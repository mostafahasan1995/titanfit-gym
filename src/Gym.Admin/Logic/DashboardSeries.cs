using System.Globalization;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Admin.Logic;

/// <summary>One day of revenue (memberships, private training and cafeteria together) in the input currency.</summary>
public sealed record DayRevenue(DateOnly Date, decimal Total);

/// <summary>Check-ins per hour for the bars: the hours shown, their counts and the busiest one (-1 when none).</summary>
public sealed record HourBarsData(IReadOnlyList<int> Hours, IReadOnlyList<int> Counts, int PeakIndex)
{
    public int Total => Counts.Sum();
}

/// <summary>
/// The numbers behind the luxe dashboard's charts (docs/PLAN.md, "Admin app"): the daily revenue of the last 30 days from
/// the subscription and sales reports by day, a rounded axis, and the hours of the check-in bars.
/// </summary>
public static class DashboardSeries
{
    /// <summary>The days of the revenue chart.</summary>
    public const int RevenueDays = 30;

    /// <summary>Every day from <paramref name="today"/> − (days − 1) to today with the subscriptions and sales of that day (0 when none).</summary>
    public static IReadOnlyList<DayRevenue> DailyRevenue(DateOnly today, int days, IEnumerable<DayAmount> subscriptions, IEnumerable<DayAmount> sales)
    {
        ArgumentNullException.ThrowIfNull(subscriptions);
        ArgumentNullException.ThrowIfNull(sales);
        var totals = new Dictionary<DateOnly, decimal>();
        foreach (var day in subscriptions.Concat(sales))
        {
            totals[day.Date] = totals.GetValueOrDefault(day.Date) + day.Total;
        }

        var first = today.AddDays(-(Math.Max(1, days) - 1));
        return Enumerable.Range(0, Math.Max(1, days))
            .Select(i => first.AddDays(i))
            .Select(d => new DayRevenue(d, totals.GetValueOrDefault(d)))
            .ToList();
    }

    /// <summary>The average per day over all the days shown.</summary>
    public static decimal Average(IReadOnlyList<DayRevenue> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        return days.Count == 0 ? 0 : Math.Round(days.Sum(d => d.Total) / days.Count, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>The best day (the latest of equal ones), or null when every day is 0.</summary>
    public static DayRevenue? Best(IReadOnlyList<DayRevenue> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        return days.Where(d => d.Total > 0).OrderByDescending(d => d.Total).ThenByDescending(d => d.Date).FirstOrDefault();
    }

    /// <summary>
    /// A round top for the value axis above <paramref name="max"/> (at least 10 % head room) and its step, with
    /// <paramref name="ticks"/> steps: 1, 2, 2.5 or 5 times a power of ten. 0 gives 100 in steps of 25 (an empty chart).
    /// </summary>
    public static (decimal Top, decimal Step) NiceAxis(decimal max, int ticks = 3)
    {
        ticks = Math.Max(1, ticks);
        if (max <= 0)
        {
            return (100m, 25m);
        }

        var raw = (double)max * 1.1 / ticks;
        var power = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var step = new[] { 1, 2, 2.5, 5, 10 }.Select(f => f * power).First(s => s >= raw);
        var stepValue = (decimal)step;
        return (stepValue * ticks, stepValue);
    }

    /// <summary>An axis label: "$600" or "1.2M" / "750K" for pounds (short, no currency word).</summary>
    public static string AxisLabel(decimal value, Currency currency)
    {
        if (currency == Currency.Syp)
        {
            return value >= 1_000_000
                ? (value / 1_000_000).ToString("0.#", CultureInfo.InvariantCulture) + "M"
                : value >= 1_000 ? (value / 1_000).ToString("0.#", CultureInfo.InvariantCulture) + "K" : value.ToString("0", CultureInfo.InvariantCulture);
        }

        return "$" + value.ToString("#,0", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The hours of the check-in bars: <paramref name="firstHour"/> to <paramref name="lastHour"/>, widened to any hour
    /// with check-ins; the busiest hour is the first of the highest.
    /// </summary>
    public static HourBarsData Hours(IReadOnlyList<HourCount> byHour, int firstHour = 6, int lastHour = 23)
    {
        ArgumentNullException.ThrowIfNull(byHour);
        var withData = byHour.Where(h => h.Count > 0).Select(h => h.Hour).ToList();
        var from = Math.Min(firstHour, withData.Count == 0 ? firstHour : withData.Min());
        var to = Math.Max(lastHour, withData.Count == 0 ? lastHour : withData.Max());
        var hours = Enumerable.Range(from, to - from + 1).ToList();
        var counts = hours.Select(h => byHour.Where(x => x.Hour == h).Sum(x => x.Count)).ToList();
        var max = counts.Count == 0 ? 0 : counts.Max();
        return new HourBarsData(hours, counts, max <= 0 ? -1 : counts.IndexOf(max));
    }
}
