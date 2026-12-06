namespace Gym.Infrastructure.Services;

/// <summary>
/// The staff contracts (H3, docs/PLAN.md "Documents and contracts (H3)"): a draft from the contract template for a staff
/// member, filled from his data (position, the position's pay in the start month, shift, day off) and the gym's details,
/// with the manager's own values and extra clauses; signed on the screen or on paper, which freezes the filled text;
/// renewed into a new draft linked to the previous one; ended early. The state (draft, signed, active, expiring, expired,
/// renewed, terminated) is computed by <see cref="ContractRules.StatusOf"/>; expiring is a notice, never a block. Server only.
/// </summary>
public sealed class ContractService(GymDbContext db, GymClock clock)
{
    private DocumentService Documents => new(db, clock);

    /// <summary>The contracts (of a staff member, in a state), newest start first.</summary>
    public async Task<IReadOnlyList<StaffContractDto>> ListAsync(int? staffId = null, ContractStatus? status = null, CancellationToken ct = default)
    {
        var query = db.StaffContracts.AsNoTracking();
        if (staffId is { } id)
        {
            query = query.Where(c => c.StaffId == id);
        }

        var heads = await query
            .Select(c => new ContractHead(
                c.Id, c.StaffId, c.TemplateId, c.TemplateVersionId, c.PreviousContractId, c.Language, c.StartDate, c.Months, c.EndDate, c.ProbationMonths,
                c.SignMethod, c.SignedOn, c.EmployeeSignature != null, c.ManagerSignature != null, c.SignedById, c.SignedAt, c.TerminatedOn,
                c.TerminationNote, c.Note, c.CreatedById, c.CreatedAt, c.UpdatedById, c.UpdatedAt, c.Snapshot))
            .ToListAsync(ct);
        if (heads.Count == 0)
        {
            return [];
        }

        var settings = await new SettingsService(db, clock).GetAsync(ct);
        var staffIds = heads.Select(h => h.StaffId)
            .Concat(heads.Select(h => h.SignedById ?? 0)).Concat(heads.Select(h => h.CreatedById)).Concat(heads.Select(h => h.UpdatedById ?? 0))
            .Distinct().ToList();
        var staff = await db.Staff.AsNoTracking().Where(s => staffIds.Contains(s.Id)).Select(s => new { s.Id, s.FullName, s.PositionId }).ToListAsync(ct);
        var names = staff.ToDictionary(s => s.Id, s => s.FullName);
        var positions = await db.Positions.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var versionIds = heads.Select(h => h.TemplateVersionId).Distinct().ToList();
        var numbers = await db.DocumentTemplateVersions.AsNoTracking().Where(v => versionIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, v => v.Number, ct);
        var today = clock.Today;
        var list = heads.Select(h =>
        {
            // A signed contract shows the position it was signed for; a draft the staff member's position now.
            var frozen = h.SignedOn is null ? null : DocumentJson.Context(h.Snapshot)?.Staff;
            var positionId = staff.FirstOrDefault(s => s.Id == h.StaffId)?.PositionId;
            var position = positionId is { } pid ? positions.GetValueOrDefault(pid) : null;
            var renewal = heads.Where(r => r.PreviousContractId == h.Id).OrderByDescending(r => r.Id).FirstOrDefault();
            return new StaffContractDto(
                h.Id, ContractRules.NumberOf(h.Id), h.StaffId, names.GetValueOrDefault(h.StaffId) ?? "",
                frozen is not null ? frozen.PositionEn : position?.NameEn, frozen is not null ? frozen.PositionAr : position?.NameAr,
                h.TemplateId, h.TemplateVersionId, numbers.GetValueOrDefault(h.TemplateVersionId), h.Language, h.StartDate, h.Months, h.EndDate, h.ProbationMonths,
                ContractRules.ProbationEnd(h.StartDate, h.ProbationMonths), StatusOf(h, heads, today, settings.ContractNoticeDays), ContractRules.DaysLeft(Facts(h, heads), today),
                h.SignMethod, h.SignedOn, h.HasEmployeeSignature, h.HasManagerSignature, h.SignedById is { } by ? names.GetValueOrDefault(by) : null, h.SignedAt,
                h.TerminatedOn, h.TerminationNote, h.PreviousContractId, renewal?.Id, renewal is null ? null : StatusOf(renewal, heads, today, settings.ContractNoticeDays),
                h.Note, names.GetValueOrDefault(h.CreatedById) ?? "", h.CreatedAt, h.UpdatedById is { } up ? names.GetValueOrDefault(up) : null, h.UpdatedAt);
        });
        return list
            .Where(c => status is null || c.Status == status)
            .OrderByDescending(c => c.StartDate).ThenByDescending(c => c.Id)
            .ToList();
    }

