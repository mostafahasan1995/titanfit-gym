using Gym.Contracts;
using Gym.Domain;
using Gym.Reception;
using Gym.Reception.Logic;
using Gym.UI;
using static Gym.Tests.Domain.Dates;

namespace Gym.Tests.Reception;

/// <summary>The check-in card texts, the renew date preview, counted words and the phone field.</summary>
public sealed class CheckInCardTests
{
    private static readonly DateTime At = new(2026, 11, 27, 16, 42, 0, DateTimeKind.Utc);

    [Fact]
    public void Active_is_green_with_the_days_left()
    {
        var card = CheckInCard.For(Result(CheckInResult.Active, daysLeft: 25), "18:42", AppLanguage.English);

        Assert.Equal(CardTone.Good, card.Tone);
        Assert.Equal("Access granted", card.Headline);
        Assert.Equal("Active · 25 days left", card.StatusText);
        Assert.Equal("25", card.DaysNumber);
        Assert.Equal("days left", card.DaysCaption);
        Assert.Equal("Entry logged at 18:42.", card.Note);
        Assert.False(card.ShowRenew);
    }

    [Fact]
    public void Expiring_soon_is_amber_with_the_days_to_go()
    {
        var card = CheckInCard.For(Result(CheckInResult.ExpiringSoon, daysLeft: 2), "18:42", AppLanguage.English);

        Assert.Equal(CardTone.Warning, card.Tone);
        Assert.Equal("Renew soon", card.Headline);
        Assert.Equal("Expires in 2 days", card.StatusText);
        Assert.False(card.ShowRenew);
    }

    [Fact]
    public void Expired_is_red_with_the_days_since_and_a_Renew_button()
    {
        var card = CheckInCard.For(Result(CheckInResult.Expired, daysOverdue: 6), "18:42", AppLanguage.English);

        Assert.Equal(CardTone.Bad, card.Tone);
        Assert.Equal("Access denied", card.Headline);
        Assert.Equal("Expired 6 days ago", card.StatusText);
        Assert.Equal("6", card.DaysNumber);
        Assert.Equal("days since expiry", card.DaysCaption);
        Assert.True(card.ShowRenew);
    }

    [Fact]
    public void Never_paid_is_red_with_Renew_and_unknown_codes_are_red_without()
    {
        var never = CheckInCard.For(Result(CheckInResult.NoSubscription), "18:42", AppLanguage.English);
        var unknown = CheckInCard.For(Result(CheckInResult.UnknownMember), "18:42", AppLanguage.English);

        Assert.Equal(CardTone.Bad, never.Tone);
        Assert.True(never.ShowRenew);
        Assert.Equal("—", never.DaysNumber);
        Assert.Equal(CardTone.Bad, unknown.Tone);
        Assert.False(unknown.ShowRenew);
        Assert.Equal("Not recognised", unknown.Headline);
    }

    [Fact]
    public void A_repeat_entry_is_orange_lets_the_member_in_and_says_when_he_came_in_earlier()
    {
        var earlier = At.AddMinutes(-130);
        var card = CheckInCard.For(Result(CheckInResult.Active, daysLeft: 25) with { EarlierToday = [earlier] }, "18:42", AppLanguage.English);

        Assert.Equal(CardTone.Warning, card.Tone);
        Assert.Equal(CardTone.Good, card.StatusTone); // the subscription is still shown green
        Assert.True(card.IsRepeat);
        Assert.Equal("Access granted again", card.Headline);
        Assert.Equal($"Came in earlier today at {DateText.Time(earlier)}, 2 h 10 min ago", card.RepeatText);
        Assert.Equal("Active · 25 days left", card.StatusText);
        Assert.Equal("Entry logged at 18:42 as a repeat entry.", card.Note);
        Assert.False(card.ShowRenew);
    }

