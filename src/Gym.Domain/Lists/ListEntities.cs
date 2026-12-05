namespace Gym.Domain;

// The dynamic lists of H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)", decision 4): types of allowances and
// deductions, recurring pay rules, leave types, payment methods and custom fields. Built-in rows have a code (kept); the
// manager adds more and deactivates them (an inactive row stays on the records that use it). Synced to the stations:
// payment methods, custom field definitions and the members' field values; the rest is server only.

/// <summary>Whether a pay item adds to the pay or takes from it.</summary>
public enum PayItemKind
{
    Allowance = 0,
    Deduction = 1,
}

/// <summary>Who a recurring pay rule applies to.</summary>
public enum PayRuleScope
{
    /// <summary>Every staff member in the payroll.</summary>
    All = 0,

    /// <summary>The staff of one position.</summary>
    Position = 1,

    /// <summary>One staff member.</summary>
    Staff = 2,
}

/// <summary>Whose custom field it is.</summary>
public enum CustomFieldEntity
{
    Member = 0,
    Staff = 1,
}

/// <summary>What a custom field holds (the value is stored as text in a canonical form).</summary>
public enum CustomFieldKind
{
    /// <summary>Free text (up to 500 characters).</summary>
    Text = 0,

    /// <summary>A number, stored with a dot and no thousands separator ("12.5").</summary>
    Number = 1,

    /// <summary>A day, stored as yyyy-MM-dd.</summary>
    Date = 2,

    /// <summary>One of the definition's options, stored as the option key.</summary>
    Choice = 3,
}

/// <summary>A type of allowance or deduction (one-off adjustments and recurring pay rules use it). Server only.</summary>
public class PayItemType
{
    public const int NameMaxLength = 64;
    public const int CodeMaxLength = 32;

    public int Id { get; set; }

    /// <summary>The built-in types' key (<see cref="PayItemTypeCodes"/>); null for one the manager added.</summary>
    public string? Code { get; set; }

    public PayItemKind Kind { get; set; }

    public string NameEn { get; set; } = "";

    public string NameAr { get; set; } = "";

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public static IReadOnlyList<PayItemType> Defaults() =>
    [
        New(PayItemTypeCodes.Bonus, PayItemKind.Allowance, "Bonus", "مكافأة", 1),
        New(PayItemTypeCodes.Allowance, PayItemKind.Allowance, "Allowance", "بدل", 2),
        New(PayItemTypeCodes.Deduction, PayItemKind.Deduction, "Deduction", "حسم", 3),
        New(PayItemTypeCodes.SocialInsurance, PayItemKind.Deduction, "Social insurance", "التأمينات الاجتماعية", 4),
    ];

    private static PayItemType New(string code, PayItemKind kind, string en, string ar, int sort) =>
        new() { Code = code, Kind = kind, NameEn = en, NameAr = ar, SortOrder = sort };
}

/// <summary>The built-in pay item types.</summary>
public static class PayItemTypeCodes
{
    public const string Bonus = "bonus";
    public const string Allowance = "allowance";
    public const string Deduction = "deduction";
    public const string SocialInsurance = "social_insurance";

    public static IReadOnlyList<string> All { get; } = [Bonus, Allowance, Deduction, SocialInsurance];
}

/// <summary>
/// A recurring allowance or deduction: an amount (in <see cref="Currency"/>) or a percent of the base salary, for all
/// staff, a position or one staff member, from a month (the 1st) to an optional last month. Every payroll draft of a month
/// it covers gets it as its own line; paid months keep what they were paid with. Server only.
/// </summary>
public class PayRule
{
    public const int NoteMaxLength = 200;

    public int Id { get; set; }

    public int TypeId { get; set; }

    public PayItemType? Type { get; set; }

    /// <summary>A fixed amount per month (null for a percent rule).</summary>
    public decimal? Amount { get; set; }

    /// <summary>A percent of the line's base salary (null for an amount rule).</summary>
    public decimal? Percent { get; set; }

    /// <summary>The currency of <see cref="Amount"/> (the input currency when it was set; converted at a switch).</summary>
    public Currency Currency { get; set; } = Currency.Usd;

    public PayRuleScope Scope { get; set; }

    public int? PositionId { get; set; }

    public int? StaffId { get; set; }

    /// <summary>The first month (the 1st).</summary>
    public DateOnly FromMonth { get; set; }

    /// <summary>The last month (the 1st), or null: no end.</summary>
    public DateOnly? ToMonth { get; set; }

    public string? Note { get; set; }

    public bool IsActive { get; set; } = true;

    public int CreatedById { get; set; }

    public DateTime CreatedAt { get; set; }

    public int? UpdatedById { get; set; }

    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// A leave type: the three built-in ones (annual, sick, unpaid; their flags are fixed) and the manager's own, each paid or
/// unpaid and counted against the annual balance or not. Server only.
/// </summary>
public class LeaveTypeEntry
{
    public const int NameMaxLength = 64;
    public const int CodeMaxLength = 32;

    public int Id { get; set; }

    /// <summary>The built-in types' key (<see cref="LeaveTypeCodes"/>); null for one the manager added.</summary>
    public string? Code { get; set; }

    public string NameEn { get; set; } = "";

    public string NameAr { get; set; } = "";

