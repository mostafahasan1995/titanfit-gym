namespace Gym.Infrastructure.Services;

/// <summary>
/// Permissions per position and per staff member (H2, docs/PLAN.md "Dynamic staff, lists and network (H2)"). Effective =
/// the position's set + the staff member's grants − his denies (<see cref="PermissionRules.Effective"/>); a full
/// administrator (role Admin: every login of the built-in Administrator position) has everything. The server checks them on
/// every endpoint and on the stations' operations; a station computes the same from its copy (also offline). Every change
/// is audited.
/// </summary>
public sealed class PermissionService(GymDbContext db, GymClock clock)
{
    /// <summary>The effective permissions of a staff member (none for an unknown, inactive or deleted one).</summary>
    public async Task<AccessDto> AccessAsync(int staffId, CancellationToken ct = default)
    {
        var staff = await db.Staff.AsNoTracking()
            .Where(s => s.Id == staffId)
            .Select(s => new { s.Role, s.PositionId, s.IsActive, s.DeletedAt })
            .FirstOrDefaultAsync(ct);
        if (staff is null || !staff.IsActive || staff.DeletedAt is not null)
        {
            return AccessDto.None;
        }

        if (staff.Role == StaffRole.Admin)
        {
            return AccessDto.Administrator;
        }

        var positionNames = staff.PositionId is { } positionId
            ? await db.PositionPermissions.AsNoTracking().Where(p => p.PositionId == positionId).Select(p => p.Name).ToListAsync(ct)
            : [];
        var overrides = await db.StaffPermissions.AsNoTracking()
            .Where(p => p.StaffId == staffId)
            .Select(p => new PermissionOverrideDto(p.Name, p.Granted, null, null))
            .ToListAsync(ct);
        return PermissionRules.Effective(staff.Role, positionNames, overrides);
    }

    /// <summary>403 <c>not_allowed</c> unless the staff member has any of <paramref name="names"/>.</summary>
    public async Task EnsureAnyAsync(int staffId, IReadOnlyList<string> names, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(names);
        var access = await AccessAsync(staffId, ct);
        if (!names.Any(access.Allows))
        {
            throw new ForbiddenException("not_allowed", "The manager has not allowed this for this login.");
        }
    }

    /// <summary>Whether the staff member has <paramref name="name"/>.</summary>
    public async Task<bool> AllowsAsync(int staffId, string name, CancellationToken ct = default) =>
        (await AccessAsync(staffId, ct)).Allows(name);

    // Positions' sets

