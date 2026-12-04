namespace Gym.Infrastructure.Services;

/// <summary>
/// Enrolled fingers of staff and members (H1). The reader model is not confirmed: the template is stored as the reader's
/// SDK gives it (at most 8 KB) and matched on the PC. Enrolling a finger again replaces its template. Synced to the
/// Reception PCs (the kiosk and the member check-in match there, also offline); enrolling needs the server.
/// </summary>
public sealed class FingerprintService(GymDbContext db, GymClock clock)
{
    public async Task<IReadOnlyList<FingerprintDto>> ListAsync(int? staffId, Guid? memberId, CancellationToken ct = default)
    {
        var rows = await db.Fingerprints.AsNoTracking()
            .Where(f => staffId != null ? f.StaffId == staffId : f.MemberId == memberId)
            .OrderBy(f => f.Finger)
            .ToListAsync(ct);
        var names = await db.Staff.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.FullName, ct);
        return rows.Select(f => ToDto(f, names)).ToList();
    }

    public async Task<FingerprintDto> EnrollStaffAsync(int staffId, EnrollFingerprintRequest request, int byId, CancellationToken ct = default)
    {
        if (!await db.Staff.AnyAsync(s => s.Id == staffId, ct))
        {
            throw new NotFoundException("staff_not_found", $"Staff member {staffId} does not exist.");
        }

        return await EnrollAsync(FingerprintOwner.Staff, staffId, null, request, byId, ct);
    }

    public async Task<FingerprintDto> EnrollMemberAsync(Guid memberId, EnrollFingerprintRequest request, int byId, CancellationToken ct = default)
    {
        if (!await db.Members.AnyAsync(m => m.Id == memberId, ct))
        {
            throw new NotFoundException("member_not_found", $"Member {memberId} does not exist.");
        }

        return await EnrollAsync(FingerprintOwner.Member, null, memberId, request, byId, ct);
    }

    /// <summary>Removes an enrolled finger; a Reception login may remove only a member's.</summary>
    public async Task<Fingerprint> DeleteAsync(long id, StaffRole role, CancellationToken ct = default)
    {
        var row = await db.Fingerprints.FindAsync([id], ct) ?? throw new NotFoundException("fingerprint_not_found", "No such fingerprint.");
        if (role != StaffRole.Admin && row.Owner != FingerprintOwner.Member)
        {
            throw new ForbiddenException("not_allowed", "Only an admin can remove a staff member's fingerprint.");
        }

        db.Fingerprints.Remove(row);
        await db.SaveChangesAsync(ct);
        return row;
    }

    /// <summary>The templates of staff (active ones) or members, for matching on the PC.</summary>
    public async Task<IReadOnlyList<FingerprintTemplateDto>> TemplatesAsync(FingerprintOwner owner, CancellationToken ct = default)
    {
        var active = await db.Staff.AsNoTracking().Where(s => s.IsActive).Select(s => s.Id).ToListAsync(ct);
        return (await db.Fingerprints.AsNoTracking().Where(f => f.Owner == owner).ToListAsync(ct))
            .Where(f => f.StaffId is not { } staffId || active.Contains(staffId))
            .Select(f => new FingerprintTemplateDto(f.Id, f.Owner, f.StaffId, f.MemberId, f.Finger, f.Format, f.Template))
            .ToList();
    }

    private async Task<FingerprintDto> EnrollAsync(FingerprintOwner owner, int? staffId, Guid? memberId, EnrollFingerprintRequest request, int byId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var finger = Guard.Defined(request.Finger, "Finger");
        var format = Guard.Required(request.Format, "Format", Fingerprint.FormatMaxLength);
        if (request.Template is not { Length: > 0 and <= Fingerprint.MaxTemplateBytes })
        {
            throw new DomainException("invalid_template", "The fingerprint template is empty or larger than 8 KB.");
        }

        var row = await db.Fingerprints.FirstOrDefaultAsync(
            f => (staffId != null ? f.StaffId == staffId : f.MemberId == memberId) && f.Finger == finger, ct);
        if (row is null)
        {
            row = new Fingerprint { Owner = owner, StaffId = staffId, MemberId = memberId, Finger = finger };
            db.Fingerprints.Add(row);
        }

        row.Format = format;
        row.Template = request.Template;
        row.Device = Guard.Optional(request.Device, "Device", Fingerprint.DeviceMaxLength);
        row.EnrolledById = byId;
        row.EnrolledAt = clock.UtcNow;
        await db.SaveChangesOrConflictAsync(ct);
        return ToDto(row, await db.Staff.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.FullName, ct));
    }

    private static FingerprintDto ToDto(Fingerprint f, Dictionary<int, string> names) =>
        new(f.Id, f.Owner, f.StaffId, f.MemberId, f.Finger, f.Format, f.Device, f.EnrolledAt, names.GetValueOrDefault(f.EnrolledById, ""));
}
