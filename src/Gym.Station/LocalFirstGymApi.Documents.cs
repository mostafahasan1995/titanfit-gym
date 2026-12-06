namespace Gym.Station;

/// <summary>
/// H3 documents on a station (docs/PLAN.md "Documents and contracts (H3)"). A Reception PC keeps a copy of the templates,
/// their versions and the acceptances: it reads, prints and exports them from its copy (also offline; without the pay,
/// which never comes to a station) and records an acceptance through the outbox (also offline), with the version it
/// showed. A Cafeteria PC asks the server. Editing the templates and the staff contracts need the server.
/// </summary>
public sealed partial class LocalFirstGymApi
{
    public Task<IReadOnlyList<DocumentTemplateDto>> GetDocumentTemplatesAsync(CancellationToken ct = default) =>
        DocumentsAsync((db, clock) => new DocumentService(db, clock).ListAsync(ct), c => remote.GetDocumentTemplatesAsync(c), ct);

    public Task<DocumentTemplateDetailDto> GetDocumentTemplateAsync(int id, int? versionId = null, CancellationToken ct = default) =>
        DocumentsAsync((db, clock) => new DocumentService(db, clock).GetAsync(id, versionId, ct), c => remote.GetDocumentTemplateAsync(id, versionId, c), ct);

    public Task<DocumentTemplateDetailDto> SaveDocumentTemplateAsync(int id, SaveDocumentTemplateRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.SaveDocumentTemplateAsync(id, request, c), ct);

    public Task<DocumentTemplateDetailDto> RestoreDefaultDocumentTemplateAsync(int id, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.RestoreDefaultDocumentTemplateAsync(id, c), ct);

    public Task<IReadOnlyList<DocumentVersionDto>> GetDocumentVersionsAsync(int templateId, CancellationToken ct = default) =>
        DocumentsAsync((db, clock) => new DocumentService(db, clock).VersionsAsync(templateId, ct), c => remote.GetDocumentVersionsAsync(templateId, c), ct);

    public Task<DocumentVersionDetailDto> GetDocumentVersionAsync(int versionId, CancellationToken ct = default) =>
        DocumentsAsync((db, clock) => new DocumentService(db, clock).VersionAsync(versionId, ct), c => remote.GetDocumentVersionAsync(versionId, c), ct);

    public Task<IReadOnlyList<PlaceholderInfo>> GetDocumentPlaceholdersAsync(CancellationToken ct = default) => Task.FromResult(DocumentPlaceholders.All);

    /// <summary>From this PC's copy of the settings (both station kinds keep it).</summary>
    public Task<DocumentSettingsDto> GetDocumentSettingsAsync(CancellationToken ct = default) =>
        ReadAsync((db, clock) => new DocumentService(db, clock).GetSettingsAsync(ct), ct);

    public Task<DocumentSettingsDto> UpdateDocumentSettingsAsync(DocumentSettingsDto settings, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UpdateDocumentSettingsAsync(settings, c), ct);

    public Task<DocumentPrintDto> PrintDocumentAsync(int templateId, DocumentPrintOptions? options = null, CancellationToken ct = default) =>
        DocumentsAsync(
            (db, clock) => new DocumentService(db, clock).PrintAsync(templateId, options, includePay: false, ct), c => remote.PrintDocumentAsync(templateId, options, c), ct);

    public async Task<byte[]> ExportDocumentAsync(int templateId, DocumentExportFormat format, DocumentPrintOptions? options = null, CancellationToken ct = default) =>
        store.Scope == ModelScope.Reception
            ? DocumentRender.Export(await PrintDocumentAsync(templateId, options, ct), format)
            : await engine.OnlineAsync(c => remote.ExportDocumentAsync(templateId, format, options, c), ct);

    /// <summary>
    /// A Reception PC records it at once on its copy (also offline) with its own id and the version it showed, and sends it
    /// through the outbox; the server keeps that version (what the person saw). A Cafeteria PC needs the server.
    /// </summary>
    public async Task<DocumentAcceptanceDto> RecordAcceptanceAsync(AcceptDocumentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (store.Scope != ModelScope.Reception)
        {
            return await engine.OnlineAsync(c => remote.RecordAcceptanceAsync(request, c), ct);
        }

        var id = request.Id ?? Guid.CreateVersion7();
        var versionId = request.VersionId ?? await ReadAsync((db, clock) => new DocumentService(db, clock).CurrentVersionIdAsync(request.TemplateId, ct), ct);
        var op = request with { Id = id, VersionId = versionId, Station = string.IsNullOrWhiteSpace(request.Station) ? StationName : request.Station };
        var summary = request.MemberId is { } memberId ? await NameOfAsync(memberId, ct) : null;
        await WriteAsync(SyncOpKinds.DocumentAccept, op, summary, ct: ct);
        return await ReadAsync((db, clock) => new DocumentService(db, clock).AcceptanceAsync(id, ct), ct);
    }

