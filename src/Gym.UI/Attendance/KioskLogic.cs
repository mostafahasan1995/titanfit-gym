using System.Globalization;
using System.Net;
using System.Net.Http;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI.Hardware;

namespace Gym.UI.Attendance;

// The staff attendance kiosk's logic without WPF (H1, docs/PLAN.md "HR, attendance and finance (H1)"): what a scan is,
// what the result card says, who is in now, durations in English and Arabic. Tested in tests/Gym.Tests/Reception.

/// <summary>The colour of the result card (always with an icon and a headline, never colour alone).</summary>
public enum KioskTone
{
    /// <summary>Clocked in.</summary>
    Good,

    /// <summary>Clocked out.</summary>
    Info,

    /// <summary>The same punch again, a card that was not read, a member card.</summary>
    Warning,

    /// <summary>Unknown card, inactive employee, not allowed, server down.</summary>
    Bad,
}

/// <summary>The sound of a result, like check-in: OK, warning, denied.</summary>
public enum KioskSound
{
    None,
    Ok,
    Warning,
    Denied,
}

/// <summary>What a scanned text is.</summary>
public enum KioskScanKind
{
    /// <summary>A staff QR card (<see cref="StaffCardCode"/>, <c>TFS-</c>).</summary>
    StaffCard,

    /// <summary>An ID card: its national number (11 digits).</summary>
    NationalNo,

    /// <summary>A member's QR code (<c>TF1-</c>): not for the staff kiosk.</summary>
    MemberCard,

    /// <summary>Nothing the kiosk can use.</summary>
    Unreadable,
}

/// <summary>A scan: its kind and the value to send (the normalized code or the national number).</summary>
public readonly record struct KioskScan(KioskScanKind Kind, string Value);

/// <summary>Something the kiosk shows itself, without a punch result from the server. Nothing is recorded.</summary>
public enum KioskProblem
{
    /// <summary>A scan that is neither a staff card nor an ID card with a national number.</summary>
    Unreadable,

    /// <summary>A member's QR code at the staff kiosk.</summary>
    MemberCard,

    /// <summary>A finger that matches no enrolled fingerprint.</summary>
    FingerNotRecognised,

    /// <summary>403: the Reception role may not use the kiosk (Admin > Permissions).</summary>
    NotAllowed,

    /// <summary>403 <c>local_only</c>: the login-free kiosk endpoints answer the server PC only.</summary>
    NotServerPc,

    /// <summary>The server does not answer (not running, network).</summary>
    ServerDown,

    /// <summary>Any other refusal (the server's message is shown).</summary>
    Failed,
}

/// <summary>Tells a staff card from an ID card scan (or a member QR) in the text a scanner typed.</summary>
public static class KioskInput
{
    private static readonly TolerantIdCardParser Parser = new();

    public static KioskScan Classify(string? text)
    {
        var raw = (text ?? "").Trim();
        if (raw.Length == 0)
        {
            return new KioskScan(KioskScanKind.Unreadable, "");
        }

        var code = SearchText.NormalizeDigits(raw).Trim().ToUpperInvariant();
        if (code.StartsWith(StaffCardCode.Prefix, StringComparison.Ordinal))
        {
            return new KioskScan(KioskScanKind.StaffCard, StaffCardCode.Normalize(code));
        }

        if (code.StartsWith(MemberQrCode.Prefix, StringComparison.Ordinal))
        {
            return new KioskScan(KioskScanKind.MemberCard, MemberQrCode.Normalize(code));
        }

        return Parser.Parse(raw).NationalNo is { } nationalNo
            ? new KioskScan(KioskScanKind.NationalNo, nationalNo)
            : new KioskScan(KioskScanKind.Unreadable, raw);
    }

    /// <summary>The punch to send for a scan, or null when there is nothing to send (member card, unreadable).</summary>
    public static PunchRequest? RequestFor(KioskScan scan, string station) => scan.Kind switch
    {
        KioskScanKind.StaffCard => new PunchRequest(station, Code: scan.Value),
        KioskScanKind.NationalNo => new PunchRequest(station, NationalNo: scan.Value),
        _ => null,
    };
}

