using System.Text.Json;

namespace Gym.Infrastructure.Services;

/// <summary>
/// Documents (H3, docs/PLAN.md "Documents and contracts (H3)"): the templates and their versions (every save a new version;
/// "Restore default"), the document settings, the print model of a template for a member or a staff member, and the
/// acceptances (recorded, never required). Also runs on a Reception PC on its copy (templates, versions, acceptances,
/// settings and staff are synced; the salary is server only, so a station prints without it).
/// </summary>
public sealed class DocumentService(GymDbContext db, GymClock clock)
{
    // Settings

    public async Task<DocumentSettingsDto> GetSettingsAsync(CancellationToken ct = default) =>
        ToSettings(await new SettingsService(db, clock).GetAsync(ct));

    /// <summary>Saves the gym's details for the documents (null keeps, empty clears) and the contracts' notice days.</summary>
    public async Task<DocumentSettingsDto> UpdateSettingsAsync(DocumentSettingsDto request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var settings = await db.Settings.FirstOrDefaultAsync(s => s.Id == GymSettings.SingletonId, ct);
        if (settings is null)
        {
            settings = new GymSettings();
            db.Settings.Add(settings);
        }

        if (request.GymName is not null)
        {
            settings.SetGymNameAndWeek(request.GymName, null, clock.UtcNow);
        }

        settings.SetDocumentInfo(request.LegalName, request.Address, request.Phone, request.ManagerName, request.RegistrationNo, request.ContractNoticeDays, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return ToSettings(settings);
    }

    public static DocumentSettingsDto ToSettings(GymSettings s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return new(s.GymName, s.LegalName, s.Address, s.Phone, s.ManagerName, s.RegistrationNo, s.ContractNoticeDays);
    }

    public static DocumentGymInfo GymInfo(GymSettings s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return new(s.GymName, s.LegalName, s.Address, s.Phone, s.ManagerName, s.RegistrationNo);
    }

    // Templates

    /// <summary>The templates with their current version, in their order.</summary>
    public async Task<IReadOnlyList<DocumentTemplateDto>> ListAsync(CancellationToken ct = default)
    {
        var templates = await db.DocumentTemplates.AsNoTracking().OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync(ct);
        var current = await CurrentHeadsAsync(ct);
        var names = await NamesAsync(current.Values.Select(v => v.CreatedById), ct);
        return templates.Where(t => current.ContainsKey(t.Id)).Select(t => ToDto(t, current[t.Id], names)).ToList();
    }

    /// <summary>A template with the text of <paramref name="versionId"/> (default: the current version).</summary>
    public async Task<DocumentTemplateDetailDto> GetAsync(int id, int? versionId = null, CancellationToken ct = default)
    {
        var template = await TemplateAsync(id, ct);
        var heads = await HeadsAsync(id, ct);
        var current = heads.FirstOrDefault() ?? throw new NotFoundException("document_version_not_found", $"Template {id} has no text.");
        var wanted = versionId ?? current.Id;
        var version = await db.DocumentTemplateVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == wanted && v.TemplateId == id, ct)
            ?? throw new NotFoundException("document_version_not_found", $"Version {wanted} of template {id} does not exist.");
        var names = await NamesAsync([current.CreatedById, version.CreatedById], ct);
        var ar = DocumentJson.Sections(version.SectionsAr);
        var en = DocumentJson.Sections(version.SectionsEn);
        var unknown = DocumentText.KeysIn(ar.Concat(en)).Where(k => !DocumentPlaceholders.Keys.Contains(k)).ToList();
        return new DocumentTemplateDetailDto(ToDto(template, current, names), ToVersionDto(Head(version), current.Id, names), ar, en, unknown);
    }