    public async Task<IReadOnlyList<PositionPermissionsDto>> ListPositionsAsync(CancellationToken ct = default)
    {
        var positions = await db.Positions.AsNoTracking().OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync(ct);
        var rows = await db.PositionPermissions.AsNoTracking().ToListAsync(ct);
        var counts = await db.Staff.AsNoTracking()
            .Where(s => s.PositionId != null && s.DeletedAt == null)
            .GroupBy(s => s.PositionId!.Value)
            .Select(g => new { PositionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.PositionId, g => g.Count, ct);
        var names = await StaffNamesAsync(rows.Where(r => r.GrantedById is not null).Select(r => r.GrantedById!.Value), ct);
        return positions.Select(p =>
        {
            var own = rows.Where(r => r.PositionId == p.Id).ToList();
            var last = own.OrderByDescending(r => r.GrantedAt).FirstOrDefault();
            var isAdministrator = p.Code == PositionCodes.Administrator;
            return new PositionPermissionsDto(
                p.Id, p.Code, p.NameEn, p.NameAr, isAdministrator,
                isAdministrator ? PermissionCatalog.Names : Ordered(own.Select(r => r.Name)),
                counts.GetValueOrDefault(p.Id),
                last?.GrantedById is { } by ? names.GetValueOrDefault(by) : null,
                last?.GrantedAt);
        }).ToList();
    }

    /// <summary>
    /// Replaces a position's set (<c>invalid_permission</c> for an unknown name; the built-in Administrator always has
    /// everything: <c>administrator_has_all</c>). Audited.
    /// </summary>
    public async Task<PositionPermissionsDto> SetPositionAsync(int positionId, SetPositionPermissionsRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var wanted = Validate(request.Permissions);
        var position = await db.Positions.AsNoTracking().FirstOrDefaultAsync(p => p.Id == positionId, ct)
            ?? throw new NotFoundException("position_not_found", $"Position {positionId} does not exist.");
        if (position.Code == PositionCodes.Administrator)
        {
            throw new DomainException("administrator_has_all", "The Administrator position always has every permission.");
        }

        var rows = await db.PositionPermissions.Where(p => p.PositionId == positionId).ToListAsync(ct);
        var before = Ordered(rows.Select(r => r.Name));
        var now = clock.UtcNow;
        db.PositionPermissions.RemoveRange(rows.Where(r => !wanted.Contains(r.Name)));
        foreach (var name in wanted.Where(n => rows.All(r => r.Name != n)))
        {
            db.PositionPermissions.Add(new PositionPermission { PositionId = positionId, Name = name, GrantedById = byId, GrantedAt = now });
        }

        var after = Ordered(wanted);
        if (!before.SequenceEqual(after))
        {
            AuditService.Add(db, now, byId, AuditActions.PositionPermissions, AuditEntities.Position, positionId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                null, null, Change(before, after));
        }

        await db.SaveChangesOrConflictAsync(ct);
        return (await ListPositionsAsync(ct)).Single(p => p.PositionId == positionId);
    }

    // Staff overrides

    public async Task<StaffPermissionsDto> GetStaffAsync(int staffId, CancellationToken ct = default)
    {
        var staff = await db.Staff.AsNoTracking().FirstOrDefaultAsync(s => s.Id == staffId, ct)
            ?? throw new NotFoundException("staff_not_found", $"Staff member {staffId} does not exist.");
        var position = staff.PositionId is { } positionId ? await db.Positions.AsNoTracking().FirstOrDefaultAsync(p => p.Id == positionId, ct) : null;
        IReadOnlyList<string> positionNames = position is null
            ? []
            : position.Code == PositionCodes.Administrator
                ? PermissionCatalog.Names
                : Ordered(await db.PositionPermissions.AsNoTracking().Where(p => p.PositionId == position.Id).Select(p => p.Name).ToListAsync(ct));
        var rows = await db.StaffPermissions.AsNoTracking().Where(p => p.StaffId == staffId).ToListAsync(ct);
        var names = await StaffNamesAsync(rows.Where(r => r.SetById is not null).Select(r => r.SetById!.Value), ct);
        var overrides = rows
            .OrderBy(r => Index(r.Name))
            .Select(r => new PermissionOverrideDto(r.Name, r.Granted, r.SetById is { } by ? names.GetValueOrDefault(by) : null, r.SetAt))
            .ToList();
        var effective = staff.IsActive && !staff.IsDeleted ? PermissionRules.Effective(staff.Role, positionNames, overrides) : AccessDto.None;
        return new StaffPermissionsDto(staff.Id, staff.FullName, position?.Id, position?.NameEn, position?.NameAr, staff.Role, positionNames, overrides, effective);
    }

    /// <summary>Replaces a staff member's overrides (a name once; <c>invalid_permission</c> for an unknown one). Audited.</summary>
    public async Task<StaffPermissionsDto> SetStaffAsync(int staffId, SetStaffPermissionsRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Overrides);
        if (request.Overrides.FirstOrDefault(o => !PermissionNames.IsKnown(o.Name)) is { } unknown)
        {
            throw new DomainException("invalid_permission", $"'{unknown.Name}' is not a permission.");
        }

        if (request.Overrides.GroupBy(o => o.Name).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw new DomainException("invalid_permission", $"'{twice.Key}' is given twice.");
        }

        if (!await db.Staff.AnyAsync(s => s.Id == staffId, ct))
        {
            throw new NotFoundException("staff_not_found", $"Staff member {staffId} does not exist.");
        }

        var rows = await db.StaffPermissions.Where(p => p.StaffId == staffId).ToListAsync(ct);
        var before = rows.OrderBy(r => Index(r.Name)).Select(r => (r.Granted ? "+" : "-") + r.Name).ToList();
        var now = clock.UtcNow;
        db.StaffPermissions.RemoveRange(rows.Where(r => request.Overrides.All(o => o.Name != r.Name)));
        foreach (var wanted in request.Overrides)
        {
            var row = rows.FirstOrDefault(r => r.Name == wanted.Name);
            if (row is null)
            {
                db.StaffPermissions.Add(new StaffPermission { StaffId = staffId, Name = wanted.Name, Granted = wanted.Granted, SetById = byId, SetAt = now });
            }
            else if (row.Granted != wanted.Granted)
            {
                row.Granted = wanted.Granted;
                row.SetById = byId;
                row.SetAt = now;
            }
        }

        var after = request.Overrides.OrderBy(o => Index(o.Name)).Select(o => (o.Granted ? "+" : "-") + o.Name).ToList();
        if (!before.SequenceEqual(after))
        {
            AuditService.Add(db, now, byId, AuditActions.StaffPermissions, AuditEntities.Staff, staffId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                null, null, Change(before, after));
        }

        await db.SaveChangesOrConflictAsync(ct);
        return await GetStaffAsync(staffId, ct);
    }

    // H1 compatibility (the Permissions page of H1 until the stage 2 screen): the Receptionist position's reception names.

    public async Task<IReadOnlyList<PermissionDto>> ListAsync(CancellationToken ct = default)
    {
        var receptionist = await db.Positions.AsNoTracking().Where(p => p.Code == PositionCodes.Receptionist).Select(p => (int?)p.Id).FirstOrDefaultAsync(ct);
        var rows = receptionist is { } id
            ? await db.PositionPermissions.AsNoTracking().Where(p => p.PositionId == id).ToListAsync(ct)
            : [];
        var names = await StaffNamesAsync(rows.Where(r => r.GrantedById is not null).Select(r => r.GrantedById!.Value), ct);
        return PermissionNames.Reception
            .Select(name => rows.FirstOrDefault(r => r.Name == name) is { } row
                ? new PermissionDto(StaffRole.Reception, name, true, row.GrantedById is { } by ? names.GetValueOrDefault(by) : null, row.GrantedAt)
                : new PermissionDto(StaffRole.Reception, name, false))
            .ToList();
    }

