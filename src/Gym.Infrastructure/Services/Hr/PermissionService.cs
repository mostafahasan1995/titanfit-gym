namespace Gym.Infrastructure.Services;

/// <summary>
/// What the Reception role may do (H1, Admin > Permissions). A missing row means allowed (everything reception does today
/// plus the staff attendance kiosk), Admin can always do everything, finance has no permission and is never granted. The
/// server checks them on its endpoints and on the stations' operations; a Reception PC checks its synced copy (offline too).
/// </summary>
public sealed class PermissionService(GymDbContext db, GymClock clock)
{
    public async Task<IReadOnlyList<PermissionDto>> ListAsync(CancellationToken ct = default)
    {
        var rows = await db.RolePermissions.AsNoTracking().Where(p => p.Role == StaffRole.Reception).ToListAsync(ct);
        var names = await db.Staff.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.FullName, ct);
        return PermissionNames.Reception
            .Select(name => rows.FirstOrDefault(r => r.Name == name) is { } row
                ? new PermissionDto(StaffRole.Reception, name, row.Allowed, row.UpdatedById is { } by ? names.GetValueOrDefault(by) : null, row.UpdatedAt)
                : new PermissionDto(StaffRole.Reception, name, true))
            .ToList();
    }

    /// <summary>Ticks or unticks the Reception role's permissions (<c>invalid_permission</c> for any other role or name).</summary>
    public async Task<IReadOnlyList<PermissionDto>> SetAsync(SetPermissionsRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Permissions);
        if (request.Permissions.FirstOrDefault(p => !PermissionNames.IsGrantable(request.Role, p.Name)) is { } wrong)
        {
            throw new DomainException("invalid_permission", $"'{wrong.Name}' cannot be set for {request.Role}.");
        }

        var rows = await db.RolePermissions.Where(p => p.Role == request.Role).ToListAsync(ct);
        foreach (var setting in request.Permissions)
        {
            var row = rows.FirstOrDefault(r => r.Name == setting.Name);
            if (row is null)
            {
                row = new RolePermission { Role = request.Role, Name = setting.Name };
                db.RolePermissions.Add(row);
                rows.Add(row);
            }

            row.Allowed = setting.Allowed;
            row.UpdatedById = byId;
            row.UpdatedAt = clock.UtcNow;
        }

        await db.SaveChangesOrConflictAsync(ct);
        return await ListAsync(ct);
    }

    /// <summary>Whether <paramref name="role"/> may do <paramref name="name"/> (Admin always; Reception unless unticked).</summary>
    public async Task<bool> AllowsAsync(StaffRole role, string name, CancellationToken ct = default) => role switch
    {
        StaffRole.Admin => true,
        StaffRole.Reception => PermissionNames.Reception.Contains(name)
            && await db.RolePermissions.AsNoTracking().Where(p => p.Role == StaffRole.Reception && p.Name == name).Select(p => (bool?)p.Allowed).FirstOrDefaultAsync(ct) != false,
        _ => false,
    };

    /// <summary>403 <c>not_allowed</c> unless <paramref name="role"/> may do <paramref name="name"/>.</summary>
    public async Task EnsureAsync(StaffRole role, string name, CancellationToken ct = default)
    {
        if (!await AllowsAsync(role, name, ct))
        {
            throw new ForbiddenException("not_allowed", "The manager has not allowed this for this login.");
        }
    }

    /// <summary>
    /// 403 <c>not_allowed</c> unless the staff member has any of <paramref name="names"/>. (Temporary H1 semantics until the
    /// H2 permission tables land: admin everything, reception the H1 names, cashier the cafeteria defaults.)
    /// </summary>
    public async Task EnsureAnyAsync(int staffId, IReadOnlyList<string> names, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(names);
        var role = await db.Staff.AsNoTracking().Where(s => s.Id == staffId).Select(s => s.Role).FirstOrDefaultAsync(ct);
        foreach (var name in names)
        {
            var allowed = role switch
            {
                StaffRole.Admin => true,
                StaffRole.Reception => name == PermissionNames.AppReception || await AllowsAsync(StaffRole.Reception, name, ct),
                StaffRole.Cashier => PermissionNames.CashierDefaults.Contains(name),
                _ => false,
            };
            if (allowed)
            {
                return;
            }
        }

        throw new ForbiddenException("not_allowed", "The manager has not allowed this for this login.");
    }

    /// <summary>The permission a station operation needs (null: none).</summary>
    public static string? ForOperation(string? kind) => kind switch
    {
        SyncOpKinds.CheckIn => PermissionNames.CheckIn,
        SyncOpKinds.MemberCreate => PermissionNames.MembersCreate,
        SyncOpKinds.MemberUpdate or SyncOpKinds.MemberPhoto => PermissionNames.MembersEdit,
        SyncOpKinds.MemberRenew => PermissionNames.MembersRenew,
        SyncOpKinds.MemberQr => PermissionNames.MembersQr,
        SyncOpKinds.TrainerLink or SyncOpKinds.TrainerUnlink or SyncOpKinds.TrainerService => PermissionNames.PrivateTrainers,
        SyncOpKinds.AttendancePunch => PermissionNames.StaffAttendance,
        _ => null,
    };
}
