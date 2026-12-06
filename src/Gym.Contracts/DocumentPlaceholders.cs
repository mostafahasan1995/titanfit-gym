using System.Globalization;

namespace Gym.Contracts;

/// <summary>One placeholder for the template editor: its key (written <c>{{key}}</c>), group, labels and an example value.</summary>
public sealed record PlaceholderInfo(string Key, string Group, string LabelEn, string LabelAr, string ExampleEn, string ExampleAr);

/// <summary>The gym's details on a document (from the settings).</summary>
public sealed record DocumentGymInfo(
    string Name,
    string? LegalName = null,
    string? Address = null,
    string? Phone = null,
    string? Manager = null,
    string? RegistrationNo = null);

/// <summary>
/// A staff member's data on a document: his own, his position (both names), the pay of his position in the document's
/// month (server only; null on a station), his allowance, his weekly shift and day off, his leave days.
/// </summary>
public sealed record DocumentStaffInfo(
    int Id,
    string Name,
    string? NationalNo = null,
    string? Phone = null,
    DateOnly? HiredOn = null,
    string? PositionEn = null,
    string? PositionAr = null,
    decimal? Salary = null,
    Currency? Currency = null,
    decimal? Allowance = null,
    Currency? AllowanceCurrency = null,
    int? MonthlyHours = null,
    string? ShiftEn = null,
    string? ShiftAr = null,
    TimeOnly? ShiftStart = null,
    TimeOnly? ShiftEnd = null,
    DayOfWeek? DayOff = null,
    int? LeaveDays = null);

/// <summary>A member's data on a document.</summary>
public sealed record DocumentMemberInfo(Guid Id, string Name, int? Number = null, string? Phone = null, string? NationalNo = null);

/// <summary>A contract's dates on a document.</summary>
public sealed record DocumentContractInfo(string Number, DateOnly Start, DateOnly End, int Months, int ProbationMonths);

/// <summary>Everything the placeholders of one document are filled from.</summary>
public sealed record DocumentContext(
    DocumentGymInfo Gym,
    DateOnly Today,
    DocumentStaffInfo? Staff = null,
    DocumentMemberInfo? Member = null,
    DocumentContractInfo? Contract = null);

/// <summary>
/// The placeholders of the templates (H3, docs/PLAN.md "Documents and contracts (H3)") and how each is filled, in one
/// place for the server, the stations and the sample. A known key without a value prints as a line to fill in
/// (<see cref="DocumentText.Blank"/>); dates are dd/MM/yyyy; amounts have thousands separators and up to 2 decimals.
/// </summary>
public static class DocumentPlaceholders
{
    public const string GroupGym = "gym";
    public const string GroupStaff = "staff";
    public const string GroupContract = "contract";
    public const string GroupMember = "member";
    public const string GroupGeneral = "general";

    public const string GymName = "gym.name";
    public const string GymLegalName = "gym.legal_name";
    public const string GymAddress = "gym.address";
    public const string GymPhone = "gym.phone";
    public const string GymManager = "gym.manager";
    public const string GymRegistrationNo = "gym.registration_no";
    public const string Today = "today";
    public const string StaffName = "staff.name";
    public const string StaffNationalNo = "staff.national_no";
    public const string StaffPhone = "staff.phone";
    public const string StaffHiredOn = "staff.hired_on";
    public const string PositionName = "position.name";
    public const string Salary = "salary";
    public const string Currency = "currency";
    public const string Allowance = "allowance";
    public const string MonthlyHours = "monthly_hours";
    public const string Shift = "shift";
    public const string DayOff = "day_off";
    public const string LeaveDays = "leave_days";
    public const string ContractNumber = "contract.number";
    public const string ContractStart = "contract.start";
    public const string ContractEnd = "contract.end";
    public const string ContractMonths = "contract.months";
    public const string ContractDuration = "contract.duration";
    public const string ProbationMonths = "probation.months";
    public const string ProbationDuration = "probation.duration";
    public const string ProbationEnd = "probation.end";
    public const string MemberName = "member.name";
    public const string MemberNumber = "member.number";
    public const string MemberPhone = "member.phone";
    public const string MemberNationalNo = "member.national_no";