/// <summary>A line under the result: late, left early, overtime, same punch.</summary>
public sealed record KioskNote(string Text, KioskTone Tone);

/// <summary>What the result card shows (texts in one language, numbers not yet bidi-fixed).</summary>
public sealed record KioskCardModel
{
    public required KioskTone Tone { get; init; }

    public required string Headline { get; init; }

    public string? Name { get; init; }

    public string? Position { get; init; }

    /// <summary>"IN" / "OUT" (null for a problem).</summary>
    public string? Direction { get; init; }

    /// <summary>The punch time, "07:02".</summary>
    public string? Time { get; init; }

    /// <summary>"07:00–15:00", or "No shift today".</summary>
    public string? Shift { get; init; }

    /// <summary>The minutes worked today, after an "out".</summary>
    public string? Worked { get; init; }

    public IReadOnlyList<KioskNote> Notes { get; init; } = [];

    public KioskSound Sound { get; init; }

    public bool IsIn { get; init; }
}

/// <summary>The result card for a punch result or a problem.</summary>
public static class KioskCard
{
    public static KioskCardModel For(PunchResultDto result, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(result);
        var position = language == AppLanguage.Arabic ? result.PositionNameAr ?? result.PositionNameEn : result.PositionNameEn ?? result.PositionNameAr;
        switch (result.Outcome)
        {
            case PunchOutcome.UnknownCard:
                return new KioskCardModel
                {
                    Tone = KioskTone.Bad,
                    Headline = KioskText.UnknownCard.For(language),
                    Notes = [new KioskNote(KioskText.UnknownCardNote.For(language), KioskTone.Bad)],
                    Sound = KioskSound.Denied,
                };
            case PunchOutcome.StaffInactive:
                return new KioskCardModel
                {
                    Tone = KioskTone.Bad,
                    Headline = KioskText.StaffInactive.For(language),
                    Name = result.StaffName,
                    Position = position,
                    Notes = [new KioskNote(KioskText.StaffInactiveNote.For(language), KioskTone.Bad)],
                    Sound = KioskSound.Denied,
                };
        }

        var punch = result.Punch;
        var isIn = punch?.Direction != PunchDirection.Out;
        var same = result.Outcome == PunchOutcome.SamePunch;
        var notes = new List<KioskNote>();
        if (same)
        {
            notes.Add(new KioskNote(KioskText.SamePunchNote.For(language), KioskTone.Warning));
        }

        if (result.ShiftStart is null || result.ShiftEnd is null)
        {
            notes.Add(new KioskNote(KioskText.NoShiftNote.For(language), KioskTone.Info));
        }
        else if (isIn && result.LateMinutes > 0)
        {
            notes.Add(new KioskNote(KioskText.LateNote.Format(language, KioskFormat.Duration(result.LateMinutes, language)), KioskTone.Warning));
        }

        if (!isIn && result.EarlyLeaveMinutes > 0)
        {
            notes.Add(new KioskNote(KioskText.EarlyLeaveNote.Format(language, KioskFormat.Duration(result.EarlyLeaveMinutes, language)), KioskTone.Warning));
        }

        if (!isIn && result.OvertimeMinutes > 0)
        {
            notes.Add(new KioskNote(KioskText.OvertimeNote.Format(language, KioskFormat.Duration(result.OvertimeMinutes, language)), KioskTone.Info));
        }

        return new KioskCardModel
        {
            Tone = same ? KioskTone.Warning : isIn ? KioskTone.Good : KioskTone.Info,
            Headline = (same ? KioskText.SamePunch : isIn ? KioskText.InRecorded : KioskText.OutRecorded).For(language),
            Name = result.StaffName,
            Position = position,
            Direction = (isIn ? KioskText.In : KioskText.Out).For(language),
            Time = punch is null ? null : DateText.Time(punch.At),
            Shift = result.ShiftStart is { } start && result.ShiftEnd is { } end ? KioskFormat.ShiftRange(start, end) : KioskText.NoShift.For(language),
            Worked = isIn || result.WorkedMinutesToday <= 0 ? null : KioskFormat.Duration(result.WorkedMinutesToday, language),
            Notes = notes,
            Sound = same ? KioskSound.Warning : KioskSound.Ok,
            IsIn = isIn,
        };
    }

