using Gym.Contracts;

namespace Gym.Client;

/// <summary>
/// H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)"): permissions per position and per staff member, the soft
/// delete of members and staff, the audit log.
/// </summary>
public partial interface IGymApi
{
    // Permissions

    /// <summary>The login's effective permissions now (any login; a station computes them from its copy, also offline).</summary>
    Task<AccessDto> GetMyAccessAsync(CancellationToken ct = default);

    /// <summary>Every permission with its app, group and EN / AR label (any login).</summary>
    Task<IReadOnlyList<PermissionInfo>> GetPermissionCatalogAsync(CancellationToken ct = default);

    /// <summary>Each position's set (the Administrator's is everything, read only) (<c>permissions</c>).</summary>
    Task<IReadOnlyList<PositionPermissionsDto>> GetPositionPermissionsAsync(CancellationToken ct = default);

    /// <summary>Replaces a position's set (<c>permissions</c>; the Administrator: <c>administrator_has_all</c>).</summary>
    Task<PositionPermissionsDto> SetPositionPermissionsAsync(int positionId, SetPositionPermissionsRequest request, CancellationToken ct = default);

    /// <summary>A staff member's position set, overrides and effective permissions (<c>permissions</c>).</summary>
    Task<StaffPermissionsDto> GetStaffPermissionsAsync(int staffId, CancellationToken ct = default);

    /// <summary>Replaces a staff member's overrides (<c>permissions</c>).</summary>
    Task<StaffPermissionsDto> SetStaffPermissionsAsync(int staffId, SetStaffPermissionsRequest request, CancellationToken ct = default);

    // Soft delete

    /// <summary>The deleted members (search like <see cref="SearchMembersAsync"/>), newest number first.</summary>
    Task<PagedResult<MemberSummary>> SearchDeletedMembersAsync(string? query = null, int page = 1, int pageSize = 20, CancellationToken ct = default);

    /// <summary>Deletes a member (soft; <c>members.delete</c>; works offline on a Reception PC). Returns him as he is now.</summary>
    Task<MemberDto> DeleteMemberAsync(Guid id, string? note = null, CancellationToken ct = default);

    /// <summary>Restores a deleted member (<c>members.delete</c>; works offline on a Reception PC).</summary>
    Task<MemberDto> RestoreMemberAsync(Guid id, CancellationToken ct = default);

    /// <summary>The deleted staff, with who deleted them and the note (<c>app.admin</c> or <c>staff</c>).</summary>
    Task<IReadOnlyList<StaffDto>> GetDeletedStaffAsync(CancellationToken ct = default);

    /// <summary>Deletes a staff member (soft: inactive, last day, login revoked; <c>staff.delete</c>; the last admin: <c>last_admin</c>).</summary>
    Task<StaffDto> DeleteStaffAsync(int id, string? note = null, CancellationToken ct = default);

    /// <summary>Restores a deleted staff member (still inactive) (<c>staff.delete</c>).</summary>
    Task<StaffDto> RestoreStaffAsync(int id, CancellationToken ct = default);

    /// <summary>The audit log (deletes, restores, permission changes), newest first, at most 1000 (UTC times).</summary>
    Task<IReadOnlyList<AuditEntryDto>> GetAuditLogAsync(
        DateTime? from = null, DateTime? to = null, string? entity = null, string? entityId = null, CancellationToken ct = default);
}
