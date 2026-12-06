using System.Net;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client.Sample;

/// <summary>
/// H3 documents and contracts in the sample (docs/PLAN.md "Documents and contracts (H3)"): the four templates with a
/// version history (the company policy edited once, the member terms edited and then restored to the default), the gym's
/// document details, contracts in every state (draft with an extra clause and an own value, signed and starting later,
/// active, expiring with a draft renewal, expired, renewed with its active renewal, terminated), signatures on the screen
/// and on paper, and acceptances (members of the current and of an older terms version, staff acknowledgements). The
/// server's rules (ContractRules, DocumentText, DocumentPlaceholders, DocumentRender).
/// </summary>
public sealed partial class SampleGymApi
{
    private readonly List<TemplateRow> documentTemplates = [];
    private readonly List<VersionRow> documentVersions = [];
    private readonly List<AcceptanceRow> documentAcceptances = [];
    private readonly List<ContractRow> contracts = [];
    private DocumentSettingsDto documentSettings = new(
        GymSettings.DefaultGymName, "نادي تايتن فت الرياضي", "دمشق – المزة، أوتوستراد المزة", "011 611 2233", "خالد الأحمد", "12345", ContractRules.DefaultNoticeDays);

    private int NoticeDays => documentSettings.ContractNoticeDays ?? ContractRules.DefaultNoticeDays;

    // Templates

    public Task<IReadOnlyList<DocumentTemplateDto>> GetDocumentTemplatesAsync(CancellationToken ct = default) =>
        ListOf(documentTemplates.OrderBy(t => t.SortOrder).ThenBy(t => t.Id).Select(TemplateDto));

    public Task<DocumentTemplateDetailDto> GetDocumentTemplateAsync(int id, int? versionId = null, CancellationToken ct = default)
    {
        var template = Template(id);
        var version = versionId is { } wanted
            ? documentVersions.FirstOrDefault(v => v.Id == wanted && v.TemplateId == id) ?? throw NotFound("document_version_not_found", "No such version.")
            : CurrentVersion(id);
        return Task.FromResult(TemplateDetail(template, version));
    }

    public Task<DocumentTemplateDetailDto> SaveDocumentTemplateAsync(int id, SaveDocumentTemplateRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var template = Template(id);
        if (string.IsNullOrWhiteSpace(request.NameEn) || string.IsNullOrWhiteSpace(request.NameAr))
        {
            throw Bad("validation", "Both names are required.");
        }

        var ar = Clean(request.SectionsAr);
        var en = Clean(request.SectionsEn);
        template.NameEn = request.NameEn.Trim();
        template.NameAr = request.NameAr.Trim();
        template.IsActive = request.IsActive;
        AddVersion(template.Id, ar, en, false, string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(), current?.FullName ?? "Admin", DateTime.UtcNow);
        return Task.FromResult(TemplateDetail(template, CurrentVersion(id)));
    }

    public Task<DocumentTemplateDetailDto> RestoreDefaultDocumentTemplateAsync(int id, CancellationToken ct = default)
    {
        var template = Template(id);
        var builtIn = DocumentDefaults.For(template.Code) ?? throw Bad("no_default_text", "This template has no built-in text.");
        template.NameEn = builtIn.NameEn;
        template.NameAr = builtIn.NameAr;
        AddVersion(template.Id, Clean(builtIn.SectionsAr), Clean(builtIn.SectionsEn), true, null, current?.FullName ?? "Admin", DateTime.UtcNow);
        return Task.FromResult(TemplateDetail(template, CurrentVersion(id)));
    }

    public Task<IReadOnlyList<DocumentVersionDto>> GetDocumentVersionsAsync(int templateId, CancellationToken ct = default)
    {
        _ = Template(templateId);
        var currentId = CurrentVersion(templateId).Id;
        return ListOf(documentVersions.Where(v => v.TemplateId == templateId).OrderByDescending(v => v.Number).Select(v => VersionDto(v, currentId)));
    }

    public Task<DocumentVersionDetailDto> GetDocumentVersionAsync(int versionId, CancellationToken ct = default)
    {
        var version = documentVersions.FirstOrDefault(v => v.Id == versionId) ?? throw NotFound("document_version_not_found", "No such version.");
        return Task.FromResult(new DocumentVersionDetailDto(VersionDto(version, CurrentVersion(version.TemplateId).Id), version.Ar, version.En));
    }

    public Task<IReadOnlyList<PlaceholderInfo>> GetDocumentPlaceholdersAsync(CancellationToken ct = default) => Task.FromResult(DocumentPlaceholders.All);

    public Task<DocumentSettingsDto> GetDocumentSettingsAsync(CancellationToken ct = default) =>
        Task.FromResult(documentSettings with { GymName = settings.GymName ?? GymSettings.DefaultGymName });

    public Task<DocumentSettingsDto> UpdateDocumentSettingsAsync(DocumentSettingsDto request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ContractNoticeDays is < 0 or > ContractRules.MaxNoticeDays)
        {
            throw Bad("invalid_setting", $"The contract notice is 0 to {ContractRules.MaxNoticeDays} days.");
        }

        if (request.GymName is { } name)
        {
            settings = settings with { GymName = string.IsNullOrWhiteSpace(name) ? throw Bad("invalid_setting", "The gym name is required.") : name.Trim() };
        }

