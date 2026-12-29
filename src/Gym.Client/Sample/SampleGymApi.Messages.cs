using System.Globalization;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client.Sample;

/// <summary>
/// The messages in the sample (v0.9): switched on with a low balance, four templates in different states, the three automatic
/// messages, and a log with every state. Nothing leaves the PC; the texts, lengths and dates follow the server's rules.
/// </summary>
public sealed partial class SampleGymApi
{
    private readonly List<SmsTemplateDto> smsTemplates = [];
    private readonly List<SmsRuleDto> smsRules = [];
    private readonly List<SmsMessageDto> smsLog = [];
    private SmsSettingsDto smsSettings = new(
        true, false, "titanfit", true, false, "TITANFIT", SmsWay.Template, new TimeOnly(9, 0), new TimeOnly(21, 0), SmsSettings.DefaultBalanceWarning,
        new SmsGateway(), null, null, null, null);

    public Task<SmsStatusDto> GetSmsStatusAsync(CancellationToken ct = default)
    {
        var s = smsSettings;
        var balance = s.Account?.Balance;
        return Task.FromResult(new SmsStatusDto(
            s.Enabled, s.TestMode, s.Way, s.UserName is not null && s.PasswordSet && s.Sender is not null, balance, s.AccountCheckedAt, s.BalanceWarning,
            s.BalanceWarning > 0 && balance < s.BalanceWarning, null, null, null, smsLog.Count(m => m.State == SmsState.Waiting), s.AllowedFrom, s.AllowedTo));
    }

    public async Task<SmsOptionsDto> GetSmsOptionsAsync(CancellationToken ct = default) => new(
        await GetSmsStatusAsync(ct).ConfigureAwait(true),
        smsTemplates.Where(t => t.State != SmsTemplateState.Stopped).ToList(),
        plans.Select(p => new SmsPlanDto(p.Id, p.Days)).OrderBy(p => p.Days).ToList());

    public Task<IReadOnlyList<SmsMemberDto>> SearchSmsMembersAsync(string search, CancellationToken ct = default)
    {
        var name = SearchText.Normalize(search);
        var phone = PhoneNumber.SearchKey(search);
        return ListOf(members
            .Where(m => m.Deleted is null && name.Length > 0
                && (SearchText.Normalize(m.FullName).Contains(name, StringComparison.Ordinal)
                    || (phone.Length >= 3 && m.Phone?.Contains(phone, StringComparison.Ordinal) == true)
                    || m.MemberNo.ToString(CultureInfo.InvariantCulture) == phone))
            .Take(30)
            .Select(SmsMember));
    }

    public Task<SmsPreviewDto> PreviewSmsAsync(SmsSendRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var people = SmsAudienceOf(request);
        var items = SmsItems(people, request.TemplateId, request.Text, request.Values);
        var now = DateTime.Now;
        var start = request.SendAt is { } at && at > now ? at : now;
        return Task.FromResult(new SmsPreviewDto(
            items.Count,
            items.Sum(i => i.Parts),
            items.Count == 0 ? 0 : items.Max(i => i.Parts),
            items.Take(5).ToList(),
            people.Where(m => !m.NoMessages && SmsNumber.Normalize(m.Phone) is null).Select(SmsMember).ToList(),
            people.Count(m => m.NoMessages),
            people.Count(m => !m.NoMessages && SmsNumber.Normalize(m.Phone) is not null) - items.Count,
            smsSettings.Account?.Balance,
            SmsProblem(request.TemplateId, request.Text, request.Values, items.Count),
            SmsRuleDates.NextAllowed(start, smsSettings.AllowedFrom, smsSettings.AllowedTo).ToUniversalTime()));
    }

