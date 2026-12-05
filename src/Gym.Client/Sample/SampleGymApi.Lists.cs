using System.Net;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client.Sample;

/// <summary>
/// H2 dynamic lists in the sample (docs/PLAN.md "Dynamic staff, lists and network (H2)", decision 4): the built-in pay item
/// types (+ transport allowance, health insurance), leave types (+ marriage leave, paid, not from the balance; used once),
/// payment methods (+ a mobile wallet; every fourth seeded payment and sale by card), recurring pay rules from last month on
/// (social insurance 7 % for all, a trainers' transport allowance, one staff member's health insurance for last month only) and custom
/// fields (4 for members with values on several members, 2 for staff with values). The server's rules (ListRules).
/// </summary>
public sealed partial class SampleGymApi
{
    private readonly List<PayItemTypeDto> payItemTypes = [];
    private readonly List<LeaveTypeDto> leaveTypes = [];
    private readonly List<PaymentMethodDto> paymentMethods = [];
    private readonly List<CustomFieldDto> customFields = [];
    private readonly List<PayRuleDto> payRules = [];
    private readonly Dictionary<Guid, List<CustomFieldValueDto>> memberFields = [];
    private readonly Dictionary<int, List<CustomFieldValueDto>> staffFields = [];

    // Pay item types

    public Task<IReadOnlyList<PayItemTypeDto>> GetPayItemTypesAsync(bool includeInactive = false, CancellationToken ct = default) =>
        ListOf(payItemTypes.Where(t => includeInactive || t.IsActive).OrderBy(t => t.SortOrder).ThenBy(t => t.Id));

    public Task<PayItemTypeDto> CreatePayItemTypeAsync(SavePayItemTypeRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var type = new PayItemTypeDto(NextId(), null, request.Kind, Name(request.NameEn), Name(request.NameAr), request.SortOrder, request.IsActive);
        payItemTypes.Add(type);
        return Task.FromResult(type);
    }

    public Task<PayItemTypeDto> UpdatePayItemTypeAsync(int id, SavePayItemTypeRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var old = payItemTypes.FirstOrDefault(t => t.Id == id) ?? throw NotFound("pay_item_type_not_found", "No such type.");
        var type = old with
        {
            Kind = old.IsBuiltIn ? old.Kind : request.Kind,
            NameEn = Name(request.NameEn),
            NameAr = Name(request.NameAr),
            SortOrder = request.SortOrder,
            IsActive = request.IsActive,
        };
        payItemTypes[payItemTypes.IndexOf(old)] = type;
        return Task.FromResult(type);
    }

    // Leave types

    public Task<IReadOnlyList<LeaveTypeDto>> GetLeaveTypesAsync(bool includeInactive = false, CancellationToken ct = default) =>
        ListOf(leaveTypes.Where(t => includeInactive || t.IsActive).OrderBy(t => t.SortOrder).ThenBy(t => t.Id));

    public Task<LeaveTypeDto> CreateLeaveTypeAsync(SaveLeaveTypeRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var type = new LeaveTypeDto(NextId(), null, Name(request.NameEn), Name(request.NameAr), request.Paid, request.FromAnnualBalance, request.SortOrder, request.IsActive);
        leaveTypes.Add(type);
        return Task.FromResult(type);
    }

    public Task<LeaveTypeDto> UpdateLeaveTypeAsync(int id, SaveLeaveTypeRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var old = leaveTypes.FirstOrDefault(t => t.Id == id) ?? throw NotFound("leave_type_not_found", "No such leave type.");
        if (old.BuiltIn is { } kind && ((request.Paid, request.FromAnnualBalance) != LeaveTypeCodes.FlagsOf(kind) || !request.IsActive))
        {
            throw Bad("built_in_type", "A built-in leave type keeps its rules and stays active; it can be renamed.");
        }

        var type = old with
        {
            NameEn = Name(request.NameEn),
            NameAr = Name(request.NameAr),
            Paid = request.Paid,
            FromAnnualBalance = request.FromAnnualBalance,
            SortOrder = request.SortOrder,
            IsActive = request.IsActive,
        };
        leaveTypes[leaveTypes.IndexOf(old)] = type;
        return Task.FromResult(type);
    }