    public async Task<StaffContractDetailDto> GetAsync(int id, CancellationToken ct = default) => await DetailAsync(await FindAsync(id, tracked: false, ct), ct);

    /// <summary>A new draft from the contract template's current text (<c>invalid_contract</c> for the length or the probation).</summary>
    public async Task<StaffContractDetailDto> CreateAsync(CreateStaffContractRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var contract = await NewDraftAsync(request.StaffId, request.StartDate, request.Months, request.ProbationMonths, request.Language, request.Note, null, byId, ct);
        await db.SaveChangesAsync(ct);
        return await DetailAsync(contract, ct);
    }

    /// <summary>
    /// Edits a draft (409 <c>contract_signed</c> once signed): dates, probation, language, the text, the extra clauses and the
    /// manager's own values (<c>invalid_placeholder</c> for a key that is not a known one or a date of the contract).
    /// </summary>
    public async Task<StaffContractDetailDto> UpdateAsync(int id, UpdateStaffContractRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var contract = await FindAsync(id, tracked: true, ct);
        EnsureDraft(contract);
        ContractRules.Check(request.Months, request.ProbationMonths);
        contract.StartDate = request.StartDate;
        contract.Months = request.Months;
        contract.EndDate = ContractRules.EndDate(request.StartDate, request.Months);
        contract.ProbationMonths = request.ProbationMonths;
        contract.Language = Guard.Defined(request.Language, "Language");
        if (request.SectionsAr is { } sectionsAr)
        {
            contract.SectionsAr = DocumentJson.Write(DocumentService.Clean(sectionsAr));
        }

        if (request.SectionsEn is { } sectionsEn)
        {
            contract.SectionsEn = DocumentJson.Write(DocumentService.Clean(sectionsEn));
        }

        if (request.ExtraClausesAr is { } extraAr)
        {
            contract.ExtraAr = DocumentJson.Write(DocumentService.Clean(extraAr));
        }

        if (request.ExtraClausesEn is { } extraEn)
        {
            contract.ExtraEn = DocumentJson.Write(DocumentService.Clean(extraEn));
        }

        if (request.Overrides is { } overrides)
        {
            contract.Overrides = DocumentJson.Write(CleanOverrides(overrides));
        }

        contract.Note = Guard.Optional(request.Note, "Note", StaffContract.NoteMaxLength);
        contract.UpdatedById = byId;
        contract.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return await DetailAsync(contract, ct);
    }

    /// <summary>A draft takes the contract template's current text again (its extra clauses and own values stay).</summary>
    public async Task<StaffContractDetailDto> ReloadTextAsync(int id, int byId, CancellationToken ct = default)
    {
        var contract = await FindAsync(id, tracked: true, ct);
        EnsureDraft(contract);
        var version = await CurrentContractVersionAsync(ct);
        contract.TemplateId = version.TemplateId;
        contract.TemplateVersionId = version.Id;
        contract.SectionsAr = version.SectionsAr;
        contract.SectionsEn = version.SectionsEn;
        contract.UpdatedById = byId;
        contract.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return await DetailAsync(contract, ct);
    }

