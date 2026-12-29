using Gym.Domain;

namespace Gym.Tests.Messages;

/// <summary>The rules of the messages (v0.9, docs/PLAN.md "Messages"): lengths, numbers, blanks, Syriatel's answers, the days of the automatic messages.</summary>
public class SmsRulesTests
{
    [Theory]
    [InlineData('ا', 70, 1)]
    [InlineData('ا', 71, 2)]
    [InlineData('ا', 134, 2)]
    [InlineData('ا', 135, 3)]
    [InlineData('a', 160, 1)]
    [InlineData('a', 161, 2)]
    [InlineData('a', 306, 2)]
    [InlineData('a', 307, 3)]
    [InlineData('€', 80, 1)] // counts twice in the Latin alphabet
    [InlineData('€', 81, 2)]
    public void A_message_is_counted_in_parts(char letter, int count, int parts) => Assert.Equal(parts, SmsText.Measure(new string(letter, count)).Parts);

    [Fact]
    public void One_Arabic_letter_makes_the_whole_message_Arabic()
    {
        Assert.Equal(new SmsLength(0, 0, false), SmsText.Measure(null));
        Assert.Equal((100, 1, false), Of(new string('a', 100)));
        Assert.Equal((101, 2, true), Of(new string('a', 100) + "م"));

        static (int, int, bool) Of(string text) => SmsText.Measure(text) is var l ? (l.Characters, l.Parts, l.IsUnicode) : default;
    }

