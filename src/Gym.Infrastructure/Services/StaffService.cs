using Microsoft.AspNetCore.Identity;

namespace Gym.Infrastructure.Services;

/// <summary>
/// Staff, optional logins (hashed passwords), the soft delete (H2) and the club trainers' monthly ratings. Since H2 a login
/// needs only a username and a password; what it may do comes from its position's permissions and its overrides, and role
/// Admin (every login of the Administrator position) is a full administrator.
/// </summary>
public sealed class StaffService(GymDbContext db, GymClock clock, IPasswordHasher<StaffMember> hasher)
{
    private const long SetupLockKey = 0x7469_7461_6E66_6974; // "titanfit"
    private static readonly StaffMember TimingDummy = new();
    private static readonly string TimingDummyHash = new PasswordHasher<StaffMember>().HashPassword(TimingDummy, "timing-dummy");

    /// <summary>Returns the staff member when the username and password are right and the login is active.</summary>
    public async Task<StaffMember?> VerifyLoginAsync(string? username, string? password, CancellationToken ct = default)
    {
        var normalized = StaffMember.NormalizeUsername(username);
        var staff = normalized is null ? null : await db.Staff.FirstOrDefaultAsync(s => s.Username == normalized, ct);
        if (staff is null || !staff.CanLogIn || string.IsNullOrEmpty(password))
        {
            // Same work as a real check, so a wrong username is not faster than a wrong password.
            hasher.VerifyHashedPassword(TimingDummy, TimingDummyHash, password ?? "");
            return null;
        }

        var result = hasher.VerifyHashedPassword(staff, staff.PasswordHash!, password);
        if (result == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            staff.PasswordHash = hasher.HashPassword(staff, password);
        }

        staff.LastLoginAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return staff;
    }

    /// <summary>True for the token check: the staff member still exists, is active and the token is not outdated.</summary>
    public Task<bool> IsTokenValidAsync(int staffId, Guid securityStamp, CancellationToken ct = default) =>
        db.Staff.AsNoTracking().AnyAsync(s => s.Id == staffId && s.IsActive && s.DeletedAt == null && s.SecurityStamp == securityStamp, ct);

    public async Task<bool> NeedsSetupAsync(CancellationToken ct = default) =>
        !await db.Staff.AnyAsync(
            s => s.IsActive && s.DeletedAt == null && s.Role == StaffRole.Admin && s.Username != null && s.PasswordHash != null, ct);

    /// <summary>First run: creates the first admin login. Refused once an admin exists.</summary>
    public async Task<StaffMember> SetupFirstAdminAsync(SetupAdminRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({SetupLockKey})", ct);
        if (!await NeedsSetupAsync(ct))
        {
            throw new ConflictException("already_set_up", "The first admin already exists. Log in instead.");
        }

        var admin = new StaffMember
        {
            FullName = Guard.Required(request.FullName, "Full name", StaffMember.NameMaxLength),
            Type = StaffType.Admin,
            CreatedAt = clock.UtcNow,
            HiredOn = clock.Today,
            PositionId = await PositionIdForAsync(StaffType.Admin, ct),
        };
        SetLogin(admin, request.Username, StaffRole.Admin);
        SetPassword(admin, request.Password);
        await EnsureUsernameFreeAsync(admin, ct);
        db.Staff.Add(admin);
        await db.SaveChangesOrConflictAsync(ct);
        await transaction.CommitAsync(ct);
        return admin;
    }

    /// <param name="deleted">H2: false (default) = the staff not deleted; true = only the deleted ones (with who deleted them).</param>
    public async Task<IReadOnlyList<StaffDto>> ListAsync(StaffType? type, bool includeInactive, CancellationToken ct = default, bool deleted = false)
    {
        var query = db.Staff.AsNoTracking().Where(s => (includeInactive || s.IsActive || deleted) && (s.DeletedAt != null) == deleted);
        if (type is { } staffType)
        {
            query = query.Where(s => s.Type == staffType);
        }

        var staff = await query.OrderBy(s => s.FullName).ThenBy(s => s.Id).ToListAsync(ct);
        var byIds = staff.Where(s => s.DeletedById is not null).Select(s => s.DeletedById!.Value).Distinct().ToList();
        var names = byIds.Count == 0
            ? new Dictionary<int, string>()
            : await db.Staff.AsNoTracking().Where(s => byIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.FullName, ct);
        return staff.Select(s => ToDto(s, s.DeletedById is { } by ? names.GetValueOrDefault(by) : null)).ToList();
    }

