namespace Gym.Station;

/// <summary>
/// H2 on a station: the login's permissions come from this PC's copy (also offline); a member delete or restore goes
/// through the outbox (also offline, Reception); the permission screens, the staff delete and the audit log need the server.
/// </summary>
public sealed partial class LocalFirstGymApi
{
    public Task<AccessDto> GetMyAccessAsync(CancellationToken ct = default) => LocalAccessAsync(Me.Id, ct);

    public Task<IReadOnlyList<PermissionInfo>> GetPermissionCatalogAsync(CancellationToken ct = default) =>
        Task.FromResult(PermissionCatalog.All);

    public Task<IReadOnlyList<PositionPermissionsDto>> GetPositionPermissionsAsync(CancellationToken ct = default) =>
        engine.OnlineAsync(remote.GetPositionPermissionsAsync, ct);

    public Task<PositionPermissionsDto> SetPositionPermissionsAsync(int positionId, SetPositionPermissionsRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.SetPositionPermissionsAsync(positionId, request, c), ct);

    public Task<StaffPermissionsDto> GetStaffPermissionsAsync(int staffId, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetStaffPermissionsAsync(staffId, c), ct);

    public Task<StaffPermissionsDto> SetStaffPermissionsAsync(int staffId, SetStaffPermissionsRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.SetStaffPermissionsAsync(staffId, request, c), ct);

    public Task<PagedResult<MemberSummary>> SearchDeletedMembersAsync(string? query = null, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        ReadAsync((db, clock) => Members(db, clock).SearchAsync(query, null, null, page, pageSize, ct, deleted: true), ct);

    /// <summary>Deleted on this PC at once (also offline) and sent to the server (<c>members.delete</c>).</summary>
    public async Task<MemberDto> DeleteMemberAsync(Guid id, string? note = null, CancellationToken ct = default)
    {
        var result = await WriteAsync(SyncOpKinds.MemberDelete, new MemberDeleteOp(id, note), await NameOfAsync(id, ct), ct: ct);
        Announce(result, () => live?.PublishMemberChanged(id, MemberChangeKind.Deleted));
        return await GetMemberAsync(id, ct);
    }

    /// <summary>Restored on this PC at once (also offline) and sent to the server (<c>members.delete</c>).</summary>
    public async Task<MemberDto> RestoreMemberAsync(Guid id, CancellationToken ct = default)
    {
        var result = await WriteAsync(SyncOpKinds.MemberRestore, new MemberRestoreOp(id), await NameOfAsync(id, ct), ct: ct);
        Announce(result, () => live?.PublishMemberChanged(id, MemberChangeKind.Restored));
        return await GetMemberAsync(id, ct);
    }

    public Task<IReadOnlyList<StaffDto>> GetDeletedStaffAsync(CancellationToken ct = default) => engine.OnlineAsync(remote.GetDeletedStaffAsync, ct);

    public Task<StaffDto> DeleteStaffAsync(int id, string? note = null, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.DeleteStaffAsync(id, note, c), ct);

    public Task<StaffDto> RestoreStaffAsync(int id, CancellationToken ct = default) => OnlineThenSync(c => remote.RestoreStaffAsync(id, c), ct);

    public Task<IReadOnlyList<AuditEntryDto>> GetAuditLogAsync(
        DateTime? from = null, DateTime? to = null, string? entity = null, string? entityId = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetAuditLogAsync(from, to, entity, entityId, c), ct);
}
