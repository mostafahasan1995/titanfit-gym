using System.Globalization;

namespace Gym.Infrastructure.Services;

/// <summary>
/// Check-in at reception by QR code or member number. Every scan is logged, except a second admitted scan of the same
/// member within <see cref="CheckInRules.SameEntryWindow"/> of an admitted entry (the same entry). An admitted entry after
/// an earlier one the same day is a repeat (<see cref="CheckInRules.EarlierSameDay"/>): recorded, a warning only. The
/// same service runs on the server and, offline, on the Reception PCs, at the time the scan was made.
/// </summary>
public sealed class CheckInService(GymDbContext db, GymClock clock, SettingsService settings)
{
    public const int MaxListSize = 1000;

    public async Task<CheckInResultDto> CheckInAsync(CheckInRequest request, int? staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var station = Guard.Required(request.Station, "Station", CheckIn.StationMaxLength);
        var hasCode = !string.IsNullOrWhiteSpace(request.Code);
        if ((hasCode ? 1 : 0) + (request.MemberNo.HasValue ? 1 : 0) + (request.FingerprintId.HasValue ? 1 : 0) != 1)
        {
            throw new DomainException("validation", "Give either the QR code, the member number or the fingerprint.");
        }

        CheckInMethod method;
        string scanned;
        Member? member;
        if (hasCode)
        {
            method = CheckInMethod.QrCode;
            scanned = MemberQrCode.Normalize(request.Code);
            if (scanned.Length > CheckIn.ScannedValueMaxLength)
            {
                scanned = scanned[..CheckIn.ScannedValueMaxLength];
            }

            var code = scanned;
            member = await db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.QrCode == code, ct);
        }
        else if (request.FingerprintId is { } fingerprintId)
        {
            // The member's enrolled finger the reception PC matched (H1).
            method = CheckInMethod.Fingerprint;
            scanned = "fingerprint " + fingerprintId.ToString(CultureInfo.InvariantCulture);
            var memberId = await db.Fingerprints.AsNoTracking().Where(f => f.Id == fingerprintId).Select(f => f.MemberId).FirstOrDefaultAsync(ct);
            member = memberId is { } id ? await db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id, ct) : null;
        }
        else
        {
            method = CheckInMethod.MemberNo;
            var memberNo = request.MemberNo.GetValueOrDefault();
            scanned = memberNo.ToString(CultureInfo.InvariantCulture);
            member = await db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.MemberNo == memberNo, ct);
        }

        var today = clock.Today;
        var threshold = await settings.GetExpiringSoonDaysAsync(ct);
        DateOnly? membershipEnd = null;
        DateOnly? serviceEnd = null;
        if (member is not null)
        {
            var memberId = member.Id;
            var ends = await db.Subscriptions.AsNoTracking()
                .Where(s => s.MemberId == memberId)
                .GroupBy(s => s.Kind)
                .Select(g => new { Kind = g.Key, End = g.Max(s => s.EndDate) })
                .ToListAsync(ct);
            membershipEnd = ends.Where(e => e.Kind == SubscriptionKind.Membership).Select(e => (DateOnly?)e.End).FirstOrDefault();
            serviceEnd = ends.Where(e => e.Kind == SubscriptionKind.PrivateTraining).Select(e => (DateOnly?)e.End).FirstOrDefault();
        }

        SubscriptionState? state = membershipEnd is { } end ? SubscriptionRules.GetStatus(end, today, threshold) : null;
        // H2: a deleted member is logged and never let in (the card offers Restore to who may).
        var result = member is null ? CheckInResult.UnknownMember
            : member.IsDeleted ? CheckInResult.MemberDeleted
            : CheckInRules.ResultFor(state);
        var privateService = member?.Type == MemberType.PrivateTrainer ? Dto.Status(serviceEnd, today, threshold) : null;
        var at = clock.UtcNow;
        IReadOnlyList<DateTime> earlier = [];
        if (member is not null && CheckInRules.IsAdmitted(result))
        {
            // The member's admitted entries of today, and any within the window around this scan (also after it: an
            // offline station's scan is applied as of the time it was made, maybe after a later one arrived).
            var entries = await AdmittedEntriesAroundAsync(member.Id, at, ct);
            var same = entries.Where(e => CheckInRules.IsSameEntry(e.At, at)).MinBy(e => (e.At - at).Duration());
            if (same is not null)
            {
                return ToDto(same, member, membershipEnd, privateService) with
                {
                    EarlierToday = EarlierOf(same, entries),
                    SameEntry = true,
                };
            }

            earlier = entries.Where(e => e.At < at && clock.ToLocalDate(e.At) == clock.ToLocalDate(at)).Select(e => e.At).ToList();
        }

        var checkIn = new CheckIn
        {
            MemberId = member?.Id,
            At = at,
            Station = station,
            Method = method,
            ScannedValue = scanned,
            Result = result,
            DaysLeft = state?.DaysLeft ?? 0,
            DaysOverdue = state?.DaysOverdue ?? 0,
            StaffId = staffId,
        };
        db.CheckIns.Add(checkIn);
        await db.SaveChangesAsync(ct);

        return ToDto(checkIn, member, membershipEnd, privateService) with { EarlierToday = earlier };
    }

    public async Task<IReadOnlyList<CheckInResultDto>> ListAsync(DateOnly from, DateOnly to, Guid? memberId, CancellationToken ct = default)
    {
        var (start, end) = clock.UtcRange(from, to);
        var query = db.CheckIns.AsNoTracking().Where(c => c.At >= start && c.At < end);
        if (memberId is { } id)
        {
            query = query.Where(c => c.MemberId == id);
        }

        var rows = await query
            .OrderByDescending(c => c.At).ThenByDescending(c => c.Id)
            .Take(MaxListSize)
            .Select(c => new { CheckIn = c, c.Member })
            .ToListAsync(ct);
        if (rows.Count == 0)
        {
            return [];
        }

        // The repeat marks, from all admitted entries of the days listed (also those beyond the list size).
        var first = clock.StartOfDayUtc(clock.ToLocalDate(rows[^1].CheckIn.At));
        var entries = db.CheckIns.AsNoTracking()
            .Where(c => c.At >= first && c.At < end && c.MemberId != null)
            .Where(c => c.Result == CheckInResult.Active || c.Result == CheckInResult.ExpiringSoon);
        if (memberId is { } member)
        {
            entries = entries.Where(c => c.MemberId == member);
        }

        var earlier = CheckInRules.EarlierSameDay(
            await entries.Select(c => new CheckInEntry(c.Id, c.MemberId, c.At, c.Result)).ToListAsync(ct),
            clock.ToLocalDate);
        return rows.Select(r => ToDto(r.CheckIn, r.Member, null, null) with
        {
            EarlierToday = earlier.TryGetValue(r.CheckIn.Id, out var times) ? times : [],
        }).ToList();
    }

    /// <summary>
    /// The member's admitted entries, by time, of the whole local days the window around <paramref name="at"/> touches
    /// (normally just that day).
    /// </summary>
    private async Task<List<CheckIn>> AdmittedEntriesAroundAsync(Guid memberId, DateTime at, CancellationToken ct)
    {
        var (from, to) = clock.UtcRange(clock.ToLocalDate(at - CheckInRules.SameEntryWindow), clock.ToLocalDate(at + CheckInRules.SameEntryWindow));
        return await db.CheckIns.AsNoTracking()
            .Where(c => c.MemberId == memberId && c.At >= from && c.At < to)
            .Where(c => c.Result == CheckInResult.Active || c.Result == CheckInResult.ExpiringSoon)
            .OrderBy(c => c.At).ThenBy(c => c.Id)
            .ToListAsync(ct);
    }

    /// <summary>The earlier entries the same local day of <paramref name="entry"/>, among the member's <paramref name="entries"/>.</summary>
    private IReadOnlyList<DateTime> EarlierOf(CheckIn entry, IEnumerable<CheckIn> entries) =>
        CheckInRules.EarlierSameDay(entries.Select(c => new CheckInEntry(c.Id, c.MemberId, c.At, c.Result)), clock.ToLocalDate)
            .TryGetValue(entry.Id, out var times) ? times : [];

    private static CheckInResultDto ToDto(CheckIn c, Member? member, DateOnly? endDate, SubscriptionStatusDto? privateService) => new(
        c.Id,
        c.Result,
        CheckInRules.IsAdmitted(c.Result),
        c.At,
        c.Station,
        c.Method,
        member?.Id,
        member?.MemberNo,
        member is null ? null : MemberNumber.Format(member.MemberNo),
        member?.FullName,
        member?.Type,
        member is null ? null : Dto.PhotoUrl(member.Id, member.PhotoFile),
        endDate,
        c.DaysLeft,
        c.DaysOverdue,
        privateService);
}
