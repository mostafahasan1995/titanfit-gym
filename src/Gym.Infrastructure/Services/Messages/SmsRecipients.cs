using System.Globalization;

namespace Gym.Infrastructure.Services;

/// <summary>A member with his latest membership, as the messages see him.</summary>
internal sealed record SmsRecipient(
    Guid Id,
    int MemberNo,
    string FirstName,
    string FullName,
    string? Phone,
    bool NoMessages,
    int? SubscriptionId = null,
    int? PlanId = null,
    int Days = 0,
    DateOnly? Start = null,
    DateOnly? End = null,
    DateTime? SoldAt = null,
    bool IsFirst = false)
{
    public string? Number { get; } = SmsNumber.Normalize(Phone);

    public SmsMemberDto ToDto() => new(Id, MemberNumber.Format(MemberNo), FullName, Phone, Number, NoMessages, End);
}

/// <summary>A template or a free text, ready to be filled for each member.</summary>
internal sealed record SmsDraft(
    string Text, IReadOnlyList<SmsBlankDef> Blanks, int? TemplateId, string? TemplateName, string? TemplateCode, SmsTemplateState? State)
{
    public static SmsDraft Of(SmsTemplate t) => new(t.Text, t.BlankDefs(), t.Id, t.Name, t.Code, t.State);

    public static SmsDraft Free(string text) => new(text, [], null, null, null, null);

    /// <summary>The values of the blanks of the text in the order of their numbers, for one member.</summary>
    public IReadOnlyList<(int Number, string Value)> ValuesFor(
        SmsRecipient member, string gymName, DateOnly day, IReadOnlyDictionary<int, string>? typed, string separator) =>
        TemplateId is null
            ? []
            : SmsText.Blanks(Text).Select(number =>
            {
                var source = Blanks.FirstOrDefault(b => b.Number == number)?.Source ?? SmsBlank.Typed;
                return (number, SmsText.CleanValue(source switch
                {
                    SmsBlank.FirstName => member.FirstName,
                    SmsBlank.FullName => member.FullName,
                    SmsBlank.Plan => member.Days > 0 ? SmsText.ArabicDays(member.Days) : "",
                    SmsBlank.StartDate => member.Start is { } start ? SmsText.Date(start) : "",
                    SmsBlank.EndDate => member.End is { } end ? SmsText.Date(end) : "",
                    SmsBlank.DaysLeft => member.End is { } last ? Math.Max(0, last.DayNumber - day.DayNumber).ToString(CultureInfo.InvariantCulture) : "",
                    SmsBlank.GymName => gymName,
                    _ => typed?.GetValueOrDefault(number),
                }, separator));
            }).ToList();

    /// <summary>A blank to type that has no text.</summary>
    public bool MissesTyped(IReadOnlyDictionary<int, string>? typed) =>
        TemplateId is not null && SmsText.Blanks(Text).Any(number =>
            (Blanks.FirstOrDefault(b => b.Number == number)?.Source ?? SmsBlank.Typed) == SmsBlank.Typed
            && string.IsNullOrWhiteSpace(typed?.GetValueOrDefault(number)));

    /// <summary>Why this cannot be sent for real with the way of the settings, or null.</summary>
    public string? ProblemFor(SmsSettings settings, IReadOnlyDictionary<int, string>? typed)
    {
        if (string.IsNullOrWhiteSpace(Text))
        {
            return "sms_no_text";
        }

        if (State == SmsTemplateState.Stopped)
        {
            return "sms_template_stopped";
        }

        if (MissesTyped(typed))
        {
            return "sms_value_missing";
        }

        if (settings.TestMode || settings.Way == SmsWay.FreeText)
        {
            return null;
        }

        return TemplateId is null ? "sms_free_text_way" : string.IsNullOrWhiteSpace(TemplateCode) ? "sms_template_no_code" : null;
    }
}

/// <summary>One message before it is written: who, where to, what.</summary>
internal sealed record SmsDraftMessage(SmsRecipient Member, string Number, string Text, IReadOnlyList<string> Values, SmsLength Length);

