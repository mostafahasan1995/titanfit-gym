using System.Globalization;
using Gym.Contracts;

namespace Gym.Client;

/// <summary>H2: permissions, the soft delete, the audit log.</summary>
public sealed partial class GymApiClient
{
    public Task<AccessDto> GetMyAccessAsync(CancellationToken ct = default) => GetAsync<AccessDto>("api/auth/access", ct);

    public Task<IReadOnlyList<PermissionInfo>> GetPermissionCatalogAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PermissionInfo>>("api/permissions/catalog", ct);

    public Task<IReadOnlyList<PositionPermissionsDto>> GetPositionPermissionsAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PositionPermissionsDto>>("api/permissions/positions", ct);

    public Task<PositionPermissionsDto> SetPositionPermissionsAsync(int positionId, SetPositionPermissionsRequest request, CancellationToken ct = default) =>
        SendAsync<PositionPermissionsDto>(HttpMethod.Put, FormattableString.Invariant($"api/permissions/positions/{positionId}"), request, ct);

    public Task<StaffPermissionsDto> GetStaffPermissionsAsync(int staffId, CancellationToken ct = default) =>
        GetAsync<StaffPermissionsDto>(FormattableString.Invariant($"api/permissions/staff/{staffId}"), ct);

    public Task<StaffPermissionsDto> SetStaffPermissionsAsync(int staffId, SetStaffPermissionsRequest request, CancellationToken ct = default) =>
        SendAsync<StaffPermissionsDto>(HttpMethod.Put, FormattableString.Invariant($"api/permissions/staff/{staffId}"), request, ct);

    public Task<PagedResult<MemberSummary>> SearchDeletedMembersAsync(string? query = null, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        GetAsync<PagedResult<MemberSummary>>("api/members" + Query(("q", query), ("page", page), ("pageSize", pageSize), ("deleted", true)), ct);

    public Task<MemberDto> DeleteMemberAsync(Guid id, string? note = null, CancellationToken ct = default) =>
        PostAsync<MemberDto>($"api/members/{id}/delete", new DeleteRequest(note), ct);

    public Task<MemberDto> RestoreMemberAsync(Guid id, CancellationToken ct = default) =>
        PostAsync<MemberDto>($"api/members/{id}/restore", null, ct);

    public Task<IReadOnlyList<StaffDto>> GetDeletedStaffAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<StaffDto>>("api/staff" + Query(("deleted", true)), ct);

    public Task<StaffDto> DeleteStaffAsync(int id, string? note = null, CancellationToken ct = default) =>
        PostAsync<StaffDto>(FormattableString.Invariant($"api/staff/{id}/delete"), new DeleteRequest(note), ct);

    public Task<StaffDto> RestoreStaffAsync(int id, CancellationToken ct = default) =>
        PostAsync<StaffDto>(FormattableString.Invariant($"api/staff/{id}/restore"), null, ct);

    public Task<IReadOnlyList<AuditEntryDto>> GetAuditLogAsync(
        DateTime? from = null, DateTime? to = null, string? entity = null, string? entityId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<AuditEntryDto>>(
            "api/audit-log" + Query(("from", from?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)), ("to", to?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)),
                ("entity", entity), ("entityId", entityId)),
            ct);
}