    // Payment methods

    public Task<IReadOnlyList<PaymentMethodDto>> GetPaymentMethodsAsync(bool includeInactive = false, CancellationToken ct = default) =>
        ListOf(paymentMethods.Where(m => includeInactive || m.IsActive).OrderBy(m => m.SortOrder).ThenBy(m => m.Id));

    public Task<PaymentMethodDto> CreatePaymentMethodAsync(SavePaymentMethodRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var method = new PaymentMethodDto(NextId(), null, Name(request.NameEn), Name(request.NameAr), request.SortOrder, request.IsActive);
        paymentMethods.Add(method);
        return Task.FromResult(method);
    }

    public Task<PaymentMethodDto> UpdatePaymentMethodAsync(int id, SavePaymentMethodRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var old = paymentMethods.FirstOrDefault(m => m.Id == id) ?? throw NotFound("payment_method_not_found", "No such payment method.");
        if (old.IsCash && !request.IsActive)
        {
            throw Bad("built_in_type", "Cash stays in the list (a payment without a method is cash).");
        }

        var method = old with { NameEn = Name(request.NameEn), NameAr = Name(request.NameAr), SortOrder = request.SortOrder, IsActive = request.IsActive };
        paymentMethods[paymentMethods.IndexOf(old)] = method;
        return Task.FromResult(method);
    }

    // Custom fields

    public Task<IReadOnlyList<CustomFieldDto>> GetCustomFieldsAsync(CustomFieldEntity? entity = null, bool includeInactive = false, CancellationToken ct = default) =>
        ListOf(customFields
            .Where(f => (entity is null || f.Entity == entity) && (includeInactive || f.IsActive))
            .OrderBy(f => f.Entity).ThenBy(f => f.SortOrder).ThenBy(f => f.Id));

    public Task<CustomFieldDto> CreateCustomFieldAsync(SaveCustomFieldRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var field = new CustomFieldDto(
            NextId(), request.Entity, Name(request.LabelEn), Name(request.LabelAr), request.Kind, OptionsFor(request), request.SortOrder, request.IsActive);
        customFields.Add(field);
        return Task.FromResult(field);
    }

    public Task<CustomFieldDto> UpdateCustomFieldAsync(int id, SaveCustomFieldRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var old = customFields.FirstOrDefault(f => f.Id == id) ?? throw NotFound("custom_field_not_found", "No such field.");
        if (old.Entity != request.Entity)
        {
            throw Bad("invalid_custom_field", "A field of members cannot become a field of staff (or the other way): add a new one.");
        }

        var field = old with
        {
            LabelEn = Name(request.LabelEn),
            LabelAr = Name(request.LabelAr),
            Kind = request.Kind,
            Options = OptionsFor(request),
            SortOrder = request.SortOrder,
            IsActive = request.IsActive,
        };
        customFields[customFields.IndexOf(old)] = field;
        return Task.FromResult(field);
    }

    // Pay rules

    public Task<IReadOnlyList<PayRuleDto>> GetPayRulesAsync(bool includeInactive = true, CancellationToken ct = default) =>
        ListOf(payRules.Where(r => includeInactive || r.IsActive).OrderBy(r => r.Scope).ThenBy(r => r.FromMonth).ThenBy(r => r.Id));

    public Task<PayRuleDto> CreatePayRuleAsync(SavePayRuleRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var rule = NewPayRule(NextId(), request, Me.FullName, DateTime.UtcNow, null);
        payRules.Add(rule);
        return Task.FromResult(rule);
    }