    public Task<SmsBatchDto> SendSmsAsync(SmsSendRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var items = SmsItems(SmsAudienceOf(request), request.TemplateId, request.Text, request.Values);
        if (SmsProblem(request.TemplateId, request.Text, request.Values, items.Count) is { } problem)
        {
            throw Bad(problem, "The messages cannot be sent as they are.");
        }

        var at = request.SendAt?.ToUniversalTime() ?? DateTime.UtcNow;
        var template = smsTemplates.FirstOrDefault(t => t.Id == request.TemplateId);
        foreach (var item in items)
        {
            smsLog.Add(SmsRow(item, SmsKind.Manual, template?.Name, smsSettings.TestMode ? SmsState.Test : SmsState.Waiting, DateTime.UtcNow, current?.FullName) with { NotBefore = at });
        }

        return Task.FromResult(new SmsBatchDto(NextId(), items.Count, smsSettings.TestMode, at));
    }

    public Task<SmsNumbersDto> GetSmsNumbersAsync(SmsSendRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var people = SmsAudienceOf(request);
        return Task.FromResult(new SmsNumbersDto(
            people.Where(m => !m.NoMessages && SmsNumber.Normalize(m.Phone) is not null)
                .Select(m => new SmsNumberRowDto(SmsNumber.Format(SmsNumber.Normalize(m.Phone)!, SmsNumberFormat.International), m.FullName))
                .DistinctBy(r => r.Number).ToList(),
            people.Count(m => !m.NoMessages && SmsNumber.Normalize(m.Phone) is null),
            people.Count(m => m.NoMessages)));
    }