/// <summary>Reads the members for the messages and fills the texts.</summary>
internal static class SmsRecipients
{
    /// <summary>Every member who is not deleted, with his latest membership (by its end, a renewal bought in advance too).</summary>
    public static async Task<List<SmsRecipient>> LoadAsync(GymDbContext db, IReadOnlyCollection<Guid>? ids, CancellationToken ct)
    {
        var members = db.Members.AsNoTracking().Where(m => m.DeletedAt == null);
        var subscriptions = db.Subscriptions.AsNoTracking().Where(s => s.Kind == SubscriptionKind.Membership);
        if (ids?.ToList() is { } wanted)
        {
            members = members.Where(m => wanted.Contains(m.Id));
            subscriptions = subscriptions.Where(s => wanted.Contains(s.MemberId));
        }

        var people = await members
            .OrderBy(m => m.MemberNo)
            .Select(m => new { m.Id, m.MemberNo, m.FirstName, m.FatherName, m.LastName, m.Phone, m.NoMessages })
            .ToListAsync(ct);
        var periods = (await subscriptions
                .Select(s => new { s.Id, s.MemberId, s.PlanId, s.Days, s.StartDate, s.EndDate, s.CreatedAt })
                .ToListAsync(ct))
            .ToLookup(s => s.MemberId);
        return people.Select(m =>
        {
            var name = Member.JoinNames(m.FirstName, m.FatherName, m.LastName);
            var all = periods[m.Id].ToList();
            var last = all.OrderByDescending(s => s.EndDate).ThenByDescending(s => s.Id).FirstOrDefault();
            return last is null
                ? new SmsRecipient(m.Id, m.MemberNo, m.FirstName, name, m.Phone, m.NoMessages)
                : new SmsRecipient(
                    m.Id, m.MemberNo, m.FirstName, name, m.Phone, m.NoMessages, last.Id, last.PlanId,
                    last.Days > 0 ? last.Days : last.EndDate.DayNumber - last.StartDate.DayNumber + 1,
                    last.StartDate, last.EndDate, last.CreatedAt, all.Count == 1);
        }).ToList();
    }

    /// <summary>The members of an audience on <paramref name="today"/>.</summary>
    public static async Task<List<SmsRecipient>> AudienceAsync(
        GymDbContext db, GymClock clock, SmsAudience audience, int? value, IReadOnlyCollection<Guid>? ids, CancellationToken ct)
    {
        var today = clock.Today;
        if (audience == SmsAudience.Picked)
        {
            return ids is { Count: > 0 } ? await LoadAsync(db, ids, ct) : [];
        }

        if (audience == SmsAudience.StillAttending)
        {
            var coming = (await UnpaidVisitQueries.ListAsync(db, clock, ct)).Select(m => m.MemberId).ToList();
            return coming.Count == 0 ? [] : await LoadAsync(db, coming, ct);
        }

        var all = await LoadAsync(db, null, ct);
        return audience switch
        {
            SmsAudience.Active => all.Where(m => m.End >= today).ToList(),
            SmsAudience.EndingSoon => all.Where(m => m.End >= today && m.End <= today.AddDays(Math.Clamp(value ?? 7, 0, 3650))).ToList(),
            SmsAudience.Ended => all.Where(m => m.End < today && (value is not { } days || days <= 0 || m.End >= today.AddDays(-Math.Min(days, 36500)))).ToList(),
            SmsAudience.Plan => all.Where(m => m.End >= today && m.PlanId == value).ToList(),
            _ => all,
        };
    }

    /// <summary>
    /// The messages for these members: those who want none and those without a mobile number are left out. A number shared by
    /// two members gets the same text once; texts that differ (a name in them) go to both.
    /// </summary>
    public static (List<SmsDraftMessage> Messages, List<SmsDraftMessage> SameNumber) Fill(
        SmsDraft draft, IEnumerable<SmsRecipient> members, string gymName, DateOnly day, IReadOnlyDictionary<int, string>? typed, string separator)
    {
        var messages = new List<SmsDraftMessage>();
        var same = new List<SmsDraftMessage>();
        var seen = new HashSet<(string Number, string Text)>();
        foreach (var member in members)
        {
            if (member.NoMessages || member.Number is not { } number)
            {
                continue;
            }

            var values = draft.ValuesFor(member, gymName, day, typed, separator);
            var text = SmsText.Fill(draft.Text, values.ToDictionary(v => v.Number, v => v.Value));
            var message = new SmsDraftMessage(member, number, text, values.Select(v => v.Value).ToList(), SmsText.Measure(text));
            (seen.Add((number, text)) ? messages : same).Add(message);
        }

        return (messages, same);
    }

    public static SmsPreviewItemDto ToPreview(this SmsDraftMessage m) =>
        new(m.Member.Id, m.Member.FullName, m.Number, m.Text, m.Length.Characters, m.Length.Parts);

    /// <summary>The row of a message, waiting (or only written down in test mode).</summary>
    public static SmsMessage ToRow(this SmsDraftMessage m, SmsDraft draft, SmsKind kind, bool isTest, DateTime notBefore, DateTime now, int? staffId) => new()
    {
        MemberId = m.Member.Id,
        MemberName = m.Member.FullName,
        Number = m.Number,
        Kind = kind,
        TemplateId = draft.TemplateId,
        TemplateName = draft.TemplateName,
        TemplateCode = draft.TemplateCode,
        Values = [.. m.Values],
        Text = m.Text,
        Parts = m.Length.Parts,
        State = isTest ? SmsState.Test : SmsState.Waiting,
        IsTest = isTest,
        NotBefore = notBefore,
        StateAt = now,
        CreatedAt = now,
        CreatedById = staffId,
    };
}