    /// <summary>Paid: the day costs nothing. Unpaid: the day's pay is deducted (like the built-in unpaid leave).</summary>
    public bool Paid { get; set; } = true;

    /// <summary>The days count against the annual leave balance (like the built-in annual leave).</summary>
    public bool FromAnnualBalance { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>The built-in kind of this type (its code), or null for one the manager added.</summary>
    public LeaveType? BuiltIn => LeaveTypeCodes.KindOf(Code);

    /// <summary>The nearest built-in kind (kept on each leave for the older screens): unpaid, else annual, else sick.</summary>
    public LeaveType Kind => LeaveTypeCodes.NearestKind(Paid, FromAnnualBalance);

    public static IReadOnlyList<LeaveTypeEntry> Defaults() =>
    [
        new() { Code = LeaveTypeCodes.Annual, NameEn = "Annual leave", NameAr = "إجازة سنوية", Paid = true, FromAnnualBalance = true, SortOrder = 1 },
        new() { Code = LeaveTypeCodes.Sick, NameEn = "Sick leave", NameAr = "إجازة مرضية", Paid = true, FromAnnualBalance = false, SortOrder = 2 },
        new() { Code = LeaveTypeCodes.Unpaid, NameEn = "Unpaid leave", NameAr = "إجازة بلا أجر", Paid = false, FromAnnualBalance = false, SortOrder = 3 },
    ];
}

/// <summary>The built-in leave types (the H1 kinds).</summary>
public static class LeaveTypeCodes
{
    public const string Annual = "annual";
    public const string Sick = "sick";
    public const string Unpaid = "unpaid";

    public static IReadOnlyList<string> All { get; } = [Annual, Sick, Unpaid];

    public static string CodeOf(LeaveType kind) => kind switch
    {
        LeaveType.Annual => Annual,
        LeaveType.Sick => Sick,
        _ => Unpaid,
    };

    public static LeaveType? KindOf(string? code) => code switch
    {
        Annual => LeaveType.Annual,
        Sick => LeaveType.Sick,
        Unpaid => LeaveType.Unpaid,
        _ => null,
    };

    /// <summary>The flags of a built-in kind: annual = paid + from the balance, sick = paid, unpaid = not paid.</summary>
    public static (bool Paid, bool FromAnnualBalance) FlagsOf(LeaveType kind) => kind switch
    {
        LeaveType.Annual => (true, true),
        LeaveType.Sick => (true, false),
        _ => (false, false),
    };

    public static LeaveType NearestKind(bool paid, bool fromAnnualBalance) =>
        !paid ? LeaveType.Unpaid : fromAnnualBalance ? LeaveType.Annual : LeaveType.Sick;
}

/// <summary>How a customer paid (cash by default). Synced to every station.</summary>
public class PaymentMethod
{
    public const int NameMaxLength = 64;
    public const int CodeMaxLength = 32;

    public int Id { get; set; }

    /// <summary>The built-in methods' key (<see cref="PaymentMethodCodes"/>); null for one the manager added.</summary>
    public string? Code { get; set; }

    public string NameEn { get; set; } = "";

    public string NameAr { get; set; } = "";

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public static IReadOnlyList<PaymentMethod> Defaults() =>
    [
        new() { Code = PaymentMethodCodes.Cash, NameEn = "Cash", NameAr = "نقدًا", SortOrder = 1 },
        new() { Code = PaymentMethodCodes.Card, NameEn = "Card", NameAr = "بطاقة", SortOrder = 2 },
        new() { Code = PaymentMethodCodes.Transfer, NameEn = "Transfer", NameAr = "تحويل", SortOrder = 3 },
    ];
}

/// <summary>The built-in payment methods. A payment without a method is cash.</summary>
public static class PaymentMethodCodes
{
    public const string Cash = "cash";
    public const string Card = "card";
    public const string Transfer = "transfer";

    public static IReadOnlyList<string> All { get; } = [Cash, Card, Transfer];
}

/// <summary>
/// A custom field of members or staff: labels, kind, the options of a choice (JSON), order, active. Always optional. Synced
/// to every station (the Reception PCs show and edit the members' fields offline).
/// </summary>
public class CustomFieldDefinition
{
    public const int LabelMaxLength = 64;
    public const int OptionsMaxLength = 4000;
    public const int MaxOptions = 50;

    public int Id { get; set; }

    public CustomFieldEntity Entity { get; set; }

    public string LabelEn { get; set; } = "";

    public string LabelAr { get; set; } = "";

    public CustomFieldKind Kind { get; set; }

    /// <summary>The choices of a <see cref="CustomFieldKind.Choice"/> field as JSON (<c>[{ "key", "labelEn", "labelAr" }]</c>), else null.</summary>
    public string? Options { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>A member's value of a custom field (canonical text). Synced to the Reception PCs.</summary>
public class MemberFieldValue
{
    public const int ValueMaxLength = 500;

    public long Id { get; set; }

    public Guid MemberId { get; set; }

    public int DefinitionId { get; set; }

    public string Value { get; set; } = "";
}

/// <summary>A staff member's value of a custom field (canonical text). Server only.</summary>
public class StaffFieldValue
{
    public int Id { get; set; }

    public int StaffId { get; set; }

    public int DefinitionId { get; set; }

    public string Value { get; set; } = "";
}
