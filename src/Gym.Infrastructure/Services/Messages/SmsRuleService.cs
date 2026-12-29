using System.Globalization;
using Gym.Infrastructure.Storage;
using Microsoft.Extensions.Logging;

namespace Gym.Infrastructure.Services;

/// <summary>
/// The automatic messages: once a day at their hour (or later the same day when the PC was off, inside the allowed hours) each
/// rule writes its messages into the queue. The key of a reminder is unique in the database, so nobody gets the same one twice.
/// </summary>
public sealed class SmsRuleService(GymDbContext db, GymClock clock, SettingsService gym, FingerprintCipher cipher, ILogger<SmsRuleService> logger)
{
    public async Task<IReadOnlyList<SmsRuleDto>> ListAsync(CancellationToken ct = default) =>
        (await db.SmsRules.AsNoTracking().ToListAsync(ct)).OrderBy(r => r.Kind).Select(ToDto).ToList();

    public async Task<SmsRuleDto> SaveAsync(SmsRuleKind kind, SaveSmsRuleRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var rule = await FindAsync(kind, ct);
        if (request.TemplateId is { } id && !await db.SmsTemplates.AnyAsync(t => t.Id == id, ct))
        {
            throw new NotFoundException("sms_template_not_found", $"Template {id} does not exist.");
        }

        var days = SmsRuleDates.CleanDays(request.Days, kind);
        if (kind != SmsRuleKind.Welcome && days.Count == 0)
        {
            throw new DomainException("sms_no_days", "Give at least one number of days.");
        }

        var now = clock.UtcNow;
        if (request.Enabled && !rule.Enabled)
        {
            rule.EnabledAt = now;
        }

        if (request.Hour != rule.Hour && request.Hour > TimeOnly.FromDateTime(clock.LocalNow))
        {
            rule.LastRunOn = null; // Moved to later today: it runs then; the keys keep anybody from getting it twice.
        }

        rule.Enabled = request.Enabled;
        rule.TemplateId = request.TemplateId;
        rule.Days = [.. days];
        rule.Hour = request.Hour;
        rule.CameWithinDays = Guard.Range(request.CameWithinDays, "Days since the last visit", 1, SmsRuleDates.MaxDays);
        rule.Values = SmsJson.Write((request.Values ?? new Dictionary<int, string>())
            .Where(v => !string.IsNullOrWhiteSpace(v.Value)).ToDictionary(v => v.Key, v => SmsText.CleanValue(v.Value)));
        rule.UpdatedAt = now;
        rule.UpdatedById = staffId;
        AuditService.Add(
            db, now, staffId, AuditActions.MessageRule, AuditEntities.Messages, "rule " + kind, null, null,
            $"enabled={rule.Enabled}; template={rule.TemplateId}; days={string.Join(',', rule.Days)}; hour={rule.Hour.ToString("HH:mm", CultureInfo.InvariantCulture)}");
        await db.SaveChangesAsync(ct);
        return ToDto(rule);
    }

    /// <summary>Who would get it today, whether the rule is on or not.</summary>
    public async Task<SmsRulePreviewDto> PreviewAsync(SmsRuleKind kind, CancellationToken ct = default)
    {
        var settings = await SmsSettingsService.ReadAsync(db, ct);
        var rule = await db.SmsRules.AsNoTracking().FirstOrDefaultAsync(r => r.Kind == kind, ct) ?? throw NotFound(kind);
        var due = await DueAsync(rule, settings, ct);
        var problem = !settings.Enabled ? "sms_off" : !rule.Enabled ? "sms_rule_off" : due.Problem;
        return new SmsRulePreviewDto(
            due.Messages.Select(m => m.Draft.ToPreview()).ToList(),
            due.WithoutNumber.Select(m => m.ToDto()).ToList(),
            due.NoMessages,
            due.Already,
            problem);
    }

    /// <summary>Runs every rule that is due now. Returns how many messages were written.</summary>
    public async Task<int> RunDueAsync(CancellationToken ct = default)
    {
        var settings = await SmsSettingsService.ReadAsync(db, ct);
        if (!settings.Enabled)
        {
            return 0;
        }

        var written = 0;
        foreach (var kind in await db.SmsRules.AsNoTracking().Where(r => r.Enabled).OrderBy(r => r.Id).Select(r => r.Kind).ToListAsync(ct))
        {
            written += await RunAsync(kind, settings, ct);
        }

        return written;
    }

