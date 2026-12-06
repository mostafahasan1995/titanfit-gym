using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Reception.Logic;

/// <summary>The colour of the check-in card. Always shown together with an icon and a label.</summary>
public enum CardTone
{
    /// <summary>No scan yet.</summary>
    Waiting,

    /// <summary>Green: active.</summary>
    Good,

    /// <summary>Amber (orange): admitted, expires within the threshold from the settings, or a repeat entry.</summary>
    Warning,

    /// <summary>Red: expired, never paid or unknown code.</summary>
    Bad,
}

/// <summary>What the big check-in card says for one result, in one language.</summary>
/// <param name="Headline">"Access granted", "Renew soon", "Access denied", "Not recognised".</param>
/// <param name="StatusText">"Active · 25 days left", "Expires in 2 days", "Expired 6 days ago", …</param>
/// <param name="DaysNumber">The big number: days left, or days since the end date; "—" when there is none.</param>
/// <param name="DaysCaption">Under the big number: "days left" or "days since expiry".</param>
/// <param name="Note">The line at the bottom of the card.</param>
/// <param name="ShowRenew">The gold Renew button (expired or never paid).</param>
public sealed record CheckInCardModel(
    CardTone Tone,
    string Headline,
    string StatusText,
    string DaysNumber,
    string DaysCaption,
    string Note,
    bool ShowRenew)
{
    /// <summary>The colour of the subscription status (the pill and the days): <see cref="Tone"/> unless a repeat entry.</summary>
    public CardTone StatusTone { get; init; } = Tone;

    /// <summary>
    /// A repeat entry (the card is orange, the member is let in): "Came in earlier today at 9:15, 2 h 10 min ago", numbers
    /// already in order for Arabic (<see cref="BidiText.FixNumbers"/>). Empty for a first entry.
    /// </summary>
    public string RepeatText { get; init; } = "";

    public bool IsRepeat => RepeatText.Length > 0;

    /// <summary>H2: a deleted member (red "Member deleted", never let in); Restore for a login with <c>members.delete</c>.</summary>
    public bool IsDeleted { get; init; }
}

/// <summary>Turns a check-in result into the card text (green / amber / red, docs/PLAN.md "Check-in").</summary>
public static class CheckInCard
{
    public static CardTone ToneOf(CheckInResult result) => result switch
    {
        CheckInResult.Active => CardTone.Good,
        CheckInResult.ExpiringSoon => CardTone.Warning,
        _ => CardTone.Bad,
    };

    /// <summary>The colour of a check-in: orange for a repeat entry, otherwise its status colour.</summary>
    public static CardTone ToneOf(CheckInResultDto checkIn)
    {
        ArgumentNullException.ThrowIfNull(checkIn);
        return IsRepeat(checkIn) ? CardTone.Warning : ToneOf(checkIn.Result);
    }

    /// <summary>A repeat entry: let in, after an earlier entry the same day (a warning only).</summary>
    public static bool IsRepeat(CheckInResultDto checkIn) => checkIn is { Admitted: true, IsRepeat: true };

    /// <summary>
    /// "Came in earlier today at 9:15, 2 h 10 min ago", or with several earlier entries "… at 9:15 · 12:40, last time
    /// 1 h 5 min ago" (the time since the last one, counted to this entry). Arabic numbers stay in reading order.
    /// </summary>
    public static string RepeatText(CheckInResultDto checkIn, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(checkIn);
        if (!IsRepeat(checkIn))
        {
            return "";
        }

        var times = string.Join(" · ", checkIn.EarlierToday.Select(DateText.Time));
        var ago = ReceptionFormat.Duration(checkIn.At - checkIn.EarlierToday[^1], language);
        var text = (checkIn.EarlierToday.Count == 1 ? ReceptionText.RepeatOnce : ReceptionText.RepeatMany).Format(language, times, ago);
        return BidiText.FixNumbers(text, language);
    }

    /// <summary>The status line: "Active · 25 days left", "Expires in 2 days", "Expires today", "Expired 6 days ago".</summary>
    public static string StatusText(CheckInResult result, int daysLeft, int daysOverdue, AppLanguage language) => result switch
    {
        CheckInResult.Active => ReceptionText.StatusActiveDays.Format(language, ReceptionFormat.Days(daysLeft, language)),
        CheckInResult.ExpiringSoon => daysLeft switch
        {
            <= 0 => ReceptionText.StatusExpiresToday.For(language),
            1 => ReceptionText.StatusExpiresTomorrow.For(language),
            _ => ReceptionText.StatusExpiresIn.Format(language, ReceptionFormat.Days(daysLeft, language, ArabicCase.Genitive)),
        },
        CheckInResult.Expired => daysOverdue <= 1
            ? ReceptionText.StatusExpiredYesterday.For(language)
            : ReceptionText.StatusExpiredAgo.Format(language, ReceptionFormat.Days(daysOverdue, language, ArabicCase.Genitive)),
        CheckInResult.NoSubscription => ReceptionText.StatusNoSubscription.For(language),
        CheckInResult.MemberDeleted => ReceptionStationText.StatusDeleted.For(language),
        _ => ReceptionText.StatusUnknownCode.For(language),
    };