    [Fact]
    public void Several_earlier_entries_are_all_listed_with_the_time_since_the_last_one()
    {
        var (first, second) = (At.AddMinutes(-447), At.AddMinutes(-65));
        var checkIn = Result(CheckInResult.Active, daysLeft: 25) with { EarlierToday = [first, second] };

        var english = CheckInCard.For(checkIn, "18:42", AppLanguage.English);
        var arabic = CheckInCard.For(checkIn, "18:42", AppLanguage.Arabic);

        Assert.Equal($"Came in earlier today at {DateText.Time(first)} · {DateText.Time(second)}, last time 1 h 5 min ago", english.RepeatText);
        Assert.Equal("مسموح بالدخول مجددًا", arabic.Headline);
        Assert.Equal(
            BidiText.FixNumbers($"دخل في وقت سابق اليوم الساعة {DateText.Time(first)} · {DateText.Time(second)}، آخر مرة قبل ساعة و5 دقائق", AppLanguage.Arabic),
            arabic.RepeatText);

        // Arabic: each time is one left-to-right run, the earlier one first (read right to left), so none comes out reversed.
        var firstRun = arabic.RepeatText.IndexOf(BidiText.Ltr(DateText.Time(first)), StringComparison.Ordinal);
        var secondRun = arabic.RepeatText.IndexOf(BidiText.Ltr(DateText.Time(second)), StringComparison.Ordinal);
        Assert.True(firstRun > 0 && secondRun > firstRun, arabic.RepeatText);
        Assert.Equal("سُجّل الدخول الساعة 18:42 كدخول متكرر.", arabic.Note);
    }

    [Fact]
    public void A_repeat_of_an_expiring_member_stays_orange_with_the_renew_reminder()
    {
        var card = CheckInCard.For(Result(CheckInResult.ExpiringSoon, daysLeft: 2) with { EarlierToday = [At.AddHours(-3)] }, "18:42", AppLanguage.English);

        Assert.Equal((CardTone.Warning, CardTone.Warning), (card.Tone, card.StatusTone));
        Assert.Equal("Access granted again", card.Headline);
        Assert.Equal("Entry logged. Remind the member to renew.", card.Note);
        Assert.Equal($"Came in earlier today at {DateText.Time(At.AddHours(-3))}, 3 h ago", card.RepeatText);
    }

    [Fact]
    public void A_first_entry_and_a_refused_scan_are_never_marked_repeat()
    {
        var first = Result(CheckInResult.Active, daysLeft: 25);
        var refused = Result(CheckInResult.Expired, daysOverdue: 6) with { EarlierToday = [At.AddHours(-3)] };

        Assert.False(CheckInCard.For(first, "18:42", AppLanguage.English).IsRepeat);
        Assert.Equal(CardTone.Good, CheckInCard.ToneOf(first));
        Assert.Equal(CardTone.Bad, CheckInCard.ToneOf(refused));
        Assert.False(CheckInCard.For(refused, "18:42", AppLanguage.English).IsRepeat);
        Assert.Equal("Active", CheckInCard.ShortLabel(first).En);
    }

    [Fact]
    public void A_repeat_in_a_list_carries_the_orange_Repeat_mark()
    {
        var repeat = Result(CheckInResult.Active, daysLeft: 25) with { EarlierToday = [At.AddHours(-3)] };

        Assert.Equal(("Repeat", "متكرر"), (CheckInCard.ShortLabel(repeat).En, CheckInCard.ShortLabel(repeat).Ar));
        Assert.Equal(Gym.UI.Controls.PillTone.Warning, CheckInCard.PillToneOf(repeat));
        Assert.Equal(CardTone.Warning, CheckInCard.ToneOf(repeat));
        Assert.Equal(Gym.UI.Controls.PillTone.Good, CheckInCard.PillToneOf(Result(CheckInResult.Active, daysLeft: 25)));
    }

    [Theory]
    [InlineData(0.5, "1 min", "دقيقة")]
    [InlineData(1, "1 min", "دقيقة")]
    [InlineData(2, "2 min", "دقيقتين")]
    [InlineData(10, "10 min", "10 دقائق")]
    [InlineData(45, "45 min", "45 دقيقة")]
    [InlineData(60, "1 h", "ساعة")]
    [InlineData(130, "2 h 10 min", "ساعتين و10 دقائق")]
    [InlineData(185, "3 h 5 min", "3 ساعات و5 دقائق")]
    [InlineData(720, "12 h", "12 ساعة")]
    public void Time_since_the_earlier_entry_is_counted_in_both_languages(double minutes, string english, string arabic)
    {
        Assert.Equal(english, ReceptionFormat.Duration(TimeSpan.FromMinutes(minutes), AppLanguage.English));
        Assert.Equal(arabic, ReceptionFormat.Duration(TimeSpan.FromMinutes(minutes), AppLanguage.Arabic));
    }

