using System.Globalization;
using Gym.Infrastructure.Storage;

namespace Gym.Infrastructure.Services;

/// <summary>Sending by hand: who gets it, the preview, putting it in the queue, and the file of numbers.</summary>
public sealed class SmsSendService(GymDbContext db, GymClock clock, SettingsService gym, SmsSettingsService messages, FingerprintCipher cipher)
{
    private const int Samples = 5;
    private const int MaxSearch = 30;

    public async Task<SmsOptionsDto> OptionsAsync(CancellationToken ct = default)
    {
        var templates = await db.SmsTemplates.AsNoTracking().Where(t => t.State != SmsTemplateState.Stopped).OrderBy(t => t.Id).ToListAsync(ct);
        var plans = await db.Plans.AsNoTracking().OrderByDescending(p => p.IsActive).ThenBy(p => p.Days)
            .Select(p => new SmsPlanDto(p.Id, p.Days)).ToListAsync(ct);
        return new SmsOptionsDto(await messages.StatusAsync(ct), templates.Select(t => SmsTemplateService.ToDto(t, false)).ToList(), plans);
    }

    /// <summary>Members by name, phone or member number, to pick them by hand.</summary>
    public async Task<IReadOnlyList<SmsMemberDto>> SearchAsync(string? search, CancellationToken ct = default)
    {
        var name = SearchText.Normalize(search);
        if (name.Length == 0)
        {
            return [];
        }

        var pattern = "%" + Guard.EscapeLike(name) + "%";
        var phone = PhoneNumber.SearchKey(search);
        var phonePattern = "%" + phone + "%";
        var number = int.TryParse(SearchText.DigitsOnly(search), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1;
        var ids = await db.Members.AsNoTracking()
            .Where(m => m.DeletedAt == null
                && (EF.Functions.Like(m.SearchName, pattern, "\\") || m.MemberNo == number
                    || (phone.Length >= 3 && m.Phone != null && EF.Functions.Like(m.Phone, phonePattern))))
            .OrderBy(m => m.SearchName).ThenBy(m => m.MemberNo)
            .Take(MaxSearch)
            .Select(m => m.Id)
            .ToListAsync(ct);
        return ids.Count == 0 ? [] : (await SmsRecipients.LoadAsync(db, ids, ct)).OrderBy(m => m.FullName, StringComparer.Ordinal).Select(m => m.ToDto()).ToList();
    }

    public async Task<SmsPreviewDto> PreviewAsync(SmsSendRequest request, CancellationToken ct = default)
    {
        var plan = await PlanAsync(request, ct);
        var lengths = plan.Messages.Select(m => m.Length.Parts).ToList();
        return new SmsPreviewDto(
            plan.Messages.Count,
            lengths.Sum(),
            lengths.Count == 0 ? 0 : lengths.Max(),
            plan.Messages.Take(Samples).Select(m => m.ToPreview()).ToList(),
            plan.Members.Where(m => !m.NoMessages && m.Number is null).Select(m => m.ToDto()).ToList(),
            plan.Members.Count(m => m.NoMessages),
            plan.SameNumber.Count,
            await messages.BalanceAsync(plan.Settings, ct),
            plan.Problem,
            Leaves(plan));
    }

    /// <summary>Puts the messages in the queue (in test mode only in the log). The same request again is the same sending.</summary>
    public async Task<SmsBatchDto> SendAsync(SmsSendRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var requestId = request.RequestId is { } given && given != Guid.Empty ? given : Guid.NewGuid();
        if (await db.SmsBatches.AsNoTracking().FirstOrDefaultAsync(b => b.RequestId == requestId, ct) is { } first)
        {
            return ToDto(first);
        }

        var plan = await PlanAsync(request, ct);
        if (plan.Problem is { } problem)
        {
            throw new DomainException(problem, "The messages cannot be sent as they are.");
        }

        var now = clock.UtcNow;
        var isTest = plan.Settings.TestMode;
        var batch = new SmsBatch
        {
            RequestId = requestId,
            Kind = SmsKind.Manual,
            Audience = request.Audience,
            AudienceValue = request.Value,
            TemplateId = plan.Draft.TemplateId,
            Text = plan.Draft.Text,
            ScheduledAt = plan.SendAt,
            Total = plan.Messages.Count,
            IsTest = isTest,
            CreatedAt = now,
            CreatedById = staffId,
        };
        await using var transaction = await Transactions.BeginAsync(db, ct);
        db.SmsBatches.Add(batch);
        await db.SaveChangesOrConflictAsync(ct);
        foreach (var message in plan.Messages)
        {
            var row = message.ToRow(plan.Draft, SmsKind.Manual, isTest, plan.SendAt, now, staffId);
            row.BatchId = batch.Id;
            db.SmsMessages.Add(row);
        }

        AuditService.Add(
            db, now, staffId, AuditActions.MessageSend, AuditEntities.Messages, "batch " + batch.Id.ToString(CultureInfo.InvariantCulture), null,
            plan.Draft.TemplateName, $"audience={request.Audience}; messages={batch.Total}; test={isTest}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ToDto(batch);
    }

    /// <summary>The audience's numbers once each, for an advertisement on Syriatel's own site. Written down: numbers leave the program.</summary>
    public async Task<SmsNumbersDto> NumbersAsync(SmsSendRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var members = await MembersAsync(request, ct);
        var rows = members.Where(m => !m.NoMessages && m.Number is not null)
            .DistinctBy(m => m.Number)
            .Select(m => new SmsNumberRowDto(SmsNumber.Format(m.Number!, SmsNumberFormat.International), m.FullName))
            .ToList();
        AuditService.Add(
            db, clock.UtcNow, staffId, AuditActions.MessageNumbers, AuditEntities.Messages, "numbers", null, null, $"audience={request.Audience}; numbers={rows.Count}");
        await db.SaveChangesAsync(ct);
        return new SmsNumbersDto(rows, members.Count(m => !m.NoMessages && m.Number is null), members.Count(m => m.NoMessages));
    }

    /// <summary>The template, or the free text.</summary>
    internal static async Task<SmsDraft> DraftAsync(GymDbContext db, int? templateId, string? text, CancellationToken ct)
    {
        if (templateId is { } id)
        {
            return SmsDraft.Of(await db.SmsTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct)
                ?? throw new NotFoundException("sms_template_not_found", $"Template {id} does not exist."));
        }

        return SmsDraft.Free(Guard.Optional(text, "Text", SmsText.MaxLength) ?? "");
    }

    private Task<List<SmsRecipient>> MembersAsync(SmsSendRequest request, CancellationToken ct) =>
        SmsRecipients.AudienceAsync(db, clock, Guard.Defined(request.Audience, "Audience"), request.Value, request.MemberIds?.Distinct().ToList(), ct);

    private async Task<Plan> PlanAsync(SmsSendRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var settings = await SmsSettingsService.ReadAsync(db, ct);
        var draft = await DraftAsync(db, request.TemplateId, request.Text, ct);
        var members = await MembersAsync(request, ct);
        var now = clock.UtcNow;
        var sendAt = request.SendAt is { } at ? ToUtc(at) : now;
        sendAt = sendAt < now ? now : sendAt;
        var (messages, same) = SmsRecipients.Fill(
            draft, members, (await gym.GetAsync(ct)).GymName, clock.ToLocalDate(sendAt), request.Values, settings.Gateway().ValueSeparator);
        var problem = !settings.Enabled ? "sms_off"
            : draft.ProblemFor(settings, request.Values)
                ?? (messages.Count == 0 ? "sms_no_recipients"
                    : !settings.TestMode && SmsQueue.AccountOf(settings, cipher) is null ? "sms_not_set_up"
                    : null);
        return new Plan(settings, draft, members, messages, same, sendAt, problem);
    }

    /// <summary>When the first one leaves: the chosen time, moved into the allowed hours.</summary>
    private DateTime Leaves(Plan plan) =>
        clock.LocalToUtc(SmsRuleDates.NextAllowed(clock.ToLocal(plan.SendAt), plan.Settings.AllowedFrom, plan.Settings.AllowedTo));

    private DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => clock.LocalToUtc(value),
    };

    private static SmsBatchDto ToDto(SmsBatch b) => new(b.Id, b.Total, b.IsTest, b.ScheduledAt);

    private sealed record Plan(
        SmsSettings Settings, SmsDraft Draft, List<SmsRecipient> Members, List<SmsDraftMessage> Messages, List<SmsDraftMessage> SameNumber,
        DateTime SendAt, string? Problem);
}
