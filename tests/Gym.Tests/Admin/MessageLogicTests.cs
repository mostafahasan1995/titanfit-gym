using System.Text.RegularExpressions;
using Gym.Admin;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Tests.Admin;

/// <summary>The Messages pages' logic (v0.9): the words for errors, the typed days, the status line, who sees which page, the sample.</summary>
public class MessageLogicTests
{
    [Fact]
    public void Every_error_has_words_of_its_own_in_both_languages()
    {
        var texts = Enum.GetValues<SmsError>().Where(e => e != SmsError.Unreadable).Select(e => (Error: e, Text: MessageErrors.Of(e))).ToList();
        Assert.All(texts, t => Assert.NotEqual(MessageErrors.Unreadable, t.Text));
        Assert.All(texts, t => Assert.NotEqual(t.Text.En, t.Text.Ar));
        Assert.Contains("VPN", MessageErrors.Of(SmsError.Blocked).Ar, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_code_of_the_server_has_words()
    {
        // The codes in the server's sources; a table name is no code.
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "TitanFit.slnx")))
        {
            root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("The repository was not found.");
        }

        var files = Directory.GetFiles(Path.Combine(root, "src", "Gym.Infrastructure", "Services", "Messages"), "*.cs")
            .Append(Path.Combine(root, "src", "Gym.Domain", "Messages", "SmsGateway.cs"));
        var codes = files.SelectMany(f => Regex.Matches(File.ReadAllText(f), "\"(sms_[a-z_]+)\"").Select(m => m.Groups[1].Value)).Distinct().ToList();
        Assert.Contains("sms_off", codes);
        Assert.Contains("sms_bad_pattern", codes);
        Assert.Empty(codes.Except(MessageErrors.Codes));
        Assert.Equal("unknown_code", MessageErrors.OfCode("unknown_code", AppLanguage.Arabic));
    }

    [Theory]
    [InlineData("3", new[] { 3 })]
    [InlineData("7, 3", new[] { 7, 3 })]
    [InlineData("٧، ٣", new[] { 7, 3 })]
    [InlineData("7 3", new[] { 7, 3 })]
    public void Days_are_read_as_they_are_typed(string text, int[] days) => Assert.Equal(days, MessageDays.Parse(text, SmsRuleKind.EndingSoon));

    [Fact]
    public void Days_that_are_not_valid_are_refused()
    {
        Assert.Null(MessageDays.Parse("", SmsRuleKind.EndingSoon));
        Assert.Null(MessageDays.Parse("x", SmsRuleKind.EndingSoon));
        Assert.Null(MessageDays.Parse("3, 400", SmsRuleKind.EndingSoon));
        Assert.Equal([0], MessageDays.Parse("0", SmsRuleKind.EndingSoon));
        Assert.Null(MessageDays.Parse("0", SmsRuleKind.StillAttending));
    }

    [Fact]
    public void The_status_line_says_the_most_important_thing()
    {
        var on = new SmsStatusDto(true, false, SmsWay.Template, true, 20_000, DateTime.UtcNow, 10_000, false, null, null, null, 0, new TimeOnly(9, 0), new TimeOnly(21, 0));
        Assert.Equal("Good", Tone(on));
        Assert.Equal("Warning", Tone(on with { Enabled = false, TestMode = true }));
        Assert.Equal("Gold", Tone(on with { TestMode = true, IsSetUp = false }));
        Assert.Equal("Warning", Tone(on with { IsSetUp = false }));
        Assert.Equal("Bad", Tone(on with { PausedUntil = DateTime.UtcNow.AddMinutes(5), PauseError = SmsError.NoBalance, IsLow = true }));
        Assert.Equal("Good", Tone(on with { PausedUntil = DateTime.UtcNow.AddMinutes(-5), PauseError = SmsError.NoBalance }));
        Assert.Equal("Warning", Tone(on with { IsLow = true, Balance = 12 }));
        Assert.Contains("20,000", MessageStatusBar.Describe(on, AppLanguage.Arabic).Text, StringComparison.Ordinal);

        static string Tone(SmsStatusDto status) => MessageStatusBar.Describe(status, AppLanguage.Arabic).Tone;
    }

    [Fact]
    public void Who_may_send_sees_the_send_page_and_the_log_only()
    {
        var sender = new AccessDto(false, [PermissionNames.AppAdmin, PermissionNames.MessagesSend]);
        var manager = new AccessDto(false, [PermissionNames.AppAdmin, PermissionNames.MessagesManage]);
        Assert.Equal([AdminMessages.SendId, AdminMessages.LogId], AdminMessages.Order.Where(id => AdminAccess.CanOpen(id, sender)));
        Assert.Equal(
            [AdminMessages.TemplatesId, AdminMessages.AutomaticId, AdminMessages.LogId, AdminMessages.SettingsId],
            AdminMessages.Order.Where(id => AdminAccess.CanOpen(id, manager)));
        Assert.DoesNotContain(AdminMessages.Order, id => AdminAccess.CanOpen(id, new AccessDto(false, [PermissionNames.AppAdmin])));
    }

    [Fact]
    public async Task The_sample_counts_like_the_server()
    {
        var api = new SampleGymApi();
        await api.LoginAsync(SampleGymApi.UsernameFor(StaffRole.Admin), SampleGymApi.SamplePassword);
        var all = await api.PreviewSmsAsync(new SmsSendRequest(SmsAudience.All, Text: "نص"));
        Assert.True(all.Messages > 0);
        Assert.Equal(all.Messages, all.Parts);
        Assert.Equal(1, all.NoMessages);
        Assert.Equal("sms_free_text_way", all.Problem);

        var typed = new SmsSendRequest(SmsAudience.Active, TemplateId: 5);
        Assert.Equal("sms_value_missing", (await api.PreviewSmsAsync(typed)).Problem);
        Assert.Null((await api.PreviewSmsAsync(typed with { Values = new Dictionary<int, string> { [1] = "a", [2] = "b" } })).Problem);
        Assert.Equal("sms_template_no_code", (await api.PreviewSmsAsync(new SmsSendRequest(SmsAudience.All, TemplateId: 2))).Problem);

        api.UseFreshMessages();
        var status = await api.GetSmsStatusAsync();
        Assert.Equal((false, true, false), (status.Enabled, status.TestMode, status.IsSetUp));
    }
}
