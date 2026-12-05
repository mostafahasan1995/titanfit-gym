using Gym.Admin.Logic;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Tests.Admin;

/// <summary>The numbers behind the luxe dashboard's charts: the daily revenue, the value axis and the check-in hours.</summary>
public sealed class DashboardSeriesTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);

    [Fact]
    public void Daily_revenue_has_every_day_with_subscriptions_and_sales_together()
    {
        var subscriptions = new[] { new DayAmount(Today, 2, 75m), new DayAmount(Today.AddDays(-3), 1, 25m), new DayAmount(Today.AddDays(-40), 1, 99m) };
        var sales = new[] { new DayAmount(Today, 9, 86.05m), new DayAmount(Today.AddDays(-29), 3, 4.5m) };

        var days = DashboardSeries.DailyRevenue(Today, 30, subscriptions, sales);

        Assert.Equal(30, days.Count);
        Assert.Equal(Today.AddDays(-29), days[0].Date);
        Assert.Equal(Today, days[^1].Date);
        Assert.Equal(161.05m, days[^1].Total);
        Assert.Equal(25m, days[^4].Total);
        Assert.Equal(4.5m, days[0].Total);
        Assert.Equal(0m, days[1].Total);
        Assert.Equal(Math.Round(190.55m / 30, 2), DashboardSeries.Average(days));
        Assert.Equal(Today, DashboardSeries.Best(days)!.Date);
        Assert.Null(DashboardSeries.Best(DashboardSeries.DailyRevenue(Today, 30, [], [])));
    }

    [Theory]
    [InlineData(612, 750, 250)]
    [InlineData(486.5, 600, 200)]
    [InlineData(9.5, 15, 5)]
    [InlineData(5629250, 7500000, 2500000)]
    [InlineData(0, 100, 25)]
    public void The_value_axis_has_round_steps_with_head_room(double max, double top, double step)
    {
        var (axisTop, axisStep) = DashboardSeries.NiceAxis((decimal)max);

        Assert.Equal((decimal)top, axisTop);
        Assert.Equal((decimal)step, axisStep);
        Assert.True(axisTop >= (decimal)max);
    }

    [Fact]
    public void Axis_labels_are_short()
    {
        Assert.Equal("$600", DashboardSeries.AxisLabel(600, Currency.Usd));
        Assert.Equal("$1,200", DashboardSeries.AxisLabel(1200, Currency.Usd));
        Assert.Equal("7.5M", DashboardSeries.AxisLabel(7_500_000, Currency.Syp));
        Assert.Equal("750K", DashboardSeries.AxisLabel(750_000, Currency.Syp));
        Assert.Equal("0", DashboardSeries.AxisLabel(0, Currency.Syp));
    }

    [Fact]
    public void The_hour_bars_cover_the_day_and_light_the_busiest_hour()
    {
        var hours = DashboardSeries.Hours([new HourCount(5, 2), new HourCount(18, 22), new HourCount(19, 22), new HourCount(7, 9)]);

        Assert.Equal(5, hours.Hours[0]);
        Assert.Equal(23, hours.Hours[^1]);
        Assert.Equal(19, hours.Hours.Count);
        Assert.Equal(18, hours.Hours[hours.PeakIndex]);
        Assert.Equal(55, hours.Total);

        var empty = DashboardSeries.Hours([]);
        Assert.Equal(-1, empty.PeakIndex);
        Assert.Equal(6, empty.Hours[0]);
        Assert.Equal(18, empty.Counts.Count);
    }
}
