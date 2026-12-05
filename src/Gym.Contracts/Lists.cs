namespace Gym.Contracts;

// The dynamic lists of H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)", decision 4): types of allowances and
// deductions, recurring pay rules, leave types, payment methods and custom fields. Reading a list needs only a login;
// changing one needs PermissionNames.Lists; the pay rules need PermissionNames.FinancePay.

/// <summary>The lists in the routes (<c>/api/lists/{list}</c>).</summary>
public static class ListNames
{
    public const string PayItemTypes = "pay-item-types";
    public const string LeaveTypes = "leave-types";
    public const string PaymentMethods = "payment-methods";
    public const string CustomFields = "custom-fields";

    public static IReadOnlyList<string> All { get; } = [PayItemTypes, LeaveTypes, PaymentMethods, CustomFields];
}

/// <summary>A type of allowance or deduction (<see cref="Code"/>: a built-in one, e.g. <c>social_insurance</c>).</summary>
public sealed record PayItemTypeDto(int Id, string? Code, PayItemKind Kind, string NameEn, string NameAr, int SortOrder, bool IsActive)
{
    public bool IsBuiltIn => Code is not null;
}

/// <summary>A new or edited pay item type (a built-in one keeps its kind).</summary>
public sealed record SavePayItemTypeRequest(PayItemKind Kind, string NameEn, string NameAr, int SortOrder = 0, bool IsActive = true);

/// <summary>
/// A leave type. The built-in ones (<see cref="BuiltIn"/>: annual, sick, unpaid) keep their flags and stay active; the
/// manager's own are paid or not and count against the annual balance or not.
/// </summary>
public sealed record LeaveTypeDto(
    int Id, string? Code, string NameEn, string NameAr, bool Paid, bool FromAnnualBalance, int SortOrder, bool IsActive, LeaveType? BuiltIn = null)
{
    public bool IsBuiltIn => Code is not null;

    /// <summary>The kind kept on each leave for the older screens (unpaid, else annual, else sick).</summary>
    public LeaveType Kind => LeaveTypeCodes.NearestKind(Paid, FromAnnualBalance);
}

public sealed record SaveLeaveTypeRequest(string NameEn, string NameAr, bool Paid = true, bool FromAnnualBalance = false, int SortOrder = 0, bool IsActive = true);

/// <summary>A payment method (<see cref="Code"/> <c>cash</c>, <c>card</c>, <c>transfer</c> for the built-in ones). Cash stays active.</summary>
public sealed record PaymentMethodDto(int Id, string? Code, string NameEn, string NameAr, int SortOrder, bool IsActive)
{
    public bool IsBuiltIn => Code is not null;

    public bool IsCash => Code == PaymentMethodCodes.Cash;
}

public sealed record SavePaymentMethodRequest(string NameEn, string NameAr, int SortOrder = 0, bool IsActive = true);

/// <summary>One choice of a choice field: a stable key (the stored value) and its labels.</summary>
public sealed record CustomFieldOptionDto(string Key, string LabelEn, string LabelAr);

/// <summary>A custom field of members or staff (always optional).</summary>
public sealed record CustomFieldDto(
    int Id,
    CustomFieldEntity Entity,
    string LabelEn,
    string LabelAr,
    CustomFieldKind Kind,
    IReadOnlyList<CustomFieldOptionDto> Options,
    int SortOrder,
    bool IsActive);

/// <summary>
/// A new or edited custom field. A choice needs options (an option without a key gets one: <c>o1</c>, <c>o2</c>...; keep
/// the keys when editing so the stored values stay). The entity cannot change (<c>invalid_custom_field</c>).
/// </summary>
public sealed record SaveCustomFieldRequest(
    CustomFieldEntity Entity,
    string LabelEn,
    string LabelAr,
    CustomFieldKind Kind,
    IReadOnlyList<CustomFieldOptionDto>? Options = null,
    int SortOrder = 0,
    bool IsActive = true);

/// <summary>
/// A custom field value (canonical text: a number with a dot, a day as yyyy-MM-dd, a choice's key). In a request, a null or
/// blank value clears it; fields not listed keep their value.
/// </summary>
public sealed record CustomFieldValueDto(int DefinitionId, string? Value);

/// <summary>
/// A recurring allowance or deduction: an amount (in <see cref="Currency"/>) or a percent of the base salary, for all staff,
/// a position or one staff member, from <see cref="FromMonth"/> to <see cref="ToMonth"/> (the 1st; null: no end).
/// </summary>
public sealed record PayRuleDto(
    int Id,
    int TypeId,
    string TypeNameEn,
    string TypeNameAr,
    PayItemKind Kind,
    decimal? Amount,
    decimal? Percent,
    Currency Currency,
    PayRuleScope Scope,
    int? PositionId,
    string? PositionNameEn,
    string? PositionNameAr,
    int? StaffId,
    string? StaffName,
    DateOnly FromMonth,
    DateOnly? ToMonth,
    string? Note,
    bool IsActive,
    string CreatedBy,
    DateTime CreatedAt);

/// <summary>
/// A new or edited pay rule (an amount in the input currency, or a percent; any day of the months; <c>invalid_pay_rule</c>).
/// </summary>
public sealed record SavePayRuleRequest(
    int TypeId,
    PayRuleScope Scope,
    DateOnly FromMonth,
    decimal? Amount = null,
    decimal? Percent = null,
    int? PositionId = null,
    int? StaffId = null,
    DateOnly? ToMonth = null,
    string? Note = null,
    bool IsActive = true);

/// <summary>One recurring line on a payroll line (from a pay rule): its type, what it is worth this month, the percent if any.</summary>
public sealed record PayrollItemDto(int? RuleId, int TypeId, string NameEn, string NameAr, PayItemKind Kind, decimal Amount, decimal? Percent = null);

/// <summary>The days of one leave type in a year (a balance's details).</summary>
public sealed record LeaveTypeDaysDto(int LeaveTypeId, string NameEn, string NameAr, bool Paid, bool FromAnnualBalance, int Days);
