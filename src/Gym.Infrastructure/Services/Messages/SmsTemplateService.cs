namespace Gym.Infrastructure.Services;

/// <summary>The templates: Syriatel approves the text and gives a code, the management adds both here.</summary>
public sealed class SmsTemplateService(GymDbContext db, GymClock clock, SettingsService gym)
{
    /// <summary>The document code of the letter (<see cref="LetterAsync"/>).</summary>
    public const string LetterCode = "sms-letter";

    public async Task<IReadOnlyList<SmsTemplateDto>> ListAsync(CancellationToken ct = default)
    {
        var used = await db.SmsRules.AsNoTracking().Where(r => r.Enabled && r.TemplateId != null).Select(r => r.TemplateId!.Value).ToListAsync(ct);
        return (await db.SmsTemplates.AsNoTracking().OrderBy(t => t.Id).ToListAsync(ct)).Select(t => ToDto(t, used.Contains(t.Id))).ToList();
    }

    public async Task<SmsTemplateDto> CreateAsync(SaveSmsTemplateRequest request, int staffId, CancellationToken ct = default)
    {
        var template = new SmsTemplate { CreatedAt = clock.UtcNow };
        Apply(template, request, staffId);
        db.SmsTemplates.Add(template);
        await using var transaction = await Transactions.BeginAsync(db, ct);
        await db.SaveChangesOrConflictAsync(ct);
        Audit(staffId, AuditActions.MessageTemplate, template);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ToDto(template, false);
    }

    public async Task<SmsTemplateDto> UpdateAsync(int id, SaveSmsTemplateRequest request, int staffId, CancellationToken ct = default)
    {
        var template = await FindAsync(id, ct);
        Apply(template, request, staffId);
        Audit(staffId, AuditActions.MessageTemplate, template);
        await db.SaveChangesOrConflictAsync(ct);
        return ToDto(template, await db.SmsRules.AnyAsync(r => r.Enabled && r.TemplateId == id, ct));
    }

    /// <summary>
    /// Deletes a template. The log keeps its texts; an automatic message that used it has none then and does not run. A ready
    /// draft comes back at the next start, so it is stopped instead.
    /// </summary>
    public async Task DeleteAsync(int id, int staffId, CancellationToken ct = default)
    {
        var template = await FindAsync(id, ct);
        Audit(staffId, AuditActions.MessageTemplateDelete, template);
        if (template.Key is null)
        {
            db.SmsTemplates.Remove(template);
        }
        else
        {
            template.State = SmsTemplateState.Stopped;
            template.StateDate = clock.Today;
            template.UpdatedAt = clock.UtcNow;
            template.UpdatedById = staffId;
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>One page with the chosen templates for Syriatel, to be stamped and signed; always in Arabic.</summary>
    public async Task<DocumentPrintDto> LetterAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var templates = await db.SmsTemplates.AsNoTracking().Where(t => ids.Contains(t.Id)).OrderBy(t => t.Id).ToListAsync(ct);
        if (templates.Count == 0)
        {
            throw new DomainException("sms_no_templates", "Choose at least one template.");
        }

        var settings = await gym.GetAsync(ct);
        var sender = (await SmsSettingsService.ReadAsync(db, ct)).Sender;
        return SmsLetter.Print(DocumentService.GymInfo(settings), sender, templates.Select(t => ToDto(t, false)).ToList(), clock.Today, clock.UtcNow);
    }

    internal static SmsTemplateDto ToDto(SmsTemplate t, bool isUsed) =>
        new(t.Id, t.Key, t.Name, t.Code, t.Text, t.BlankDefs(), t.State, t.Notes, t.StateDate, t.UpdatedAt, isUsed);

    private async Task<SmsTemplate> FindAsync(int id, CancellationToken ct) =>
        await db.SmsTemplates.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("sms_template_not_found", $"Template {id} does not exist.");

    private void Apply(SmsTemplate template, SaveSmsTemplateRequest request, int staffId)
    {
        ArgumentNullException.ThrowIfNull(request);
        var state = Guard.Defined(request.State, "State");
        template.Name = Guard.Required(request.Name, "Name", SmsTemplate.NameMaxLength);
        template.Code = Guard.Optional(request.Code, "Code", SmsTemplate.CodeMaxLength);
        template.Text = Guard.Required(request.Text, "Text", SmsText.MaxLength);
        template.Notes = Guard.Optional(request.Notes, "Notes", SmsTemplate.NotesMaxLength);
        template.StateDate = request.StateDate ?? (state == template.State ? template.StateDate : clock.Today);
        template.State = state;

        // Exactly the blanks the text has, in order; one nobody chose is typed when sending.
        var chosen = (request.Blanks ?? []).GroupBy(b => b.Number).ToDictionary(g => g.Key, g => g.Last());
        template.Blanks = SmsJson.Write(SmsText.Blanks(template.Text)
            .Select(n => chosen.TryGetValue(n, out var blank)
                ? new SmsBlankDef(n, Guard.Defined(blank.Source, "Blank"), blank.Source == SmsBlank.Typed ? Guard.Optional(blank.Label, "Label", 60) : null)
                : new SmsBlankDef(n, SmsBlank.Typed))
            .ToList());
        template.UpdatedAt = clock.UtcNow;
        template.UpdatedById = staffId;
    }

    private void Audit(int staffId, string action, SmsTemplate template) =>
        AuditService.Add(
            db, clock.UtcNow, staffId, action, AuditEntities.Messages, "template " + template.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            null, template.Name, $"state={template.State}; code={template.Code ?? "-"}");
}

/// <summary>The four ready drafts, the three automatic messages (off) and the settings row (off, test mode), added when missing.</summary>
public static class SmsSeeds
{
    public const string EndingSoon = "ending-soon";
    public const string Ended = "ended";
    public const string StillAttending = "still-attending";
    public const string Welcome = "welcome";

