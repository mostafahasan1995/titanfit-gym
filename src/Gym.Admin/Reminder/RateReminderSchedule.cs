using Gym.Contracts;
using Gym.Domain;

namespace Gym.Admin.Reminder;

/// <summary>What the reminder does now.</summary>
public enum ReminderAction
{
    /// <summary>Nothing today: today's rate was entered or kept, or prices are in Syrian pounds (close the window if open).</summary>
    None,

    /// <summary>Not yet: before 11:00, shown less than an hour ago, or the server does not answer.</summary>
    Wait,

    /// <summary>Show the reminder now (or bring it to the front again, with the sound).</summary>
    Show,
}

/// <summary>The decision, when to look again, and why (for the log and <c>--rate-reminder --check</c>).</summary>
public sealed record ReminderStep(ReminderAction Action, DateTime NextCheck, string Reason);

/// <summary>
/// When the daily exchange rate reminder shows on the server PC (owner, 2026-12-01): at 11:00 PC time, only while prices
/// are in US dollars and today's rate was neither entered nor kept. A PC that was off or logged out at 11:00 shows it at
/// the next start after 11:00. Closed or ignored, it comes back every hour until someone updates or keeps the rate. A
/// warning only: nothing is ever blocked.
/// </summary>
public static class RateReminderSchedule
{
    /// <summary>The time of the daily reminder (PC local time).</summary>
    public static TimeOnly RemindAt { get; } = new(11, 0);

    /// <summary>How long until an unanswered reminder shows again.</summary>
    public static TimeSpan RepeatEvery { get; } = TimeSpan.FromHours(1);

    /// <summary>How soon to ask the server again when it does not answer.</summary>
    public static TimeSpan RetryEvery { get; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// True when the rate in use is from today (entered or kept). The later of the server's and this PC's day counts,
    /// like on the stations.
    /// </summary>
    public static bool IsEnteredToday(ExchangeRateStatusDto status, DateOnly localToday)
    {
        ArgumentNullException.ThrowIfNull(status);
        var day = status.Today > localToday ? status.Today : localToday;
        return CurrencyRules.GetState(status.Rate?.Date, day) == ExchangeRateState.Today;
    }

    /// <param name="nowLocal">This PC's local time.</param>
    /// <param name="status">The server's answer, or null when it does not answer.</param>
    /// <param name="lastShownLocal">When the reminder last showed (local time), or null.</param>
    public static ReminderStep Next(DateTime nowLocal, ExchangeRateStatusDto? status, DateTime? lastShownLocal)
    {
        var today = DateOnly.FromDateTime(nowLocal);
        var dueToday = today.ToDateTime(RemindAt);
        var dueTomorrow = today.AddDays(1).ToDateTime(RemindAt);
        if (status is null)
        {
            return new(ReminderAction.Wait, nowLocal + RetryEvery, "the server does not answer; asking again in a minute");
        }

        if (status.InputCurrency == Currency.Syp)
        {
            return new(ReminderAction.None, dueTomorrow, "prices are in Syrian pounds: no exchange rate is needed");
        }

        if (IsEnteredToday(status, today))
        {
            return new(ReminderAction.None, dueTomorrow, "today's rate was entered or kept");
        }

        if (nowLocal < dueToday)
        {
            return new(ReminderAction.Wait, dueToday, "today's rate is missing; the reminder shows at 11:00");
        }

        if (lastShownLocal is { } last && DateOnly.FromDateTime(last) == today && nowLocal < last + RepeatEvery)
        {
            return new(ReminderAction.Wait, last + RepeatEvery, "shown less than an hour ago; it shows again one hour after the last time");
        }

        return new(ReminderAction.Show, nowLocal + RepeatEvery, "11:00 has passed and today's rate is missing");
    }
}
