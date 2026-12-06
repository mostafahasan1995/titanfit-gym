namespace Gym.Infrastructure.Services;

/// <summary>
/// The four built-in templates (H3), added at the start when missing (by code), each with its default Arabic and English
/// text as version 1. The manager's later versions are never touched.
/// </summary>
public static class DocumentSeeds
{
    public static async Task SeedAsync(GymDbContext db, DateTime nowUtc, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        var codes = await db.DocumentTemplates.Select(t => t.Code).ToListAsync(ct);
        var added = new List<(DocumentTemplate Template, DocumentDefault Default)>();
        foreach (var builtIn in DocumentDefaults.All.Where(d => !codes.Contains(d.Code)))
        {
            var template = DocumentDefaults.NewTemplate(builtIn);
            db.DocumentTemplates.Add(template);
            added.Add((template, builtIn));
        }

        if (added.Count == 0)
        {
            return;
        }

        await db.SaveChangesAsync(ct);
        foreach (var (template, builtIn) in added)
        {
            db.DocumentTemplateVersions.Add(new DocumentTemplateVersion
            {
                TemplateId = template.Id,
                Number = 1,
                SectionsAr = DocumentJson.Write(DocumentService.Clean(builtIn.SectionsAr)),
                SectionsEn = DocumentJson.Write(DocumentService.Clean(builtIn.SectionsEn)),
                IsDefault = true,
                CreatedAt = nowUtc,
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
