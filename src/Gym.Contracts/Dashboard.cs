namespace Gym.Contracts;

public sealed record HourCount(int Hour, int Count);

public sealed record DayAmount(DateOnly Date, int Count, decimal Total);

/// <param name="Count">For attendance: the people (different members let in that day).</param>
/// <param name="Repeats">For attendance: the repeat entries that day (a member let in again the same day).</param>
public sealed record DayCount(DateOnly Date, int Count, int Repeats = 0);

/// <param name="CheckInsToday">The people let in today: different members, not entries (owner, 2026-12-02).</param>
/// <param name="CheckInsByHour">The people let in per hour (a member counts once in an hour).</param>
/// <param name="RepeatEntriesToday">Today's repeat entries (a member let in again the same day).</param>
public sealed record DashboardDto(
    DateOnly Date,
    int CheckInsToday,
    int DeniedToday,
    IReadOnlyList<HourCount> CheckInsByHour,
    int ActiveMembers,
    int ExpiringSoonMembers,
    int ExpiredMembers,
    decimal RevenueSubscriptions,
    decimal RevenuePrivateTraining,
    decimal RevenueCafeteria,
    decimal RevenueTotal,
    IReadOnlyList<StockLevelDto> LowStock,
    IReadOnlyList<MemberSummary> ExpiringSoon,
    Currency Currency = Currency.Usd,
    int RepeatEntriesToday = 0);

/// <summary>
/// The payments of one plan length: a membership by its <see cref="Days"/> (v0.8; <see cref="Months"/> 0), the private
/// training service by its <see cref="Months"/> (<see cref="Days"/> 0).
/// </summary>
public sealed record SubscriptionReportRow(SubscriptionKind Kind, int Months, int Count, decimal Total, int Days = 0);

public sealed record StaffAmount(int StaffId, string StaffName, int Count, decimal Total);

public sealed record SubscriptionReportDto(
    DateOnly From,
    DateOnly To,
    int Count,
    decimal Total,
    IReadOnlyList<SubscriptionReportRow> ByPlan,
    IReadOnlyList<DayAmount> ByDay,
    IReadOnlyList<StaffAmount> ByStaff,
    CurrencyTotals? Paid = null,
    Currency Currency = Currency.Usd);

/// <param name="Admitted">Admitted entries (every entry, repeats too).</param>
/// <param name="ByDay">The people per day (different members) and the repeat entries.</param>
/// <param name="ByHour">The people per hour (a member counts once in an hour of a day).</param>
/// <param name="RepeatEntries">Entries of a member let in again the same day.</param>
public sealed record AttendanceReportDto(
    DateOnly From,
    DateOnly To,
    int TotalScans,
    int Admitted,
    int Denied,
    int UniqueMembers,
    IReadOnlyList<DayCount> ByDay,
    IReadOnlyList<HourCount> ByHour,
    int RepeatEntries = 0);

public sealed record SalesReportDto(
    DateOnly From,
    DateOnly To,
    int SaleCount,
    decimal Total,
    IReadOnlyList<DayAmount> ByDay,
    IReadOnlyList<ProductSalesDto> ByProduct,
    IReadOnlyList<StaffAmount> ByCashier,
    CurrencyTotals? Paid = null,
    Currency Currency = Currency.Usd);

/// <summary>
/// The admin settings. <see cref="PrivateTrainingMonthlyFee"/> is in the <see cref="InputCurrency"/>; amounts in Syrian
/// pounds converted from dollars are rounded to a multiple of <see cref="SypRoundingStep"/> pounds. <c>PUT /api/settings</c>
/// does not change the input currency (<c>PUT /api/settings/currency</c> does); it answers 409 <c>currency_changed</c>
/// when the one sent is not the current one (the fee would be read in the wrong currency). H2: <see cref="WeekStartsOn"/>
/// (the weekly report's first day, Saturday by default) and <see cref="GymName"/> (the LAN discovery answer) always come
/// with a read; in <c>PUT</c> null keeps them.
/// </summary>
public sealed record SettingsDto(
    int ExpiringSoonDays,
    decimal PrivateTrainingMonthlyFee,
    int SypRoundingStep = CurrencyRules.DefaultSypRoundingStep,
    Currency InputCurrency = Currency.Usd,
    DayOfWeek? WeekStartsOn = null,
    string? GymName = null);