    /// <summary>Every placeholder in the order the editor lists them.</summary>
    public static IReadOnlyList<PlaceholderInfo> All { get; } =
    [
        new(GymName, GroupGym, "Gym name", "اسم النادي", "TitanFit", "TitanFit"),
        new(GymLegalName, GroupGym, "Legal (company) name, else the gym name", "الاسم القانوني (أو اسم النادي)", "Titan Fit Sports Club", "نادي تايتن فت الرياضي"),
        new(GymAddress, GroupGym, "Gym address", "عنوان النادي", "Damascus, Mazzeh", "دمشق، المزة"),
        new(GymPhone, GroupGym, "Gym phone", "هاتف النادي", "011 000 0000", "011 000 0000"),
        new(GymManager, GroupGym, "Manager who signs for the gym", "المدير الموقّع عن النادي", "Khaled Al-Ahmad", "خالد الأحمد"),
        new(GymRegistrationNo, GroupGym, "Commercial registration number", "رقم السجل التجاري", "12345", "12345"),
        new(Today, GroupGeneral, "Today's date (the signing day for a signed contract)", "تاريخ اليوم (يوم التوقيع للعقد الموقّع)", "06/12/2026", "06/12/2026"),
        new(StaffName, GroupStaff, "Employee's full name", "اسم الموظف الكامل", "Sara Mansour", "سارة منصور"),
        new(StaffNationalNo, GroupStaff, "Employee's national number", "الرقم الوطني للموظف", "01234567890", "01234567890"),
        new(StaffPhone, GroupStaff, "Employee's phone", "هاتف الموظف", "0944000002", "0944000002"),
        new(StaffHiredOn, GroupStaff, "Hire date", "تاريخ التعيين", "01/03/2026", "01/03/2026"),
        new(PositionName, GroupStaff, "Position", "المنصب", "Receptionist", "موظف استقبال"),
        new(Salary, GroupStaff, "Monthly salary of the position (the contract's first month)", "الراتب الشهري للمنصب (أول شهر في العقد)", "180", "180"),
        new(Currency, GroupStaff, "Currency of the salary", "عملة الراتب", "US dollars", "دولار أمريكي"),
        new(Allowance, GroupStaff, "Employee's monthly allowance with its currency", "البدل الشهري للموظف مع عملته", "20 US dollars", "20 دولار أمريكي"),
        new(MonthlyHours, GroupStaff, "Monthly working hours of the position", "ساعات العمل الشهرية للمنصب", "208", "208"),
        new(Shift, GroupStaff, "Weekly shift with its times", "الوردية الأسبوعية مع أوقاتها", "Staff – morning (07:00–15:00)", "الموظفون – صباحي (07:00–15:00)"),
        new(DayOff, GroupStaff, "Weekly day off", "يوم العطلة الأسبوعية", "Friday", "الجمعة"),
        new(LeaveDays, GroupStaff, "Paid annual leave days (position + own)", "أيام الإجازة السنوية المدفوعة (المنصب + الإضافية)", "14", "14"),
        new(ContractNumber, GroupContract, "Contract number", "رقم العقد", "C-00007", "C-00007"),
        new(ContractStart, GroupContract, "Contract start", "بداية العقد", "01/01/2027", "01/01/2027"),
        new(ContractEnd, GroupContract, "Contract end (last day)", "نهاية العقد (آخر يوم)", "31/12/2027", "31/12/2027"),
        new(ContractMonths, GroupContract, "Contract length in months (a number)", "مدة العقد بالأشهر (رقم)", "12", "12"),
        new(ContractDuration, GroupContract, "Contract length in words", "مدة العقد كتابةً", "12 months", "12 شهرًا"),
        new(ProbationMonths, GroupContract, "Probation in months (a number)", "فترة التجربة بالأشهر (رقم)", "3", "3"),
        new(ProbationDuration, GroupContract, "Probation in words", "فترة التجربة كتابةً", "3 months", "3 أشهر"),
        new(ProbationEnd, GroupContract, "Last day of the probation", "آخر يوم في فترة التجربة", "31/03/2027", "31/03/2027"),
        new(MemberName, GroupMember, "Member's full name", "اسم المشترك الكامل", "Sami Omar Haddad", "سامي عمر حداد"),
        new(MemberNumber, GroupMember, "Member number", "رقم المشترك", "#00231", "#00231"),
        new(MemberPhone, GroupMember, "Member's phone", "هاتف المشترك", "0933000000", "0933000000"),
        new(MemberNationalNo, GroupMember, "Member's national number", "الرقم الوطني للمشترك", "01234567890", "01234567890"),
    ];