    [Theory]
    [InlineData(CheckInResult.ExpiringSoon, 0, 0, "Expires today", "ينتهي اليوم")]
    [InlineData(CheckInResult.ExpiringSoon, 1, 0, "Expires tomorrow", "ينتهي غدًا")]
    [InlineData(CheckInResult.ExpiringSoon, 2, 0, "Expires in 2 days", "ينتهي بعد يومين")]
    [InlineData(CheckInResult.ExpiringSoon, 3, 0, "Expires in 3 days", "ينتهي بعد 3 أيام")]
    [InlineData(CheckInResult.Active, 25, 0, "Active · 25 days left", "فعّال · متبقٍ 25 يومًا")]
    [InlineData(CheckInResult.Active, 10, 0, "Active · 10 days left", "فعّال · متبقٍ 10 أيام")]
    [InlineData(CheckInResult.Expired, 0, 1, "Expired yesterday", "انتهى أمس")]
    [InlineData(CheckInResult.Expired, 0, 2, "Expired 2 days ago", "انتهى منذ يومين")]
    [InlineData(CheckInResult.Expired, 0, 40, "Expired 40 days ago", "انتهى منذ 40 يومًا")]
    [InlineData(CheckInResult.NoSubscription, 0, 0, "No subscription yet", "لا يوجد اشتراك بعد")]
    public void Status_text_in_both_languages(CheckInResult result, int daysLeft, int daysOverdue, string english, string arabic)
    {
        Assert.Equal(english, CheckInCard.StatusText(result, daysLeft, daysOverdue, AppLanguage.English));
        Assert.Equal(arabic, CheckInCard.StatusText(result, daysLeft, daysOverdue, AppLanguage.Arabic));
    }

    [Fact]
    public void A_members_status_uses_the_same_words()
    {
        var expiring = new SubscriptionStatusDto(SubscriptionStatus.ExpiringSoon, D("2026-11-29"), 2, 0);

        Assert.Equal("Expires in 2 days", CheckInCard.StatusText(expiring, AppLanguage.English));
        Assert.Equal("No subscription yet", CheckInCard.StatusText(null, AppLanguage.English));
    }

    [Theory]
    [InlineData(1, "1 month", "شهر واحد")]
    [InlineData(2, "2 months", "شهران")]
    [InlineData(3, "3 months", "3 أشهر")]
    [InlineData(6, "6 months", "6 أشهر")]
    [InlineData(12, "12 months", "12 شهرًا")]
    [InlineData(100, "100 months", "100 شهر")]
    public void Months_are_counted_correctly(int months, string english, string arabic)
    {
        Assert.Equal(english, ReceptionFormat.Months(months, AppLanguage.English));
        Assert.Equal(arabic, ReceptionFormat.Months(months, AppLanguage.Arabic));
    }

    [Theory]
    [InlineData(1, "1 day", "يوم واحد")]
    [InlineData(2, "2 days", "يومان")]
    [InlineData(7, "7 days", "7 أيام")]
    [InlineData(10, "10 days", "10 أيام")]
    [InlineData(15, "15 days", "15 يومًا")]
    [InlineData(30, "30 days", "30 يومًا")]
    [InlineData(90, "90 days", "90 يومًا")]
    [InlineData(100, "100 days", "100 يوم")]
    [InlineData(103, "103 days", "103 أيام")]
    [InlineData(180, "180 days", "180 يومًا")]
    [InlineData(365, "365 days", "365 يومًا")]
    [InlineData(3650, "3,650 days", "3,650 يومًا")]
    public void Plan_days_are_counted_correctly(int days, string english, string arabic)
    {
        Assert.Equal(english, PlanLengthText.Days(days, AppLanguage.English));
        Assert.Equal(arabic, PlanLengthText.Days(days, AppLanguage.Arabic));
    }

    [Fact]
    public void A_payment_shows_a_membership_in_days_and_the_private_service_in_months()
    {
        var membership = new SubscriptionDto(1, Guid.NewGuid(), SubscriptionKind.Membership, 1, 0, D("2026-12-09"), D("2026-12-15"), 12m, 2, "Sara", DateTime.UtcNow, Days: 7);
        var beforeV08 = membership with { Months = 3, Days = 0 };
        var service = membership with { Kind = SubscriptionKind.PrivateTraining, PlanId = null, Months = 3, Days = 0 };

        Assert.Equal("7 days", PlanLengthText.Of(membership, AppLanguage.English));
        Assert.Equal("7 أيام", PlanLengthText.Of(membership, AppLanguage.Arabic));
        Assert.Equal("90 days", PlanLengthText.Of(beforeV08, AppLanguage.English)); // its months in days
        Assert.Equal("3 أشهر", PlanLengthText.Of(service, AppLanguage.Arabic));
    }