    /// <summary>
    /// Signs a draft (409 <c>contract_signed</c> when signed already): on the screen with at least one PNG signature
    /// (<c>signature_required</c>, <c>invalid_signature</c>, <c>signature_too_large</c>) or on paper. The data and the filled
    /// text are frozen: later template or data changes never change a signed contract.
    /// </summary>
    public async Task<StaffContractDetailDto> SignAsync(int id, SignStaffContractRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var contract = await FindAsync(id, tracked: true, ct);
        EnsureDraft(contract);
        var method = Guard.Defined(request.Method, "Method");
        byte[]? employee = null;
        byte[]? manager = null;
        if (method == ContractSignMethod.OnScreen)
        {
            employee = request.EmployeeSignature is { Length: > 0 } e ? e : null;
            manager = request.ManagerSignature is { Length: > 0 } m ? m : null;
            ContractRules.CheckSignature(employee);
            ContractRules.CheckSignature(manager);
            if (employee is null && manager is null)
            {
                throw new DomainException("signature_required", "Draw at least one signature, or choose signed on paper.");
            }
        }

        contract.SignMethod = method;
        contract.SignedOn = request.SignedOn ?? clock.Today;
        contract.EmployeeSignature = employee;
        contract.ManagerSignature = manager;
        contract.SignedById = byId;
        contract.SignedAt = clock.UtcNow;
        if (request.Note is not null)
        {
            contract.Note = Guard.Optional(request.Note, "Note", StaffContract.NoteMaxLength);
        }

        // Frozen: the data as of the signing (the position's pay in the start month) and the filled text in both languages.
        var context = await LiveContextAsync(contract, ct);
        contract.Snapshot = DocumentJson.Write(context with { Contract = null });
        contract.RenderedAr = DocumentJson.Write(Render(contract, context, DocumentLanguage.Ar));
        contract.RenderedEn = DocumentJson.Write(Render(contract, context, DocumentLanguage.En));
        await db.SaveChangesAsync(ct);
        return await DetailAsync(contract, ct);
    }

    /// <summary>
    /// A renewal: a new draft for the same employee linked to this contract, from the template's current text, starting the
    /// day after its end and lasting as long unless given; its extra clauses and the manager's own values are carried over.
    /// </summary>
    public async Task<StaffContractDetailDto> RenewAsync(int id, RenewStaffContractRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var previous = await FindAsync(id, tracked: false, ct);
        var renewal = await NewDraftAsync(
            previous.StaffId, request.StartDate ?? ContractRules.RenewalStart(previous.EndDate), request.Months ?? previous.Months, request.ProbationMonths,
            previous.Language, request.Note, previous.Id, byId, ct);
        renewal.ExtraAr = previous.ExtraAr;
        renewal.ExtraEn = previous.ExtraEn;
        renewal.Overrides = previous.Overrides;
        await db.SaveChangesAsync(ct);
        return await DetailAsync(renewal, ct);
    }

    /// <summary>Ends a signed contract early (a day and a note; again: changes them). A draft is deleted instead (<c>contract_not_signed</c>).</summary>
    public async Task<StaffContractDetailDto> TerminateAsync(int id, TerminateStaffContractRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var contract = await FindAsync(id, tracked: true, ct);
        if (!contract.IsSigned)
        {
            throw new ConflictException("contract_not_signed", "A draft is not ended: delete it.");
        }

        contract.TerminatedOn = request.EndedOn;
        contract.TerminationNote = Guard.Optional(request.Note, "Note", StaffContract.NoteMaxLength);
        contract.TerminatedById = byId;
        contract.UpdatedById = byId;
        contract.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return await DetailAsync(contract, ct);
    }

    /// <summary>Deletes a draft (a signed contract is kept: 409 <c>contract_signed</c>; end it instead).</summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var contract = await FindAsync(id, tracked: true, ct);
        EnsureDraft(contract);
        foreach (var renewal in await db.StaffContracts.Where(c => c.PreviousContractId == id).ToListAsync(ct))
        {
            renewal.PreviousContractId = null;
        }

        db.StaffContracts.Remove(contract);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>A signature image drawn on the screen (null when none).</summary>
    public async Task<byte[]?> SignatureAsync(int id, ContractSigner signer, CancellationToken ct = default)
    {
        var row = await db.StaffContracts.AsNoTracking().Where(c => c.Id == id)
            .Select(c => new { c.EmployeeSignature, c.ManagerSignature })
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("contract_not_found", $"Contract {id} does not exist.");
        var image = signer == ContractSigner.Manager ? row.ManagerSignature : row.EmployeeSignature;
        return image is { Length: > 0 } ? image : null;
    }

    /// <summary>
    /// The contracts to look at (dashboard): of current staff, expiring or expired (not renewed, not ended), unless the
    /// staff member already has a later signed contract; the soonest end first.
    /// </summary>
    public async Task<IReadOnlyList<ContractReminderDto>> RemindersAsync(CancellationToken ct = default)
    {
        var all = await ListAsync(null, null, ct);
        var current = (await db.Staff.AsNoTracking().Where(s => s.IsActive && s.DeletedAt == null).Select(s => s.Id).ToListAsync(ct)).ToHashSet();
        return all
            .Where(c => current.Contains(c.StaffId) && c.Status is ContractStatus.Expiring or ContractStatus.Expired)
            .Where(c => !all.Any(o => o.StaffId == c.StaffId && o.Id != c.Id && o.IsSigned && o.StartDate > c.EndDate))
            .OrderBy(c => c.EndDate)
            .Select(c => new ContractReminderDto(c.Id, c.Number, c.StaffId, c.StaffName, c.EndDate, c.DaysLeft ?? 0, c.Status, c.RenewalId))
            .ToList();
    }