    /// <summary>
    /// Saves a template's names and text: a new version when the text changed (numbered after the newest; the same text
    /// saves no new version). <c>invalid_template</c> for too many or too long sections.
    /// </summary>
    public async Task<DocumentTemplateDetailDto> SaveAsync(int id, SaveDocumentTemplateRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var template = await db.DocumentTemplates.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("document_template_not_found", $"Template {id} does not exist.");
        template.NameEn = Guard.Required(request.NameEn, "NameEn", DocumentTemplate.NameMaxLength);
        template.NameAr = Guard.Required(request.NameAr, "NameAr", DocumentTemplate.NameMaxLength);
        template.IsActive = request.IsActive;
        var ar = DocumentJson.Write(Clean(request.SectionsAr));
        var en = DocumentJson.Write(Clean(request.SectionsEn));
        await AddVersionAsync(template.Id, ar, en, isDefault: false, Guard.Optional(request.Note, "Note", DocumentTemplateVersion.NoteMaxLength), staffId, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, null, ct);
    }

    /// <summary>The built-in text and names again, as a new version marked default (nothing new when the text is already the default).</summary>
    public async Task<DocumentTemplateDetailDto> RestoreDefaultAsync(int id, int staffId, CancellationToken ct = default)
    {
        var template = await db.DocumentTemplates.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("document_template_not_found", $"Template {id} does not exist.");
        var builtIn = DocumentDefaults.For(template.Code)
            ?? throw new DomainException("no_default_text", "This template has no built-in text.");
        template.NameEn = builtIn.NameEn;
        template.NameAr = builtIn.NameAr;
        await AddVersionAsync(template.Id, DocumentJson.Write(Clean(builtIn.SectionsAr)), DocumentJson.Write(Clean(builtIn.SectionsEn)), isDefault: true, null, staffId, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, null, ct);
    }

    /// <summary>The versions of a template, newest first.</summary>
    public async Task<IReadOnlyList<DocumentVersionDto>> VersionsAsync(int templateId, CancellationToken ct = default)
    {
        _ = await TemplateAsync(templateId, ct);
        var heads = await HeadsAsync(templateId, ct);
        var names = await NamesAsync(heads.Select(h => h.CreatedById), ct);
        var currentId = heads.FirstOrDefault()?.Id ?? 0;
        return heads.Select(h => ToVersionDto(h, currentId, names)).ToList();
    }

