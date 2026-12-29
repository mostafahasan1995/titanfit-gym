using Gym.Client;
using Gym.IntegrationTests.Api;

namespace Gym.IntegrationTests.Messages;

/// <summary>The three automatic messages (v0.9): on their day, once, later the same day after a missed hour, and never late.</summary>
public sealed class MessageRuleTests
{
    [Fact]
    public async Task The_reminder_before_the_end_goes_out_once_on_its_day_and_not_after_a_renewal()
    {
        await using var h = await MessageHarness.CreateAsync();
        var members = await h.MembersAsync(3);
        await OnAsync(h, SmsRuleKind.EndingSoon, "ending-soon", [3]);
        var end = members[0].Membership!.EndDate;
        await h.Admin.RenewMemberAsync(members[1].Id, await h.Admin.PlanIdAsync(1)); // bought in advance

        // Two days early, and on the day before the hour: nothing.
        h.Api.Time.SetToday(end.AddDays(-4), 13);
        await h.RunAsync();
        h.Api.Time.SetToday(end.AddDays(-3), 11);
        await h.RunAsync();
        Assert.Empty(await h.RowsAsync());
        Assert.Equal([members[0].Id, members[2].Id], (await h.Admin.PreviewSmsRuleAsync(SmsRuleKind.EndingSoon)).Items.Select(i => i.MemberId!.Value));

        // The PC was off at 12 and came on at 17: today still.
        h.Api.Time.SetToday(end.AddDays(-3), 17);
        await Task.WhenAll(h.RunAsync(), h.RunAsync());
        await h.RunAsync();
        var rows = await h.RowsAsync();
        Assert.Equal([members[0].Id, members[2].Id], rows.Select(m => m.MemberId!.Value));
        Assert.All(rows, m => Assert.Equal((SmsKind.EndingSoon, SmsState.Sent), (m.Kind, m.State)));
        Assert.Equal(2, h.Syriatel.Sent.Count);

        // The hour is moved to later the same day: it runs again and nobody gets it twice.
        await OnAsync(h, SmsRuleKind.EndingSoon, "ending-soon", [3], new TimeOnly(18, 0));
        h.Api.Time.SetToday(end.AddDays(-3), 18);
        await h.RunAsync();
        h.Api.Time.SetToday(end.AddDays(-2), 18);
        await h.RunAsync();
        Assert.Equal(2, h.Syriatel.Sent.Count);
        Assert.Equal(end.AddDays(-2), (await h.Admin.GetSmsRulesAsync()).Single(r => r.Kind == SmsRuleKind.EndingSoon).LastRunOn);
    }

    [Fact]
    public async Task Who_still_attends_after_the_end_is_reminded_and_who_left_is_not()
    {
        await using var h = await MessageHarness.CreateAsync();
        var members = await h.MembersAsync(3);
        await OnAsync(h, SmsRuleKind.StillAttending, "still-attending", [3, 7]);
        var reception = await h.Api.ReceptionAsync();
        var end = members[0].Membership!.EndDate;
        h.Api.Time.SetToday(end.AddDays(1), 10);
        await ScanAsync(members[0]);
        await ScanAsync(members[1]);
        h.Api.Time.SetToday(end.AddDays(2), 13);
        await h.RunAsync();
        Assert.Empty(h.Syriatel.Sent);

        // He pays before day 3: nothing for him.
        reception = await h.Api.ReceptionAsync();
        await reception.RenewMemberAsync(members[1].Id, await h.Admin.PlanIdAsync(1));
        foreach (var day in new[] { 3, 4, 5 })
        {
            h.Api.Time.SetToday(end.AddDays(day), 13);
            await h.RunAsync();
        }

        Assert.Equal(members[0].Phone, Assert.Single(h.Syriatel.Sent).To);

        // Day 7 is a reminder of its own.
        h.Api.Time.SetToday(end.AddDays(7), 13);
        await h.RunAsync();
        Assert.Equal([members[0].Phone, members[0].Phone], h.Syriatel.Sent.Select(c => c.To));
        Assert.All(await h.RowsAsync(), m => Assert.Equal(SmsKind.StillAttending, m.Kind));

        async Task ScanAsync(MemberDto member) =>
            Assert.Equal(CheckInResult.Expired, (await reception.CheckInAsync(new CheckInRequest("Reception 1", Code: member.QrCode))).Result);
    }