    [Theory]
    [InlineData("0900000000", "0900000000")]
    [InlineData("0900 000 000", "0900000000")]
    [InlineData("963900000000", "0900000000")]
    [InlineData("+963 900 000 000", "0900000000")]
    [InlineData("+963 0900-000-000", "0900000000")]
    [InlineData("00963900000000", "0900000000")]
    [InlineData("٠٩٠٠٠٠٠٠٠٠", "0900000000")]
    [InlineData("0110000000", null)] // a landline
    [InlineData("090000000", null)]
    [InlineData("09000000000", null)]
    [InlineData("905000000000", null)] // another country
    [InlineData("no number", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Only_a_Syrian_mobile_number_gets_messages(string? written, string? number)
    {
        Assert.Equal(number, SmsNumber.Normalize(written));
        if (number is not null)
        {
            Assert.Equal("0900000000", SmsNumber.Format(number, SmsNumberFormat.Local));
            Assert.Equal("963900000000", SmsNumber.Format(number, SmsNumberFormat.International));
        }
    }

    [Fact]
    public void Blanks_are_found_and_filled()
    {
        const string text = "مرحبًا (1)، ينتهي اشتراكك بتاريخ (٢). (1) (12) (0) (x)";
        Assert.Equal([1, 2, 12], SmsText.Blanks(text));
        Assert.Equal(
            "مرحبًا سامر، ينتهي اشتراكك بتاريخ 25/12/2026. سامر (12) (0) (x)",
            SmsText.Fill(text, new Dictionary<int, string> { [1] = "سامر", [2] = SmsText.Date(new DateOnly(2026, 12, 25)) }));
        Assert.Empty(SmsText.Blanks("no blanks"));

        // A name with "(2)" in it does not become a blank.
        Assert.Equal("(2) b", SmsText.Fill("(1) (2)", new Dictionary<int, string> { [1] = "(2)", [2] = "b" }));
    }

    [Theory]
    [InlineData("  Sami\r\n Haddad ", "Sami Haddad")]
    [InlineData("a;b", "a b")]
    [InlineData(";", "")]
    [InlineData(null, "")]
    public void A_value_cannot_move_the_values_after_it(string? value, string clean) => Assert.Equal(clean, SmsText.CleanValue(value));

    [Theory]
    [InlineData(1, "يوم واحد")]
    [InlineData(2, "يومان")]
    [InlineData(7, "7 أيام")]
    [InlineData(30, "30 يومًا")]
    [InlineData(100, "100 يوم")]
    [InlineData(365, "365 يومًا")]
    public void The_plan_is_written_in_Arabic(int days, string text) => Assert.Equal(text, SmsText.ArabicDays(days));

    [Theory]
    [InlineData("123456", "123456")]
    [InlineData(" 123456 \r\n", "123456")]
    [InlineData("\uFEFF123456", "123456")]
    [InlineData("123456\r\n\r\n<!DOCTYPE html PUBLIC \"-//W3C//DTD\"><html><body><form></form></body></html>", "123456")]
    [InlineData("<html><body>123456</body></html>", "123456")]
    public void A_whole_number_is_the_job(string answer, string job) => Assert.Equal(new SmsSendAnswer(job, null), SmsAnswers.Send(answer));

    [Theory]
    [InlineData("Missing required parameter(s)", SmsError.MissingParameters)]
    [InlineData("Username or password is incorrect", SmsError.WrongLogin)]
    [InlineData("User isn't active", SmsError.NotActive)]
    [InlineData("User isn’t active", SmsError.NotActive)]
    [InlineData("You don't have permission to use API", SmsError.NoApiRight)]
    [InlineData("You can't perform this action", SmsError.NotAllowed)]
    [InlineData("Invalid date format", SmsError.BadDate)]
    [InlineData("Invalid  mobile   number", SmsError.BadNumber)]
    [InlineData("Sender doesn't exist", SmsError.WrongSender)]
    [InlineData("You are not allowed to send during this period", SmsError.OutsideHours)]
    [InlineData("You don't have enough balance", SmsError.NoBalance)]
    [InlineData("INTERNAL ERROR 4711", SmsError.Internal)]
    [InlineData("Job ID doesn't exist", SmsError.JobNotFound)]
    [InlineData("<html><body>Username or password is incorrect</body></html>", SmsError.WrongLogin)]
    [InlineData("Welcome to our new service", SmsError.Unreadable)]
    [InlineData("", SmsError.Unreadable)]
    [InlineData(null, SmsError.Unreadable)]
    public void A_sentence_is_an_error(string? answer, SmsError error) => Assert.Equal(new SmsSendAnswer(null, error), SmsAnswers.Send(answer));

    [Fact]
    public void How_a_good_answer_looks_is_a_setting()
    {
        Assert.Equal(new SmsSendAnswer("77", null), SmsAnswers.Send("OK: job 77, 1 message", @"^OK: job (?<job>\d+)"));
        Assert.Equal(new SmsSendAnswer(null, null), SmsAnswers.Send("Success", "^success$"));
        Assert.Equal(SmsError.Unreadable, SmsAnswers.Send("77", "[").Error); // a broken pattern finds nothing
        Assert.False(SmsAnswers.IsPattern("["));
        Assert.True(SmsAnswers.IsPattern(SmsAnswers.DefaultGoodAnswer));
    }

    [Fact]
    public void The_account_is_read_leniently()
    {
        var account = SmsAnswers.Account(
            "FirstName:Titan,LastName:Fit,Email:,AccessTimeStart:900,AccessTimeEnd:2100,UsingAPI:True,SMSBalance:8420,MMSBalance:0,ExpiryDate:31/12/2027,Active:False");
        Assert.Equal(new SmsAccountStatus("Titan Fit", new TimeOnly(9, 0), new TimeOnly(21, 0), true, 8420m, "31/12/2027", false), account);
        Assert.Null(SmsAnswers.Account("Username or password is incorrect"));
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(2, null)]
    [InlineData(4, null)]
    [InlineData(7, 7)]
    [InlineData(0, null)]
    [InlineData(-3, null)]
    public void A_reminder_before_the_end_is_due_on_its_day_only(int daysLeft, int? due)
    {
        var today = new DateOnly(2026, 12, 29);
        Assert.Equal(due, SmsRuleDates.EndingSoon(today.AddDays(daysLeft), today, [3, 7]));
    }

    [Fact]
    public void Leap_days_and_the_turn_of_the_year_count_as_days()
    {
        Assert.Equal(3, SmsRuleDates.EndingSoon(new DateOnly(2028, 3, 1), new DateOnly(2028, 2, 27), [3]));
        Assert.Equal(1, SmsRuleDates.EndingSoon(new DateOnly(2028, 2, 29), new DateOnly(2028, 2, 28), [1]));
        Assert.Equal(3, SmsRuleDates.EndingSoon(new DateOnly(2027, 1, 1), new DateOnly(2026, 12, 29), [3]));

        // A renewal or a moved end counts at once: only today's end date is looked at.
        Assert.Null(SmsRuleDates.EndingSoon(new DateOnly(2027, 1, 31), new DateOnly(2026, 12, 29), [3]));
    }

    [Theory]
    [InlineData(0, 0, null)] // the last day is still paid
    [InlineData(2, 2, null)] // day 2: the first reminder is for day 3
    [InlineData(3, 3, 3)]
    [InlineData(5, 4, 3)] // he came again on day 4: day 3 is still due, once (the key)
    [InlineData(8, 8, 7)]
    [InlineData(20, 5, null)] // he left
    [InlineData(5, 0, null)] // he never came after the end
    public void After_the_end_only_who_still_attends_is_reminded(int daysAfterEnd, int lastVisitAfterEnd, int? due)
    {
        var end = new DateOnly(2026, 12, 1);
        Assert.Equal(due, SmsRuleDates.StillAttending(end, end.AddDays(lastVisitAfterEnd), end.AddDays(daysAfterEnd), [3, 7], cameWithin: 7));
    }

    [Theory]
    [InlineData("11:59", false, false)]
    [InlineData("12:00", false, true)]
    [InlineData("17:40", false, true)] // the PC was off at 12
    [InlineData("21:00", false, false)] // too late today
    [InlineData("12:00", true, false)] // done today
    public void A_missed_hour_runs_later_the_same_day(string now, bool ranToday, bool due)
    {
        var day = new DateOnly(2026, 12, 29);
        Assert.Equal(due, SmsRuleDates.IsDue(day.ToDateTime(TimeOnly.Parse(now, System.Globalization.CultureInfo.InvariantCulture)), new TimeOnly(12, 0), ranToday ? day : day.AddDays(-1), new TimeOnly(9, 0), new TimeOnly(21, 0)));
    }

    [Theory]
    [InlineData("08:00", "09:00", "21:00", "29 09:00")]
    [InlineData("10:00", "09:00", "21:00", "29 10:00")]
    [InlineData("21:00", "09:00", "21:00", "30 09:00")]
    [InlineData("01:00", "20:00", "02:00", "29 01:00")] // over midnight
    [InlineData("03:00", "20:00", "02:00", "29 20:00")]
    [InlineData("03:00", "00:00", "00:00", "29 03:00")] // all day
    public void Messages_leave_inside_the_allowed_hours(string now, string from, string to, string leaves)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var next = SmsRuleDates.NextAllowed(new DateOnly(2026, 12, 29).ToDateTime(TimeOnly.Parse(now, culture)), TimeOnly.Parse(from, culture), TimeOnly.Parse(to, culture));
        Assert.Equal(leaves, next.ToString("dd HH:mm", culture));
    }

    [Fact]
    public void The_key_of_a_reminder_is_one_per_membership_rule_and_day()
    {
        string[] keys =
        [
            SmsRuleDates.Key(SmsRuleKind.EndingSoon, 5, 3), SmsRuleDates.Key(SmsRuleKind.EndingSoon, 5, 7), SmsRuleDates.Key(SmsRuleKind.EndingSoon, 6, 3),
            SmsRuleDates.Key(SmsRuleKind.StillAttending, 5, 3), SmsRuleDates.Key(SmsRuleKind.Welcome, 5, 0), SmsRuleDates.TestKey(SmsRuleDates.Key(SmsRuleKind.Welcome, 5, 0)),
        ];
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.Equal([3, 7], SmsRuleDates.CleanDays([7, 3, 3, 0, -1, 900], SmsRuleKind.StillAttending));
        Assert.Equal([0, 3], SmsRuleDates.CleanDays([3, 0], SmsRuleKind.EndingSoon));
    }

    [Fact]
    public void The_password_is_taken_out_in_every_form()
    {
        const string password = "p&ss w+rd<1>";
        var text = string.Join(" | ", password, Uri.EscapeDataString(password), System.Net.WebUtility.UrlEncode(password), System.Net.WebUtility.HtmlEncode(password), Uri.EscapeDataString(password).ToLowerInvariant());
        Assert.Equal("*** | *** | *** | *** | ***", SmsRedaction.Clean(text, password));
        Assert.Equal("text", SmsRedaction.Clean("text", null));
        Assert.Equal("", SmsRedaction.Clean(null, password));
    }

    [Fact]
    public void The_advanced_settings_are_checked()
    {
        var gateway = new SmsGateway();
        Assert.Null(gateway.Problem());
        Assert.Equal("https://bms.syriatel.sy/API/", gateway.BaseAddress);
        Assert.Equal("sms_bad_address", (gateway with { BaseAddress = "http://bms.syriatel.sy/API/" }).Problem()); // the password would be readable
        Assert.Equal("sms_bad_address", (gateway with { BaseAddress = "https://a:b@example.test/" }).Problem());
        Assert.Equal("sms_bad_page", (gateway with { SendPage = "https://example.test/x" }).Problem());
        Assert.Equal("sms_bad_parameter", (gateway with { ToParameter = "a=b" }).Problem());
        Assert.Null((gateway with { JobNameParameter = "" }).Problem());
        Assert.Equal("sms_bad_separator", (gateway with { ValueSeparator = "" }).Problem());
        Assert.Equal("sms_bad_pattern", (gateway with { GoodAnswer = "(" }).Problem());
        Assert.Equal("sms_bad_number", (gateway with { TimeoutSeconds = 0 }).Problem());
    }
}