    /// <summary>
    /// Deletes a staff member (soft, H2): hidden from the lists, inactive, his employment ends today (unless a last day
    /// was set), his login stops working at once (kept, for a restore); his past attendance and pay stay. The last admin
    /// login cannot be deleted (<c>last_admin</c>). Audited. Deleting a deleted one changes nothing (false).
    /// </summary>
    public async Task<bool> DeleteAsync(int id, string? note, int byId, CancellationToken ct = default)
    {
        var staff = await FindAsync(id, ct);
        if (staff.IsDeleted)
        {
            return false;
        }

        if (staff.IsActiveAdmin)
        {
            await EnsureAnotherAdminAsync(id, ct);
        }

        var now = clock.UtcNow;
        staff.DeletedAt = now;
        staff.DeletedById = byId;
        staff.DeleteNote = Guard.Optional(note, "Note", StaffMember.DeleteNoteMaxLength);
        staff.IsActive = false;
        staff.EndedOn ??= clock.Today;
        staff.RotateSecurityStamp();
        AuditService.Add(db, now, byId, AuditActions.StaffDelete, AuditEntities.Staff, id.ToString(System.Globalization.CultureInfo.InvariantCulture), null, staff.DeleteNote);
        await db.SaveChangesOrConflictAsync(ct);
        return true;
    }

    /// <summary>Brings a deleted staff member back to the lists, still inactive (the manager makes him active again). Audited.</summary>
    public async Task<bool> RestoreAsync(int id, int byId, CancellationToken ct = default)
    {
        var staff = await FindAsync(id, ct);
        if (!staff.IsDeleted)
        {
            return false;
        }

        staff.DeletedAt = null;
        staff.DeletedById = null;
        staff.DeleteNote = null;
        AuditService.Add(db, clock.UtcNow, byId, AuditActions.StaffRestore, AuditEntities.Staff, id.ToString(System.Globalization.CultureInfo.InvariantCulture), null, null);
        await db.SaveChangesOrConflictAsync(ct);
        return true;
    }

    public async Task<StaffDto> GetAsync(int id, CancellationToken ct = default) => ToDto(await FindAsync(id, ct));

    public async Task<StaffDto> CreateAsync(CreateStaffRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var staff = new StaffMember
        {
            FullName = Guard.Required(request.FullName, "Full name", StaffMember.NameMaxLength),
            Phone = Guard.Optional(PhoneNumber.Normalize(request.Phone), "Phone", Member.PhoneMaxLength),
            Type = Guard.Defined(request.Type, "Staff type"),
            CreatedAt = clock.UtcNow,
            HiredOn = clock.Today,
        };
        await SetPositionAsync(staff, request.PositionId, ct);

        if (StaffMember.NormalizeUsername(request.Username) is not null)
        {
            SetLogin(staff, request.Username, request.Role ?? StaffMember.DefaultRoleFor(staff.Type));
            staff.SyncRoleWithPosition(await IsAdministratorPositionAsync(staff.PositionId, ct), false);
            if (request.Password is not null)
            {
                SetPassword(staff, request.Password);
            }
        }
        else if (request.Role is not null || request.Password is not null)
        {
            throw new DomainException("username_required", "A login needs a username.");
        }

        await EnsureUsernameFreeAsync(staff, ct);
        db.Staff.Add(staff);
        await db.SaveChangesOrConflictAsync(ct);
        return ToDto(staff);
    }