    public static KioskCardModel For(KioskProblem problem, string? detail, AppLanguage language)
    {
        var (headline, note, tone) = problem switch
        {
            KioskProblem.Unreadable => (KioskText.Unreadable, KioskText.UnreadableNote.For(language), KioskTone.Warning),
            KioskProblem.MemberCard => (KioskText.MemberCard, KioskText.MemberCardNote.For(language), KioskTone.Warning),
            KioskProblem.FingerNotRecognised => (KioskText.FingerNotRecognised, KioskText.FingerNotRecognisedNote.For(language), KioskTone.Bad),
            KioskProblem.NotAllowed => (KioskText.NotAllowed, KioskText.NotAllowedNote.For(language), KioskTone.Bad),
            KioskProblem.NotServerPc => (KioskText.NotServerPc, KioskText.NotServerPcNote.For(language), KioskTone.Bad),
            KioskProblem.ServerDown => (KioskText.ServerDown, KioskText.ServerDownNote.For(language), KioskTone.Bad),
            _ => (KioskText.Failed, detail ?? "", KioskTone.Bad),
        };
        return new KioskCardModel
        {
            Tone = tone,
            Headline = headline.For(language),
            Notes = note.Length == 0 ? Array.Empty<KioskNote>() : new[] { new KioskNote(note, tone) },
            Sound = tone == KioskTone.Warning ? KioskSound.Warning : KioskSound.Denied,
        };
    }
}

/// <summary>Which problem an error of a punch or of today's list is.</summary>
public static class KioskErrors
{
    /// <summary>The errors the kiosk shows on its card (anything else is a bug and goes to the app's error handler).</summary>
    public static bool IsExpected(Exception error) => error is GymApiException or HttpRequestException or TaskCanceledException or TimeoutException;

    public static KioskProblem Classify(Exception error) => error switch
    {
        GymApiException { StatusCode: HttpStatusCode.Forbidden, Code: "local_only" } => KioskProblem.NotServerPc,
        GymApiException { StatusCode: HttpStatusCode.Forbidden } => KioskProblem.NotAllowed,
        HttpRequestException or TaskCanceledException or TimeoutException => KioskProblem.ServerDown,
        _ => KioskProblem.Failed,
    };
}

/// <summary>A person clocked in now, for the side list.</summary>
public sealed record PresentStaff(int StaffId, string Name, DateTime Since, PunchMethod Method);

/// <summary>
/// Who is in right now (today): each staff member's latest punch of the day; in when it is an "in". Loaded from the kiosk's
/// today list (the latest punches; people whose punch is older than the list are counted from the server's number) and
/// kept up to date with every punch (the kiosk's own and the live ones). The same punch twice changes nothing.
/// </summary>
public sealed class WhoIsIn
{
    private readonly Dictionary<int, PunchDto> latest = [];
    private int hidden;

    /// <summary>The local day of the list.</summary>
    public DateOnly Day { get; private set; } = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>People in now whose "in" is older than the list (only counted).</summary>
    public int Hidden => hidden;

    /// <summary>Everyone in now: the listed ones and the hidden ones.</summary>
    public int Count => Present.Count + hidden;

    /// <summary>The people in now, the latest "in" first.</summary>
    public IReadOnlyList<PresentStaff> Present => latest.Values
        .Where(p => p.Direction == PunchDirection.In)
        .OrderByDescending(p => p.At)
        .ThenBy(p => p.StaffName, StringComparer.Ordinal)
        .Select(p => new PresentStaff(p.StaffId, p.StaffName, p.At, p.Method))
        .ToList();