    [Fact]
    public void Early_renewal_starts_the_day_after_the_current_end()
    {
        // PLAN example: 30 days bought on 26 Nov are valid up to 25 Dec; renewed on 20 Dec for 30 days: 26 Dec to 24 Jan.
        var preview = RenewPreview.For(D("2026-12-25"), D("2026-12-20"), 30);

        Assert.Equal(new PeriodPreview(D("2026-12-26"), D("2027-01-24"), ContinuesCurrent: true), preview);
    }

    [Fact]
    public void Renewal_after_expiry_or_a_first_payment_starts_today()
    {
        Assert.Equal(new PeriodPreview(D("2027-01-05"), D("2027-02-03"), false), RenewPreview.For(D("2026-12-25"), D("2027-01-05"), 30));
        Assert.Equal(new PeriodPreview(D("2026-11-27"), D("2027-02-24"), false), RenewPreview.For(null, D("2026-11-27"), 90));
        Assert.Equal(new PeriodPreview(D("2026-11-27"), D("2026-11-27"), false), RenewPreview.For(null, D("2026-11-27"), 1)); // today only
    }

    [Fact]
    public void Renewal_on_the_last_day_and_month_ends_follow_the_server_rules()
    {
        Assert.Equal(D("2026-11-28"), RenewPreview.For(D("2026-11-27"), D("2026-11-27"), 30).Start);
        Assert.Equal(D("2028-03-01"), RenewPreview.For(null, D("2028-01-31"), 31).End); // 29 days in February 2028
        Assert.Equal(D("2027-03-02"), RenewPreview.For(null, D("2027-01-31"), 31).End);

        // The private training service keeps its calendar months.
        Assert.Equal(D("2028-02-29"), RenewPreview.For(null, D("2028-01-31"), SubscriptionKind.PrivateTraining, 1).End);
        Assert.Equal(D("2027-02-28"), RenewPreview.For(null, D("2027-01-31"), SubscriptionKind.PrivateTraining, 1).End);
    }

    [Theory]
    [InlineData("2026-11-01", "2026-11-30", "2026-11-15", 0.5)]
    [InlineData("2026-11-01", "2026-11-30", "2026-10-20", 0.0)]
    [InlineData("2026-11-01", "2026-11-30", "2026-12-20", 1.0)]
    public void Used_part_of_the_period(string start, string end, string today, double expected)
    {
        Assert.Equal(expected, RenewPreview.UsedFraction(D(start), D(end), D(today)), 2);
    }

    [Theory]
    [InlineData("944 123 456", "0944123456")]
    [InlineData("0944 123 456", "0944123456")]
    [InlineData("+963 944 123 456", "0944123456")]
    [InlineData("00963944123456", "0944123456")]
    [InlineData("٠٩٤٤١٢٣٤٥٦", "0944123456")]
    [InlineData("011 2233445", "0112233445")]
    [InlineData("", null)]
    [InlineData("abc", null)]
    public void The_phone_is_stored_like_the_existing_members(string typed, string? stored)
    {
        Assert.Equal(stored, ReceptionPhone.Normalize(typed));
    }

    [Fact]
    public void The_phone_is_shown_in_groups()
    {
        Assert.Equal("0944 123 456", ReceptionPhone.Format("0944123456"));
        Assert.Equal("944 123 456", ReceptionPhone.ForInput("+963944123456"));
        Assert.Equal("", ReceptionPhone.Format(null));
        Assert.True(ReceptionPhone.LooksLikeMobile("0944123456"));
        Assert.False(ReceptionPhone.LooksLikeMobile("0112233445"));
    }

    [Fact]
    public void Every_reception_string_has_English_and_Arabic()
    {
        var texts = LocalTextAudit.FindTexts(typeof(ReceptionText).Assembly);

        Assert.True(texts.Count > 200);
        Assert.Empty(LocalTextAudit.FindProblems(typeof(ReceptionText).Assembly));
    }

    private static CheckInResultDto Result(CheckInResult result, int daysLeft = 0, int daysOverdue = 0) => new(
        1, result, CheckInRules.IsAdmitted(result), At, "Reception 1", CheckInMethod.QrCode,
        result == CheckInResult.UnknownMember ? null : Guid.NewGuid(),
        result == CheckInResult.UnknownMember ? null : 231,
        result == CheckInResult.UnknownMember ? null : "#00231",
        result == CheckInResult.UnknownMember ? null : "Omar Al-Khatib",
        result == CheckInResult.UnknownMember ? null : MemberType.Regular,
        null,
        result is CheckInResult.NoSubscription or CheckInResult.UnknownMember ? null : D("2026-12-22"),
        daysLeft,
        daysOverdue,
        null);
}