    /// <summary>H1 shape: ticks or unticks reception names of the Receptionist position (<c>invalid_permission</c> otherwise).</summary>
    public async Task<IReadOnlyList<PermissionDto>> SetAsync(SetPermissionsRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Permissions);
        if (request.Permissions.FirstOrDefault(p => request.Role != StaffRole.Reception || !PermissionNames.Reception.Contains(p.Name)) is { } wrong)
        {
            throw new DomainException("invalid_permission", $"'{wrong.Name}' cannot be set for {request.Role}.");
        }

        var receptionist = await db.Positions.AsNoTracking().Where(p => p.Code == PositionCodes.Receptionist).Select(p => (int?)p.Id).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("position_not_found", "The Receptionist position does not exist.");
        var current = await db.PositionPermissions.AsNoTracking().Where(p => p.PositionId == receptionist).Select(p => p.Name).ToListAsync(ct);
        var wanted = current.ToHashSet(StringComparer.Ordinal);
        foreach (var setting in request.Permissions)
        {
            if (setting.Allowed)
            {
                wanted.Add(setting.Name);
            }
            else
            {
                wanted.Remove(setting.Name);
            }
        }

        await SetPositionAsync(receptionist, new SetPositionPermissionsRequest(wanted.ToList()), byId, ct);
        return await ListAsync(ct);
    }

    /// <summary>The permission a station operation needs (null: none).</summary>
    public static string? ForOperation(string? kind) => kind switch
    {
        SyncOpKinds.CheckIn => PermissionNames.CheckIn,
        SyncOpKinds.MemberCreate => PermissionNames.MembersCreate,
        SyncOpKinds.MemberUpdate or SyncOpKinds.MemberPhoto => PermissionNames.MembersEdit,
        SyncOpKinds.MemberRenew => PermissionNames.MembersRenew,
        SyncOpKinds.MemberQr => PermissionNames.MembersQr,
        SyncOpKinds.MemberDelete or SyncOpKinds.MemberRestore => PermissionNames.MembersDelete,
        SyncOpKinds.TrainerLink or SyncOpKinds.TrainerUnlink or SyncOpKinds.TrainerService => PermissionNames.PrivateTrainers,
        SyncOpKinds.AttendancePunch => PermissionNames.StaffAttendance,
        SyncOpKinds.SaleCreate or SyncOpKinds.ShiftOpen => PermissionNames.CafeteriaSell,
        SyncOpKinds.StockIn or SyncOpKinds.StockAdjust => PermissionNames.CafeteriaStock,
        SyncOpKinds.ShiftClose => PermissionNames.CafeteriaShiftClose,
        _ => null,
    };

    /// <summary>The permission a station of a scope needs to sync (<c>app.reception</c> / <c>app.cafeteria</c>).</summary>
    public static string ForScope(string? scope) => scope switch
    {
        SyncScopeNames.Reception => PermissionNames.AppReception,
        SyncScopeNames.Cafeteria => PermissionNames.AppCafeteria,
        _ => throw new DomainException("invalid_scope", $"Unknown sync scope '{scope}'."),
    };

    /// <summary>The default sets of the seeded positions (a new database; the migration does the same for an existing one).</summary>
    public static IReadOnlyList<string> DefaultsFor(string? positionCode) => positionCode switch
    {
        PositionCodes.Receptionist => PermissionNames.ReceptionistDefaults,
        PositionCodes.Cashier => PermissionNames.CashierDefaults,
        _ => [],
    };

    private static HashSet<string> Validate(IReadOnlyList<string>? names)
    {
        ArgumentNullException.ThrowIfNull(names);
        if (names.FirstOrDefault(n => !PermissionNames.IsKnown(n)) is { } unknown)
        {
            throw new DomainException("invalid_permission", $"'{unknown}' is not a permission.");
        }

        return names.ToHashSet(StringComparer.Ordinal);
    }

    private static int Index(string name)
    {
        var index = PermissionCatalog.Names.ToList().IndexOf(name);
        return index < 0 ? int.MaxValue : index;
    }

    private static List<string> Ordered(IEnumerable<string> names) =>
        names.Distinct(StringComparer.Ordinal).OrderBy(Index).ThenBy(n => n, StringComparer.Ordinal).ToList();

    /// <summary>The audit detail: <c>before=a,b;after=a,c</c> (an override as <c>+name</c> or <c>-name</c>).</summary>
    private static string Change(IReadOnlyList<string> before, IReadOnlyList<string> after) =>
        "before=" + string.Join(",", before) + ";after=" + string.Join(",", after);

    private async Task<Dictionary<int, string>> StaffNamesAsync(IEnumerable<int> ids, CancellationToken ct)
    {
        var wanted = ids.Distinct().ToList();
        return wanted.Count == 0
            ? new Dictionary<int, string>()
            : await db.Staff.AsNoTracking().Where(s => wanted.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.FullName, ct);
    }
}