    public void Load(AttendanceTodayDto today)
    {
        ArgumentNullException.ThrowIfNull(today);
        Day = today.Date;
        latest.Clear();
        hidden = 0;
        foreach (var punch in today.Recent)
        {
            Keep(punch);
        }

        hidden = Math.Max(0, today.PresentCount - Present.Count);
    }

    /// <summary>A new punch (this kiosk's or a live one). True when the list changed.</summary>
    public bool Apply(PunchDto punch)
    {
        ArgumentNullException.ThrowIfNull(punch);
        if (DateOnly.FromDateTime(punch.At.ToLocalTime()) != Day)
        {
            return false;
        }

        var known = latest.ContainsKey(punch.StaffId);
        if (!Keep(punch))
        {
            return false;
        }

        // An "out" of someone whose "in" was older than the list: one of the hidden people left.
        if (!known && punch.Direction == PunchDirection.Out && hidden > 0)
        {
            hidden--;
        }

        return true;
    }

    private bool Keep(PunchDto punch)
    {
        if (latest.TryGetValue(punch.StaffId, out var current)
            && (current.At > punch.At || (current.At == punch.At && current.Direction == punch.Direction)))
        {
            return false;
        }

        latest[punch.StaffId] = punch;
        return true;
    }
}

/// <summary>Durations and times for the kiosk, in English and Arabic (Arabic counted nouns: 1, 2, 3 to 10, 11 and up).</summary>
public static class KioskFormat
{
    /// <summary>"25 min", "1 h", "8 h 5 min" / "25 دقيقة", "ساعة واحدة", "8 ساعات و5 دقائق".</summary>
    public static string Duration(int minutes, AppLanguage language)
    {
        minutes = Math.Max(0, minutes);
        var (hours, rest) = (minutes / 60, minutes % 60);
        if (hours == 0)
        {
            return Minutes(rest, language);
        }

        return rest == 0 ? Hours(hours, language) : KioskText.HoursAndMinutes.Format(language, Hours(hours, language), Minutes(rest, language));
    }

    public static string Minutes(int count, AppLanguage language) =>
        Counted(count, language, KioskText.MinuteOne, KioskText.MinuteTwo, KioskText.MinutesFew, KioskText.MinutesMany);

    public static string Hours(int count, AppLanguage language) =>
        Counted(count, language, KioskText.HourOne, KioskText.HourTwo, KioskText.HoursFew, KioskText.HoursMany);

    /// <summary>"07:00–15:00" (always left to right).</summary>
    public static string ShiftRange(TimeOnly start, TimeOnly end) =>
        start.ToString("HH:mm", CultureInfo.InvariantCulture) + "–" + end.ToString("HH:mm", CultureInfo.InvariantCulture);

    private static string Counted(int count, AppLanguage language, LocalText one, LocalText two, LocalText few, LocalText many)
    {
        if (count == 1)
        {
            return one.For(language);
        }

        if (count == 2)
        {
            return two.For(language);
        }

        var rest = count % 100;
        return (rest is >= 3 and <= 10 ? few : many).Format(language, count);
    }
}

/// <summary>
/// The camera sees the same card in many frames: only the first sighting punches. A code counts again once it has not
/// been seen for <see cref="Window"/> (each sighting restarts the wait), like the member check-in.
/// </summary>
public sealed class KioskScanDebouncer
{
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromSeconds(5);

    private readonly Dictionary<string, DateTime> lastSeen = new(StringComparer.Ordinal);

    public KioskScanDebouncer(TimeSpan? window = null)
    {
        Window = window ?? DefaultWindow;
        if (Window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window), "The window must be positive.");
        }
    }

    public TimeSpan Window { get; }

    /// <summary>True when <paramref name="code"/> should punch now; false for a sighting within the window.</summary>
    public bool ShouldPunch(string code, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(code);
        var key = code.Trim().ToUpperInvariant();
        foreach (var old in lastSeen.Where(e => now - e.Value >= Window).Select(e => e.Key).ToList())
        {
            lastSeen.Remove(old);
        }

        var repeat = lastSeen.ContainsKey(key);
        lastSeen[key] = now;
        return !repeat;
    }
}