    public static IReadOnlySet<string> Keys { get; } = All.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);

    /// <summary>The keys a manager may set by hand on a contract (all but the <c>contract.*</c> / <c>probation.*</c> dates).</summary>
    public static bool IsOverridable(string key) =>
        Keys.Contains(key) && !key.StartsWith("contract.", StringComparison.Ordinal) && !key.StartsWith("probation.", StringComparison.Ordinal);

    /// <summary>
    /// The value of every key for <paramref name="context"/> in <paramref name="language"/> (null: no value, printed as a
    /// line to fill in), then the manager's <paramref name="overrides"/> (a blank one is ignored).
    /// </summary>
    public static IReadOnlyDictionary<string, string?> Values(DocumentContext context, DocumentLanguage language, IReadOnlyDictionary<string, string>? overrides = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        var ar = language == DocumentLanguage.Ar;
        var values = All.ToDictionary(p => p.Key, _ => (string?)null, StringComparer.Ordinal);
        var gym = context.Gym;
        values[GymName] = gym.Name;
        values[GymLegalName] = string.IsNullOrWhiteSpace(gym.LegalName) ? gym.Name : gym.LegalName;
        values[GymAddress] = gym.Address;
        values[GymPhone] = gym.Phone;
        values[GymManager] = gym.Manager;
        values[GymRegistrationNo] = gym.RegistrationNo;
        values[Today] = Date(context.Today);

        if (context.Staff is { } staff)
        {
            values[StaffName] = staff.Name;
            values[StaffNationalNo] = staff.NationalNo;
            values[StaffPhone] = staff.Phone;
            values[StaffHiredOn] = staff.HiredOn is { } hired ? Date(hired) : null;
            values[PositionName] = ar ? staff.PositionAr ?? staff.PositionEn : staff.PositionEn ?? staff.PositionAr;
            values[Salary] = staff.Salary is > 0m and { } salary ? Money(salary) : null;
            values[Currency] = staff.Currency is { } currency ? CurrencyName(currency, language) : null;
            values[Allowance] = staff.Allowance is { } allowance
                ? Money(allowance) + " " + CurrencyName(staff.AllowanceCurrency ?? staff.Currency ?? Domain.Currency.Usd, language)
                : null;
            values[MonthlyHours] = staff.MonthlyHours?.ToString(CultureInfo.InvariantCulture);
            var shiftName = ar ? staff.ShiftAr ?? staff.ShiftEn : staff.ShiftEn ?? staff.ShiftAr;
            values[Shift] = shiftName is null
                ? null
                : staff.ShiftStart is { } start && staff.ShiftEnd is { } end ? $"{shiftName} ({Time(start)}–{Time(end)})" : shiftName;
            values[DayOff] = staff.DayOff is { } day ? DayName(day, language) : null;
            values[LeaveDays] = staff.LeaveDays?.ToString(CultureInfo.InvariantCulture);
        }

        if (context.Member is { } member)
        {
            values[MemberName] = member.Name;
            values[MemberNumber] = member.Number is { } number ? Domain.MemberNumber.Format(number) : null;
            values[MemberPhone] = member.Phone;
            values[MemberNationalNo] = member.NationalNo;
        }

        if (context.Contract is { } contract)
        {
            values[ContractNumber] = contract.Number;
            values[ContractStart] = Date(contract.Start);
            values[ContractEnd] = Date(contract.End);
            values[ContractMonths] = contract.Months.ToString(CultureInfo.InvariantCulture);
            values[ContractDuration] = Duration(contract.Months, language);
            values[ProbationMonths] = contract.ProbationMonths.ToString(CultureInfo.InvariantCulture);
            values[ProbationDuration] = contract.ProbationMonths > 0 ? Duration(contract.ProbationMonths, language) : ar ? "بدون فترة تجربة" : "no probation";
            values[ProbationEnd] = ContractRules.ProbationEnd(contract.Start, contract.ProbationMonths) is { } probationEnd ? Date(probationEnd) : null;
        }

        if (overrides is not null)
        {
            foreach (var (key, value) in overrides)
            {
                if (IsOverridable(key) && !string.IsNullOrWhiteSpace(value))
                {
                    values[key] = value.Trim();
                }
            }
        }

        return values;
    }

    /// <summary>A day as dd/MM/yyyy.</summary>
    public static string Date(DateOnly day) => day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    /// <summary>An amount with thousands separators and up to 2 decimals ("1,500,000", "180", "12.5").</summary>
    public static string Money(decimal amount) => amount.ToString("#,0.##", CultureInfo.InvariantCulture);

    public static string Time(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string CurrencyName(Currency currency, DocumentLanguage language) => (currency, language) switch
    {
        (Domain.Currency.Syp, DocumentLanguage.Ar) => "ليرة سورية",
        (Domain.Currency.Syp, _) => "Syrian pounds",
        (_, DocumentLanguage.Ar) => "دولار أمريكي",
        _ => "US dollars",
    };

    public static string DayName(DayOfWeek day, DocumentLanguage language) => language != DocumentLanguage.Ar
        ? day.ToString()
        : day switch
        {
            DayOfWeek.Saturday => "السبت",
            DayOfWeek.Sunday => "الأحد",
            DayOfWeek.Monday => "الاثنين",
            DayOfWeek.Tuesday => "الثلاثاء",
            DayOfWeek.Wednesday => "الأربعاء",
            DayOfWeek.Thursday => "الخميس",
            _ => "الجمعة",
        };

    /// <summary>A number of months in words: "1 month" / "6 months"; Arabic with the right plural (شهر واحد، شهران، 3 أشهر، 12 شهرًا).</summary>
    public static string Duration(int months, DocumentLanguage language)
    {
        var n = months.ToString(CultureInfo.InvariantCulture);
        if (language != DocumentLanguage.Ar)
        {
            return months == 1 ? "1 month" : n + " months";
        }

        return months switch
        {
            1 => "شهر واحد",
            2 => "شهران",
            >= 3 and <= 10 => n + " أشهر",
            _ => n + " شهرًا",
        };
    }
}