    public Task<IReadOnlyList<DocumentAcceptanceDto>> GetAcceptancesAsync(Guid? memberId = null, int? staffId = null, int? templateId = null, CancellationToken ct = default) =>
        DocumentsAsync(
            (db, clock) => new DocumentService(db, clock).AcceptancesAsync(memberId, staffId, templateId, ct), c => remote.GetAcceptancesAsync(memberId, staffId, templateId, c), ct);

    public Task<IReadOnlyList<AcceptanceStatusDto>> GetAcceptanceStatusAsync(Guid? memberId = null, int? staffId = null, CancellationToken ct = default) =>
        DocumentsAsync(
            (db, clock) => new DocumentService(db, clock).AcceptanceStatusAsync(memberId, staffId, ct), c => remote.GetAcceptanceStatusAsync(memberId, staffId, c), ct);

    /// <summary>The image of an acceptance not sent yet comes from this PC; a synced one from the server (stations keep no signature images).</summary>
    public async Task<byte[]?> GetAcceptanceSignatureAsync(Guid id, CancellationToken ct = default)
    {
        if (store.Scope == ModelScope.Reception)
        {
            var local = await ReadAsync(
                db => db.DocumentAcceptances.AsNoTracking().Where(a => a.Id == id).Select(a => new { a.HasSignature, a.Signature }).FirstOrDefaultAsync(ct), ct);
            if (local is { HasSignature: false })
            {
                return null;
            }

            if (local?.Signature is { Length: > 0 } image)
            {
                return image;
            }
        }

        return await engine.OnlineAsync(c => remote.GetAcceptanceSignatureAsync(id, c), ct);
    }

    // Staff contracts (Admin, online)

    public Task<IReadOnlyList<StaffContractDto>> GetStaffContractsAsync(int? staffId = null, ContractStatus? status = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetStaffContractsAsync(staffId, status, c), ct);

    public Task<StaffContractDetailDto> GetStaffContractAsync(int id, CancellationToken ct = default) => engine.OnlineAsync(c => remote.GetStaffContractAsync(id, c), ct);

    public Task<StaffContractDetailDto> CreateStaffContractAsync(CreateStaffContractRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CreateStaffContractAsync(request, c), ct);

    public Task<StaffContractDetailDto> UpdateStaffContractAsync(int id, UpdateStaffContractRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.UpdateStaffContractAsync(id, request, c), ct);

    public Task<StaffContractDetailDto> ReloadStaffContractTextAsync(int id, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.ReloadStaffContractTextAsync(id, c), ct);

    public Task<StaffContractDetailDto> SignStaffContractAsync(int id, SignStaffContractRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.SignStaffContractAsync(id, request, c), ct);

    public Task<StaffContractDetailDto> RenewStaffContractAsync(int id, RenewStaffContractRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.RenewStaffContractAsync(id, request, c), ct);

    public Task<StaffContractDetailDto> TerminateStaffContractAsync(int id, TerminateStaffContractRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.TerminateStaffContractAsync(id, request, c), ct);

    public Task DeleteStaffContractAsync(int id, CancellationToken ct = default) =>
        engine.OnlineAsync(async c =>
        {
            await remote.DeleteStaffContractAsync(id, c);
            return true;
        }, ct);

    public Task<byte[]?> GetContractSignatureAsync(int id, ContractSigner signer, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetContractSignatureAsync(id, signer, c), ct);

    public Task<IReadOnlyList<ContractReminderDto>> GetContractRemindersAsync(CancellationToken ct = default) =>
        engine.OnlineAsync(remote.GetContractRemindersAsync, ct);

    public Task<DocumentPrintDto> PrintStaffContractAsync(int id, DocumentLanguage? language = null, bool logo = true, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.PrintStaffContractAsync(id, language, logo, c), ct);

    public Task<byte[]> ExportStaffContractAsync(int id, DocumentExportFormat format, DocumentLanguage? language = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.ExportStaffContractAsync(id, format, language, c), ct);

    /// <summary>A Reception PC reads its copy (also offline); a Cafeteria PC (no copy of the documents) asks the server.</summary>
    private Task<T> DocumentsAsync<T>(Func<GymDbContext, GymClock, Task<T>> local, Func<CancellationToken, Task<T>> online, CancellationToken ct) =>
        store.Scope == ModelScope.Reception ? ReadAsync(local, ct) : engine.OnlineAsync(online, ct);
}
