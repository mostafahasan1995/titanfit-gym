using System.Net;
using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.Admin.Reminder;
using Gym.Api.Endpoints;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Microsoft.AspNetCore.Http;

namespace Gym.Tests.Admin;

/// <summary>
/// The daily 11:00 exchange rate reminder on the server PC (fake clock: the PC's local time is passed in), the
/// conversion preview before the input currency changes, and who may read the reminder status without a login.
/// </summary>
public sealed class RateReminderTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    [Fact]
    public void Before_11_it_waits_until_11()
    {
        var step = RateReminderSchedule.Next(At(10, 59), Status(Today.AddDays(-1)), null);

        Assert.Equal((ReminderAction.Wait, At(11, 0)), (step.Action, step.NextCheck));
    }

    [Fact]
    public void At_11_without_today_s_rate_it_shows()
    {
        Assert.Equal(ReminderAction.Show, RateReminderSchedule.Next(At(11, 0), Status(Today.AddDays(-1)), null).Action);
        Assert.Equal(ReminderAction.Show, RateReminderSchedule.Next(At(11, 0), Status(null), null).Action); // no rate at all
    }

    [Fact]
    public void Entered_or_kept_today_means_no_reminder_today()
    {
        var entered = RateReminderSchedule.Next(At(11, 30), Status(Today), null);
        var kept = RateReminderSchedule.Next(At(15, 0), Status(Today, kept: true), At(11, 0));

        Assert.Equal((ReminderAction.None, At(11, 0).AddDays(1)), (entered.Action, entered.NextCheck));
        Assert.Equal(ReminderAction.None, kept.Action);
    }

    [Fact]
    public void A_pc_that_was_off_at_11_shows_it_at_the_next_start()
    {
        // Logged on at 14:20: never shown today, so it shows at once.
        Assert.Equal(ReminderAction.Show, RateReminderSchedule.Next(At(14, 20), Status(Today.AddDays(-2)), null).Action);

        // Shown yesterday (closed, never answered): today it shows again after 11:00.
        Assert.Equal(ReminderAction.Show, RateReminderSchedule.Next(At(11, 5), Status(Today.AddDays(-1)), At(16, 0).AddDays(-1)).Action);
        Assert.Equal(ReminderAction.Wait, RateReminderSchedule.Next(At(9, 0), Status(Today.AddDays(-1)), At(16, 0).AddDays(-1)).Action);
    }

    [Fact]
    public void Closed_or_ignored_it_comes_back_every_hour()
    {
        var status = Status(Today.AddDays(-1));

        var soon = RateReminderSchedule.Next(At(11, 40), status, At(11, 0));
        Assert.Equal((ReminderAction.Wait, At(12, 0)), (soon.Action, soon.NextCheck));
        Assert.Equal(ReminderAction.Show, RateReminderSchedule.Next(At(12, 0), status, At(11, 0)).Action);
        Assert.Equal(ReminderAction.Show, RateReminderSchedule.Next(At(17, 10), status, At(12, 0)).Action);
    }

    [Fact]
    public void With_prices_in_pounds_or_no_answer_it_never_shows()
    {
        var syp = RateReminderSchedule.Next(At(12, 0), Status(Today.AddDays(-5)) with { InputCurrency = Currency.Syp }, null);
        var offline = RateReminderSchedule.Next(At(12, 0), null, null);

        Assert.Equal(ReminderAction.None, syp.Action);
        Assert.Equal((ReminderAction.Wait, At(12, 1)), (offline.Action, offline.NextCheck));
    }

    [Fact]
    public void After_midnight_the_later_day_counts()
    {
        // The server still says yesterday (its last answer), the PC is already on the new day: yesterday's rate is old.
        var status = Status(Today.AddDays(-1)) with { Today = Today.AddDays(-1) };

        Assert.False(RateReminderSchedule.IsEnteredToday(status, Today));
        Assert.True(RateReminderSchedule.IsEnteredToday(status, Today.AddDays(-1)));
    }

    [Fact]
    public void The_conversion_preview_lists_every_plan_the_fee_and_three_items_like_the_server_converts()
    {
        PlanDto[] plans = [new(1, 30, 20m, true), new(2, 90, 55m, true), new(3, 180, 100m, false)];
        var settings = new SettingsDto(3, 25m, 500);
        ProductDto[] products =
        [
            Product(1, "Water", 0.25m), Product(2, "Whey", 38m), Product(3, "Bar", 1.25m), Product(4, "Shake", 3.5m),
        ];

        var rows = CurrencySwitch.Preview(plans, settings, products, Currency.Syp, 11_480m, AppLanguage.English);

        Assert.Equal(3 + 1 + CurrencySwitch.ItemExamples, rows.Count);
        Assert.Equal(new CurrencySwitchRow("Plan · 30 days", "$20.00", "229,500 SYP"), rows[0]); // 229,600 → nearest 500
        Assert.Equal("Plan · 180 days", rows[2].What); // inactive plans are converted too, listed last
        Assert.Equal(new CurrencySwitchRow("Private training, monthly fee", "$25.00", "287,000 SYP"), rows[3]);
        Assert.Equal(new CurrencySwitchRow("Bar", "$1.25", "14,500 SYP"), rows[4]); // items by name: Bar, Shake, Water; 14,350 → 14,500
        Assert.Equal(new CurrencySwitchRow("Water", "$0.25", "3,000 SYP"), rows[6]); // 2,870 → 3,000

        var noRate = CurrencySwitch.Preview(plans, settings, products, Currency.Syp, null, AppLanguage.English);
        Assert.All(noRate, r => Assert.Equal("—", r.After));

        PlanDto[] inPounds = [new(1, 1, 230_000m, true, Currency.Syp)]; // a 1-day plan
        var back = CurrencySwitch.Preview(inPounds, settings with { PrivateTrainingMonthlyFee = 287_500m, InputCurrency = Currency.Syp }, [], Currency.Usd, 12_000m, AppLanguage.English);
        Assert.Equal(new CurrencySwitchRow("Plan · 1 day", "230,000 SYP", "$19.17"), back[0]);
        Assert.Equal("$23.96", back[1].After); // 287,500 ÷ 12,000
        Assert.Contains("4 plans", CurrencySwitch.Summary(4, 17, AppLanguage.English), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("127.0.0.1", "127.0.0.1", true)]
    [InlineData("::1", "::1", true)]
    [InlineData("::ffff:127.0.0.1", "::ffff:127.0.0.1", true)]
    [InlineData("192.168.1.10", "192.168.1.10", true)] // the server PC calling itself by its LAN address
    [InlineData("192.168.1.20", "192.168.1.10", false)] // another PC on the LAN
    [InlineData("::ffff:192.168.1.20", "::ffff:192.168.1.10", false)]
    public void Only_the_server_pc_itself_reads_the_reminder_status_without_a_login(string remote, string local, bool allowed)
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        http.Connection.LocalIpAddress = IPAddress.Parse(local);

        Assert.Equal(allowed, AdminEndpoints.IsFromThisPc(http.Connection));
    }

    [Fact]
    public void A_request_without_a_client_address_is_not_the_server_pc()
    {
        var http = new DefaultHttpContext();
        http.Connection.LocalIpAddress = IPAddress.Loopback;

        Assert.False(AdminEndpoints.IsFromThisPc(http.Connection));
    }

    [Fact]
    public void The_settings_currency_strings_are_complete()
    {
        Assert.Empty(LocalTextAudit.FindProblems(typeof(CurrencyText).Assembly));
        Assert.Equal("Kept (same rate)", CurrencyText.Kept.En);
        Assert.NotEmpty(RateReminderText.Keep.Ar);
    }

    private static DateTime At(int hour, int minute) => Today.ToDateTime(new TimeOnly(hour, minute));

    private static ExchangeRateStatusDto Status(DateOnly? rateDate, bool kept = false)
    {
        var rate = rateDate is { } date ? new ExchangeRateDto(7, date, 11_500m, 1, "Admin", date.ToDateTime(new TimeOnly(9, 0)), kept) : null;
        return new ExchangeRateStatusDto(Today, rate, CurrencyRules.GetState(rateDate, Today), 1, Currency.Usd);
    }

    private static ProductDto Product(int id, string name, decimal price) =>
        new(id, name, name, 1, "Drinks", "مشروبات", null, price, 0, true, 10, false);
}