    private async Task<int> RunAsync(SmsRuleKind kind, SmsSettings settings, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Two workers: the second one waits here and then sees that today is done.
        var name = kind.ToString();
        var rule = (await db.SmsRules.FromSql($"SELECT * FROM sms_rules WHERE kind = {name} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if (rule is not { Enabled: true } || !SmsRuleDates.IsDue(clock.LocalNow, rule.Hour, rule.LastRunOn, settings.AllowedFrom, settings.AllowedTo))
        {
            return 0;
        }

        var due = await DueAsync(rule, settings, ct);
        if (due.Problem is not null)
        {
            return 0; // Shown on the page; put right today, it still runs today.
        }

        var now = clock.UtcNow;
        var today = clock.Today;
        if (due.Messages.Count > 0)
        {
            var batch = new SmsBatch
            {
                RequestId = Guid.NewGuid(),
                Kind = KindOf(kind),
                TemplateId = due.Draft.TemplateId,
                Text = due.Draft.Text,
                ScheduledAt = now,
                Total = due.Messages.Count,
                IsTest = settings.TestMode,
                CreatedAt = now,
            };
            db.SmsBatches.Add(batch);
            await db.SaveChangesAsync(ct);
            foreach (var (message, key, isSame) in due.Messages.Select(m => (m.Draft, m.Key, false)).Concat(due.SameNumber.Select(m => (m.Draft, m.Key, true))))
            {
                var row = message.ToRow(due.Draft, batch.Kind, settings.TestMode, now, now, null);
                row.BatchId = batch.Id;
                row.DedupeKey = key;
                row.ExpiresOn = today;
                if (isSame)
                {
                    row.State = SmsState.Cancelled;
                    row.Error = SmsError.SameNumber;
                }

                db.SmsMessages.Add(row);
            }
        }

        rule.LastRunOn = today;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        logger.LogInformation("Automatic messages {Kind}: {Count} written (test mode: {Test}).", kind, due.Messages.Count, settings.TestMode);
        return due.Messages.Count;
    }

    private async Task<Due> DueAsync(SmsRule rule, SmsSettings settings, CancellationToken ct)
    {
        var template = rule.TemplateId is { } id ? await db.SmsTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct) : null;
        var draft = template is null ? SmsDraft.Free("") : SmsDraft.Of(template);
        var typed = rule.TypedValues();
        var problem = template is null ? "sms_no_template"
            : draft.ProblemFor(settings, typed)
                ?? (!settings.TestMode && SmsQueue.AccountOf(settings, cipher) is null ? "sms_not_set_up" : null);

        var today = clock.Today;
        var candidates = new List<(SmsRecipient Member, string Key)>();
        if (rule.Kind == SmsRuleKind.StillAttending)
        {
            var visits = (await UnpaidVisitQueries.ListAsync(db, clock, ct)).ToDictionary(v => v.MemberId, v => v.LastVisit);
            if (visits.Count > 0)
            {
                foreach (var member in await SmsRecipients.LoadAsync(db, visits.Keys, ct))
                {
                    if (member is { End: { } end, SubscriptionId: { } subscription }
                        && SmsRuleDates.StillAttending(end, visits[member.Id], today, rule.Days, rule.CameWithinDays) is { } days)
                    {
                        candidates.Add((member, SmsRuleDates.Key(rule.Kind, subscription, days)));
                    }
                }
            }
        }
        else
        {
            // Welcome: who joined since it was switched on, today or yesterday (yesterday evening came after the hour).
            var since = rule.EnabledAt is { } enabled && rule.Enabled ? enabled : clock.StartOfDayUtc(today);
            var yesterday = clock.StartOfDayUtc(today.AddDays(-1));
            foreach (var member in await SmsRecipients.LoadAsync(db, null, ct))
            {
                if (member is not { End: { } end, SubscriptionId: { } subscription })
                {
                    continue;
                }

                if (rule.Kind == SmsRuleKind.Welcome)
                {
                    if (member.IsFirst && member.SoldAt >= since && member.SoldAt >= yesterday && end >= today)
                    {
                        candidates.Add((member, SmsRuleDates.Key(rule.Kind, subscription, 0)));
                    }
                }
                else if (SmsRuleDates.EndingSoon(end, today, rule.Days) is { } days)
                {
                    candidates.Add((member, SmsRuleDates.Key(rule.Kind, subscription, days)));
                }
            }
        }

        if (settings.TestMode)
        {
            candidates = candidates.Select(c => (c.Member, SmsRuleDates.TestKey(c.Key))).ToList();
        }

        var keys = candidates.Select(c => c.Key).ToList();
        var known = (await db.SmsMessages.AsNoTracking().Where(m => m.DedupeKey != null && keys.Contains(m.DedupeKey)).Select(m => m.DedupeKey!).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        var open = candidates.Where(c => !known.Contains(c.Key)).ToList();
        var keyOf = open.ToDictionary(c => c.Member.Id, c => c.Key);
        var (messages, same) = SmsRecipients.Fill(
            draft, open.Select(c => c.Member), (await gym.GetAsync(ct)).GymName, today, typed, settings.Gateway().ValueSeparator);
        return new Due(
            draft,
            messages.Select(m => (m, keyOf[m.Member.Id])).ToList(),
            same.Select(m => (m, keyOf[m.Member.Id])).ToList(),
            open.Select(c => c.Member).Where(m => !m.NoMessages && m.Number is null).ToList(),
            open.Count(c => c.Member.NoMessages),
            known.Count,
            problem);
    }

    private async Task<SmsRule> FindAsync(SmsRuleKind kind, CancellationToken ct) =>
        await db.SmsRules.FirstOrDefaultAsync(r => r.Kind == kind, ct) ?? throw NotFound(kind);

    private static NotFoundException NotFound(SmsRuleKind kind) => new("sms_rule_not_found", $"There is no automatic message {kind}.");

    private static SmsKind KindOf(SmsRuleKind kind) => kind switch
    {
        SmsRuleKind.EndingSoon => SmsKind.EndingSoon,
        SmsRuleKind.StillAttending => SmsKind.StillAttending,
        _ => SmsKind.Welcome,
    };

    private static SmsRuleDto ToDto(SmsRule r) => new(r.Kind, r.Enabled, r.TemplateId, r.Days, r.Hour, r.CameWithinDays, r.TypedValues(), r.LastRunOn);

    private sealed record Due(
        SmsDraft Draft,
        List<(SmsDraftMessage Draft, string Key)> Messages,
        List<(SmsDraftMessage Draft, string Key)> SameNumber,
        List<SmsRecipient> WithoutNumber,
        int NoMessages,
        int Already,
        string? Problem);
}