    public async Task<StaffDto> UpdateAsync(int id, UpdateStaffRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var staff = await FindAsync(id, ct);
        var wasActiveAdmin = staff.IsActiveAdmin;
        var wasAdministrator = await IsAdministratorPositionAsync(staff.PositionId, ct);

        staff.FullName = Guard.Required(request.FullName, "Full name", StaffMember.NameMaxLength);
        staff.Phone = Guard.Optional(PhoneNumber.Normalize(request.Phone), "Phone", Member.PhoneMaxLength);
        staff.Type = Guard.Defined(request.Type, "Staff type");
        if (request.PositionId is not null)
        {
            await SetPositionAsync(staff, request.PositionId, ct);
        }

        var isAdministrator = await IsAdministratorPositionAsync(staff.PositionId, ct);

        if (staff.IsActive != request.IsActive)
        {
            staff.IsActive = request.IsActive;
            staff.RotateSecurityStamp();

            // H1: made inactive, his employment ends today unless a last day was set (his worked days stay in the payroll);
            // made active again, the old last day goes (his position and shift apply again). A last day given wins.
            if (!request.IsActive && staff.EndedOn is null)
            {
                staff.EndedOn = clock.Today;
            }
            else if (request.IsActive)
            {
                staff.EndedOn = null;
            }
        }

        if (request.EndedOn is { } endedOn)
        {
            staff.EndedOn = endedOn;
        }

        if (StaffMember.NormalizeUsername(request.Username) is null)
        {
            if (staff.HasLogin || staff.PasswordHash is not null)
            {
                staff.Username = null;
                staff.Role = null;
                staff.PasswordHash = null;
                staff.RotateSecurityStamp();
            }
        }
        else
        {
            // H2: the role follows the Administrator position when the position changed; otherwise the one given (older apps).
            SetLogin(staff, request.Username, wasAdministrator != isAdministrator ? staff.Role : request.Role ?? staff.Role ?? StaffMember.DefaultRoleFor(staff.Type));
            staff.SyncRoleWithPosition(isAdministrator, wasAdministrator);
        }

        if (wasActiveAdmin && !staff.IsActiveAdmin)
        {
            await EnsureAnotherAdminAsync(id, ct);
        }

        await EnsureUsernameFreeAsync(staff, ct);
        await db.SaveChangesOrConflictAsync(ct);
        return ToDto(staff);
    }