    public async Task<DocumentVersionDetailDto> VersionAsync(int versionId, CancellationToken ct = default)
    {
        var version = await db.DocumentTemplateVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == versionId, ct)
            ?? throw new NotFoundException("document_version_not_found", $"Version {versionId} does not exist.");
        var currentId = (await HeadsAsync(version.TemplateId, ct)).First().Id;
        var names = await NamesAsync([version.CreatedById], ct);
        return new DocumentVersionDetailDto(ToVersionDto(Head(version), currentId, names), DocumentJson.Sections(version.SectionsAr), DocumentJson.Sections(version.SectionsEn));
    }

    /// <summary>The current version's id of a template (a station pins it on an acceptance).</summary>
    public async Task<int> CurrentVersionIdAsync(int templateId, CancellationToken ct = default) =>
        (await HeadsAsync(templateId, ct)).FirstOrDefault()?.Id
        ?? throw new NotFoundException("document_template_not_found", $"Template {templateId} does not exist.");

    // Printing

    /// <summary>
    /// The print model of a template in a language, filled for a member or a staff member (or blank lines), of a version
    /// (default: the current one), or of an acceptance (its version, its subject, its signature and day).
    /// </summary>
    /// <param name="includePay">False: the salary and the allowance are left blank (a login without the pay permissions).</param>
    public async Task<DocumentPrintDto> PrintAsync(int templateId, DocumentPrintOptions? options, bool includePay = true, CancellationToken ct = default)
    {
        options ??= new DocumentPrintOptions();
        var language = Guard.Defined(options.Language, "Language");
        var template = await TemplateAsync(templateId, ct);
        DocumentAcceptance? acceptance = null;
        if (options.AcceptanceId is { } acceptanceId)
        {
            acceptance = await db.DocumentAcceptances.AsNoTracking().FirstOrDefaultAsync(a => a.Id == acceptanceId && a.TemplateId == templateId, ct)
                ?? throw new NotFoundException("acceptance_not_found", $"Acceptance {acceptanceId} of template {templateId} does not exist.");
        }

        var versionId = acceptance?.TemplateVersionId ?? options.VersionId ?? await CurrentVersionIdAsync(templateId, ct);
        var version = await db.DocumentTemplateVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == versionId && v.TemplateId == templateId, ct)
            ?? throw new NotFoundException("document_version_not_found", $"Version {versionId} of template {templateId} does not exist.");
        DateOnly? signedOn = acceptance is null ? null : clock.ToLocalDate(acceptance.AcceptedAt);
        var context = await ContextAsync(acceptance?.StaffId ?? options.StaffId, acceptance?.MemberId ?? options.MemberId, signedOn ?? clock.Today, null, ct);
        if (!includePay && context.Staff is { } staff)
        {
            context = context with { Staff = staff with { Salary = null, Allowance = null } };
        }

        var sections = DocumentText.Resolve(
            DocumentJson.Sections(language == DocumentLanguage.En ? version.SectionsEn : version.SectionsAr), DocumentPlaceholders.Values(context, language));
        var title = language == DocumentLanguage.En ? template.NameEn : template.NameAr;
        var reference = DocumentRender.Label("version", language) + " " + version.Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return DocumentRender.Print(new DocumentPrintInput(
            template.Code, title, language, context.Gym, sections,
            DocumentRender.SignaturesFor(template.Code, template.Audience, context, language, acceptance?.Signature, signedOn),
            reference, context.Gym.Name + " · " + title + " · " + reference, options.Logo, null, clock.UtcNow));
    }

    /// <summary>
    /// What the placeholders are filled from: the gym's details, <paramref name="today"/>, a staff member (his position's
    /// pay in the month of <paramref name="payMonth"/>, default today's; server only) and / or a member.
    /// </summary>
    public async Task<DocumentContext> ContextAsync(int? staffId, Guid? memberId, DateOnly today, DateOnly? payMonth, CancellationToken ct = default)
    {
        var settings = await new SettingsService(db, clock).GetAsync(ct);
        var staff = staffId is { } sid ? await StaffInfoAsync(sid, payMonth ?? today, ct) : null;
        var member = memberId is { } mid ? await MemberInfoAsync(mid, ct) : null;
        return new DocumentContext(GymInfo(settings), today, staff, member);
    }

    public async Task<DocumentStaffInfo> StaffInfoAsync(int staffId, DateOnly month, CancellationToken ct = default)
    {
        var s = await db.Staff.AsNoTracking().FirstOrDefaultAsync(x => x.Id == staffId, ct)
            ?? throw new NotFoundException("staff_not_found", $"Staff member {staffId} does not exist.");
        var nationalNo = await db.StaffCards.AsNoTracking().Where(c => c.Id == staffId).Select(c => c.NationalNo).FirstOrDefaultAsync(ct);
        var position = s.PositionId is { } positionId ? await db.Positions.AsNoTracking().FirstOrDefaultAsync(p => p.Id == positionId, ct) : null;
        var shift = s.ShiftId is { } shiftId ? await db.WorkShifts.AsNoTracking().FirstOrDefaultAsync(w => w.Id == shiftId, ct) : null;
        decimal? salary = null;
        Currency? currency = null;
        int? hours = null;
        int? leave = null;
        decimal? allowance = null;
        Currency? allowanceCurrency = null;
        if (db.Scope == ModelScope.Server)
        {
            // The pay is server only (never on a station).
            if (position is not null)
            {
                var terms = PayrollRules.TermsFor(await db.PositionTerms.AsNoTracking().Where(t => t.PositionId == position.Id).ToListAsync(ct), month);
                if (terms is not null)
                {
                    salary = terms.MonthlySalary;
                    currency = terms.Currency;
                    hours = terms.MonthlyHours;
                    leave = terms.AnnualLeaveDays;
                }
            }

            var pay = await db.StaffPay.AsNoTracking().FirstOrDefaultAsync(p => p.Id == staffId, ct);
            allowance = pay?.MonthlyAllowance ?? 0m;
            allowanceCurrency = pay?.Currency ?? currency;
            if (pay is not null && leave is not null)
            {
                leave += pay.ExtraLeaveDays;
            }
        }

        return new DocumentStaffInfo(
            s.Id, s.FullName, nationalNo, s.Phone, s.HiredOn, position?.NameEn, position?.NameAr, salary, currency, allowance, allowanceCurrency, hours,
            shift?.NameEn, shift?.NameAr, shift?.Start, shift?.End, s.DayOff, leave);
    }

    public async Task<DocumentMemberInfo> MemberInfoAsync(Guid memberId, CancellationToken ct = default)
    {
        var m = await db.Members.AsNoTracking().FirstOrDefaultAsync(x => x.Id == memberId, ct)
            ?? throw new NotFoundException("member_not_found", $"Member {memberId} does not exist.");
        return new DocumentMemberInfo(m.Id, m.FullName, m.MemberNo > 0 ? m.MemberNo : null, m.Phone, m.NationalNo);
    }

    // Acceptances

    /// <summary>
    /// Records an acceptance (never required by anything): a member or a staff member (exactly one, <c>validation</c>), the
    /// version shown (default: the current one; <c>invalid_version</c> when it is another template's), an optional PNG
    /// signature. The same id again (a station sending it twice) changes nothing.
    /// </summary>
    public async Task<DocumentAcceptanceDto> AcceptAsync(AcceptDocumentRequest request, int recordedById, string? station, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = request.Id ?? Guid.CreateVersion7();
        if (await db.DocumentAcceptances.AsNoTracking().AnyAsync(a => a.Id == id, ct))
        {
            return await AcceptanceAsync(id, ct);
        }

        if ((request.MemberId is null) == (request.StaffId is null))
        {
            throw new DomainException("validation", "Give a member or a staff member.");
        }

        var template = await TemplateAsync(request.TemplateId, ct);
        int versionId;
        if (request.VersionId is { } wanted)
        {
            versionId = await db.DocumentTemplateVersions.AsNoTracking().AnyAsync(v => v.Id == wanted && v.TemplateId == template.Id, ct)
                ? wanted
                : throw new DomainException("invalid_version", $"Version {wanted} is not a version of template {template.Id}.");
        }
        else
        {
            versionId = await CurrentVersionIdAsync(template.Id, ct);
        }

        if (request.MemberId is { } memberId && !await db.Members.AsNoTracking().AnyAsync(m => m.Id == memberId, ct))
        {
            throw new NotFoundException("member_not_found", $"Member {memberId} does not exist.");
        }

        if (request.StaffId is { } staffId && !await db.Staff.AsNoTracking().AnyAsync(s => s.Id == staffId, ct))
        {
            throw new NotFoundException("staff_not_found", $"Staff member {staffId} does not exist.");
        }

        var signature = request.Signature is { Length: > 0 } png ? png : null;
        ContractRules.CheckSignature(signature);
        var place = string.IsNullOrWhiteSpace(station) ? request.Station : station;
        db.DocumentAcceptances.Add(new DocumentAcceptance
        {
            Id = id,
            TemplateId = template.Id,
            TemplateVersionId = versionId,
            MemberId = request.MemberId,
            StaffId = request.StaffId,
            Language = Guard.Defined(request.Language, "Language"),
            Context = Guard.Defined(request.Context, "Context"),
            AcceptedAt = clock.UtcNow,
            Station = place is { Length: > 0 } p ? p.Trim()[..Math.Min(p.Trim().Length, DocumentAcceptance.StationMaxLength)] : null,
            RecordedById = recordedById,
            HasSignature = signature is not null,
            Signature = signature,
            Note = Guard.Optional(request.Note, "Note", DocumentAcceptance.NoteMaxLength),
        });
        await db.SaveChangesAsync(ct);
        return await AcceptanceAsync(id, ct);
    }

    public async Task<DocumentAcceptanceDto> AcceptanceAsync(Guid id, CancellationToken ct = default) =>
        (await ToDtosAsync(await Rows(db.DocumentAcceptances.AsNoTracking().Where(a => a.Id == id)).ToListAsync(ct), ct)).FirstOrDefault()
        ?? throw new NotFoundException("acceptance_not_found", $"Acceptance {id} does not exist.");

    /// <summary>The acceptances of a member, a staff member and / or a template, newest first (at most 500).</summary>
    public async Task<IReadOnlyList<DocumentAcceptanceDto>> AcceptancesAsync(Guid? memberId, int? staffId, int? templateId, CancellationToken ct = default)
    {
        var query = db.DocumentAcceptances.AsNoTracking();
        if (memberId is { } m)
        {
            query = query.Where(a => a.MemberId == m);
        }

        if (staffId is { } s)
        {
            query = query.Where(a => a.StaffId == s);
        }

        if (templateId is { } t)
        {
            query = query.Where(a => a.TemplateId == t);
        }

        var rows = await Rows(query.OrderByDescending(a => a.AcceptedAt).ThenByDescending(a => a.Id).Take(500)).ToListAsync(ct);
        return await ToDtosAsync(rows, ct);
    }

    /// <summary>
    /// Where a member (the member terms and the privacy policy) or a staff member (the company policy and the privacy policy)
    /// stands: each active template's current version and his newest acceptance.
    /// </summary>
    public async Task<IReadOnlyList<AcceptanceStatusDto>> AcceptanceStatusAsync(Guid? memberId, int? staffId, CancellationToken ct = default)
    {
        if ((memberId is null) == (staffId is null))
        {
            throw new DomainException("validation", "Give a member or a staff member.");
        }

        var audience = memberId is not null ? DocumentAudience.Members : DocumentAudience.Staff;
        var templates = await db.DocumentTemplates.AsNoTracking()
            .Where(t => t.IsActive && t.Code != DocumentCodes.EmploymentContract && (t.Audience == audience || t.Audience == DocumentAudience.Everyone))
            .OrderBy(t => t.SortOrder).ThenBy(t => t.Id)
            .ToListAsync(ct);
        var current = await CurrentHeadsAsync(ct);
        var acceptances = await AcceptancesAsync(memberId, staffId, null, ct);
        return templates
            .Where(t => current.ContainsKey(t.Id))
            .Select(t => new AcceptanceStatusDto(
                t.Id, t.Code, t.NameEn, t.NameAr, current[t.Id].Id, current[t.Id].Number, acceptances.FirstOrDefault(a => a.TemplateId == t.Id)))
            .ToList();
    }

    /// <summary>An acceptance's signature image (null when none; on a station only one not synced yet).</summary>
    public async Task<byte[]?> AcceptanceSignatureAsync(Guid id, CancellationToken ct = default)
    {
        var row = await db.DocumentAcceptances.AsNoTracking().Where(a => a.Id == id).Select(a => new { a.Signature }).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("acceptance_not_found", $"Acceptance {id} does not exist.");
        return row.Signature is { Length: > 0 } image ? image : null;
    }

    // Shared

    /// <summary>Checks and tidies sections (<c>invalid_template</c>; <see cref="DocumentText.Clean"/>).</summary>
    public static IReadOnlyList<DocumentSection> Clean(IReadOnlyList<DocumentSection>? sections) => DocumentText.Clean(sections);

    /// <summary>Adds a new version when the text differs from the current one (to the context; the caller saves).</summary>
    private async Task AddVersionAsync(int templateId, string ar, string en, bool isDefault, string? note, int? staffId, CancellationToken ct)
    {
        if (ar.Length > DocumentTemplateVersion.SectionsMaxLength || en.Length > DocumentTemplateVersion.SectionsMaxLength)
        {
            throw new DomainException("invalid_template", "The document is too long.");
        }

        var current = await db.DocumentTemplateVersions.AsNoTracking()
            .Where(v => v.TemplateId == templateId)
            .OrderByDescending(v => v.Number)
            .Select(v => new { v.Number, v.SectionsAr, v.SectionsEn })
            .FirstOrDefaultAsync(ct);
        if (current is not null && current.SectionsAr == ar && current.SectionsEn == en)
        {
            return;
        }

        db.DocumentTemplateVersions.Add(new DocumentTemplateVersion
        {
            TemplateId = templateId,
            Number = (current?.Number ?? 0) + 1,
            SectionsAr = ar,
            SectionsEn = en,
            IsDefault = isDefault,
            Note = note,
            CreatedById = staffId,
            CreatedAt = clock.UtcNow,
        });
    }

    private async Task<DocumentTemplate> TemplateAsync(int id, CancellationToken ct) =>
        await db.DocumentTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct)
        ?? throw new NotFoundException("document_template_not_found", $"Template {id} does not exist.");

    /// <summary>The versions of a template without their text, newest first.</summary>
    private async Task<List<VersionHead>> HeadsAsync(int templateId, CancellationToken ct) =>
        await db.DocumentTemplateVersions.AsNoTracking()
            .Where(v => v.TemplateId == templateId)
            .OrderByDescending(v => v.Number)
            .Select(v => new VersionHead(v.Id, v.TemplateId, v.Number, v.IsDefault, v.Note, v.CreatedById, v.CreatedAt))
            .ToListAsync(ct);

    /// <summary>The current (newest) version of every template, without the text.</summary>
    private async Task<Dictionary<int, VersionHead>> CurrentHeadsAsync(CancellationToken ct)
    {
        var heads = await db.DocumentTemplateVersions.AsNoTracking()
            .Select(v => new VersionHead(v.Id, v.TemplateId, v.Number, v.IsDefault, v.Note, v.CreatedById, v.CreatedAt))
            .ToListAsync(ct);
        return heads.GroupBy(h => h.TemplateId).ToDictionary(g => g.Key, g => g.OrderByDescending(h => h.Number).First());
    }

    private async Task<Dictionary<int, string>> NamesAsync(IEnumerable<int?> ids, CancellationToken ct)
    {
        var wanted = ids.Where(i => i is not null).Select(i => i!.Value).Distinct().ToList();
        return wanted.Count == 0
            ? []
            : await db.Staff.AsNoTracking().Where(s => wanted.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.FullName, ct);
    }

    private static DocumentTemplateDto ToDto(DocumentTemplate t, VersionHead current, IReadOnlyDictionary<int, string> names)
    {
        var builtIn = DocumentDefaults.For(t.Code);
        return new DocumentTemplateDto(
            t.Id, t.Code, t.Audience, t.NameEn, t.NameAr, t.SortOrder, t.IsActive, current.Id, current.Number, current.IsDefault, current.CreatedAt,
            current.CreatedById is { } by ? names.GetValueOrDefault(by) : null, builtIn?.DescriptionEn ?? "", builtIn?.DescriptionAr ?? "");
    }

    private static DocumentVersionDto ToVersionDto(VersionHead h, int currentId, IReadOnlyDictionary<int, string> names) =>
        new(h.Id, h.TemplateId, h.Number, h.IsDefault, h.Id == currentId, h.Note, h.CreatedById is { } by ? names.GetValueOrDefault(by) : null, h.CreatedAt);

    private static VersionHead Head(DocumentTemplateVersion v) => new(v.Id, v.TemplateId, v.Number, v.IsDefault, v.Note, v.CreatedById, v.CreatedAt);

    private static IQueryable<AcceptanceRow> Rows(IQueryable<DocumentAcceptance> query) =>
        query.Select(a => new AcceptanceRow(
            a.Id, a.TemplateId, a.TemplateVersionId, a.MemberId, a.StaffId, a.Language, a.Context, a.AcceptedAt, a.Station, a.RecordedById, a.HasSignature, a.Note));

    private async Task<IReadOnlyList<DocumentAcceptanceDto>> ToDtosAsync(List<AcceptanceRow> rows, CancellationToken ct)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var templates = await db.DocumentTemplates.AsNoTracking().ToDictionaryAsync(t => t.Id, ct);
        var versionIds = rows.Select(r => r.VersionId).Distinct().ToList();
        var numbers = await db.DocumentTemplateVersions.AsNoTracking().Where(v => versionIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, v => v.Number, ct);
        var current = await CurrentHeadsAsync(ct);
        var memberIds = rows.Where(r => r.MemberId is not null).Select(r => r.MemberId!.Value).Distinct().ToList();
        Dictionary<Guid, string> members = memberIds.Count == 0
            ? []
            : (await db.Members.AsNoTracking().Where(m => memberIds.Contains(m.Id)).Select(m => new { m.Id, m.FirstName, m.FatherName, m.LastName }).ToListAsync(ct))
                .ToDictionary(m => m.Id, m => Member.JoinNames(m.FirstName, m.FatherName, m.LastName));
        var staff = await NamesAsync(rows.Select(r => r.StaffId).Concat(rows.Select(r => r.RecordedById)), ct);
        return rows.Select(r =>
        {
            var template = templates.GetValueOrDefault(r.TemplateId);
            return new DocumentAcceptanceDto(
                r.Id, r.TemplateId, template?.Code ?? "", template?.NameEn ?? "", template?.NameAr ?? "", r.VersionId, numbers.GetValueOrDefault(r.VersionId),
                current.TryGetValue(r.TemplateId, out var head) && head.Id == r.VersionId,
                r.MemberId, r.MemberId is { } m ? members.GetValueOrDefault(m) : null,
                r.StaffId, r.StaffId is { } s ? staff.GetValueOrDefault(s) : null,
                r.Language, r.Context, r.AcceptedAt, r.Station, r.RecordedById is { } by ? staff.GetValueOrDefault(by) : null, r.HasSignature, r.Note);
        }).ToList();
    }

    private sealed record VersionHead(int Id, int TemplateId, int Number, bool IsDefault, string? Note, int? CreatedById, DateTime CreatedAt);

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
        int? RecordedById,
        bool HasSignature,
        string? Note);
}

/// <summary>The JSON columns of the documents (sections, the contracts' snapshot and the manager's values).</summary>
public static class DocumentJson
{
    public static IReadOnlyList<DocumentSection> Sections(string? json) =>
        string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<List<DocumentSection>>(json, GymJson.Options) ?? [];

    public static string Write(IEnumerable<DocumentSection> sections) => JsonSerializer.Serialize(sections.ToList(), GymJson.Options);

    public static IReadOnlyDictionary<string, string> Map(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(JsonSerializer.Deserialize<Dictionary<string, string>>(json, GymJson.Options) ?? [], StringComparer.Ordinal);

    public static string Write(IReadOnlyDictionary<string, string> map) =>
        JsonSerializer.Serialize(map.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal), GymJson.Options);

    public static DocumentContext? Context(string? json) =>
        string.IsNullOrWhiteSpace(json) || json.Trim() == "{}" ? null : JsonSerializer.Deserialize<DocumentContext>(json, GymJson.Options);

    public static string Write(DocumentContext context) => JsonSerializer.Serialize(context, GymJson.Options);
}
