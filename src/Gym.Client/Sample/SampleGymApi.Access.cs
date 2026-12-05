using System.Net;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client.Sample;

/// <summary>
/// H2 in the sample (docs/PLAN.md "Dynamic staff, lists and network (H2)"): permissions per position (the Receptionist and
/// the Cashier as migrated, a Supervisor with some Admin pages), overrides (the cashier Hiba may count stock, the
/// receptionist Rana may not delete members… she never could; Rana may delete members, Sara may not), a deleted member and a
/// deleted staff member with their audit entries. The rules are the server's (<see cref="PermissionRules.Effective"/>).
/// </summary>
public sealed partial class SampleGymApi
{
    private readonly Dictionary<int, HashSet<string>> positionPermissions = [];
    private readonly Dictionary<int, List<PermissionOverrideDto>> staffOverrides = [];
    private readonly List<AuditEntryDto> audit = [];

    /// <summary>The login's effective permissions (the role Admin has everything).</summary>
    public AccessDto AccessFor(StaffDto user)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!user.IsActive || user.Deleted is not null)
        {
            return AccessDto.None;
        }

        var positionId = user.PositionId ?? employees.GetValueOrDefault(user.Id)?.PositionId;
        IEnumerable<string> names = positionId is { } id && positionPermissions.TryGetValue(id, out var set) ? set : [];
        return PermissionRules.Effective(user.Role, names, staffOverrides.GetValueOrDefault(user.Id) ?? []);
    }

    public Task<AccessDto> GetMyAccessAsync(CancellationToken ct = default) =>
        Task.FromResult(AccessFor(current ?? throw new GymApiException(HttpStatusCode.Unauthorized, null, "Not logged in.")));

    public Task<IReadOnlyList<PermissionInfo>> GetPermissionCatalogAsync(CancellationToken ct = default) => Task.FromResult(PermissionCatalog.All);

    public Task<IReadOnlyList<PositionPermissionsDto>> GetPositionPermissionsAsync(CancellationToken ct = default) =>
        ListOf(positions.OrderBy(p => p.SortOrder).ThenBy(p => p.Id).Select(PositionPermissions));

    public Task<PositionPermissionsDto> SetPositionPermissionsAsync(int positionId, SetPositionPermissionsRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var position = Position(positionId);
        if (position.Code == PositionCodes.Administrator)
        {
            throw Bad("administrator_has_all", "The Administrator position always has every permission.");
        }

        if (request.Permissions.FirstOrDefault(n => !PermissionNames.IsKnown(n)) is { } unknown)
        {
            throw Bad("invalid_permission", $"'{unknown}' is not a permission.");
        }

        positionPermissions[positionId] = request.Permissions.ToHashSet(StringComparer.Ordinal);
        AddAudit("permissions.position", "position", positionId.ToString(System.Globalization.CultureInfo.InvariantCulture), null, string.Join(",", request.Permissions));
        Live.PublishPermissionsChanged(new PermissionsChangedEvent(positionId));
        return Task.FromResult(PositionPermissions(position));
    }

    public Task<StaffPermissionsDto> GetStaffPermissionsAsync(int staffId, CancellationToken ct = default) =>
        Task.FromResult(StaffPermissions(Staff(staffId)));

    public Task<StaffPermissionsDto> SetStaffPermissionsAsync(int staffId, SetStaffPermissionsRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var person = Staff(staffId);
        if (request.Overrides.FirstOrDefault(o => !PermissionNames.IsKnown(o.Name)) is { } unknown)
        {
            throw Bad("invalid_permission", $"'{unknown.Name}' is not a permission.");
        }

        if (request.Overrides.GroupBy(o => o.Name).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw Bad("invalid_permission", $"'{twice.Key}' is given twice.");
        }

        staffOverrides[staffId] = request.Overrides.Select(o => o with { SetBy = Me.FullName, SetAt = DateTime.UtcNow }).ToList();
        AddAudit("permissions.staff", "staff", staffId.ToString(System.Globalization.CultureInfo.InvariantCulture), null,
            string.Join(",", request.Overrides.Select(o => (o.Granted ? "+" : "-") + o.Name)));
        Live.PublishPermissionsChanged(new PermissionsChangedEvent(StaffId: staffId));
        return Task.FromResult(StaffPermissions(person));
    }

    // H1 compatibility: the Receptionist position's reception names.

    public Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken ct = default)
    {
        var receptionist = positions.First(p => p.Code == PositionCodes.Receptionist).Id;
        var set = positionPermissions.GetValueOrDefault(receptionist) ?? [];
        return ListOf(PermissionNames.Reception.Select(name => new PermissionDto(StaffRole.Reception, name, set.Contains(name))));
    }

    public Task<IReadOnlyList<PermissionDto>> SetPermissionsAsync(SetPermissionsRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Permissions.FirstOrDefault(p => request.Role != StaffRole.Reception || !PermissionNames.Reception.Contains(p.Name)) is { } wrong)
        {
            throw Bad("invalid_permission", $"'{wrong.Name}' cannot be set for {request.Role}.");
        }

        var receptionist = positions.First(p => p.Code == PositionCodes.Receptionist).Id;
        var set = positionPermissions.TryGetValue(receptionist, out var existing) ? existing : positionPermissions[receptionist] = [];
        foreach (var setting in request.Permissions)
        {
            if (setting.Allowed)
            {
                set.Add(setting.Name);
            }
            else
            {
                set.Remove(setting.Name);
            }
        }

        Live.PublishPermissionsChanged(new PermissionsChangedEvent(receptionist));
        return GetPermissionsAsync(ct);
    }

    // Soft delete

    public Task<PagedResult<MemberSummary>> SearchDeletedMembersAsync(string? query = null, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var list = members
            .Where(m => m.Deleted is not null && (string.IsNullOrWhiteSpace(query) || Matches(m, query)))
            .OrderByDescending(m => m.MemberNo)
            .ToList();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);
        return Task.FromResult(new PagedResult<MemberSummary>(list.Skip((page - 1) * pageSize).Take(pageSize).Select(ToSummary).ToList(), list.Count, page, pageSize));
    }

    public Task<MemberDto> DeleteMemberAsync(Guid id, string? note = null, CancellationToken ct = default)
    {
        var row = Member(id);
        if (row.Deleted is null)
        {
            row.Deleted = new DeletedInfoDto(DateTime.UtcNow, Me.Id, Me.FullName, string.IsNullOrWhiteSpace(note) ? null : note.Trim());
            AddAudit("member.delete", "member", id.ToString(), note, null);
            Live.PublishMemberChanged(new MemberChangedEvent(id, MemberChangeKind.Deleted));
        }

        return Task.FromResult(ToDto(row));
    }

    public Task<MemberDto> RestoreMemberAsync(Guid id, CancellationToken ct = default)
    {
        var row = Member(id);
        if (row.Deleted is not null)
        {
            row.Deleted = null;
            AddAudit("member.restore", "member", id.ToString(), null, null);
            Live.PublishMemberChanged(new MemberChangedEvent(id, MemberChangeKind.Restored));
        }

        return Task.FromResult(ToDto(row));
    }

    public Task<IReadOnlyList<StaffDto>> GetDeletedStaffAsync(CancellationToken ct = default) =>
        ListOf(staff.Where(s => s.Deleted is not null).OrderBy(s => s.FullName, StringComparer.Ordinal));

    public Task<StaffDto> DeleteStaffAsync(int id, string? note = null, CancellationToken ct = default)
    {
        var person = Staff(id);
        if (person.Deleted is null)
        {
            if (person.Role == StaffRole.Admin && person.IsActive && staff.Count(s => s.Role == StaffRole.Admin && s.IsActive && s.Deleted is null) <= 1)
            {
                throw new GymApiException(HttpStatusCode.Conflict, "last_admin", "This is the last admin login. Create another admin first.");
            }

            person = person with
            {
                IsActive = false,
                Deleted = new DeletedInfoDto(DateTime.UtcNow, Me.Id, Me.FullName, string.IsNullOrWhiteSpace(note) ? null : note.Trim()),
            };
            staff[staff.FindIndex(s => s.Id == id)] = person;
            if (employees.TryGetValue(id, out var e))
            {
                e.EndedOn ??= Today;
            }

            AddAudit("staff.delete", "staff", id.ToString(System.Globalization.CultureInfo.InvariantCulture), note, null);
        }

        return Task.FromResult(person);
    }

    public Task<StaffDto> RestoreStaffAsync(int id, CancellationToken ct = default)
    {
        var person = Staff(id);
        if (person.Deleted is not null)
        {
            person = person with { Deleted = null };
            staff[staff.FindIndex(s => s.Id == id)] = person;
            AddAudit("staff.restore", "staff", id.ToString(System.Globalization.CultureInfo.InvariantCulture), null, null);
        }

        return Task.FromResult(person);
    }

    public Task<IReadOnlyList<AuditEntryDto>> GetAuditLogAsync(
        DateTime? from = null, DateTime? to = null, string? entity = null, string? entityId = null, CancellationToken ct = default) =>
        ListOf(audit
            .Where(a => (from is null || a.At >= from) && (to is null || a.At <= to)
                        && (string.IsNullOrEmpty(entity) || a.Entity == entity) && (string.IsNullOrEmpty(entityId) || a.EntityId == entityId))
            .OrderByDescending(a => a.At).ThenByDescending(a => a.Id));

    /// <summary>
    /// The sets as the H2 migration leaves them (Receptionist, Cashier), a Supervisor who may open the Admin app for the
    /// dashboard, reports, the weekly report and staff attendance, a cashier allowed to count stock, a receptionist who may
    /// delete members; a deleted member (with the note) and a deleted staff member.
    /// </summary>
    private void SeedAccess()
    {
        foreach (var position in positions)
        {
            positionPermissions[position.Id] = position.Code switch
            {
                PositionCodes.Receptionist => [.. PermissionNames.ReceptionistDefaults],
                PositionCodes.Cashier => [.. PermissionNames.CashierDefaults],
                PositionCodes.Supervisor =>
                [
                    PermissionNames.AppAdmin, PermissionNames.Dashboard, PermissionNames.Reports, PermissionNames.ReportsWeekly,
                    PermissionNames.Attendance, PermissionNames.Schedule, PermissionNames.Leave,
                ],
                _ => [],
            };
        }

        var admin = staff[0];
        staffOverrides[5] = [new(PermissionNames.CafeteriaStockCount, true, admin.FullName, At(Today.AddDays(-7), 10, 0))];
        staffOverrides[3] = [new(PermissionNames.MembersDelete, true, admin.FullName, At(Today.AddDays(-7), 10, 5))];

        // A member deleted last week (a duplicate registration; hidden from the searches, shown by the Deleted filter), and a
        // staff member added by mistake and deleted (not in the HR lists).
        var deletedAt = At(Today.AddDays(-6), 18, 20);
        var duplicate = new MemberRow
        {
            Id = new Guid(99, 0x7f17, 0x4e3a, [0x9b, 0x1c, 0, 0, 0, 0, 0, 99]),
            MemberNo = members.Max(m => m.MemberNo) + 1,
            Type = MemberType.Regular,
            FirstName = "يزن",
            FatherName = "عمر",
            LastName = "الحلبي",
            Phone = "0933111222",
            QrCode = "TF1-SAMPLE" + 99.ToString("D14", System.Globalization.CultureInfo.InvariantCulture),
            CreatedAt = At(Today.AddDays(-7), 17, 40),
            Deleted = new DeletedInfoDto(deletedAt, staff[1].Id, staff[1].FullName, "سجل مكرر"),
        };
        members.Add(duplicate);
        audit.Add(new AuditEntryDto(NextId(), deletedAt, staff[1].Id, staff[1].FullName, "member.delete", "member", duplicate.Id.ToString(), "Reception 1", "سجل مكرر", null));

        var staffDeletedAt = At(Today.AddDays(-20), 12, 0);
        staff.Add(new StaffDto(
            18, "حسان مراد", "0944000018", StaffType.Other, false, null, null, false, At(Today.AddDays(-25), 9, 0), null, null,
            new DeletedInfoDto(staffDeletedAt, admin.Id, admin.FullName, "أضيف بالخطأ")));
        audit.Add(new AuditEntryDto(NextId(), staffDeletedAt, admin.Id, admin.FullName, "staff.delete", "staff", "18", null, "أضيف بالخطأ", null));

        audit.Add(new AuditEntryDto(
            NextId(), At(Today.AddDays(-7), 10, 0), admin.Id, admin.FullName, "permissions.staff", "staff", "5", null, null, "+" + PermissionNames.CafeteriaStockCount));
    }

    private PositionPermissionsDto PositionPermissions(PositionRow position)
    {
        var isAdministrator = position.Code == PositionCodes.Administrator;
        var set = positionPermissions.GetValueOrDefault(position.Id) ?? [];
        return new PositionPermissionsDto(
            position.Id, position.Code, position.NameEn, position.NameAr, isAdministrator,
            isAdministrator ? PermissionCatalog.Names : PermissionCatalog.Names.Where(set.Contains).ToList(),
            staff.Count(s => s.Deleted is null && (s.PositionId ?? employees.GetValueOrDefault(s.Id)?.PositionId) == position.Id));
    }

    private StaffPermissionsDto StaffPermissions(StaffDto person)
    {
        var position = PositionOrNull(person.PositionId ?? employees.GetValueOrDefault(person.Id)?.PositionId);
        var names = position is null ? []
            : position.Code == PositionCodes.Administrator ? PermissionCatalog.Names
            : PermissionCatalog.Names.Where((positionPermissions.GetValueOrDefault(position.Id) ?? []).Contains).ToList();
        var overrides = staffOverrides.GetValueOrDefault(person.Id) ?? [];
        return new StaffPermissionsDto(person.Id, person.FullName, position?.Id, position?.NameEn, position?.NameAr, person.Role, names, overrides, AccessFor(person));
    }

    private void AddAudit(string action, string entity, string entityId, string? note, string? detail) =>
        audit.Add(new AuditEntryDto(NextId(), DateTime.UtcNow, current?.Id, current?.FullName, action, entity, entityId, null, note, detail));
}