    /// <summary>Admin sets a new password. The staff member's old tokens stop working.</summary>
    public async Task ResetPasswordAsync(int id, string? newPassword, CancellationToken ct = default)
    {
        var staff = await FindAsync(id, ct);
        if (!staff.HasLogin)
        {
            throw new DomainException("no_login", "Give this staff member a username first.");
        }

        SetPassword(staff, newPassword);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The logged-in user changes his own password. He logs in again afterwards.</summary>
    public async Task ChangeOwnPasswordAsync(int id, string? currentPassword, string? newPassword, CancellationToken ct = default)
    {
        var staff = await FindAsync(id, ct);
        if (staff.PasswordHash is null
            || hasher.VerifyHashedPassword(staff, staff.PasswordHash, currentPassword ?? "") == PasswordVerificationResult.Failed)
        {
            throw new DomainException("wrong_password", "The current password is not right.");
        }

        SetPassword(staff, newPassword);
        await db.SaveChangesAsync(ct);
    }

    public async Task<RatingDto> SetRatingAsync(int staffId, int year, int month, SetRatingRequest request, int ratedById, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var trainer = await FindAsync(staffId, ct);
        var now = clock.UtcNow;
        var rating = await db.StaffRatings.FirstOrDefaultAsync(r => r.StaffId == staffId && r.Year == year && r.Month == month, ct);
        if (rating is null)
        {
            rating = StaffRating.Create(trainer, year, month, request.Stars, request.Note, ratedById, now);
            db.StaffRatings.Add(rating);
        }
        else
        {
            StaffRating.EnsureCanBeRated(trainer);
            rating.Update(request.Stars, request.Note, ratedById, now);
        }

        await db.SaveChangesOrConflictAsync(ct);
        var id = rating.Id;
        return await ProjectRatings(db.StaffRatings.AsNoTracking().Where(r => r.Id == id)).SingleAsync(ct);
    }

    public async Task<IReadOnlyList<RatingDto>> GetRatingsAsync(int staffId, CancellationToken ct = default)
    {
        await FindAsync(staffId, ct);
        return await ProjectRatings(db.StaffRatings.AsNoTracking()
                .Where(r => r.StaffId == staffId)
                .OrderByDescending(r => r.Year).ThenByDescending(r => r.Month))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<RatingDto>> GetMonthRatingsAsync(int year, int month, CancellationToken ct = default) =>
        await ProjectRatings(db.StaffRatings.AsNoTracking()
                .Where(r => r.Year == year && r.Month == month)
                .OrderBy(r => r.Staff!.FullName))
            .ToListAsync(ct);

    public static StaffDto ToDto(StaffMember s) => ToDto(s, null);

    public static StaffDto ToDto(StaffMember s, string? deletedBy)
    {
        ArgumentNullException.ThrowIfNull(s);
        return new(
            s.Id, s.FullName, s.Phone, s.Type, s.IsActive, s.Username, s.Role, s.CanLogIn, s.CreatedAt, s.LastLoginAt, s.PositionId,
            s.DeletedAt is { } at ? new DeletedInfoDto(at, s.DeletedById, deletedBy, s.DeleteNote) : null,
            Dto.StaffPhotoUrl(s.Id, s.PhotoFile));
    }

    /// <summary>
    /// v0.8: stores the new photo file name (the file is saved by the caller) and returns the old one to delete, or null.
    /// A deleted staff member keeps his photo; a photo can be changed while he is deleted too.
    /// </summary>
    public async Task<string?> SetPhotoAsync(int id, string photoFile, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(photoFile);
        var staff = await FindAsync(id, ct);
        var old = staff.PhotoFile;
        staff.PhotoFile = photoFile;
        await db.SaveChangesAsync(ct);
        return old;
    }

    /// <summary>v0.8: removes the photo; returns the old file name to delete (null when he had none: nothing changes).</summary>
    public async Task<string?> RemovePhotoAsync(int id, CancellationToken ct = default)
    {
        var staff = await FindAsync(id, ct);
        var old = staff.PhotoFile;
        if (old is not null)
        {
            staff.PhotoFile = null;
            await db.SaveChangesAsync(ct);
        }

        return old;
    }

    /// <summary>v0.8: the staff member's photo file name, or null (also a deleted staff member's); 404 for an unknown id.</summary>
    public async Task<string?> GetPhotoFileAsync(int id, CancellationToken ct = default) =>
        (await db.Staff.AsNoTracking().Where(s => s.Id == id).Select(s => new { s.PhotoFile }).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("staff_not_found", $"Staff member {id} does not exist.")).PhotoFile;

    /// <summary>404 <c>staff_not_found</c> for an unknown id (before a photo file is written).</summary>
    public async Task EnsureExistsAsync(int id, CancellationToken ct = default) => await FindAsync(id, ct);

    /// <summary>Whether a position is the built-in Administrator (its logins are full administrators).</summary>
    public Task<bool> IsAdministratorPositionAsync(int? positionId, CancellationToken ct = default) => IsAdministratorPositionAsync(db, positionId, ct);

    public static async Task<bool> IsAdministratorPositionAsync(GymDbContext db, int? positionId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        return positionId is { } id && await db.Positions.AsNoTracking().AnyAsync(p => p.Id == id && p.Code == PositionCodes.Administrator, ct);
    }

    /// <summary>
    /// After his position changed (H2): the role follows the Administrator position; the last admin login cannot leave it
    /// (<c>last_admin</c>). For <see cref="HrService.UpdateEmploymentAsync"/>.
    /// </summary>
    public static async Task FollowPositionAsync(GymDbContext db, StaffMember staff, int? oldPositionId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(staff);
        var wasActiveAdmin = staff.IsActiveAdmin;
        staff.SyncRoleWithPosition(await IsAdministratorPositionAsync(db, staff.PositionId, ct), await IsAdministratorPositionAsync(db, oldPositionId, ct));
        if (wasActiveAdmin && !staff.IsActiveAdmin)
        {
            await EnsureAnotherAdminAsync(db, staff.Id, ct);
        }
    }

    /// <summary>
    /// Ends the employment (a dismissal, H1): inactive, last day <paramref name="endedOn"/>, login removed (his tokens stop
    /// working). The last admin login cannot be removed (<c>last_admin</c>).
    /// </summary>
    public async Task DismissAsync(int id, DateOnly endedOn, CancellationToken ct = default)
    {
        var staff = await FindAsync(id, ct);
        if (staff.IsActiveAdmin)
        {
            await EnsureAnotherAdminAsync(id, ct);
        }

        staff.IsActive = false;
        staff.EndedOn = endedOn;
        staff.Username = null;
        staff.Role = null;
        staff.PasswordHash = null;
        staff.RotateSecurityStamp();
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The position given (its staff type becomes his), else the seeded position of his staff type.</summary>
    private async Task SetPositionAsync(StaffMember staff, int? positionId, CancellationToken ct)
    {
        if (positionId is { } id)
        {
            var position = await db.Positions.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
                ?? throw new NotFoundException("position_not_found", $"Position {id} does not exist.");
            staff.PositionId = position.Id;
            staff.Type = position.StaffType;
        }
        else
        {
            staff.PositionId ??= await PositionIdForAsync(staff.Type, ct);
        }
    }

    private async Task<int?> PositionIdForAsync(StaffType type, CancellationToken ct)
    {
        var code = type == StaffType.Other ? null : PositionCodes.ForStaffType(type);
        return code is null ? null : await db.Positions.AsNoTracking().Where(p => p.Code == code).Select(p => (int?)p.Id).FirstOrDefaultAsync(ct);
    }

    private static IQueryable<RatingDto> ProjectRatings(IQueryable<StaffRating> query) =>
        query.Select(r => new RatingDto(r.Id, r.StaffId, r.Staff!.FullName, r.Year, r.Month, r.Stars, r.Note, r.RatedBy!.FullName, r.UpdatedAt));

    private static void SetLogin(StaffMember staff, string? username, StaffRole? role)
    {
        var normalized = StaffMember.NormalizeUsername(username);
        if (!StaffMember.IsValidUsername(normalized))
        {
            throw new DomainException(
                "invalid_username",
                $"The username must be {StaffMember.UsernameMinLength} to {StaffMember.UsernameMaxLength} characters: a-z, 0-9, '.', '_' or '-'.");
        }

        // H2: the role is optional (only Admin means something: a full administrator).
        if (role is { } chosen)
        {
            Guard.Defined(chosen, "Role");
        }

        if (staff.Username != normalized || staff.Role != role)
        {
            staff.RotateSecurityStamp();
        }

        staff.Username = normalized;
        staff.Role = role;
    }

    private void SetPassword(StaffMember staff, string? password)
    {
        StaffMember.EnsureValidPassword(password);
        staff.PasswordHash = hasher.HashPassword(staff, password!);
        staff.RotateSecurityStamp();
    }

    private async Task EnsureUsernameFreeAsync(StaffMember staff, CancellationToken ct)
    {
        var username = staff.Username;
        if (username is not null && await db.Staff.AnyAsync(s => s.Username == username && s.Id != staff.Id, ct))
        {
            throw DbErrors.ToConflict("ux_staff_username");
        }
    }

    private Task EnsureAnotherAdminAsync(int exceptId, CancellationToken ct) => EnsureAnotherAdminAsync(db, exceptId, ct);

    private static async Task EnsureAnotherAdminAsync(GymDbContext db, int exceptId, CancellationToken ct)
    {
        var another = await db.Staff.AnyAsync(
            s => s.Id != exceptId && s.IsActive && s.DeletedAt == null && s.Role == StaffRole.Admin && s.Username != null && s.PasswordHash != null, ct);
        if (!another)
        {
            throw new ConflictException("last_admin", "This is the last admin login. Create another admin first.");
        }
    }

    private async Task<StaffMember> FindAsync(int id, CancellationToken ct) =>
        await db.Staff.FindAsync([id], ct) ?? throw new NotFoundException("staff_not_found", $"Staff member {id} does not exist.");
}
