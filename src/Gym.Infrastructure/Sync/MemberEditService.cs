using System.Text.Json;
using Gym.Infrastructure.Services;

namespace Gym.Infrastructure.Sync;

/// <summary>
/// Edits of a member's data on the server, with the change log (<see cref="MemberChange"/>). The owner's rule (2026-12-01):
/// when the same member is edited on two PCs, the last edit wins (by the time it was made; an edit made offline can
/// arrive late) and the other one is kept in the change log for the admin, with an alert.
/// </summary>
public sealed class MemberEditService(GymDbContext db, GymClock clock)
{
    /// <summary>Where an edit comes from: the station, who, when it was made, its operation, the row version it was made on.</summary>
    public sealed record Source(string? Station, int? StaffId, DateTime EditedAt, Guid? OpId = null, long? BaseVersion = null);

    public sealed record Result(MemberDto Member, bool Applied, bool Conflict);

    /// <summary>An edit made online (Admin app, or a station's request): now, on the newest data.</summary>
    public async Task<MemberDto> UpdateOnlineAsync(Guid id, UpdateMemberRequest request, int staffId, string? station, CancellationToken ct = default) =>
        (await ApplyAsync(id, request, new Source(station, staffId, clock.UtcNow), ct)).Member;

    public async Task<Result> ApplyAsync(Guid id, UpdateMemberRequest request, Source source, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(source);
        var members = Members();
        await using var transaction = await Transactions.BeginAsync(db, ct);
        var member = await db.Members.FirstOrDefaultAsync(m => m.Id == id, ct)
            ?? throw new NotFoundException("member_not_found", $"Member {id} does not exist.");
        var now = clock.UtcNow;
        var values = JsonSerializer.Serialize(request, GymJson.Options);
        var latest = await db.MemberChanges.AsNoTracking()
            .Where(c => c.MemberId == id && c.Outcome == MemberChangeOutcomes.Applied)
            .OrderByDescending(c => c.EditedAt).ThenByDescending(c => c.Id)
            .FirstOrDefaultAsync(ct);

        if (latest is not null && latest.EditedAt > source.EditedAt)
        {
            // A later edit (made after this one, maybe on another PC) is already applied: it stays; this one is logged.
            db.MemberChanges.Add(new MemberChange
            {
                MemberId = id,
                OpId = source.OpId,
                Station = source.Station,
                StaffId = source.StaffId,
                EditedAt = source.EditedAt,
                RecordedAt = now,
                Outcome = MemberChangeOutcomes.Overridden,
                Values = values,
            });
            db.SyncAlerts.Add(Alert(source, id, $"later={Station(latest.Station)}"));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return new Result(await members.GetAsync(id, ct), Applied: false, Conflict: true);
        }

        var previous = JsonSerializer.Serialize(ToRequest(member), GymJson.Options);
        var overwritten = source.BaseVersion is { } baseVersion
            ? await db.MemberChanges
                .Where(c => c.MemberId == id && c.Outcome == MemberChangeOutcomes.Applied && c.VersionAfter > baseVersion && c.Station != source.Station)
                .ToListAsync(ct)
            : new List<MemberChange>();

        var dto = await members.UpdateAsync(id, request, ct);
        var versionAfter = await db.Members.AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => EF.Property<long>(m, SyncTables.RowVersion))
            .FirstAsync(ct);
        foreach (var earlier in overwritten)
        {
            earlier.Outcome = MemberChangeOutcomes.Overwritten;
        }

        db.MemberChanges.Add(new MemberChange
        {
            MemberId = id,
            OpId = source.OpId,
            Station = source.Station,
            StaffId = source.StaffId,
            EditedAt = source.EditedAt,
            RecordedAt = now,
            Outcome = MemberChangeOutcomes.Applied,
            Values = values,
            Previous = previous,
            VersionAfter = versionAfter,
        });
        if (overwritten.Count > 0)
        {
            db.SyncAlerts.Add(Alert(source, id, "earlier=" + string.Join(",", overwritten.Select(o => Station(o.Station)).Distinct())));
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new Result(dto, Applied: true, Conflict: overwritten.Count > 0);
    }

    /// <summary>The member's data as an edit request (the values before an edit).</summary>
    public static UpdateMemberRequest ToRequest(Member m)
    {
        ArgumentNullException.ThrowIfNull(m);
        return new(m.FirstName, m.LastName, m.FatherName, m.MotherName, m.BirthDate, m.BirthPlace, m.NationalNo, m.Phone, m.Notes, m.Type);
    }

    private MemberService Members()
    {
        var settings = new SettingsService(db, clock);
        return new MemberService(db, clock, settings, new ExchangeRateService(db, clock, settings));
    }

    private SyncAlert Alert(Source source, Guid memberId, string detail) => new()
    {
        Kind = AlertKinds.MemberEditConflict,
        At = clock.UtcNow,
        Station = source.Station,
        OpId = source.OpId,
        OpKind = SyncOpKinds.MemberUpdate,
        MemberId = memberId,
        StaffId = source.StaffId,
        Detail = detail,
    };

    private static string Station(string? station) => string.IsNullOrWhiteSpace(station) ? "Admin" : station;
}