    public Task<PayRuleDto> UpdatePayRuleAsync(int id, SavePayRuleRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var old = payRules.FirstOrDefault(r => r.Id == id) ?? throw NotFound("pay_rule_not_found", "No such pay rule.");
        var rule = NewPayRule(id, request, old.CreatedBy, old.CreatedAt, request.Amount == old.Amount ? old.Currency : null);
        payRules[payRules.IndexOf(old)] = rule;
        return Task.FromResult(rule);
    }

    public Task DeletePayRuleAsync(int id, CancellationToken ct = default)
    {
        payRules.Remove(payRules.FirstOrDefault(r => r.Id == id) ?? throw NotFound("pay_rule_not_found", "No such pay rule."));
        return Task.CompletedTask;
    }

    // Staff custom fields

    public Task<IReadOnlyList<CustomFieldValueDto>> GetStaffFieldsAsync(int staffId, CancellationToken ct = default)
    {
        _ = Staff(staffId);
        return ListOf(Ordered(staffFields.GetValueOrDefault(staffId) ?? []));
    }

    public Task<IReadOnlyList<CustomFieldValueDto>> SetStaffFieldsAsync(int staffId, IReadOnlyList<CustomFieldValueDto> fields, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(fields);
        _ = Staff(staffId);
        staffFields[staffId] = Merge(staffFields.GetValueOrDefault(staffId) ?? [], CustomFieldEntity.Staff, fields);
        return GetStaffFieldsAsync(staffId, ct);
    }

    // Plumbing used by the members, payroll, leave and payments of the sample.

    /// <summary>A member's custom field values, by the fields' order.</summary>
    private IReadOnlyList<CustomFieldValueDto> MemberFields(Guid memberId) => Ordered(memberFields.GetValueOrDefault(memberId) ?? []);

    private void SetMemberFields(Guid memberId, IReadOnlyList<CustomFieldValueDto>? fields)
    {
        if (fields is { Count: > 0 })
        {
            memberFields[memberId] = Merge(memberFields.GetValueOrDefault(memberId) ?? [], CustomFieldEntity.Member, fields);
        }
    }

    /// <summary>The method of a payment (null: cash); <c>payment_method_not_found</c> for an unknown one.</summary>
    private int? MethodOf(PaymentRequest? payment) =>
        payment?.PaymentMethodId is not { } id ? null
        : paymentMethods.Any(m => m.Id == id) ? id
        : throw NotFound("payment_method_not_found", "No such payment method.");

    /// <summary>The recurring pay rule lines of a payroll line (the server's ListRules).</summary>
    private IReadOnlyList<PayrollItemDto> RuleItems(int staffId, int? positionId, DateOnly month, decimal baseSalary, Currency currency) =>
        payRules
            .Select(r => (Dto: r, Rule: new PayRule
            {
                Id = r.Id, TypeId = r.TypeId, Amount = r.Amount, Percent = r.Percent, Currency = r.Currency, Scope = r.Scope, PositionId = r.PositionId,
                StaffId = r.StaffId, FromMonth = r.FromMonth, ToMonth = r.ToMonth, IsActive = r.IsActive,
            }))
            .Where(x => ListRules.Applies(x.Rule, month, staffId, positionId))
            .OrderBy(x => x.Dto.Kind).ThenBy(x => payItemTypes.FirstOrDefault(t => t.Id == x.Dto.TypeId)?.SortOrder ?? 0).ThenBy(x => x.Dto.Id)
            .Select(x => new PayrollItemDto(
                x.Dto.Id, x.Dto.TypeId, x.Dto.TypeNameEn, x.Dto.TypeNameAr, x.Dto.Kind,
                ListRules.Value(x.Rule, baseSalary, x.Dto.Amount is { } amount ? In(currency, amount, x.Dto.Currency, x.Dto.CreatedAt) : 0m, currency),
                x.Dto.Percent))
            .ToList();

    /// <summary>A leave's type: the one asked for, else the built-in type of the kind.</summary>
    private LeaveTypeDto? LeaveTypeFor(SaveLeaveRequest request) =>
        request.LeaveTypeId is { } id
            ? leaveTypes.FirstOrDefault(t => t.Id == id) ?? throw NotFound("leave_type_not_found", "No such leave type.")
            : leaveTypes.FirstOrDefault(t => t.BuiltIn == request.Type);