    public Task<SmsLogDto> GetSmsLogAsync(
        DateOnly? from = null, DateOnly? to = null, SmsState? state = null, SmsKind? kind = null, string? search = null, int page = 1, int pageSize = 50,
        CancellationToken ct = default)
    {
        var rows = smsLog
            .Where(m => (from is null || LocalDay(m.CreatedAt) >= from) && (to is null || LocalDay(m.CreatedAt) <= to) && (kind is null || m.Kind == kind)
                && (string.IsNullOrWhiteSpace(search) || SearchText.Normalize(m.MemberName).Contains(SearchText.Normalize(search), StringComparison.Ordinal)
                    || m.Number.Contains(search.Trim(), StringComparison.Ordinal)))
            .OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id)
            .ToList();
        var states = rows.GroupBy(m => m.State).ToDictionary(g => g.Key, g => g.Count());
        var shown = rows.Where(m => state is null || m.State == state).ToList();
        return Task.FromResult(new SmsLogDto(shown.Skip((page - 1) * pageSize).Take(pageSize).ToList(), shown.Count, page, pageSize, shown.Sum(m => m.Parts), states));
    }

    public Task<IReadOnlyList<SmsTotalDto>> GetSmsTotalsAsync(DateOnly from, DateOnly to, bool byMonth, CancellationToken ct = default) =>
        ListOf(smsLog
            .Where(m => LocalDay(m.CreatedAt) >= from && LocalDay(m.CreatedAt) <= to)
            .GroupBy(m => byMonth ? new DateOnly(LocalDay(m.CreatedAt).Year, LocalDay(m.CreatedAt).Month, 1) : LocalDay(m.CreatedAt))
            .OrderByDescending(g => g.Key)
            .Select(g =>
            {
                var sent = g.Where(m => m.State is SmsState.Sent or SmsState.Delivered or SmsState.NotDelivered).ToList();
                return new SmsTotalDto(
                    g.Key, sent.Count, sent.Sum(m => m.Parts), g.Count(m => m.State == SmsState.Delivered), g.Count(m => m.State == SmsState.NotDelivered),
                    g.Count(m => m.State == SmsState.Failed), g.Count(m => m.State == SmsState.Unknown), g.Count(m => m.State == SmsState.Test));
            }));

    public Task<SmsChangedDto> ResendSmsAsync(SmsIdsRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var count = 0;
        foreach (var id in request.Ids)
        {
            var index = smsLog.FindIndex(m => m.Id == id && m.CanResend && (request.MaybeSent || m.State != SmsState.Unknown));
            if (index >= 0)
            {
                var old = smsLog[index];
                smsLog[index] = old with { CanResend = false };
                smsLog.Add(SmsRow(new SmsPreviewItemDto(old.MemberId, old.MemberName, old.Number, old.Text, 0, old.Parts), old.Kind, old.TemplateName, SmsState.Waiting, DateTime.UtcNow, current?.FullName));
                count++;
            }
        }

        return Task.FromResult(new SmsChangedDto(count, request.Ids.Count - count));
    }

    public Task<SmsChangedDto> CancelSmsAsync(SmsIdsRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var count = 0;
        for (var i = 0; i < smsLog.Count; i++)
        {
            if (smsLog[i].State == SmsState.Waiting && (request.Ids.Count == 0 || request.Ids.Contains(smsLog[i].Id)))
            {
                smsLog[i] = smsLog[i] with { State = SmsState.Cancelled, Error = SmsError.ByHand, CanCancel = false, CanResend = true, StateAt = DateTime.UtcNow };
                count++;
            }
        }

        return Task.FromResult(new SmsChangedDto(count, Math.Max(0, request.Ids.Count - count)));
    }

    public Task<IReadOnlyList<SmsTemplateDto>> GetSmsTemplatesAsync(CancellationToken ct = default) => ListOf(smsTemplates.OrderBy(t => t.Id));

    public Task<SmsTemplateDto> CreateSmsTemplateAsync(SaveSmsTemplateRequest request, CancellationToken ct = default)
    {
        var template = SmsTemplateOf(NextId(), null, request);
        smsTemplates.Add(template);
        return Task.FromResult(template);
    }

    public Task<SmsTemplateDto> UpdateSmsTemplateAsync(int id, SaveSmsTemplateRequest request, CancellationToken ct = default)
    {
        var index = SmsTemplateIndex(id);
        smsTemplates[index] = SmsTemplateOf(id, smsTemplates[index].Key, request) with { IsUsedByRule = smsTemplates[index].IsUsedByRule };
        return Task.FromResult(smsTemplates[index]);
    }

    public Task DeleteSmsTemplateAsync(int id, CancellationToken ct = default)
    {
        var index = SmsTemplateIndex(id);
        if (smsTemplates[index].Key is null)
        {
            smsTemplates.RemoveAt(index);
        }
        else
        {
            smsTemplates[index] = smsTemplates[index] with { State = SmsTemplateState.Stopped, StateDate = Today };
        }

        return Task.CompletedTask;
    }

    public Task<DocumentPrintDto> PrintSmsLetterAsync(IReadOnlyList<int> templateIds, CancellationToken ct = default)
    {
        var chosen = smsTemplates.Where(t => templateIds.Contains(t.Id)).ToList();
        if (chosen.Count == 0)
        {
            throw Bad("sms_no_templates", "Choose at least one template.");
        }

        var d = documentSettings;
        return Task.FromResult(SmsLetter.Print(
            new DocumentGymInfo(d.GymName ?? GymSettings.DefaultGymName, d.LegalName, d.Address, d.Phone, d.ManagerName, d.RegistrationNo),
            smsSettings.Sender, chosen, DateTime.UtcNow));
    }

    public Task<IReadOnlyList<SmsRuleDto>> GetSmsRulesAsync(CancellationToken ct = default) => ListOf(smsRules);

    public Task<SmsRuleDto> SaveSmsRuleAsync(SmsRuleKind kind, SaveSmsRuleRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var days = SmsRuleDates.CleanDays(request.Days, kind);
        if (kind != SmsRuleKind.Welcome && days.Count == 0)
        {
            throw Bad("sms_no_days", "Give at least one number of days.");
        }

        var index = smsRules.FindIndex(r => r.Kind == kind);
        smsRules[index] = smsRules[index] with
        {
            Enabled = request.Enabled,
            TemplateId = request.TemplateId,
            Days = days,
            Hour = request.Hour,
            CameWithinDays = request.CameWithinDays,
            Values = request.Values ?? new Dictionary<int, string>(),
        };
        return Task.FromResult(smsRules[index]);
    }

    public Task<SmsRulePreviewDto> PreviewSmsRuleAsync(SmsRuleKind kind, CancellationToken ct = default)
    {
        var rule = smsRules.First(r => r.Kind == kind);
        var people = members.Where(m => m.Deleted is null && StatusOf(m.Id, SubscriptionKind.Membership) is { } membership && kind switch
        {
            SmsRuleKind.EndingSoon => SmsRuleDates.EndingSoon(membership.EndDate, Today, rule.Days) is not null,
            SmsRuleKind.StillAttending => UnpaidOf(m.Id) is { } visits
                && SmsRuleDates.StillAttending(membership.EndDate, visits.LastDay, Today, rule.Days, rule.CameWithinDays) is not null,
            _ => subscriptions.Count(s => s.MemberId == m.Id && s.Kind == SubscriptionKind.Membership) == 1
                && subscriptions.First(s => s.MemberId == m.Id && s.Kind == SubscriptionKind.Membership).StartDate == Today,
        }).ToList();
        return Task.FromResult(new SmsRulePreviewDto(
            SmsItems(people, rule.TemplateId, null, rule.Values),
            people.Where(m => !m.NoMessages && SmsNumber.Normalize(m.Phone) is null).Select(SmsMember).ToList(),
            people.Count(m => m.NoMessages),
            0,
            !smsSettings.Enabled ? "sms_off" : !rule.Enabled ? "sms_rule_off" : SmsProblem(rule.TemplateId, null, rule.Values, 1)));
    }

    public Task<SmsSettingsDto> GetSmsSettingsAsync(CancellationToken ct = default) => Task.FromResult(smsSettings);

    public Task<SmsSettingsDto> SaveSmsSettingsAsync(SaveSmsSettingsRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Gateway?.Problem() is { } problem)
        {
            throw Bad(problem, "The advanced settings are not valid.");
        }

        smsSettings = smsSettings with
        {
            Enabled = request.Enabled,
            TestMode = request.TestMode,
            UserName = request.UserName,
            PasswordSet = request.Password is null ? smsSettings.PasswordSet : request.Password.Length > 0,
            Sender = request.Sender,
            Way = request.Way,
            AllowedFrom = request.AllowedFrom,
            AllowedTo = request.AllowedTo,
            BalanceWarning = request.BalanceWarning,
            Gateway = request.Gateway ?? smsSettings.Gateway,
        };
        return Task.FromResult(smsSettings);
    }

    public Task<SmsCheckDto> CheckSmsAccountAsync(CancellationToken ct = default)
    {
        if (smsSettings.CertificateFingerprint is null)
        {
            return Task.FromResult(new SmsCheckDto(SmsError.Certificate, null, null, string.Concat(Enumerable.Repeat("5A3C9E1F", 8)), "CN=bms.syriatel.sy"));
        }

        return Task.FromResult(new SmsCheckDto(
            null, smsSettings.Account,
            "FirstName:TitanFit,LastName:Gym,Email:,AccessTimeStart:900,AccessTimeEnd:2100,UsingAPI:True,SMSBalance:8420,MMSBalance:0,VMSBalance:0,FlashBalance:0,ExpiryDate:31/12/2027,Active:True"));
    }

    public Task<SmsSettingsDto> AcceptSmsCertificateAsync(AcceptSmsCertificateRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        smsSettings = smsSettings with { CertificateFingerprint = request.Fingerprint, CertificateAcceptedAt = DateTime.UtcNow };
        return Task.FromResult(smsSettings);
    }

    public Task<SmsTrialDto> SendTrialSmsAsync(SmsTrialRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (SmsNumber.Normalize(request.Number) is not { } number)
        {
            throw Bad("sms_bad_mobile", "This is not a Syrian mobile number.");
        }

        if (SmsProblem(request.TemplateId, request.Text, request.Values, 1) is { } problem)
        {
            throw Bad(problem, "This text cannot be sent as it is.");
        }

        var item = SmsItems([members[0]], request.TemplateId, request.Text, request.Values)[0] with { MemberId = null, MemberName = "", Number = number };
        var row = SmsRow(item, SmsKind.Trial, null, smsSettings.TestMode ? SmsState.Test : SmsState.Sent, DateTime.UtcNow, current?.FullName);
        smsLog.Add(row);
        return Task.FromResult(new SmsTrialDto(row.State, null, row.JobId, row.Answer, row.Text, row.Parts));
    }

    /// <summary>Smoke screenshots: the state after the installation, off and in test mode, nothing filled in.</summary>
    public void UseFreshMessages()
    {
        smsLog.Clear();
        smsSettings = new SmsSettingsDto(
            false, true, null, false, false, null, SmsWay.Template, new TimeOnly(9, 0), new TimeOnly(21, 0), SmsSettings.DefaultBalanceWarning, new SmsGateway(),
            null, null, null, null);
    }

    /// <summary>Smoke screenshots: two members without a mobile number.</summary>
    public void UseOddPhones()
    {
        members[17].Phone = "011 000 0000";
        members[18].Phone = null;
    }

    private void SeedMessages()
    {
        SmsBlankDef[] ending = [new(1, SmsBlank.FirstName), new(2, SmsBlank.EndDate), new(3, SmsBlank.GymName)];
        smsTemplates.AddRange(
        [
            new(1, "ending-soon", "قرب انتهاء الاشتراك", "TF-001", "مرحبًا (1)، ينتهي اشتراكك في (3) بتاريخ (2). ننتظرك لتجديده.", ending,
                SmsTemplateState.Approved, null, Today.AddDays(-9), At(Today.AddDays(-9), 11, 0), true),
            new(2, "ended", "انتهى الاشتراك", null, "مرحبًا (1)، انتهى اشتراكك في (3) بتاريخ (2). يسعدنا أن تعود إلينا.", ending,
                SmsTemplateState.Sent, "أُرسل الكتاب مع المندوب", Today.AddDays(-2), At(Today.AddDays(-2), 13, 0)),
            new(3, "still-attending", "انتهى الاشتراك وما زال يحضر", "TF-002", "مرحبًا (1)، انتهى اشتراكك في (3) بتاريخ (2). نرجو تجديده في زيارتك القادمة.", ending,
                SmsTemplateState.Approved, null, Today.AddDays(-9), At(Today.AddDays(-9), 11, 5), true),
            new(4, "welcome", "ترحيب بمشترك جديد", null, "أهلًا بك (1) في (2). اشتراكك ساري حتى (3). نتمنى لك تمرينًا موفقًا.",
                [new(1, SmsBlank.FirstName), new(2, SmsBlank.GymName), new(3, SmsBlank.EndDate)], SmsTemplateState.Draft, null, null, At(Today.AddDays(-12), 10, 0)),
            new(5, null, "عطلة النادي", "TF-003", "مشتركنا العزيز، النادي مغلق يوم (1) بمناسبة (2). نراكم بعدها بخير.",
                [new(1, SmsBlank.Typed, "اليوم والتاريخ"), new(2, SmsBlank.Typed, "المناسبة")], SmsTemplateState.Approved, null, Today.AddDays(-4), At(Today.AddDays(-4), 9, 30)),
        ]);
        smsRules.AddRange(
        [
            new(SmsRuleKind.EndingSoon, true, 1, [3], new TimeOnly(12, 0), SmsRule.DefaultCameWithin, new Dictionary<int, string>(), Today),
            new(SmsRuleKind.StillAttending, true, 3, [1, 7], new TimeOnly(12, 0), SmsRule.DefaultCameWithin, new Dictionary<int, string>(), Today),
            new(SmsRuleKind.Welcome, false, 4, [], new TimeOnly(12, 0), SmsRule.DefaultCameWithin, new Dictionary<int, string>(), null),
        ]);
        smsSettings = smsSettings with
        {
            CertificateFingerprint = string.Concat(Enumerable.Repeat("5A3C9E1F", 8)),
            CertificateAcceptedAt = At(Today.AddDays(-9), 10, 30),
            Account = new SmsAccountStatus("TitanFit Gym", new TimeOnly(9, 0), new TimeOnly(21, 0), true, 8420m, "31/12/2027", true),
            AccountCheckedAt = At(Today, 12, 1),
        };
        members[20].NoMessages = true;

        var holiday = SmsItems(members.Take(9).ToList(), 5, null, new Dictionary<int, string> { [1] = "الجمعة", [2] = "العيد" });
        foreach (var (item, i) in holiday.Select((item, i) => (item, i)))
        {
            smsLog.Add(SmsRow(
                item, SmsKind.Manual, smsTemplates[4].Name,
                i switch { 2 => SmsState.NotDelivered, 5 => SmsState.Failed, 7 => SmsState.Unknown, _ => SmsState.Delivered },
                At(Today.AddDays(-3), 16, 20), staff[0].FullName));
        }

        foreach (var (back, index) in new[] { (2, 14), (1, 21), (1, 0), (0, 1), (0, 12) })
        {
            var item = SmsItems([members[index]], 1, null, null)[0];
            smsLog.Add(SmsRow(item, SmsKind.EndingSoon, smsTemplates[0].Name, back == 0 ? SmsState.Sent : SmsState.Delivered, At(Today.AddDays(-back), 12, 0), null));
        }

        foreach (var item in SmsItems([members[2], members[15]], 3, null, null))
        {
            smsLog.Add(SmsRow(item, SmsKind.StillAttending, smsTemplates[2].Name, SmsState.Waiting, At(Today, 12, 0), null));
        }

        smsLog.Add(SmsRow(SmsItems([members[4]], 1, null, null)[0], SmsKind.Manual, smsTemplates[0].Name, SmsState.Test, At(Today.AddDays(-10), 15, 0), staff[0].FullName));
        smsLog.Add(SmsRow(SmsItems([members[18]], 3, null, null)[0], SmsKind.StillAttending, smsTemplates[2].Name, SmsState.Cancelled, At(Today.AddDays(-4), 12, 0), null));
    }

    private List<MemberRow> SmsAudienceOf(SmsSendRequest request)
    {
        DateOnly? End(MemberRow m) => StatusOf(m.Id, SubscriptionKind.Membership)?.EndDate;
        return members.Where(m => m.Deleted is null && request.Audience switch
        {
            SmsAudience.Active => End(m) >= Today,
            SmsAudience.EndingSoon => End(m) >= Today && End(m) <= Today.AddDays(request.Value ?? 7),
            SmsAudience.Ended => End(m) < Today && (request.Value is not { } days || days <= 0 || End(m) >= Today.AddDays(-days)),
            SmsAudience.StillAttending => UnpaidOf(m.Id) is not null,
            SmsAudience.Plan => End(m) >= Today && subscriptions.Where(s => s.MemberId == m.Id && s.Kind == SubscriptionKind.Membership).MaxBy(s => s.EndDate)?.PlanId == request.Value,
            SmsAudience.Picked => request.MemberIds?.Contains(m.Id) == true,
            _ => true,
        }).ToList();
    }

    private List<SmsPreviewItemDto> SmsItems(IReadOnlyList<MemberRow> people, int? templateId, string? free, IReadOnlyDictionary<int, string>? typed)
    {
        var template = smsTemplates.FirstOrDefault(t => t.Id == templateId);
        var items = new List<SmsPreviewItemDto>();
        foreach (var m in people.Where(m => !m.NoMessages))
        {
            if (SmsNumber.Normalize(m.Phone) is not { } number)
            {
                continue;
            }

            var last = subscriptions.Where(s => s.MemberId == m.Id && s.Kind == SubscriptionKind.Membership).MaxBy(s => s.EndDate);
            var text = template is null
                ? free ?? ""
                : SmsText.Fill(template.Text, template.Blanks.ToDictionary(b => b.Number, b => SmsText.CleanValue(b.Source switch
                {
                    SmsBlank.FirstName => m.FirstName,
                    SmsBlank.FullName => m.FullName,
                    SmsBlank.Plan => last is null ? "" : SmsText.ArabicDays(last.Days),
                    SmsBlank.StartDate => last is null ? "" : SmsText.Date(last.StartDate),
                    SmsBlank.EndDate => last is null ? "" : SmsText.Date(last.EndDate),
                    SmsBlank.DaysLeft => last is null ? "" : Math.Max(0, last.EndDate.DayNumber - Today.DayNumber).ToString(CultureInfo.InvariantCulture),
                    SmsBlank.GymName => settings.GymName ?? GymSettings.DefaultGymName,
                    _ => typed?.GetValueOrDefault(b.Number) ?? "",
                })));
            var length = SmsText.Measure(text);
            if (!items.Any(i => i.Number == number && i.Text == text))
            {
                items.Add(new SmsPreviewItemDto(m.Id, m.FullName, number, text, length.Characters, length.Parts));
            }
        }

        return items;
    }

    private string? SmsProblem(int? templateId, string? free, IReadOnlyDictionary<int, string>? typed, int count)
    {
        var template = smsTemplates.FirstOrDefault(t => t.Id == templateId);
        var isReal = !smsSettings.TestMode && smsSettings.Way == SmsWay.Template;
        return !smsSettings.Enabled ? "sms_off"
            : template is null && string.IsNullOrWhiteSpace(free) ? "sms_no_text"
            : template?.Blanks.Any(b => b.Source == SmsBlank.Typed && string.IsNullOrWhiteSpace(typed?.GetValueOrDefault(b.Number))) == true ? "sms_value_missing"
            : isReal && template is null ? "sms_free_text_way"
            : isReal && template!.Code is null ? "sms_template_no_code"
            : count == 0 ? "sms_no_recipients"
            : null;
    }

    private SmsMemberDto SmsMember(MemberRow m) => new(
        m.Id, MemberNumber.Format(m.MemberNo), m.FullName, m.Phone, SmsNumber.Normalize(m.Phone), m.NoMessages, StatusOf(m.Id, SubscriptionKind.Membership)?.EndDate);

    private int SmsTemplateIndex(int id) =>
        smsTemplates.FindIndex(t => t.Id == id) is >= 0 and var index ? index : throw NotFound("sms_template_not_found", "No such template.");

    private SmsTemplateDto SmsTemplateOf(int id, string? key, SaveSmsTemplateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Text))
        {
            throw Bad("validation", "Name and text are required.");
        }

        var blanks = SmsText.Blanks(request.Text).Select(n => request.Blanks?.FirstOrDefault(b => b.Number == n) ?? new SmsBlankDef(n, SmsBlank.Typed)).ToList();
        return new SmsTemplateDto(
            id, key, request.Name.Trim(), string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim(), request.Text.Trim(), blanks, request.State,
            request.Notes, request.StateDate ?? Today, DateTime.UtcNow);
    }

    private SmsMessageDto SmsRow(SmsPreviewItemDto item, SmsKind kind, string? template, SmsState state, DateTime at, string? by)
    {
        var id = NextId();
        var left = state is SmsState.Sent or SmsState.Delivered or SmsState.NotDelivered;
        return new SmsMessageDto(
            id, item.MemberId, item.MemberName, item.Number, kind, template, item.Text, item.Parts, state, state == SmsState.Test,
            state switch { SmsState.Failed => SmsError.BadNumber, SmsState.Unknown => SmsError.NoAnswer, SmsState.Cancelled => SmsError.TooLate, _ => null },
            left ? (70_000 + id).ToString(CultureInfo.InvariantCulture) : null,
            left ? (70_000 + id).ToString(CultureInfo.InvariantCulture) : state == SmsState.Failed ? "Invalid mobile number." : null,
            at, at, by, left || state == SmsState.Unknown ? at.AddSeconds(8) : null, at.AddMinutes(2),
            state is SmsState.Failed or SmsState.NotDelivered or SmsState.Unknown or SmsState.Cancelled, state == SmsState.Waiting);
    }
}
