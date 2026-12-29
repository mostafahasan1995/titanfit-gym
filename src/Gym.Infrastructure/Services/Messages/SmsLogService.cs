using Gym.Infrastructure.Storage;

namespace Gym.Infrastructure.Services;

/// <summary>What the log is filtered by; the days are the gym's, by when the message was written.</summary>
public sealed record SmsLogFilter(DateOnly? From, DateOnly? To, SmsState? State, SmsKind? Kind, string? Search);

/// <summary>The log of the messages, its totals, sending again and cancelling.</summary>
public sealed class SmsLogService(GymDbContext db, GymClock clock, FingerprintCipher cipher)
{
    private static readonly SmsState[] Resendable = [SmsState.Failed, SmsState.NotDelivered, SmsState.Unknown, SmsState.Cancelled];

    public async Task<SmsLogDto> ListAsync(SmsLogFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        (page, pageSize) = Guard.Paging(page, pageSize, 200);
        var query = Filter(filter);
        var states = await query.GroupBy(m => m.State).Select(g => new { State = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.State, g => g.Count, ct);
        if (filter.State is { } state)
        {
            query = query.Where(m => m.State == state);
        }

        var total = await query.CountAsync(ct);
        var parts = await query.SumAsync(m => (int?)m.Parts, ct) ?? 0;
        var rows = await query.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var ids = rows.Select(r => (long?)r.Id).ToList();
        var again = (await db.SmsMessages.AsNoTracking().Where(m => ids.Contains(m.ResentOfId)).Select(m => m.ResentOfId!.Value).ToListAsync(ct)).ToHashSet();
        var staffIds = rows.Where(r => r.CreatedById is not null).Select(r => r.CreatedById!.Value).Distinct().ToList();
        var names = await db.Staff.AsNoTracking().Where(s => staffIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.FullName, ct);
        return new SmsLogDto(
            rows.Select(m => new SmsMessageDto(
                m.Id, m.MemberId, m.MemberName, m.Number, m.Kind, m.TemplateName, m.Text, m.Parts, m.State, m.IsTest, m.Error, m.JobId, m.Answer,
                m.NotBefore, m.CreatedAt, m.CreatedById is { } by ? names.GetValueOrDefault(by) : null, m.SentAt, m.StateAt,
                CanResend(m) && !again.Contains(m.Id), m.State == SmsState.Waiting)).ToList(),
            total, page, pageSize, parts, states);
    }

    /// <summary>Per day or per month, the newest first; a period without messages has no row.</summary>
    public async Task<IReadOnlyList<SmsTotalDto>> TotalsAsync(DateOnly from, DateOnly to, bool byMonth, CancellationToken ct = default)
    {
        var rows = await Filter(new SmsLogFilter(from, to, null, null, null))
            .Select(m => new { m.CreatedAt, m.State, m.Parts })
            .ToListAsync(ct);
        return rows
            .GroupBy(m => PeriodOf(clock.ToLocalDate(m.CreatedAt)))
            .OrderByDescending(g => g.Key)
            .Select(g =>
            {
                var sent = g.Where(m => m.State is SmsState.Sent or SmsState.Delivered or SmsState.NotDelivered).ToList();
                return new SmsTotalDto(
                    g.Key, sent.Count, sent.Sum(m => m.Parts), Count(SmsState.Delivered), Count(SmsState.NotDelivered), Count(SmsState.Failed),
                    Count(SmsState.Unknown), Count(SmsState.Test));

                int Count(SmsState state) => g.Count(m => m.State == state);
            })
            .ToList();

        DateOnly PeriodOf(DateOnly day) => byMonth ? new DateOnly(day.Year, day.Month, 1) : day;
    }

    /// <summary>
    /// Sends messages again: a new row each, so the old one stays as it was. Unknown ones only when the person said so
    /// (<see cref="SmsIdsRequest.MaybeSent"/>): the member may get them twice.
    /// </summary>
    public async Task<SmsChangedDto> ResendAsync(SmsIdsRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var settings = await SmsSettingsService.ReadAsync(db, ct);
        if (!settings.Enabled)
        {
            throw new DomainException("sms_off", "Messages are switched off.");
        }

        if (!settings.TestMode && SmsQueue.AccountOf(settings, cipher) is null)
        {
            throw new DomainException("sms_not_set_up", "User name, password or sender name is missing.");
        }

        var ids = request.Ids.Distinct().ToList();
        await using var transaction = await Transactions.BeginAsync(db, ct);
        var idArray = ids.ToArray();

        // Locked, so two presses at the same time make one new message.
        var rows = await db.SmsMessages.FromSql($"SELECT * FROM sms_messages WHERE id = ANY ({idArray}) ORDER BY id FOR UPDATE").ToListAsync(ct);
        var wanted = ids.Select(i => (long?)i).ToList();
        var again = (await db.SmsMessages.AsNoTracking().Where(m => wanted.Contains(m.ResentOfId)).Select(m => m.ResentOfId!.Value).ToListAsync(ct)).ToHashSet();
        var templateIds = rows.Where(r => r.TemplateId is not null).Select(r => r.TemplateId!.Value).Distinct().ToList();
        var codes = await db.SmsTemplates.AsNoTracking().Where(t => templateIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Code, ct);
        var now = clock.UtcNow;
        var count = 0;
        foreach (var old in rows.Where(m => CanResend(m) && !again.Contains(m.Id) && (request.MaybeSent || m.State != SmsState.Unknown)))
        {
            db.SmsMessages.Add(new SmsMessage
            {
                MemberId = old.MemberId,
                MemberName = old.MemberName,
                Number = old.Number,
                Kind = old.Kind,
                TemplateId = old.TemplateId,
                TemplateName = old.TemplateName,

                // The code may have come since.
                TemplateCode = old.TemplateId is { } id && codes.GetValueOrDefault(id) is { } code ? code : old.TemplateCode,
                Values = old.Values,
                Text = old.Text,
                Parts = old.Parts,
                State = settings.TestMode ? SmsState.Test : SmsState.Waiting,
                IsTest = settings.TestMode,
                NotBefore = now,
                StateAt = now,
                ResentOfId = old.Id,
                CreatedAt = now,
                CreatedById = staffId,
            });
            count++;
        }

        if (count > 0)
        {
            AuditService.Add(db, now, staffId, AuditActions.MessageResend, AuditEntities.Messages, "log", null, null, $"messages={count}");
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new SmsChangedDto(count, ids.Count - count);
    }

    /// <summary>Cancels waiting messages; without ids all that wait. One that just left is skipped.</summary>
    public async Task<SmsChangedDto> CancelAsync(SmsIdsRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.UtcNow;
        var ids = request.Ids.Distinct().ToList();
        var waiting = db.SmsMessages.Where(m => m.State == SmsState.Waiting);
        if (ids.Count > 0)
        {
            waiting = waiting.Where(m => ids.Contains(m.Id));
        }

        var count = await waiting.ExecuteUpdateAsync(
            s => s.SetProperty(m => m.State, SmsState.Cancelled).SetProperty(m => m.Error, SmsError.ByHand).SetProperty(m => m.StateAt, now), ct);
        if (count > 0)
        {
            AuditService.Add(db, now, staffId, AuditActions.MessageCancel, AuditEntities.Messages, "log", null, null, $"messages={count}");
            await db.SaveChangesAsync(ct);
        }

        return new SmsChangedDto(count, Math.Max(0, ids.Count - count));
    }

    private static bool CanResend(SmsMessage m) => !m.IsTest && Resendable.Contains(m.State) && m.Error != SmsError.SameNumber;

    private IQueryable<SmsMessage> Filter(SmsLogFilter filter)
    {
        var query = db.SmsMessages.AsNoTracking();
        if (filter.From is { } from)
        {
            var start = clock.StartOfDayUtc(from);
            query = query.Where(m => m.CreatedAt >= start);
        }

        if (filter.To is { } to)
        {
            var end = clock.StartOfDayUtc(to.AddDays(1));
            query = query.Where(m => m.CreatedAt < end);
        }

        if (filter.Kind is { } kind)
        {
            query = query.Where(m => m.Kind == kind);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var text = "%" + Guard.EscapeLike(filter.Search.Trim()) + "%";
            var phone = PhoneNumber.SearchKey(filter.Search);
            var phonePattern = "%" + phone + "%";
            query = query.Where(m => EF.Functions.ILike(m.MemberName, text, "\\") || (phone.Length >= 3 && EF.Functions.Like(m.Number, phonePattern)));
        }

        return query;
    }
}