    private PayItemTypeDto PayItemType(int id) => payItemTypes.FirstOrDefault(t => t.Id == id) ?? throw NotFound("pay_item_type_not_found", "No such type.");

    private PayRuleDto NewPayRule(int id, SavePayRuleRequest request, string createdBy, DateTime createdAt, Currency? keepCurrency)
    {
        var type = PayItemType(request.TypeId);
        var currency = keepCurrency ?? settings.InputCurrency;
        int? positionId = request.Scope == PayRuleScope.Position ? request.PositionId : null;
        int? staffId = request.Scope == PayRuleScope.Staff ? request.StaffId : null;
        try
        {
            ListRules.CheckRule(request.Amount, request.Percent, currency, request.Scope, positionId, staffId, request.FromMonth, request.ToMonth);
        }
        catch (DomainException e)
        {
            throw Bad(e.Code, e.Message);
        }

        var position = PositionOrNull(positionId);
        return new PayRuleDto(
            id, type.Id, type.NameEn, type.NameAr, type.Kind, request.Amount is { } a ? CurrencyRules.Round(a, currency) : null, request.Percent, currency,
            request.Scope, positionId, position?.NameEn, position?.NameAr, staffId, staffId is { } s ? StaffName(s) : null,
            ListRules.MonthOf(request.FromMonth), request.ToMonth is { } to ? ListRules.MonthOf(to) : null,
            string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(), request.IsActive, createdBy, createdAt);
    }

    private List<CustomFieldValueDto> Merge(List<CustomFieldValueDto> current, CustomFieldEntity entity, IReadOnlyList<CustomFieldValueDto> fields)
    {
        var values = current.ToDictionary(v => v.DefinitionId, v => v.Value);
        foreach (var field in fields)
        {
            var definition = customFields.FirstOrDefault(f => f.Id == field.DefinitionId && f.Entity == entity)
                ?? throw Bad("invalid_field_value", $"There is no such field ({field.DefinitionId}).");
            string? value;
            try
            {
                value = ListRules.NormalizeFieldValue(definition.Kind, field.Value, definition.Options.Select(o => o.Key).ToList(), definition.LabelEn);
            }
            catch (DomainException e)
            {
                throw Bad(e.Code, e.Message);
            }

            if (value is null)
            {
                values.Remove(field.DefinitionId);
            }
            else
            {
                values[field.DefinitionId] = value;
            }
        }

        return values.Select(v => new CustomFieldValueDto(v.Key, v.Value)).ToList();
    }

    private IReadOnlyList<CustomFieldValueDto> Ordered(IEnumerable<CustomFieldValueDto> values) =>
        values.OrderBy(v => customFields.FirstOrDefault(f => f.Id == v.DefinitionId)?.SortOrder ?? 0).ThenBy(v => v.DefinitionId).ToList();

    private static IReadOnlyList<CustomFieldOptionDto> OptionsFor(SaveCustomFieldRequest request)
    {
        if (request.Kind != CustomFieldKind.Choice)
        {
            return [];
        }

        if (request.Options is not { Count: > 0 } options)
        {
            throw Bad("invalid_custom_field", "A choice field needs options.");
        }

        return options.Select((o, i) => o with { Key = string.IsNullOrWhiteSpace(o.Key) ? "o" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : o.Key.Trim() })
            .ToList();
    }

    private static string Name(string? text) =>
        string.IsNullOrWhiteSpace(text) ? throw new GymApiException(HttpStatusCode.BadRequest, "validation", "A name is required.") : text.Trim();