    /// <summary>In the gym's name (blank (3) or (2)), each short enough for two Arabic messages at most.</summary>
    public static IReadOnlyList<SmsTemplate> Templates() =>
    [
        Draft(EndingSoon, "قرب انتهاء الاشتراك", "مرحبًا (1)، ينتهي اشتراكك في (3) بتاريخ (2). ننتظرك لتجديده.", SmsBlank.FirstName, SmsBlank.EndDate, SmsBlank.GymName),
        Draft(Ended, "انتهى الاشتراك", "مرحبًا (1)، انتهى اشتراكك في (3) بتاريخ (2). يسعدنا أن تعود إلينا.", SmsBlank.FirstName, SmsBlank.EndDate, SmsBlank.GymName),
        Draft(StillAttending, "انتهى الاشتراك وما زال يحضر", "مرحبًا (1)، انتهى اشتراكك في (3) بتاريخ (2). نرجو تجديده في زيارتك القادمة.", SmsBlank.FirstName, SmsBlank.EndDate, SmsBlank.GymName),
        Draft(Welcome, "ترحيب بمشترك جديد", "أهلًا بك (1) في (2). اشتراكك ساري حتى (3). نتمنى لك تمرينًا موفقًا.", SmsBlank.FirstName, SmsBlank.GymName, SmsBlank.EndDate),
    ];

    public static IReadOnlyList<SmsRule> Rules() =>
    [
        new() { Kind = SmsRuleKind.EndingSoon, Days = [3] },
        new() { Kind = SmsRuleKind.StillAttending, Days = [3] },
        new() { Kind = SmsRuleKind.Welcome },
    ];

    public static async Task SeedAsync(GymDbContext db, DateTime nowUtc, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (!await db.SmsSettings.AnyAsync(ct))
        {
            db.SmsSettings.Add(new SmsSettings { Epoch = await db.SyncMeta.Select(m => (Guid?)m.Epoch).FirstOrDefaultAsync(ct) });
        }

        var keys = await db.SmsTemplates.Where(t => t.Key != null).Select(t => t.Key!).ToListAsync(ct);
        foreach (var template in Templates().Where(t => !keys.Contains(t.Key!)))
        {
            template.CreatedAt = nowUtc;
            template.UpdatedAt = nowUtc;
            db.SmsTemplates.Add(template);
            await db.SaveChangesAsync(ct); // One by one: the pages list them in this order.
        }

        await db.SaveChangesAsync(ct);

        var kinds = await db.SmsRules.Select(r => r.Kind).ToListAsync(ct);
        var missing = Rules().Where(r => !kinds.Contains(r.Kind)).ToList();
        if (missing.Count == 0)
        {
            return;
        }

        var templates = await db.SmsTemplates.Where(t => t.Key != null).ToDictionaryAsync(t => t.Key!, t => t.Id, ct);
        foreach (var rule in missing)
        {
            rule.TemplateId = templates[rule.Kind switch
            {
                SmsRuleKind.EndingSoon => EndingSoon,
                SmsRuleKind.StillAttending => StillAttending,
                _ => Welcome,
            }];
        }

        db.SmsRules.AddRange(missing);
        await db.SaveChangesAsync(ct);
    }

    private static SmsTemplate Draft(string key, string name, string text, params SmsBlank[] blanks) => new()
    {
        Key = key,
        Name = name,
        Text = text,
        Blanks = SmsJson.Write(blanks.Select((b, i) => new SmsBlankDef(i + 1, b)).ToList()),
        State = SmsTemplateState.Draft,
    };
}
