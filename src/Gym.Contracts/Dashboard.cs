namespace Gym.Contracts;

public sealed record HourCount(int Hour, int Count);

public sealed record DayAmount(DateOnly Date, int Count, decimal Total);

public sealed record DayCount(DateOnly Date, int Count);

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
    Currency Currency = Currency.Usd);

public sealed record SubscriptionReportRow(SubscriptionKind Kind, int Months, int Count, decimal Total);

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

public sealed record AttendanceReportDto(
    DateOnly From,
    DateOnly To,
    int TotalScans,
    int Admitted,
    int Denied,
    int UniqueMembers,
    IReadOnlyList<DayCount> ByDay,
    IReadOnlyList<HourCount> ByHour);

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
/// when the one sent is not the current one (the fee would be read in the wrong currency).
/// </summary>
public sealed record SettingsDto(
    int ExpiringSoonDays,
    decimal PrivateTrainingMonthlyFee,
    int SypRoundingStep = CurrencyRules.DefaultSypRoundingStep,
    Currency InputCurrency = Currency.Usd);