    /// <summary>The built-in rows of the lists (before the HR sample, which uses the leave types) and the sample's own.</summary>
    private void SeedListTypes()
    {
        payItemTypes.AddRange(
        [
            new(NextId(), PayItemTypeCodes.Bonus, PayItemKind.Allowance, "Bonus", "مكافأة", 1, true),
            new(NextId(), PayItemTypeCodes.Allowance, PayItemKind.Allowance, "Allowance", "بدل", 2, true),
            new(NextId(), PayItemTypeCodes.Deduction, PayItemKind.Deduction, "Deduction", "حسم", 3, true),
            new(NextId(), PayItemTypeCodes.SocialInsurance, PayItemKind.Deduction, "Social insurance", "التأمينات الاجتماعية", 4, true),
            new(NextId(), null, PayItemKind.Allowance, "Transport allowance", "بدل مواصلات", 5, true),
            new(NextId(), null, PayItemKind.Deduction, "Health insurance", "التأمين الصحي", 6, true),
            new(NextId(), null, PayItemKind.Allowance, "Night shift allowance", "بدل وردية ليلية", 7, false),
        ]);
        leaveTypes.AddRange(
        [
            new(NextId(), LeaveTypeCodes.Annual, "Annual leave", "إجازة سنوية", true, true, 1, true, LeaveType.Annual),
            new(NextId(), LeaveTypeCodes.Sick, "Sick leave", "إجازة مرضية", true, false, 2, true, LeaveType.Sick),
            new(NextId(), LeaveTypeCodes.Unpaid, "Unpaid leave", "إجازة بلا أجر", false, false, 3, true, LeaveType.Unpaid),
            new(NextId(), null, "Marriage leave", "إجازة زواج", true, false, 4, true),
            new(NextId(), null, "Exam leave", "إجازة امتحانات", true, true, 5, true),
        ]);
        paymentMethods.AddRange(
        [
            new(NextId(), PaymentMethodCodes.Cash, "Cash", "نقدًا", 1, true),
            new(NextId(), PaymentMethodCodes.Card, "Card", "بطاقة", 2, true),
            new(NextId(), PaymentMethodCodes.Transfer, "Transfer", "تحويل", 3, true),
            new(NextId(), null, "Mobile wallet", "محفظة إلكترونية", 4, true),
        ]);
        customFields.AddRange(
        [
            new(NextId(), CustomFieldEntity.Member, "Blood type", "زمرة الدم", CustomFieldKind.Choice,
                [.. new[] { "A+", "A-", "B+", "B-", "O+", "O-", "AB+", "AB-" }.Select(b => new CustomFieldOptionDto(b, b, b))], 1, true),
            new(NextId(), CustomFieldEntity.Member, "Emergency contact", "رقم للطوارئ", CustomFieldKind.Text, [], 2, true),
            new(NextId(), CustomFieldEntity.Member, "Weight (kg)", "الوزن (كغ)", CustomFieldKind.Number, [], 3, true),
            new(NextId(), CustomFieldEntity.Member, "Medical check", "تاريخ الفحص الطبي", CustomFieldKind.Date, [], 4, true),
            new(NextId(), CustomFieldEntity.Staff, "Bank account", "رقم الحساب المصرفي", CustomFieldKind.Text, [], 1, true),
            new(NextId(), CustomFieldEntity.Staff, "Contract ends", "نهاية العقد", CustomFieldKind.Date, [], 2, true),
        ]);
    }

