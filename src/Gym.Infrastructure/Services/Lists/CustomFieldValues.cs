namespace Gym.Infrastructure.Services;

/// <summary>
/// The custom field values of members (synced to the Reception PCs; they travel with the member's create and edit, also
/// offline) and of staff (server only). Values are checked per kind and stored canonical; a blank value clears it; the
/// fields not listed keep their value. Always optional.
/// </summary>
public static class CustomFieldValues
{
    /// <summary>A member's values (only the ones he has), by the fields' order.</summary>
    public static async Task<IReadOnlyList<CustomFieldValueDto>> OfMemberAsync(GymDbContext db, Guid memberId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        var rows = await db.MemberFieldValues.AsNoTracking().Where(v => v.MemberId == memberId).ToListAsync(ct);
        return await OrderedAsync(db, rows.Select(r => (r.DefinitionId, r.Value)), ct);
    }

    /// <summary>A staff member's values (server only).</summary>
    public static async Task<IReadOnlyList<CustomFieldValueDto>> OfStaffAsync(GymDbContext db, int staffId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        var rows = await db.StaffFieldValues.AsNoTracking().Where(v => v.StaffId == staffId).ToListAsync(ct);
        return await OrderedAsync(db, rows.Select(r => (r.DefinitionId, r.Value)), ct);
    }

    /// <summary>Sets a member's values (null <paramref name="fields"/>: unchanged). Saved with the caller's SaveChanges.</summary>
    public static async Task ApplyToMemberAsync(GymDbContext db, Guid memberId, IReadOnlyList<CustomFieldValueDto>? fields, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (fields is null || fields.Count == 0)
        {
            return;
        }

        var values = await CheckAsync(db, CustomFieldEntity.Member, fields, ct);
        var rows = await db.MemberFieldValues.Where(v => v.MemberId == memberId).ToListAsync(ct);
        foreach (var (definitionId, value) in values)
        {
            var row = rows.FirstOrDefault(r => r.DefinitionId == definitionId);
            if (value is null)
            {
                if (row is not null)
                {
                    db.MemberFieldValues.Remove(row);
                }
            }
            else if (row is null)
            {
                db.MemberFieldValues.Add(new MemberFieldValue { MemberId = memberId, DefinitionId = definitionId, Value = value });
            }
            else if (row.Value != value)
            {
                row.Value = value;
            }
        }
    }

    /// <summary>Sets a staff member's values and saves them.</summary>
    public static async Task ApplyToStaffAsync(GymDbContext db, int staffId, IReadOnlyList<CustomFieldValueDto>? fields, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (!await db.Staff.AnyAsync(s => s.Id == staffId, ct))
        {
            throw new NotFoundException("staff_not_found", $"Staff member {staffId} does not exist.");
        }

        if (fields is null || fields.Count == 0)
        {
            return;
        }

        var values = await CheckAsync(db, CustomFieldEntity.Staff, fields, ct);
        var rows = await db.StaffFieldValues.Where(v => v.StaffId == staffId).ToListAsync(ct);
        foreach (var (definitionId, value) in values)
        {
            var row = rows.FirstOrDefault(r => r.DefinitionId == definitionId);
            if (value is null)
            {
                if (row is not null)
                {
                    db.StaffFieldValues.Remove(row);
                }
            }
            else if (row is null)
            {
                db.StaffFieldValues.Add(new StaffFieldValue { StaffId = staffId, DefinitionId = definitionId, Value = value });
            }
            else
            {
                row.Value = value;
            }
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>The canonical values (<c>invalid_field_value</c> for an unknown field, another entity's field or a wrong value).</summary>
    public static async Task<IReadOnlyList<(int DefinitionId, string? Value)>> CheckAsync(
        GymDbContext db, CustomFieldEntity entity, IReadOnlyList<CustomFieldValueDto> fields, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(fields);
        var ids = fields.Select(f => f.DefinitionId).Distinct().ToList();
        var definitions = await db.CustomFields.AsNoTracking().Where(d => ids.Contains(d.Id)).ToDictionaryAsync(d => d.Id, ct);
        var result = new List<(int, string?)>();
        foreach (var field in fields.GroupBy(f => f.DefinitionId).Select(g => g.Last()))
        {
            if (!definitions.TryGetValue(field.DefinitionId, out var definition) || definition.Entity != entity)
            {
                throw new DomainException("invalid_field_value", $"There is no such field ({field.DefinitionId}).");
            }

            var keys = ListService.OptionsOf(definition).Select(o => o.Key).ToList();
            result.Add((field.DefinitionId, ListRules.NormalizeFieldValue(definition.Kind, field.Value, keys, definition.LabelEn)));
        }

        return result;
    }

    private static async Task<IReadOnlyList<CustomFieldValueDto>> OrderedAsync(GymDbContext db, IEnumerable<(int DefinitionId, string Value)> rows, CancellationToken ct)
    {
        var list = rows.ToList();
        if (list.Count == 0)
        {
            return [];
        }

        var ids = list.Select(r => r.DefinitionId).ToList();
        var order = await db.CustomFields.AsNoTracking().Where(d => ids.Contains(d.Id))
            .Select(d => new { d.Id, d.SortOrder }).ToDictionaryAsync(d => d.Id, d => d.SortOrder, ct);
        return list
            .OrderBy(r => order.GetValueOrDefault(r.DefinitionId)).ThenBy(r => r.DefinitionId)
            .Select(r => new CustomFieldValueDto(r.DefinitionId, r.Value))
            .ToList();
    }
}
