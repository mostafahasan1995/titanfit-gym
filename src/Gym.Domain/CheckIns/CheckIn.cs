namespace Gym.Domain;

/// <summary>How the member was identified at the door. Face comes later (biometrics).</summary>
public enum CheckInMethod
{
    QrCode = 0,
    MemberNo = 1,

    /// <summary>The member's enrolled fingerprint, matched on the reception PC (H1; the reader model is still open).</summary>
    Fingerprint = 2,
}

public enum CheckInResult
{
    Active = 0,
    ExpiringSoon = 1,
    Expired = 2,

    /// <summary>The member exists but never had a membership.</summary>
    NoSubscription = 3,

    /// <summary>No member has this QR code (or member number), e.g. an old QR after a reissue.</summary>
    UnknownMember = 4,

    /// <summary>The member was deleted (H2): logged, never let in; Restore brings him back.</summary>
    MemberDeleted = 5,
}

/// <summary>Every scan at reception is logged: member, time, station, result.</summary>
public class CheckIn
{
    public const int StationMaxLength = 64;
    public const int ScannedValueMaxLength = 64;

    public long Id { get; set; }

    /// <summary>Null when the scanned code matched no member.</summary>
    public Guid? MemberId { get; set; }

    public Member? Member { get; set; }

    public DateTime At { get; set; }

    public string Station { get; set; } = "";

    public CheckInMethod Method { get; set; }

    /// <summary>The scanned QR code or the typed member number, as received.</summary>
    public string? ScannedValue { get; set; }

    public CheckInResult Result { get; set; }

    public int DaysLeft { get; set; }

    public int DaysOverdue { get; set; }

    /// <summary>The staff member logged in at the station.</summary>
    public int? StaffId { get; set; }

    public StaffMember? Staff { get; set; }
}

public static class CheckInRules
{
    /// <param name="membership">The member's membership state, or null if he never had one.</param>
    public static CheckInResult ResultFor(SubscriptionState? membership) => membership?.Status switch
    {
        null => CheckInResult.NoSubscription,
        SubscriptionStatus.Active => CheckInResult.Active,
        SubscriptionStatus.ExpiringSoon => CheckInResult.ExpiringSoon,
        _ => CheckInResult.Expired,
    };

    /// <summary>Green or amber at the door. Expired, no subscription and unknown are red.</summary>
    public static bool IsAdmitted(CheckInResult result) =>
        result is CheckInResult.Active or CheckInResult.ExpiringSoon;

    /// <summary>
    /// A second admitted scan of the same member this close to one of his admitted entries (before or after it: an
    /// offline station's scan may arrive late) is the same entry, e.g. the camera read the QR twice: nothing new is
    /// recorded and no repeat warning is given (owner, 2026-12-02).
    /// </summary>
    public static readonly TimeSpan SameEntryWindow = TimeSpan.FromMinutes(2);

    /// <summary>True when a scan at <paramref name="at"/> is the same entry as the admitted entry at <paramref name="entryAt"/>.</summary>
    public static bool IsSameEntry(DateTime entryAt, DateTime at) => (at - entryAt).Duration() <= SameEntryWindow;

    /// <summary>
    /// The repeat rule (owner, 2026-12-02): an admitted entry is a <b>repeat</b> when the same member was let in earlier on
    /// the same local day. Only admitted entries count; a refused scan is never an entry. It is a warning only: the member
    /// is always let in and the entry is recorded. Computed from the recorded rows (never stored), so a station and the
    /// server, which hold the same rows after a sync, mark the same entries, also when an offline station's earlier entry
    /// arrives after a later one.
    /// </summary>
    /// <param name="checkIns">Any check-ins; refused scans and unknown codes are skipped.</param>
    /// <param name="localDay">The gym's local day of a UTC time.</param>
    /// <returns>For each admitted entry, by id, the UTC times of the member's earlier entries that day, oldest first
    /// (empty for the first entry of the day). Entries are ordered by time, then id.</returns>
    public static IReadOnlyDictionary<long, IReadOnlyList<DateTime>> EarlierSameDay(IEnumerable<CheckInEntry> checkIns, Func<DateTime, DateOnly> localDay)
    {
        ArgumentNullException.ThrowIfNull(checkIns);
        ArgumentNullException.ThrowIfNull(localDay);
        var result = new Dictionary<long, IReadOnlyList<DateTime>>();
        var visits = checkIns
            .Where(c => c.MemberId is not null && IsAdmitted(c.Result))
            .GroupBy(c => (Member: c.MemberId!.Value, Day: localDay(c.At)));
        foreach (var visit in visits)
        {
            var times = new List<DateTime>();
            foreach (var entry in visit.OrderBy(c => c.At).ThenBy(c => c.Id))
            {
                result[entry.Id] = times.ToArray();
                times.Add(entry.At);
            }
        }

        return result;
    }

    /// <summary>The people let in: different members with an admitted entry (per day: give one day's check-ins).</summary>
    public static int People(IEnumerable<CheckInEntry> checkIns) =>
        checkIns.Where(c => c.MemberId is not null && IsAdmitted(c.Result)).Select(c => c.MemberId).Distinct().Count();
}

/// <summary>What the repeat rule needs of a check-in (<see cref="CheckInRules.EarlierSameDay"/>).</summary>
public readonly record struct CheckInEntry(long Id, Guid? MemberId, DateTime At, CheckInResult Result);