    /// <summary>The sample's data on the lists (after the members, payments, sales and HR sample).</summary>
    private void SeedListData()
    {
        var card = paymentMethods.Single(m => m.Code == PaymentMethodCodes.Card).Id;
        var wallet = paymentMethods.Single(m => m.Code is null).Id;
        for (var i = 0; i < subscriptions.Count; i++)
        {
            if (i % 4 == 3)
            {
                subscriptions[i] = subscriptions[i] with { PaymentMethodId = i % 8 == 7 ? wallet : card };
            }
        }

        for (var i = 0; i < sales.Count; i++)
        {
            if (i % 4 == 1)
            {
                sales[i] = sales[i] with { PaymentMethodId = card };
            }
        }

        // Recurring pay rules: social insurance for everyone, the trainers' transport, one staff member's health insurance.
        var admin = staff[0];
        var m0 = FirstOfMonth(Today);
        var trainer = positions.FirstOrDefault(p => p.Code == PositionCodes.Trainer);
        var insured = employees.Values.Where(e => Staff(e.StaffId).IsActive).OrderBy(e => e.StaffId).Skip(1).FirstOrDefault()?.StaffId ?? admin.Id;
        payRules.Add(NewPayRule(NextId(), new SavePayRuleRequest(
            payItemTypes.Single(t => t.Code == PayItemTypeCodes.SocialInsurance).Id, PayRuleScope.All, m0.AddMonths(-1), Percent: 7m,
            Note: "التأمينات الاجتماعية 7 %"), admin.FullName, At(m0.AddMonths(-1), 9, 0), null));
        if (trainer is not null)
        {
            payRules.Add(NewPayRule(NextId(), new SavePayRuleRequest(
                payItemTypes.Single(t => t.NameEn == "Transport allowance").Id, PayRuleScope.Position, m0.AddMonths(-1), Amount: 20m, PositionId: trainer.Id,
                Note: "بدل مواصلات المدربين"), admin.FullName, At(m0.AddMonths(-1), 9, 0), null));
        }

        payRules.Add(NewPayRule(NextId(), new SavePayRuleRequest(
            payItemTypes.Single(t => t.NameEn == "Health insurance").Id, PayRuleScope.Staff, m0.AddMonths(-1), Amount: 5m, StaffId: insured,
            ToMonth: m0.AddMonths(-1), Note: "الشهر الماضي فقط"), admin.FullName, At(m0.AddMonths(-1), 9, 0), null));

        // A marriage leave (a type the manager added: paid, not from the balance) last month.
        var marriage = leaveTypes.Single(t => t.NameEn == "Marriage leave");
        var groom = employees.Values.Where(e => Staff(e.StaffId).IsActive && e.StaffId != insured).OrderByDescending(e => e.StaffId).First();
        var from = m0.AddMonths(-1).AddDays(3);
        if (!leaves.Any(l => l.StaffId == groom.StaffId && l.To >= from && l.From <= from.AddDays(4)))
        {
            leaves.Add(NewLeave(NextId(), new SaveLeaveRequest(groom.StaffId, LeaveType.Sick, from, from.AddDays(4), "زواج", marriage.Id), admin.FullName, At(from.AddDays(-7), 10, 0)));
        }

        // Custom field values: some members have them all, some a few, most none.
        var fields = customFields.Where(f => f.Entity == CustomFieldEntity.Member).ToList();
        string[] blood = ["A+", "O+", "B+", "AB-", "O-"];
        for (var i = 0; i < Math.Min(members.Count, 10); i++)
        {
            var values = new List<CustomFieldValueDto> { new(fields[0].Id, blood[i % blood.Length]) };
            if (i % 2 == 0)
            {
                values.Add(new(fields[1].Id, "09" + (44100200 + (i * 1111)).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }

            if (i % 3 == 0)
            {
                values.Add(new(fields[2].Id, (68 + (i * 3)).ToString(System.Globalization.CultureInfo.InvariantCulture) + ".5"));
                values.Add(new(fields[3].Id, Today.AddDays(-30 * (i + 1)).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)));
            }

            SetMemberFields(members[i].Id, values);
        }

        var staffDefinitions = customFields.Where(f => f.Entity == CustomFieldEntity.Staff).ToList();
        foreach (var (person, index) in employees.Values.OrderBy(e => e.StaffId).Take(2).Select((e, i) => (e, i)))
        {
            staffFields[person.StaffId] = Merge([], CustomFieldEntity.Staff,
            [
                new(staffDefinitions[0].Id, "SY-" + (100200300 + index).ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new(staffDefinitions[1].Id, Today.AddMonths(6 + (6 * index)).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)),
            ]);
        }
    }
}