    [Fact]
    public async Task Only_who_joins_after_it_was_switched_on_is_welcomed()
    {
        await using var h = await MessageHarness.CreateAsync();
        await h.MembersAsync(2);
        h.Api.Time.Advance(TimeSpan.FromHours(1));
        await OnAsync(h, SmsRuleKind.Welcome, "welcome", []);
        h.Api.Time.Advance(TimeSpan.FromHours(1));
        var joined = (await h.MembersAsync(1))[0];
        h.Api.Time.SetToday(h.Api.Today, 12);
        await h.RunAsync();
        Assert.Equal(joined.Phone, Assert.Single(h.Syriatel.Sent).To);

        // In the evening, after the hour: the next day.
        h.Api.Time.SetToday(h.Api.Today, 19);
        var evening = (await h.MembersAsync(1))[0];
        await h.RunAsync();
        Assert.Single(h.Syriatel.Sent);
        h.Api.Time.SetToday(h.Api.Today.AddDays(1), 12);
        await h.RunAsync();
        Assert.Equal([joined.Phone, evening.Phone], h.Syriatel.Sent.Select(c => c.To));
        h.Api.Time.SetToday(h.Api.Today.AddDays(1), 12);
        await h.RunAsync();
        Assert.Equal(2, h.Syriatel.Sent.Count);
    }

    [Fact]
    public async Task A_reminder_that_could_not_leave_on_its_day_is_cancelled()
    {
        await using var h = await MessageHarness.CreateAsync();
        var member = (await h.MembersAsync(1))[0];
        await OnAsync(h, SmsRuleKind.EndingSoon, "ending-soon", [3]);
        h.Syriatel.Answer = c => Task.FromResult<string?>(c.Page == "SendTemplateSMS.aspx" ? "You don't have enough balance" : null);
        h.Api.Time.SetToday(member.Membership!.EndDate.AddDays(-3), 13);
        await h.RunAsync();
        Assert.Equal(SmsState.Waiting, Assert.Single(await h.RowsAsync()).State);
        h.Syriatel.Answer = _ => Task.FromResult<string?>(null);
        h.Api.Time.SetToday(member.Membership.EndDate.AddDays(-2), 13);
        await h.RunAsync();
        var row = Assert.Single(await h.RowsAsync());
        Assert.Equal((SmsState.Cancelled, SmsError.TooLate), (row.State, row.Error!.Value));
        Assert.Single(h.Syriatel.Sent);
    }

    [Fact]
    public async Task Tried_in_test_mode_it_still_goes_out_for_real_on_the_same_day()
    {
        await using var h = await MessageHarness.CreateAsync();
        var member = (await h.MembersAsync(1))[0];
        await OnAsync(h, SmsRuleKind.EndingSoon, "ending-soon", [3]);
        await h.SaveAsync(s => s with { TestMode = true });
        h.Api.Time.SetToday(member.Membership!.EndDate.AddDays(-3), 13);
        await h.RunAsync();
        await h.RunAsync();
        Assert.Equal(SmsState.Test, Assert.Single(await h.RowsAsync()).State);
        Assert.Empty(h.Syriatel.Sent);
        await h.SaveAsync(s => s with { TestMode = false });
        await h.RunAsync();
        Assert.Equal([SmsState.Test, SmsState.Sent], (await h.RowsAsync()).Select(m => m.State));
    }

    [Fact]
    public async Task A_rule_with_a_problem_says_so_and_runs_the_same_day_once_it_is_put_right()
    {
        await using var h = await MessageHarness.CreateAsync();
        var member = (await h.MembersAsync(1))[0];
        await OnAsync(h, SmsRuleKind.EndingSoon, "ended", [3]); // this template has no code yet
        h.Api.Time.SetToday(member.Membership!.EndDate.AddDays(-3), 12);
        await h.RunAsync();
        Assert.Empty(await h.RowsAsync());
        Assert.Equal("sms_template_no_code", (await h.Admin.PreviewSmsRuleAsync(SmsRuleKind.EndingSoon)).Problem);
        var template = (await h.Admin.GetSmsTemplatesAsync()).Single(t => t.Key == "ended");
        await h.Admin.UpdateSmsTemplateAsync(template.Id, new SaveSmsTemplateRequest(template.Name, "TF-9", template.Text, template.Blanks, SmsTemplateState.Approved));
        h.Api.Time.Advance(TimeSpan.FromHours(1));
        await h.RunAsync();
        Assert.Equal("TF-9", Assert.Single(h.Syriatel.Sent).Query["template_code"]);
    }

    private static async Task OnAsync(MessageHarness h, SmsRuleKind kind, string template, int[] days, TimeOnly? hour = null)
    {
        var t = (await h.Admin.GetSmsTemplatesAsync()).Single(x => x.Key == template);
        if (t.Code is null && template != "ended")
        {
            await h.Admin.UpdateSmsTemplateAsync(t.Id, new SaveSmsTemplateRequest(t.Name, "TF-2", t.Text, t.Blanks, SmsTemplateState.Approved));
        }

        await h.Admin.SaveSmsRuleAsync(kind, new SaveSmsRuleRequest(true, t.Id, days, hour ?? new TimeOnly(12, 0)));
    }
}