    /// <summary>
    /// The line under a deleted member's headline: "Deleted on 30 Nov 2026 by Sara Mansour · duplicate record" (empty while
    /// the details are not loaded). Numbers in reading order for Arabic.
    /// </summary>
    public static string DeletedText(DeletedInfoDto? deleted, AppLanguage language)
    {
        if (deleted is null)
        {
            return "";
        }

        var day = DateText.ShortDate(DateOnly.FromDateTime(deleted.At.ToLocalTime()), language);
        var text = (deleted.By, deleted.Note) switch
        {
            ({ Length: > 0 } by, { Length: > 0 } note) => ReceptionStationText.DeletedLineNote.Format(language, day, by, note),
            ({ Length: > 0 } by, _) => ReceptionStationText.DeletedLine.Format(language, day, by),
            _ => ReceptionStationText.DeletedOn.Format(language, day),
        };
        return BidiText.FixNumbers(text, language);
    }

    /// <summary>The same status line for a member's membership (members list, details), or "No subscription".</summary>
    public static string StatusText(SubscriptionStatusDto? membership, AppLanguage language) => membership switch
    {
        null => ReceptionText.StatusNoSubscription.For(language),
        { Status: SubscriptionStatus.Active } active => StatusText(CheckInResult.Active, active.DaysLeft, 0, language),
        { Status: SubscriptionStatus.ExpiringSoon } expiring => StatusText(CheckInResult.ExpiringSoon, expiring.DaysLeft, 0, language),
        { } expired => StatusText(CheckInResult.Expired, 0, expired.DaysOverdue, language),
    };

    /// <param name="localTime">When the check-in happened, local time "18:42" (for the note of an admitted member).</param>
    public static CheckInCardModel For(CheckInResultDto result, string localTime, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(result);
        var card = ForStatus(result, localTime, language);
        if (!IsRepeat(result))
        {
            return card;
        }

        // A repeat entry: orange, still "access granted", with today's earlier times; the status keeps its colour.
        return card with
        {
            Tone = CardTone.Warning,
            StatusTone = card.Tone,
            Headline = ReceptionText.HeadlineRepeat.For(language),
            Note = result.Result == CheckInResult.Active ? ReceptionText.NoteRepeat.Format(language, localTime) : card.Note,
            RepeatText = RepeatText(result, language),
        };
    }

    private static CheckInCardModel ForStatus(CheckInResultDto result, string localTime, AppLanguage language)
    {
        var status = StatusText(result.Result, result.DaysLeft, result.DaysOverdue, language);
        return result.Result switch
        {
            CheckInResult.Active => new CheckInCardModel(
                CardTone.Good,
                ReceptionText.HeadlineGranted.For(language),
                status,
                result.DaysLeft.ToString(System.Globalization.CultureInfo.InvariantCulture),
                (result.DaysLeft == 1 ? ReceptionText.DayLeftCaption : ReceptionText.DaysLeftCaption).For(language),
                ReceptionText.NoteGranted.Format(language, localTime),
                false),
            CheckInResult.ExpiringSoon => new CheckInCardModel(
                CardTone.Warning,
                ReceptionText.HeadlineRenewSoon.For(language),
                status,
                result.DaysLeft.ToString(System.Globalization.CultureInfo.InvariantCulture),
                (result.DaysLeft == 1 ? ReceptionText.DayLeftCaption : ReceptionText.DaysLeftCaption).For(language),
                ReceptionText.NoteRenewSoon.For(language),
                false),
            CheckInResult.Expired => new CheckInCardModel(
                CardTone.Bad,
                ReceptionText.HeadlineDenied.For(language),
                status,
                result.DaysOverdue.ToString(System.Globalization.CultureInfo.InvariantCulture),
                (result.DaysOverdue == 1 ? ReceptionText.DayOverdueCaption : ReceptionText.DaysOverdueCaption).For(language),
                ReceptionText.NoteExpired.For(language),
                true),
            CheckInResult.NoSubscription => new CheckInCardModel(
                CardTone.Bad,
                ReceptionText.HeadlineDenied.For(language),
                status,
                "—",
                "",
                ReceptionText.NoteNoSubscription.For(language),
                true),

            // H2: a deleted member is never let in (no renew on the card: restore him first).
            CheckInResult.MemberDeleted => new CheckInCardModel(
                CardTone.Bad,
                ReceptionStationText.HeadlineDeleted.For(language),
                status,
                "—",
                "",
                ReceptionStationText.NoteDeleted.For(language),
                false) { IsDeleted = true },
            _ => new CheckInCardModel(
                CardTone.Bad,
                ReceptionText.HeadlineUnknown.For(language),
                status,
                "—",
                "",
                ReceptionText.NoteUnknown.For(language),
                false),
        };
    }

    /// <summary>The short pill label of a check-in in a list: Repeat for a repeat entry, otherwise its status.</summary>
    public static LocalText ShortLabel(CheckInResultDto checkIn)
    {
        ArgumentNullException.ThrowIfNull(checkIn);
        return IsRepeat(checkIn) ? ReceptionText.ShortRepeat : ShortLabel(checkIn.Result);
    }

    /// <summary>The pill colour of a check-in in a list: orange for a repeat entry, otherwise its status colour.</summary>
    public static PillTone PillToneOf(CheckInResultDto checkIn) => ToneOf(checkIn) switch
    {
        CardTone.Good => PillTone.Good,
        CardTone.Warning => PillTone.Warning,
        _ => PillTone.Bad,
    };

    /// <summary>The short pill label of a recent check-in: Active / Expiring / Expired / Unknown.</summary>
    public static LocalText ShortLabel(CheckInResult result) => result switch
    {
        CheckInResult.Active => CommonText.StatusActive,
        CheckInResult.ExpiringSoon => CommonText.StatusExpiring,
        CheckInResult.Expired => CommonText.StatusExpired,
        CheckInResult.NoSubscription => CommonText.StatusNone,
        CheckInResult.MemberDeleted => ReceptionStationText.StatusDeleted,
        _ => ReceptionText.ShortUnknown,
    };
}