    /// <summary>The print model of a contract (the contract's language unless given): a draft filled now with a "draft" mark, a signed one as frozen.</summary>
    public async Task<DocumentPrintDto> PrintAsync(int id, DocumentLanguage? language, bool logo, CancellationToken ct = default)
    {
        var contract = await FindAsync(id, tracked: false, ct);
        var lang = Guard.Defined(language ?? contract.Language, "Language");
        var context = contract.IsSigned ? FrozenContext(contract) : await LiveContextAsync(contract, ct);
        var sections = contract.IsSigned
            ? DocumentJson.Sections(lang == DocumentLanguage.En ? contract.RenderedEn : contract.RenderedAr)
            : Render(contract, context, lang);
        var template = await db.DocumentTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == contract.TemplateId, ct);
        var title = lang == DocumentLanguage.En ? template?.NameEn ?? "Employment contract" : template?.NameAr ?? "عقد عمل";
        var number = ContractRules.NumberOf(contract.Id);
        var reference = DocumentRender.Label("contract", lang) + " " + number;
        var signatures = DocumentRender.ContractSignatures(
            context, lang, contract.EmployeeSignature, contract.ManagerSignature, contract.SignedOn, contract.SignMethod == ContractSignMethod.Paper);
        return DocumentRender.Print(new DocumentPrintInput(
            DocumentCodes.EmploymentContract, title, lang, context.Gym, sections, signatures, reference, context.Gym.Name + " · " + title + " · " + number, logo,
            contract.IsSigned ? null : DocumentRender.Label("draft", lang), clock.UtcNow));
    }

    // Plumbing

    private async Task<StaffContract> NewDraftAsync(
        int staffId, DateOnly start, int months, int probationMonths, DocumentLanguage language, string? note, int? previousId, int byId, CancellationToken ct)
    {
        ContractRules.Check(months, probationMonths);
        if (!await db.Staff.AsNoTracking().AnyAsync(s => s.Id == staffId, ct))
        {
            throw new NotFoundException("staff_not_found", $"Staff member {staffId} does not exist.");
        }

        var version = await CurrentContractVersionAsync(ct);
        var contract = new StaffContract
        {
            StaffId = staffId,
            TemplateId = version.TemplateId,
            TemplateVersionId = version.Id,
            PreviousContractId = previousId,
            Language = Guard.Defined(language, "Language"),
            StartDate = start,
            Months = months,
            EndDate = ContractRules.EndDate(start, months),
            ProbationMonths = probationMonths,
            SectionsAr = version.SectionsAr,
            SectionsEn = version.SectionsEn,
            Note = Guard.Optional(note, "Note", StaffContract.NoteMaxLength),
            CreatedById = byId,
            CreatedAt = clock.UtcNow,
        };
        db.StaffContracts.Add(contract);
        return contract;
    }

    private async Task<DocumentTemplateVersion> CurrentContractVersionAsync(CancellationToken ct)
    {
        var templateId = await db.DocumentTemplates.AsNoTracking().Where(t => t.Code == DocumentCodes.EmploymentContract).Select(t => (int?)t.Id).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("document_template_not_found", "The employment contract template does not exist.");
        return await db.DocumentTemplateVersions.AsNoTracking().Where(v => v.TemplateId == templateId).OrderByDescending(v => v.Number).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("document_version_not_found", "The employment contract template has no text.");
    }

    private async Task<StaffContract> FindAsync(int id, bool tracked, CancellationToken ct)
    {
        var query = tracked ? db.StaffContracts : db.StaffContracts.AsNoTracking();
        return await query.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("contract_not_found", $"Contract {id} does not exist.");
    }

    private static void EnsureDraft(StaffContract contract)
    {
        if (contract.IsSigned)
        {
            throw new ConflictException("contract_signed", "A signed contract does not change: renew it or end it.");
        }
    }

    private static Dictionary<string, string> CleanOverrides(IReadOnlyDictionary<string, string> overrides)
    {
        var cleaned = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in overrides)
        {
            if (!DocumentPlaceholders.IsOverridable(key))
            {
                throw new DomainException("invalid_placeholder", $"'{key}' is not a value that can be set by hand.");
            }

            var text = value?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                continue;
            }

            if (text.Length > StaffContract.NoteMaxLength)
            {
                throw new DomainException("invalid_placeholder", $"A value can be at most {StaffContract.NoteMaxLength} characters.");
            }

            cleaned[key] = text;
        }

        return cleaned;
    }

    /// <summary>A draft's data now (the position's pay in the start month; today, or the signing day), with the contract's dates.</summary>
    private async Task<DocumentContext> LiveContextAsync(StaffContract contract, CancellationToken ct)
    {
        var context = await Documents.ContextAsync(contract.StaffId, null, contract.SignedOn ?? clock.Today, contract.StartDate, ct);
        return context with { Contract = Info(contract) };
    }

    /// <summary>A signed contract's data as frozen at the signing, with its dates.</summary>
    private DocumentContext FrozenContext(StaffContract contract)
    {
        var frozen = DocumentJson.Context(contract.Snapshot) ?? new DocumentContext(new DocumentGymInfo(GymSettings.DefaultGymName), contract.SignedOn ?? clock.Today);
        return frozen with { Contract = Info(contract) };
    }

    private static DocumentContractInfo Info(StaffContract c) => new(ContractRules.NumberOf(c.Id), c.StartDate, c.EndDate, c.Months, c.ProbationMonths);

    /// <summary>The template text and the extra clauses, filled (the manager's own values over the data).</summary>
    private static IReadOnlyList<DocumentSection> Render(StaffContract contract, DocumentContext context, DocumentLanguage language)
    {
        var values = DocumentPlaceholders.Values(context, language, DocumentJson.Map(contract.Overrides));
        var sections = language == DocumentLanguage.En
            ? DocumentJson.Sections(contract.SectionsEn).Concat(DocumentJson.Sections(contract.ExtraEn))
            : DocumentJson.Sections(contract.SectionsAr).Concat(DocumentJson.Sections(contract.ExtraAr));
        return DocumentText.Resolve(sections, values);
    }

    private async Task<StaffContractDetailDto> DetailAsync(StaffContract contract, CancellationToken ct)
    {
        var dto = (await ListAsync(contract.StaffId, null, ct)).Single(c => c.Id == contract.Id);
        var context = contract.IsSigned ? FrozenContext(contract) : await LiveContextAsync(contract, ct);
        var overrides = DocumentJson.Map(contract.Overrides);
        return new StaffContractDetailDto(
            dto,
            DocumentJson.Sections(contract.SectionsAr),
            DocumentJson.Sections(contract.SectionsEn),
            DocumentJson.Sections(contract.ExtraAr),
            DocumentJson.Sections(contract.ExtraEn),
            DocumentPlaceholders.Values(context, contract.Language, overrides),
            overrides,
            contract.IsSigned ? DocumentJson.Sections(contract.RenderedAr) : Render(contract, context, DocumentLanguage.Ar),
            contract.IsSigned ? DocumentJson.Sections(contract.RenderedEn) : Render(contract, context, DocumentLanguage.En));
    }

    private static ContractFacts Facts(ContractHead h, IReadOnlyList<ContractHead> all) =>
        new(h.StartDate, h.EndDate, h.SignedOn is not null, h.TerminatedOn, all.Any(r => r.PreviousContractId == h.Id && r.SignedOn is not null));

    private static ContractStatus StatusOf(ContractHead h, IReadOnlyList<ContractHead> all, DateOnly today, int noticeDays) =>
        ContractRules.StatusOf(Facts(h, all), today, noticeDays);

    private sealed record ContractHead(
        int Id,
        int StaffId,
        int TemplateId,
        int TemplateVersionId,
        int? PreviousContractId,
        DocumentLanguage Language,
        DateOnly StartDate,
        int Months,
        DateOnly EndDate,
        int ProbationMonths,
        ContractSignMethod? SignMethod,
        DateOnly? SignedOn,
        bool HasEmployeeSignature,
        bool HasManagerSignature,
        int? SignedById,
        DateTime? SignedAt,
        DateOnly? TerminatedOn,
        string? TerminationNote,
        string? Note,
        int CreatedById,
        DateTime CreatedAt,
        int? UpdatedById,
        DateTime? UpdatedAt,
        string Snapshot);
}
