namespace Gym.Infrastructure.Services;

/// <summary>
/// Recurring allowances and deductions (H2): an amount (in the input currency) or a percent of the base salary, for all
/// staff, a position or one staff member, from a month to an optional last month. Every payroll draft of a month they cover
/// shows them as their own lines; a paid month keeps what it was paid with, so a rule changed or deleted later changes only
/// the drafts. Server only.
/// </summary>
public sealed class PayRuleService(GymDbContext db, GymClock clock, SettingsService settings)
{
    public async Task<IReadOnlyList<PayRuleDto>> ListAsync(bool includeInactive, CancellationToken ct = default)
    {
        var rules = await db.PayRules.AsNoTracking().Include(r => r.Type)
            .Where(r => includeInactive || r.IsActive)
            .OrderBy(r => r.Scope).ThenBy(r => r.FromMonth).ThenBy(r => r.Id)
            .ToListAsync(ct);
        return await ToDtosAsync(rules, ct);
    }

    public async Task<PayRuleDto> CreateAsync(SavePayRuleRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var rule = new PayRule { CreatedById = byId, CreatedAt = clock.UtcNow };
        await ApplyAsync(rule, request, ct);
        db.PayRules.Add(rule);
        await db.SaveChangesAsync(ct);
        return await GetAsync(rule.Id, ct);
    }

    public async Task<PayRuleDto> UpdateAsync(int id, SavePayRuleRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var rule = await FindAsync(id, ct);
        await ApplyAsync(rule, request, ct);
        rule.UpdatedById = byId;
        rule.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Removes a rule: the drafts lose its lines; a paid month keeps them.</summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        db.PayRules.Remove(await FindAsync(id, ct));
        await db.SaveChangesAsync(ct);
    }

    private async Task<PayRuleDto> GetAsync(int id, CancellationToken ct) =>
        (await ToDtosAsync(await db.PayRules.AsNoTracking().Include(r => r.Type).Where(r => r.Id == id).ToListAsync(ct), ct)).Single();

    private async Task ApplyAsync(PayRule rule, SavePayRuleRequest request, CancellationToken ct)
    {
        var type = await db.PayItemTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.TypeId, ct)
            ?? throw new NotFoundException("pay_item_type_not_found", $"Pay item type {request.TypeId} does not exist.");
        var scope = Guard.Defined(request.Scope, "Scope");
        var currency = request.Amount is not null && rule.Id != 0 && rule.Amount == request.Amount ? rule.Currency : await settings.GetInputCurrencyAsync(ct);
        int? positionId = scope == PayRuleScope.Position ? request.PositionId : null;
        int? staffId = scope == PayRuleScope.Staff ? request.StaffId : null;
        ListRules.CheckRule(request.Amount, request.Percent, currency, scope, positionId, staffId, request.FromMonth, request.ToMonth);
        if (positionId is { } p && !await db.Positions.AnyAsync(x => x.Id == p, ct))
        {
            throw new NotFoundException("position_not_found", $"Position {p} does not exist.");
        }

        if (staffId is { } s && !await db.Staff.AnyAsync(x => x.Id == s, ct))
        {
            throw new NotFoundException("staff_not_found", $"Staff member {s} does not exist.");
        }

        rule.TypeId = type.Id;
        rule.Scope = scope;
        rule.PositionId = positionId;
        rule.StaffId = staffId;
        rule.Amount = request.Amount is { } amount ? CurrencyRules.Round(amount, currency) : null;
        rule.Percent = request.Percent is { } percent ? Math.Round(percent, 3, MidpointRounding.AwayFromZero) : null;
        rule.Currency = currency;
        rule.FromMonth = ListRules.MonthOf(request.FromMonth);
        rule.ToMonth = request.ToMonth is { } to ? ListRules.MonthOf(to) : null;
        rule.Note = Guard.Optional(request.Note, "Note", PayRule.NoteMaxLength);
        rule.IsActive = request.IsActive;
    }

    private async Task<List<PayRuleDto>> ToDtosAsync(List<PayRule> rules, CancellationToken ct)
    {
        var staff = await db.Staff.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.FullName, ct);
        var positions = await db.Positions.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        return rules.Select(r =>
        {
            var position = r.PositionId is { } p ? positions.GetValueOrDefault(p) : null;
            return new PayRuleDto(
                r.Id, r.TypeId, r.Type?.NameEn ?? "", r.Type?.NameAr ?? "", r.Type?.Kind ?? PayItemKind.Allowance, r.Amount, r.Percent, r.Currency, r.Scope,
                r.PositionId, position?.NameEn, position?.NameAr, r.StaffId, r.StaffId is { } s ? staff.GetValueOrDefault(s) : null,
                r.FromMonth, r.ToMonth, r.Note, r.IsActive, staff.GetValueOrDefault(r.CreatedById, ""), r.CreatedAt);
        }).ToList();
    }

    private async Task<PayRule> FindAsync(int id, CancellationToken ct) =>
        await db.PayRules.FindAsync([id], ct) ?? throw new NotFoundException("pay_rule_not_found", $"Pay rule {id} does not exist.");
}
