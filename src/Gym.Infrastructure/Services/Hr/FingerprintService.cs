using Gym.Infrastructure.Storage;

namespace Gym.Infrastructure.Services;

/// <summary>
/// Enrolled fingers of staff and members (H1). The reader model is not confirmed: the template is stored as the reader's
/// SDK gives it (at most 8 KB) and matched on the PC. Enrolling a finger again replaces its template. Synced to the
/// Reception PCs (the kiosk and the member check-in match there, also offline); enrolling needs the server. H2: on the
/// server the templates are encrypted at rest (<paramref name="cipher"/>, AES-256-GCM) and decrypted for the templates
/// endpoint and the stations' feed; a station keeps them in its SQLCipher database (no cipher there). Finger images are
/// refused.
/// </summary>
public sealed class FingerprintService(GymDbContext db, GymClock clock, FingerprintCipher? cipher = null)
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

    /// <summary>
    /// Removes an enrolled finger: a member's needs <c>members.edit</c> (<paramref name="mayRemoveMember"/>), a staff
    /// member's <c>staff</c> (<paramref name="mayRemoveStaff"/>); 403 <c>not_allowed</c> otherwise.
    /// </summary>
    public async Task<Fingerprint> DeleteAsync(long id, bool mayRemoveMember, bool mayRemoveStaff, CancellationToken ct = default)
    {
        var row = await db.Fingerprints.FindAsync([id], ct) ?? throw new NotFoundException("fingerprint_not_found", "No such fingerprint.");
        if (row.Owner == FingerprintOwner.Member ? !mayRemoveMember : !mayRemoveStaff)
        {
            throw new ForbiddenException("not_allowed", "The manager has not allowed this for this login.");
        }

        db.Fingerprints.Remove(row);
        await db.SaveChangesAsync(ct);
        return row;
    }

    /// <summary>
    /// The templates of staff (active ones) or members, for matching on the PC (decrypted on the server; a template this
    /// server's key cannot read, e.g. after a restore on another PC, is left out: enrol that finger again).
    /// </summary>
    public async Task<IReadOnlyList<FingerprintTemplateDto>> TemplatesAsync(FingerprintOwner owner, CancellationToken ct = default)
    {
        var active = await db.Staff.AsNoTracking().Where(s => s.IsActive && s.DeletedAt == null).Select(s => s.Id).ToListAsync(ct);
        return (await db.Fingerprints.AsNoTracking().Where(f => f.Owner == owner).ToListAsync(ct))
            .Where(f => f.StaffId is not { } staffId || active.Contains(staffId))
            .Select(f => (Row: f, Template: cipher is null ? f.Template : cipher.TryDecrypt(f.Template)))
            .Where(x => x.Template is not null)
            .Select(x => new FingerprintTemplateDto(x.Row.Id, x.Row.Owner, x.Row.StaffId, x.Row.MemberId, x.Row.Finger, x.Row.Format, x.Template!))
            .ToList();
    }

    /// <summary>
    /// Encrypts with the current key the templates still stored plain (enrolled before H2) and those of an older key (after
    /// a key import or a restore), once at the server's start. Returns how many. Nothing without a cipher (a station).
    /// </summary>
    public async Task<int> EncryptStoredAsync(CancellationToken ct = default) => (await EncryptWithCurrentKeyAsync(ct)).Rewritten;

    /// <summary>
    /// H2 (owner, 2026-12-05): imports a key file (as exported, or the copy next to a backup; 400 <c>fingerprint_key_invalid</c>
    /// otherwise). It becomes the current key, the previous one stays readable as an older key, and every stored template
    /// is encrypted with the current key, so the next backup's key copy reads them all.
    /// </summary>
    public async Task<FingerprintKeyImportDto> ImportKeyAsync(ImportFingerprintKeyRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (cipher is null)
        {
            throw new DomainException("fingerprint_key_invalid", "This PC keeps no fingerprint key.");
        }

        if (!FingerprintKeyFile.TryRead(request.File, out var key))
        {
            throw new DomainException("fingerprint_key_invalid", "This is not a TitanFit fingerprint key file.");
        }

        var changed = cipher.Import(key);
        var (rewritten, unreadable) = await EncryptWithCurrentKeyAsync(ct);
        return new FingerprintKeyImportDto(cipher.KeyId, changed, rewritten, unreadable);
    }

    private async Task<(int Rewritten, int Unreadable)> EncryptWithCurrentKeyAsync(CancellationToken ct)
    {
        if (cipher is null)
        {
            return (0, 0);
        }

        var (rewritten, unreadable) = (0, 0);
        foreach (var row in await db.Fingerprints.ToListAsync(ct))
        {
            if (!FingerprintCipher.IsEncrypted(row.Template))
            {
                row.Template = cipher.Encrypt(row.Template);
                rewritten++;
            }
            else if (cipher.TryDecrypt(row.Template, out var withCurrentKey) is not { } plain)
            {
                unreadable++;
            }
            else if (!withCurrentKey)
            {
                row.Template = cipher.Encrypt(plain);
                rewritten++;
            }
        }

        if (rewritten > 0)
        {
            await db.SaveChangesAsync(ct);
        }

        return (rewritten, unreadable);
    }

    /// <summary>True for bytes that start like an image file (PNG, JPEG, BMP, GIF, TIFF): a finger image is never stored.</summary>
    public static bool LooksLikeImage(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        ReadOnlySpan<byte> d = data;
        return d.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47])
            || d.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])
            || (d.Length >= 26 && d.StartsWith("BM"u8) && BitConverter.ToUInt32(data, 2) == (uint)d.Length)
            || d.StartsWith("GIF8"u8)
            || d.StartsWith((ReadOnlySpan<byte>)[0x49, 0x49, 0x2A, 0x00])
            || d.StartsWith((ReadOnlySpan<byte>)[0x4D, 0x4D, 0x00, 0x2A]);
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

        if (LooksLikeImage(request.Template))
        {
            throw new DomainException("fingerprint_image_refused", "Send the reader's template, never a finger image.");
        }

        var row = await db.Fingerprints.FirstOrDefaultAsync(
            f => (staffId != null ? f.StaffId == staffId : f.MemberId == memberId) && f.Finger == finger, ct);
        if (row is null)
        {
            row = new Fingerprint { Owner = owner, StaffId = staffId, MemberId = memberId, Finger = finger };
            db.Fingerprints.Add(row);
        }

        row.Format = format;
        row.Template = cipher?.Encrypt(request.Template) ?? request.Template;
        row.Device = Guard.Optional(request.Device, "Device", Fingerprint.DeviceMaxLength);
        row.EnrolledById = byId;
        row.EnrolledAt = clock.UtcNow;
        await db.SaveChangesOrConflictAsync(ct);
        return ToDto(row, await db.Staff.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.FullName, ct));
    }

    private static FingerprintDto ToDto(Fingerprint f, Dictionary<int, string> names) =>
        new(f.Id, f.Owner, f.StaffId, f.MemberId, f.Finger, f.Format, f.Device, f.EnrolledAt, names.GetValueOrDefault(f.EnrolledById, ""));
}