        documentSettings = new DocumentSettingsDto(
            settings.GymName,
            Keep(request.LegalName, documentSettings.LegalName),
            Keep(request.Address, documentSettings.Address),
            Keep(request.Phone, documentSettings.Phone),
            Keep(request.ManagerName, documentSettings.ManagerName),
            Keep(request.RegistrationNo, documentSettings.RegistrationNo),
            request.ContractNoticeDays ?? documentSettings.ContractNoticeDays);
        return GetDocumentSettingsAsync(ct);

        static string? Keep(string? value, string? old) => value is null ? old : value.Trim().Length == 0 ? null : value.Trim();
    }

    public Task<DocumentPrintDto> PrintDocumentAsync(int templateId, DocumentPrintOptions? options = null, CancellationToken ct = default) =>
        Task.FromResult(PrintTemplate(templateId, options ?? new DocumentPrintOptions()));

    public Task<byte[]> ExportDocumentAsync(int templateId, DocumentExportFormat format, DocumentPrintOptions? options = null, CancellationToken ct = default) =>
        Task.FromResult(DocumentRender.Export(PrintTemplate(templateId, options ?? new DocumentPrintOptions()), format));

    // Acceptances

    public Task<DocumentAcceptanceDto> RecordAcceptanceAsync(AcceptDocumentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = request.Id ?? Guid.CreateVersion7();
        if (documentAcceptances.FirstOrDefault(a => a.Id == id) is { } known)
        {
            return Task.FromResult(AcceptanceDto(known));
        }

        if ((request.MemberId is null) == (request.StaffId is null))
        {
            throw Bad("validation", "Give a member or a staff member.");
        }

        var template = Template(request.TemplateId);
        var versionId = request.VersionId ?? CurrentVersion(template.Id).Id;
        if (!documentVersions.Any(v => v.Id == versionId && v.TemplateId == template.Id))
        {
            throw Bad("invalid_version", "That version is not a version of this template.");
        }

        if (request.MemberId is { } memberId && members.All(m => m.Id != memberId))
        {
            throw NotFound("member_not_found", "No such member.");
        }

        if (request.StaffId is { } staffId)
        {
            _ = Staff(staffId);
        }

        var signature = request.Signature is { Length: > 0 } png ? png : null;
        CheckSignature(signature);
        var row = new AcceptanceRow(
            id, template.Id, versionId, request.MemberId, request.StaffId, request.Language, request.Context, DateTime.UtcNow,
            request.Station ?? "Sample", current?.FullName ?? "Admin", signature, string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim());
        documentAcceptances.Add(row);
        return Task.FromResult(AcceptanceDto(row));
    }

    public Task<IReadOnlyList<DocumentAcceptanceDto>> GetAcceptancesAsync(Guid? memberId = null, int? staffId = null, int? templateId = null, CancellationToken ct = default) =>
        ListOf(documentAcceptances
            .Where(a => (memberId is null || a.MemberId == memberId) && (staffId is null || a.StaffId == staffId) && (templateId is null || a.TemplateId == templateId))
            .OrderByDescending(a => a.AcceptedAt)
            .Select(AcceptanceDto));

    public async Task<IReadOnlyList<AcceptanceStatusDto>> GetAcceptanceStatusAsync(Guid? memberId = null, int? staffId = null, CancellationToken ct = default)
    {
        if ((memberId is null) == (staffId is null))
        {
            throw Bad("validation", "Give a member or a staff member.");
        }

        var audience = memberId is not null ? DocumentAudience.Members : DocumentAudience.Staff;
        var accepted = await GetAcceptancesAsync(memberId, staffId, null, ct);
        return documentTemplates
            .Where(t => t.IsActive && t.Code != DocumentCodes.EmploymentContract && (t.Audience == audience || t.Audience == DocumentAudience.Everyone))
            .OrderBy(t => t.SortOrder)
            .Select(t =>
            {
                var head = CurrentVersion(t.Id);
                return new AcceptanceStatusDto(t.Id, t.Code, t.NameEn, t.NameAr, head.Id, head.Number, accepted.FirstOrDefault(a => a.TemplateId == t.Id));
            })
            .ToList();
    }

    public Task<byte[]?> GetAcceptanceSignatureAsync(Guid id, CancellationToken ct = default)
    {
        var row = documentAcceptances.FirstOrDefault(a => a.Id == id) ?? throw NotFound("acceptance_not_found", "No such acceptance.");
        return Task.FromResult(row.Signature is null ? null : (byte[]?)row.Signature.ToArray());
    }

    // Staff contracts

    public Task<IReadOnlyList<StaffContractDto>> GetStaffContractsAsync(int? staffId = null, ContractStatus? status = null, CancellationToken ct = default) =>
        ListOf(contracts
            .Where(c => staffId is null || c.StaffId == staffId)
            .Select(ContractDto)
            .Where(c => status is null || c.Status == status)
            .OrderByDescending(c => c.StartDate).ThenByDescending(c => c.Id));

    public Task<StaffContractDetailDto> GetStaffContractAsync(int id, CancellationToken ct = default) => Task.FromResult(ContractDetail(Contract(id)));

    public Task<StaffContractDetailDto> CreateStaffContractAsync(CreateStaffContractRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var contract = NewContract(request.StaffId, request.StartDate, request.Months, request.ProbationMonths, request.Language, request.Note, null, current?.FullName ?? "Admin", DateTime.UtcNow);
        return Task.FromResult(ContractDetail(contract));
    }

    public Task<StaffContractDetailDto> UpdateStaffContractAsync(int id, UpdateStaffContractRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var c = Draft(id);
        Check(request.Months, request.ProbationMonths);
        Dictionary<string, string>? overrides = null;
        if (request.Overrides is { } given)
        {
            overrides = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (key, value) in given)
            {
                if (!DocumentPlaceholders.IsOverridable(key))
                {
                    throw Bad("invalid_placeholder", $"'{key}' is not a value that can be set by hand.");
                }

                if (!string.IsNullOrWhiteSpace(value))
                {
                    overrides[key] = value.Trim();
                }
            }
        }

        c.Start = request.StartDate;
        c.Months = request.Months;
        c.End = ContractRules.EndDate(request.StartDate, request.Months);
        c.Probation = request.ProbationMonths;
        c.Language = request.Language;
        c.SectionsAr = request.SectionsAr is { } ar ? Clean(ar) : c.SectionsAr;
        c.SectionsEn = request.SectionsEn is { } en ? Clean(en) : c.SectionsEn;
        c.ExtraAr = request.ExtraClausesAr is { } extraAr ? Clean(extraAr) : c.ExtraAr;
        c.ExtraEn = request.ExtraClausesEn is { } extraEn ? Clean(extraEn) : c.ExtraEn;
        c.Overrides = overrides ?? c.Overrides;
        c.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        c.UpdatedBy = current?.FullName ?? "Admin";
        c.UpdatedAt = DateTime.UtcNow;
        return Task.FromResult(ContractDetail(c));
    }

    public Task<StaffContractDetailDto> ReloadStaffContractTextAsync(int id, CancellationToken ct = default)
    {
        var c = Draft(id);
        var version = ContractVersion();
        c.TemplateId = version.TemplateId;
        c.VersionId = version.Id;
        c.SectionsAr = version.Ar;
        c.SectionsEn = version.En;
        c.UpdatedBy = current?.FullName ?? "Admin";
        c.UpdatedAt = DateTime.UtcNow;
        return Task.FromResult(ContractDetail(c));
    }

    public Task<StaffContractDetailDto> SignStaffContractAsync(int id, SignStaffContractRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var c = Draft(id);
        byte[]? employee = null;
        byte[]? manager = null;
        if (request.Method == ContractSignMethod.OnScreen)
        {
            employee = request.EmployeeSignature is { Length: > 0 } e ? e : null;
            manager = request.ManagerSignature is { Length: > 0 } m ? m : null;
            CheckSignature(employee);
            CheckSignature(manager);
            if (employee is null && manager is null)
            {
                throw Bad("signature_required", "Draw at least one signature, or choose signed on paper.");
            }
        }

        Sign(c, request.Method, request.SignedOn ?? Today, employee, manager, current?.FullName ?? "Admin", DateTime.UtcNow);
        if (request.Note is not null)
        {
            c.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        }

        return Task.FromResult(ContractDetail(c));
    }

    public Task<StaffContractDetailDto> RenewStaffContractAsync(int id, RenewStaffContractRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var previous = Contract(id);
        var renewal = NewContract(
            previous.StaffId, request.StartDate ?? ContractRules.RenewalStart(previous.End), request.Months ?? previous.Months, request.ProbationMonths,
            previous.Language, request.Note, previous.Id, current?.FullName ?? "Admin", DateTime.UtcNow);
        renewal.ExtraAr = previous.ExtraAr;
        renewal.ExtraEn = previous.ExtraEn;
        renewal.Overrides = new Dictionary<string, string>(previous.Overrides, StringComparer.Ordinal);
        return Task.FromResult(ContractDetail(renewal));
    }

    public Task<StaffContractDetailDto> TerminateStaffContractAsync(int id, TerminateStaffContractRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var c = Contract(id);
        if (c.SignedOn is null)
        {
            throw new GymApiException(HttpStatusCode.Conflict, "contract_not_signed", "A draft is not ended: delete it.");
        }

        c.TerminatedOn = request.EndedOn;
        c.TerminationNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        c.UpdatedBy = current?.FullName ?? "Admin";
        c.UpdatedAt = DateTime.UtcNow;
        return Task.FromResult(ContractDetail(c));
    }

    public Task DeleteStaffContractAsync(int id, CancellationToken ct = default)
    {
        var c = Draft(id);
        foreach (var renewal in contracts.Where(r => r.PreviousId == id))
        {
            renewal.PreviousId = null;
        }

        contracts.Remove(c);
        return Task.CompletedTask;
    }

    public Task<byte[]?> GetContractSignatureAsync(int id, ContractSigner signer, CancellationToken ct = default)
    {
        var c = Contract(id);
        var image = signer == ContractSigner.Manager ? c.ManagerSignature : c.EmployeeSignature;
        return Task.FromResult(image is null ? null : (byte[]?)image.ToArray());
    }

    public async Task<IReadOnlyList<ContractReminderDto>> GetContractRemindersAsync(CancellationToken ct = default)
    {
        var all = await GetStaffContractsAsync(null, null, ct);
        return all
            .Where(c => staff.Any(s => s.Id == c.StaffId && s.IsActive && s.Deleted is null) && c.Status is ContractStatus.Expiring or ContractStatus.Expired)
            .Where(c => !all.Any(o => o.StaffId == c.StaffId && o.Id != c.Id && o.IsSigned && o.StartDate > c.EndDate))
            .OrderBy(c => c.EndDate)
            .Select(c => new ContractReminderDto(c.Id, c.Number, c.StaffId, c.StaffName, c.EndDate, c.DaysLeft ?? 0, c.Status, c.RenewalId))
            .ToList();
    }

    public Task<DocumentPrintDto> PrintStaffContractAsync(int id, DocumentLanguage? language = null, bool logo = true, CancellationToken ct = default) =>
        Task.FromResult(PrintContract(Contract(id), language, logo));

    public Task<byte[]> ExportStaffContractAsync(int id, DocumentExportFormat format, DocumentLanguage? language = null, CancellationToken ct = default) =>
        Task.FromResult(DocumentRender.Export(PrintContract(Contract(id), language, true), format));

    // Plumbing

    private TemplateRow Template(int id) => documentTemplates.FirstOrDefault(t => t.Id == id) ?? throw NotFound("document_template_not_found", "No such template.");

    private VersionRow CurrentVersion(int templateId) =>
        documentVersions.Where(v => v.TemplateId == templateId).OrderByDescending(v => v.Number).FirstOrDefault()
        ?? throw NotFound("document_version_not_found", "The template has no text.");

    private VersionRow ContractVersion() => CurrentVersion(documentTemplates.Single(t => t.Code == DocumentCodes.EmploymentContract).Id);

    private ContractRow Contract(int id) => contracts.FirstOrDefault(c => c.Id == id) ?? throw NotFound("contract_not_found", "No such contract.");

    private ContractRow Draft(int id)
    {
        var c = Contract(id);
        return c.SignedOn is null ? c : throw new GymApiException(HttpStatusCode.Conflict, "contract_signed", "A signed contract does not change: renew it or end it.");
    }

    private static IReadOnlyList<DocumentSection> Clean(IReadOnlyList<DocumentSection>? sections)
    {
        try
        {
            return DocumentText.Clean(sections);
        }
        catch (DomainException e)
        {
            throw Bad(e.Code, e.Message);
        }
    }

    private static void Check(int months, int probation)
    {
        try
        {
            ContractRules.Check(months, probation);
        }
        catch (DomainException e)
        {
            throw Bad(e.Code, e.Message);
        }
    }

    private static void CheckSignature(byte[]? png)
    {
        try
        {
            ContractRules.CheckSignature(png);
        }
        catch (DomainException e)
        {
            throw Bad(e.Code, e.Message);
        }
    }

    private void AddVersion(int templateId, IReadOnlyList<DocumentSection> ar, IReadOnlyList<DocumentSection> en, bool isDefault, string? note, string? by, DateTime at)
    {
        var head = documentVersions.Where(v => v.TemplateId == templateId).OrderByDescending(v => v.Number).FirstOrDefault();
        if (head is not null && head.Ar.SequenceEqual(ar) && head.En.SequenceEqual(en))
        {
            return;
        }

        documentVersions.Add(new VersionRow(NextId(), templateId, (head?.Number ?? 0) + 1, ar, en, isDefault, note, by, at));
    }

    private DocumentTemplateDto TemplateDto(TemplateRow t)
    {
        var head = CurrentVersion(t.Id);
        var builtIn = DocumentDefaults.For(t.Code);
        return new DocumentTemplateDto(
            t.Id, t.Code, t.Audience, t.NameEn, t.NameAr, t.SortOrder, t.IsActive, head.Id, head.Number, head.IsDefault, head.CreatedAt, head.CreatedBy,
            builtIn?.DescriptionEn ?? "", builtIn?.DescriptionAr ?? "");
    }

    private DocumentTemplateDetailDto TemplateDetail(TemplateRow t, VersionRow version)
    {
        var unknown = DocumentText.KeysIn(version.Ar.Concat(version.En)).Where(k => !DocumentPlaceholders.Keys.Contains(k)).ToList();
        return new DocumentTemplateDetailDto(TemplateDto(t), VersionDto(version, CurrentVersion(t.Id).Id), version.Ar, version.En, unknown);
    }

    private static DocumentVersionDto VersionDto(VersionRow v, int currentId) =>
        new(v.Id, v.TemplateId, v.Number, v.IsDefault, v.Id == currentId, v.Note, v.CreatedBy, v.CreatedAt);

    private DocumentAcceptanceDto AcceptanceDto(AcceptanceRow a)
    {
        var template = Template(a.TemplateId);
        var number = documentVersions.FirstOrDefault(v => v.Id == a.VersionId)?.Number ?? 0;
        var member = a.MemberId is { } memberId ? members.FirstOrDefault(m => m.Id == memberId) : null;
        return new DocumentAcceptanceDto(
            a.Id, a.TemplateId, template.Code, template.NameEn, template.NameAr, a.VersionId, number, CurrentVersion(a.TemplateId).Id == a.VersionId,
            a.MemberId, member?.FullName, a.StaffId, a.StaffId is { } staffId ? StaffName(staffId) : null, a.Language, a.Context, a.AcceptedAt, a.Station,
            a.RecordedBy, a.Signature is not null, a.Note);
    }

    /// <summary>What the placeholders are filled from (the sample's employees, positions, pay terms, shifts and members).</summary>
    private DocumentContext DocumentContextFor(int? staffId, Guid? memberId, DateOnly today, DateOnly payMonth)
    {
        var gym = new DocumentGymInfo(
            settings.GymName ?? GymSettings.DefaultGymName, documentSettings.LegalName, documentSettings.Address, documentSettings.Phone,
            documentSettings.ManagerName, documentSettings.RegistrationNo);
        DocumentStaffInfo? staffInfo = null;
        if (staffId is { } sid)
        {
            var s = Staff(sid);
            var e = employees.GetValueOrDefault(sid);
            var position = PositionOrNull(e?.PositionId);
            var shift = WorkShiftOrNull(e?.ShiftId);
            var terms = position is null ? null : TermsFor(position.Id, FirstOfMonth(payMonth));
            staffInfo = new DocumentStaffInfo(
                s.Id, s.FullName, e?.NationalNo, s.Phone, e?.HiredOn, position?.NameEn, position?.NameAr, terms?.MonthlySalary, terms?.Currency,
                e?.Allowance ?? 0m, e?.AllowanceCurrency ?? terms?.Currency, terms?.MonthlyHours, shift?.NameEn, shift?.NameAr, shift?.Start, shift?.End,
                e?.DayOff, terms is null ? null : terms.AnnualLeaveDays + (e?.ExtraLeaveDays ?? 0));
        }

        DocumentMemberInfo? memberInfo = null;
        if (memberId is { } mid)
        {
            var m = members.FirstOrDefault(x => x.Id == mid) ?? throw NotFound("member_not_found", "No such member.");
            memberInfo = new DocumentMemberInfo(m.Id, m.FullName, m.MemberNo, m.Phone, m.NationalNo);
        }

        return new DocumentContext(gym, today, staffInfo, memberInfo);
    }

    private DocumentPrintDto PrintTemplate(int templateId, DocumentPrintOptions options)
    {
        var template = Template(templateId);
        AcceptanceRow? acceptance = null;
        if (options.AcceptanceId is { } acceptanceId)
        {
            acceptance = documentAcceptances.FirstOrDefault(a => a.Id == acceptanceId && a.TemplateId == templateId)
                ?? throw NotFound("acceptance_not_found", "No such acceptance.");
        }

        var versionId = acceptance?.VersionId ?? options.VersionId ?? CurrentVersion(templateId).Id;
        var version = documentVersions.FirstOrDefault(v => v.Id == versionId && v.TemplateId == templateId) ?? throw NotFound("document_version_not_found", "No such version.");
        DateOnly? signedOn = acceptance is null ? null : DateOnly.FromDateTime(acceptance.AcceptedAt.ToLocalTime());
        var today = signedOn ?? Today;
        var context = DocumentContextFor(acceptance?.StaffId ?? options.StaffId, acceptance?.MemberId ?? options.MemberId, today, today);
        var language = options.Language;
        var sections = DocumentText.Resolve(language == DocumentLanguage.En ? version.En : version.Ar, DocumentPlaceholders.Values(context, language));
        var title = language == DocumentLanguage.En ? template.NameEn : template.NameAr;
        var reference = DocumentRender.Label("version", language) + " " + version.Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return DocumentRender.Print(new DocumentPrintInput(
            template.Code, title, language, context.Gym, sections,
            DocumentRender.SignaturesFor(template.Code, template.Audience, context, language, acceptance?.Signature, signedOn),
            reference, context.Gym.Name + " · " + title + " · " + reference, options.Logo, null, DateTime.UtcNow));
    }

    private ContractRow NewContract(
        int staffId, DateOnly start, int months, int probation, DocumentLanguage language, string? note, int? previousId, string by, DateTime at)
    {
        Check(months, probation);
        _ = Staff(staffId);
        var version = ContractVersion();
        var contract = new ContractRow
        {
            Id = NextId(),
            StaffId = staffId,
            TemplateId = version.TemplateId,
            VersionId = version.Id,
            PreviousId = previousId,
            Language = language,
            Start = start,
            Months = months,
            End = ContractRules.EndDate(start, months),
            Probation = probation,
            SectionsAr = version.Ar,
            SectionsEn = version.En,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            CreatedBy = by,
            CreatedAt = at,
        };
        contracts.Add(contract);
        return contract;
    }

    private void Sign(ContractRow c, ContractSignMethod method, DateOnly signedOn, byte[]? employee, byte[]? manager, string by, DateTime at)
    {
        c.SignMethod = method;
        c.SignedOn = signedOn;
        c.EmployeeSignature = employee;
        c.ManagerSignature = manager;
        c.SignedBy = by;
        c.SignedAt = at;
        var context = DocumentContextFor(c.StaffId, null, signedOn, c.Start);
        c.Frozen = context;
        c.RenderedAr = Render(c, ContractContext(c), DocumentLanguage.Ar);
        c.RenderedEn = Render(c, ContractContext(c), DocumentLanguage.En);
    }

    private DocumentContext ContractContext(ContractRow c) =>
        (c.Frozen ?? DocumentContextFor(c.StaffId, null, c.SignedOn ?? Today, c.Start))
        with { Contract = new DocumentContractInfo(ContractRules.NumberOf(c.Id), c.Start, c.End, c.Months, c.Probation) };

    private static IReadOnlyList<DocumentSection> Render(ContractRow c, DocumentContext context, DocumentLanguage language) =>
        DocumentText.Resolve(
            language == DocumentLanguage.En ? c.SectionsEn.Concat(c.ExtraEn) : c.SectionsAr.Concat(c.ExtraAr),
            DocumentPlaceholders.Values(context, language, c.Overrides));

    private ContractFacts Facts(ContractRow c) =>
        new(c.Start, c.End, c.SignedOn is not null, c.TerminatedOn, contracts.Any(r => r.PreviousId == c.Id && r.SignedOn is not null));

    private StaffContractDto ContractDto(ContractRow c)
    {
        var renewal = contracts.Where(r => r.PreviousId == c.Id).OrderByDescending(r => r.Id).FirstOrDefault();
        string? positionEn;
        string? positionAr;
        if (c.Frozen?.Staff is { } frozen)
        {
            positionEn = frozen.PositionEn;
            positionAr = frozen.PositionAr;
        }
        else
        {
            var position = PositionOrNull(employees.GetValueOrDefault(c.StaffId)?.PositionId);
            positionEn = position?.NameEn;
            positionAr = position?.NameAr;
        }

        var facts = Facts(c);
        return new StaffContractDto(
            c.Id, ContractRules.NumberOf(c.Id), c.StaffId, StaffName(c.StaffId), positionEn, positionAr, c.TemplateId, c.VersionId,
            documentVersions.FirstOrDefault(v => v.Id == c.VersionId)?.Number ?? 0, c.Language, c.Start, c.Months, c.End, c.Probation,
            ContractRules.ProbationEnd(c.Start, c.Probation), ContractRules.StatusOf(facts, Today, NoticeDays), ContractRules.DaysLeft(facts, Today),
            c.SignMethod, c.SignedOn, c.EmployeeSignature is not null, c.ManagerSignature is not null, c.SignedBy, c.SignedAt, c.TerminatedOn, c.TerminationNote,
            c.PreviousId, renewal?.Id, renewal is null ? null : ContractRules.StatusOf(Facts(renewal), Today, NoticeDays), c.Note, c.CreatedBy, c.CreatedAt,
            c.UpdatedBy, c.UpdatedAt);
    }

    private StaffContractDetailDto ContractDetail(ContractRow c)
    {
        var context = ContractContext(c);
        return new StaffContractDetailDto(
            ContractDto(c), c.SectionsAr, c.SectionsEn, c.ExtraAr, c.ExtraEn, DocumentPlaceholders.Values(context, c.Language, c.Overrides),
            new Dictionary<string, string>(c.Overrides, StringComparer.Ordinal),
            c.RenderedAr ?? Render(c, context, DocumentLanguage.Ar), c.RenderedEn ?? Render(c, context, DocumentLanguage.En));
    }

    private DocumentPrintDto PrintContract(ContractRow c, DocumentLanguage? language, bool logo)
    {
        var lang = language ?? c.Language;
        var context = ContractContext(c);
        var sections = c.SignedOn is null ? Render(c, context, lang) : (lang == DocumentLanguage.En ? c.RenderedEn : c.RenderedAr) ?? [];
        var template = Template(c.TemplateId);
        var title = lang == DocumentLanguage.En ? template.NameEn : template.NameAr;
        var number = ContractRules.NumberOf(c.Id);
        return DocumentRender.Print(new DocumentPrintInput(
            DocumentCodes.EmploymentContract, title, lang, context.Gym, sections,
            DocumentRender.ContractSignatures(context, lang, c.EmployeeSignature, c.ManagerSignature, c.SignedOn, c.SignMethod == ContractSignMethod.Paper),
            DocumentRender.Label("contract", lang) + " " + number, context.Gym.Name + " · " + title + " · " + number, logo,
            c.SignedOn is null ? DocumentRender.Label("draft", lang) : null, DateTime.UtcNow));
    }

    /// <summary>
    /// The sample's documents (after the HR sample): the templates and their history, acceptances by members and staff,
    /// and contracts in every state.
    /// </summary>
    private void SeedDocuments()
    {
        var admin = staff[0];
        var seededAt = At(Today.AddDays(-90), 9, 0);
        foreach (var builtIn in DocumentDefaults.All)
        {
            var template = new TemplateRow
            {
                Id = NextId(), Code = builtIn.Code, Audience = builtIn.Audience, NameEn = builtIn.NameEn, NameAr = builtIn.NameAr, SortOrder = builtIn.SortOrder,
            };
            documentTemplates.Add(template);
            AddVersion(template.Id, Clean(builtIn.SectionsAr), Clean(builtIn.SectionsEn), true, null, null, seededAt);
        }

        // The company policy edited once (a uniform rule), the member terms edited (refunds within 3 days) then restored.
        var policy = documentTemplates.Single(t => t.Code == DocumentCodes.CompanyPolicy);
        var policyAr = Edit(CurrentVersion(policy.Id).Ar, "المظهر والسلوك", "\nزي العمل: القميص الأسود الذي يحمل شعار النادي.");
        var policyEn = Edit(CurrentVersion(policy.Id).En, "Appearance and conduct", "\nWork uniform: the black shirt with the gym's logo.");
        AddVersion(policy.Id, policyAr, policyEn, false, "زي العمل", admin.FullName, At(Today.AddDays(-40), 11, 0));
        var terms = documentTemplates.Single(t => t.Code == DocumentCodes.MemberTerms);
        var termsAr = Edit(CurrentVersion(terms.Id).Ar, "الاسترداد والتجميد", "\n- يمكن استرداد الرسوم خلال 3 أيام من الدفع إذا لم يُستخدم الاشتراك.");
        var termsEn = Edit(CurrentVersion(terms.Id).En, "Refunds and freezing", "\n- Fees can be refunded within 3 days of payment if the membership was not used.");
        AddVersion(terms.Id, termsAr, termsEn, false, "استرداد خلال 3 أيام", admin.FullName, At(Today.AddDays(-30), 12, 0));
        var termsV2 = CurrentVersion(terms.Id).Id;
        var builtInTerms = DocumentDefaults.For(DocumentCodes.MemberTerms)!;
        AddVersion(terms.Id, Clean(builtInTerms.SectionsAr), Clean(builtInTerms.SectionsEn), true, null, admin.FullName, At(Today.AddDays(-10), 10, 0));
        var termsV3 = CurrentVersion(terms.Id).Id;
        var privacy = documentTemplates.Single(t => t.Code == DocumentCodes.PrivacyPolicy);
        var privacyV1 = CurrentVersion(privacy.Id).Id;

        // Members: the current terms (one with a signature), two on the older version (asked again at renewal), the privacy policy.
        var signature = SampleSignature.Png();
        var people = members.Where(m => m.Deleted is null).Take(7).ToList();
        for (var i = 0; i < people.Count; i++)
        {
            var older = i >= 4;
            var at = At(Today.AddDays(older ? -20 - i : -8 + i), 10 + i, 15);
            documentAcceptances.Add(new AcceptanceRow(
                Guid.CreateVersion7(), terms.Id, older ? termsV2 : termsV3, people[i].Id, null, DocumentLanguage.Ar,
                i % 2 == 0 ? AcceptanceContext.Registration : AcceptanceContext.Renewal, at, i % 2 == 0 ? "Reception 1" : "Reception 2",
                staff[1].FullName, i == 0 ? signature : null, null));
            if (i < 3)
            {
                documentAcceptances.Add(new AcceptanceRow(
                    Guid.CreateVersion7(), privacy.Id, privacyV1, people[i].Id, null, DocumentLanguage.Ar, AcceptanceContext.Registration, at.AddMinutes(1),
                    "Reception 1", staff[1].FullName, null, null));
            }
        }

        // Staff: the company policy (the current version, one on the first) and the privacy policy.
        var policyV1 = documentVersions.Where(v => v.TemplateId == policy.Id).OrderBy(v => v.Number).First().Id;
        var policyV2 = CurrentVersion(policy.Id).Id;
        var team = employees.Values.Where(e => Staff(e.StaffId).IsActive && Staff(e.StaffId).Deleted is null && e.PositionId is not null).OrderBy(e => e.StaffId).ToList();
        foreach (var (person, index) in team.Take(5).Select((e, i) => (e, i)))
        {
            documentAcceptances.Add(new AcceptanceRow(
                Guid.CreateVersion7(), policy.Id, index == 4 ? policyV1 : policyV2, null, person.StaffId, DocumentLanguage.Ar, AcceptanceContext.Other,
                At(Today.AddDays(index == 4 ? -60 : -35 + index), 9, 30), "Admin", admin.FullName, index == 0 ? signature : null, null));
            if (index < 2)
            {
                documentAcceptances.Add(new AcceptanceRow(
                    Guid.CreateVersion7(), privacy.Id, privacyV1, null, person.StaffId, DocumentLanguage.En, AcceptanceContext.Other,
                    At(Today.AddDays(-34 + index), 9, 40), "Admin", admin.FullName, null, null));
            }
        }

        // Contracts in every state (each for another employee).
        var by = admin.FullName;
        var m0 = FirstOfMonth(Today);
        var who = team.Select(e => e.StaffId).ToList();
        int Person(int i) => who[i % who.Count];

        var active = NewContract(Person(0), m0.AddMonths(-4), 12, 3, DocumentLanguage.Ar, null, null, by, At(m0.AddMonths(-4).AddDays(-5), 10, 0));
        Sign(active, ContractSignMethod.OnScreen, m0.AddMonths(-4).AddDays(-2), signature, signature, by, At(m0.AddMonths(-4).AddDays(-2), 12, 0));

        var expiringStart = Today.AddDays(21).AddMonths(-6);
        var expiring = NewContract(Person(1), expiringStart, 6, 0, DocumentLanguage.Ar, null, null, by, At(expiringStart.AddDays(-3), 10, 0));
        Sign(expiring, ContractSignMethod.Paper, expiringStart.AddDays(-1), null, null, by, At(expiringStart.AddDays(-1), 13, 0));
        NewContract(Person(1), ContractRules.RenewalStart(expiring.End), 12, 0, DocumentLanguage.Ar, "تجديد قيد التحضير", expiring.Id, by, At(Today.AddDays(-1), 16, 0));

        var expiredStart = Today.AddDays(-9).AddMonths(-12);
        var expired = NewContract(Person(2), expiredStart, 12, 3, DocumentLanguage.Ar, null, null, by, At(expiredStart.AddDays(-4), 10, 0));
        Sign(expired, ContractSignMethod.Paper, expiredStart, null, null, by, At(expiredStart, 9, 0));

        var oldStart = m0.AddMonths(-12);
        var renewed = NewContract(Person(3), oldStart, 12, 3, DocumentLanguage.Ar, null, null, by, At(oldStart.AddDays(-3), 10, 0));
        Sign(renewed, ContractSignMethod.OnScreen, oldStart.AddDays(-1), signature, signature, by, At(oldStart.AddDays(-1), 11, 0));
        var renewal = NewContract(Person(3), ContractRules.RenewalStart(renewed.End), 12, 0, DocumentLanguage.Ar, null, renewed.Id, by, At(m0.AddDays(-6), 10, 0));
        Sign(renewal, ContractSignMethod.OnScreen, m0.AddDays(-3), signature, signature, by, At(m0.AddDays(-3), 12, 0));

        var later = NewContract(Person(4), Today.AddDays(10), 12, 3, DocumentLanguage.En, null, null, by, At(Today.AddDays(-2), 10, 0));
        Sign(later, ContractSignMethod.Paper, Today.AddDays(-1), null, null, by, At(Today.AddDays(-1), 14, 0));

        var draft = NewContract(Person(5), Today.AddDays(7), 6, 2, DocumentLanguage.Ar, "بانتظار موافقة الموظف", null, by, At(Today.AddDays(-1), 10, 0));
        draft.ExtraAr = [new DocumentSection("بند إضافي: التدريب", "يلتزم الموظف بحضور دورة تدريبية واحدة على الأقل في السنة على نفقة النادي.")];
        draft.ExtraEn = [new DocumentSection("Extra clause: training", "The employee attends at least one training course a year, paid by the gym.")];
        draft.Overrides[DocumentPlaceholders.Allowance] = "15 دولار أمريكي";

        var endedStart = m0.AddMonths(-8);
        var ended = NewContract(Person(6), endedStart, 12, 0, DocumentLanguage.Ar, null, null, by, At(endedStart.AddDays(-2), 10, 0));
        Sign(ended, ContractSignMethod.Paper, endedStart.AddDays(-1), null, null, by, At(endedStart.AddDays(-1), 10, 0));
        ended.TerminatedOn = Today.AddDays(-15);
        ended.TerminationNote = "استقالة بإشعار مسبق";
        ended.UpdatedBy = by;
        ended.UpdatedAt = At(Today.AddDays(-15), 17, 0);
    }

    /// <summary>The sections with <paramref name="added"/> appended to the body of the one titled <paramref name="title"/>.</summary>
    private static IReadOnlyList<DocumentSection> Edit(IReadOnlyList<DocumentSection> sections, string title, string added) =>
        sections.Select(s => s.Title == title ? s with { Body = s.Body + added } : s).ToList();

    private sealed class TemplateRow
    {
        public int Id { get; init; }

        public string Code { get; init; } = "";

        public DocumentAudience Audience { get; init; }

        public string NameEn { get; set; } = "";

        public string NameAr { get; set; } = "";

        public int SortOrder { get; init; }

        public bool IsActive { get; set; } = true;
    }

    private sealed record VersionRow(
        int Id,
        int TemplateId,
        int Number,
        IReadOnlyList<DocumentSection> Ar,
        IReadOnlyList<DocumentSection> En,
        bool IsDefault,
        string? Note,
        string? CreatedBy,
        DateTime CreatedAt);

    private sealed record AcceptanceRow(
        Guid Id,
        int TemplateId,
        int VersionId,
        Guid? MemberId,
        int? StaffId,
        DocumentLanguage Language,
        AcceptanceContext Context,
        DateTime AcceptedAt,
        string? Station,
        string? RecordedBy,
        byte[]? Signature,
        string? Note);

    private sealed class ContractRow
    {
        public int Id { get; init; }

        public int StaffId { get; init; }

        public int TemplateId { get; set; }

        public int VersionId { get; set; }

        public int? PreviousId { get; set; }

        public DocumentLanguage Language { get; set; }

        public DateOnly Start { get; set; }

        public int Months { get; set; }

        public DateOnly End { get; set; }

        public int Probation { get; set; }

        public IReadOnlyList<DocumentSection> SectionsAr { get; set; } = [];

        public IReadOnlyList<DocumentSection> SectionsEn { get; set; } = [];

        public IReadOnlyList<DocumentSection> ExtraAr { get; set; } = [];

        public IReadOnlyList<DocumentSection> ExtraEn { get; set; } = [];

        public Dictionary<string, string> Overrides { get; set; } = new(StringComparer.Ordinal);

        public DocumentContext? Frozen { get; set; }

        public IReadOnlyList<DocumentSection>? RenderedAr { get; set; }

        public IReadOnlyList<DocumentSection>? RenderedEn { get; set; }

        public ContractSignMethod? SignMethod { get; set; }

        public DateOnly? SignedOn { get; set; }

        public byte[]? EmployeeSignature { get; set; }

        public byte[]? ManagerSignature { get; set; }

        public string? SignedBy { get; set; }

        public DateTime? SignedAt { get; set; }

        public DateOnly? TerminatedOn { get; set; }

        public string? TerminationNote { get; set; }

        public string? Note { get; set; }

        public string CreatedBy { get; init; } = "";

        public DateTime CreatedAt { get; init; }

        public string? UpdatedBy { get; set; }

        public DateTime? UpdatedAt { get; set; }
    }
}
