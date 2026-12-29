using System.Net;
using System.Net.Http.Headers;
using Gym.Client;
using Gym.IntegrationTests.Api;

namespace Gym.IntegrationTests.Messages;

/// <summary>
/// The messages (v0.9, docs/PLAN.md "Messages") against a fake Syriatel on this PC: what leaves, once and only once, what each
/// answer does, and that the password shows up nowhere. Each test has a server and a database of its own.
/// </summary>
public sealed class MessageFlowTests
{
    [Fact]
    public async Task The_first_state_is_off_and_in_test_mode_with_four_drafts_and_three_rules_that_are_off()
    {
        await using var h = await MessageHarness.CreateAsync(ready: false);
        var settings = await h.Admin.GetSmsSettingsAsync();
        Assert.Equal((false, true, false, null, SmsWay.Template, 10_000), (settings.Enabled, settings.TestMode, settings.PasswordSet, settings.UserName, settings.Way, settings.BalanceWarning));
        Assert.Equal(new SmsGateway(), settings.Gateway);
        var templates = await h.Admin.GetSmsTemplatesAsync();
        Assert.Equal(["ending-soon", "ended", "still-attending", "welcome"], templates.Select(t => t.Key));
        Assert.All(templates, t => Assert.Equal((null, SmsTemplateState.Draft), (t.Code, t.State)));
        var rules = await h.Admin.GetSmsRulesAsync();
        Assert.Equal([SmsRuleKind.EndingSoon, SmsRuleKind.StillAttending, SmsRuleKind.Welcome], rules.Select(r => r.Kind));
        Assert.All(rules, r => Assert.Equal((false, new TimeOnly(12, 0)), (r.Enabled, r.Hour)));

        var members = await h.MembersAsync(1);
        Assert.Equal("sms_off", (await Assert.ThrowsAsync<GymApiException>(() => h.SendAsync(members))).Code);
        Assert.Equal(0, await h.RunAsync());
        Assert.Empty(h.Syriatel.Calls);

        // The letter for the stamp has the texts of the templates.
        var letter = await h.Admin.PrintSmsLetterAsync(templates.Select(t => t.Id).ToList());
        Assert.Equal(5, letter.Sections.Count);
    }

    [Fact]
    public async Task An_unknown_certificate_is_shown_accepted_once_and_then_only_this_one_works()
    {
        await using var h = await MessageHarness.CreateAsync(ready: false);
        await h.SaveAsync();
        var refused = await h.Admin.CheckSmsAccountAsync();
        Assert.Equal((SmsError.Certificate, h.Syriatel.Fingerprint, false), (refused.Error!.Value, refused.Certificate, refused.CertificateChanged));
        Assert.Empty(h.Syriatel.Calls); // nothing, the password neither, went to a server that is not trusted

        // Another certificate than this one stays refused.
        await h.Admin.AcceptSmsCertificateAsync(new AcceptSmsCertificateRequest(new string('A', 64)));
        var changed = await h.Admin.CheckSmsAccountAsync();
        Assert.Equal((SmsError.Certificate, true), (changed.Error!.Value, changed.CertificateChanged));

        await h.Admin.AcceptSmsCertificateAsync(new AcceptSmsCertificateRequest(refused.Certificate!));
        var good = await h.Admin.CheckSmsAccountAsync();
        Assert.Null(good.Error);
        Assert.Equal((500m, new TimeOnly(9, 0), true), (good.Account!.Balance!.Value, good.Account.AccessFrom!.Value, good.Account.UsingApi!.Value));
        var status = await h.Admin.GetSmsStatusAsync();
        Assert.Equal((500m, true), (status.Balance!.Value, status.IsLow));
        var call = Assert.Single(h.Syriatel.Calls);
        Assert.Equal(("CheckUserStatus.aspx", FakeSyriatel.UserName), (call.Page, call.Query["target_user_name"]));

        // Another server gets neither the password nor the trust.
        var moved = await h.SaveAsync(s => s with { Password = null, Gateway = s.Gateway! with { BaseAddress = "https://localhost:1/API/" } });
        Assert.Equal((false, null), (moved.PasswordSet, moved.CertificateFingerprint));
    }

    [Fact]
    public async Task A_template_goes_out_one_number_at_a_time_and_its_state_is_asked_for_later()
    {
        await using var h = await MessageHarness.CreateAsync();
        var members = await h.MembersAsync(2);
        await h.Admin.CheckSmsAccountAsync();
        h.Api.Time.Advance(TimeSpan.FromMinutes(1));
        var preview = await h.Admin.PreviewSmsAsync(new SmsSendRequest(SmsAudience.Picked, MemberIds: members.Select(m => m.Id).ToList(), TemplateId: await h.TemplateAsync()));
        Assert.Equal((2, null), (preview.Messages, preview.Problem));
        var batch = await h.SendAsync(members);
        Assert.Equal((2, false), (batch.Total, batch.IsTest));
        Assert.Empty(h.Syriatel.Sent); // the request only fills the queue

        Assert.Equal(2, await h.RunAsync());
        Assert.Equal(members.Select(m => m.Phone), h.Syriatel.Sent.Select(c => c.To));
        var first = h.Syriatel.Sent[0];
        Assert.Equal(("SendTemplateSMS.aspx", "TF-1", FakeSyriatel.Sender), (first.Page, first.Query["template_code"], first.Query["sender"]));
        var end = members[0].Membership!.EndDate;
        Assert.Equal(["Member0", SmsText.Date(end)], first.Query["param_list"].Split(';').Take(2));
        var log = await h.Admin.GetSmsLogAsync();
        Assert.All(log.Items, m => Assert.Equal((SmsState.Sent, null), (m.State, m.Error)));
        Assert.Equal(["1001", "1002"], log.Items.Select(m => m.JobId).Order());
        Assert.Contains("Member0", log.Items.Single(m => m.JobId == "1001").Text, StringComparison.Ordinal);

        // What was sent is taken off the balance; what became of it comes later.
        Assert.Equal(500m - log.Parts, (await h.Admin.GetSmsStatusAsync()).Balance);
        await h.RunAsync();
        Assert.DoesNotContain(h.Syriatel.Calls, c => c.Page == "CheckJobStatus.aspx");
        h.Syriatel.JobStatus = to => to == members[0].Phone ? "DELIVERED" : "PROCESSING";
        h.Api.Time.Advance(TimeSpan.FromMinutes(3));
        await h.RunAsync();
        Assert.Equal([SmsState.Delivered, SmsState.Sent], (await h.RowsAsync()).Select(m => m.State));
        h.Syriatel.JobStatus = _ => "UNDELIVERED";
        h.Api.Time.Advance(TimeSpan.FromMinutes(11));
        await h.RunAsync();
        Assert.Equal([SmsState.Delivered, SmsState.NotDelivered], (await h.RowsAsync()).Select(m => m.State));
        Assert.Equal(2, h.Syriatel.Sent.Count);

        var total = Assert.Single(await h.Admin.GetSmsTotalsAsync(h.Api.Today, h.Api.Today, byMonth: false));
        Assert.Equal((2, 1, 1), (total.Sent, total.Delivered, total.NotDelivered));

        // Not delivered: sent again by hand is a new message, once.
        var failed = (await h.Admin.GetSmsLogAsync(state: SmsState.NotDelivered)).Items.Single();
        Assert.True(failed.CanResend);
        Assert.Equal(new SmsChangedDto(1, 0), await h.Admin.ResendSmsAsync(new SmsIdsRequest([failed.Id])));
        Assert.Equal(new SmsChangedDto(0, 1), await h.Admin.ResendSmsAsync(new SmsIdsRequest([failed.Id])));
        await h.RunAsync();
        Assert.Equal(3, h.Syriatel.Sent.Count);
    }

    [Fact]
    public async Task The_same_press_of_Send_twice_is_one_sending()
    {
        await using var h = await MessageHarness.CreateAsync();
        var member = (await h.MembersAsync(1))[0];
        var request = new SmsSendRequest(SmsAudience.Picked, MemberIds: [member.Id], TemplateId: await h.TemplateAsync(), RequestId: Guid.NewGuid());
        var first = await h.Admin.SendSmsAsync(request);
        Assert.Equal(first, await h.Admin.SendSmsAsync(request));
        await h.RunAsync();
        Assert.Single(h.Syriatel.Sent);
    }

    [Theory]
    [InlineData("Username or password is incorrect", SmsError.WrongLogin, true)]
    [InlineData("User isn't active", SmsError.NotActive, true)]
    [InlineData("You don't have permission to use API", SmsError.NoApiRight, true)]
    [InlineData("Sender doesn't exist", SmsError.WrongSender, true)]
    [InlineData("You are not allowed to send during this period", SmsError.OutsideHours, true)]
    [InlineData("You don't have enough balance", SmsError.NoBalance, true)]
    [InlineData("Missing required parameter(s)", SmsError.MissingParameters, false)]
    [InlineData("Invalid mobile number", SmsError.BadNumber, false)]
    [InlineData("You can't perform this action", SmsError.NotAllowed, false)]
    [InlineData("Internal error 4711", SmsError.Internal, false)]
    [InlineData("Something nobody expected", SmsError.Unreadable, false)]
    public async Task Each_sentence_of_Syriatel_has_its_consequence(string sentence, SmsError error, bool waits)
    {
        await using var h = await MessageHarness.CreateAsync();
        h.Syriatel.Answer = c => Task.FromResult<string?>(c.Page == "SendTemplateSMS.aspx" ? sentence : null);
        await h.SendAsync(await h.MembersAsync(1));
        await h.RunAsync();
        var row = Assert.Single(await h.RowsAsync());
        var status = await h.Admin.GetSmsStatusAsync();
        Assert.Equal(sentence, row.Answer);
        if (waits)
        {
            // A problem of the account: the message waits, the page says why, and it goes out once it is put right.
            Assert.Equal((SmsState.Waiting, error, sentence), (row.State, status.PauseError!.Value, status.PauseAnswer));
            await h.RunAsync();
            Assert.Single(h.Syriatel.Sent);
            h.Syriatel.Answer = _ => Task.FromResult<string?>(null);
            h.Api.Time.Advance(TimeSpan.FromMinutes(6));
            await h.RunAsync();
            Assert.Equal(SmsState.Sent, Assert.Single(await h.RowsAsync()).State);
            Assert.Null((await h.Admin.GetSmsStatusAsync()).PausedUntil);
        }
        else
        {
            Assert.Equal((error == SmsError.Unreadable ? SmsState.Unknown : SmsState.Failed, error), (row.State, row.Error!.Value));
            Assert.Null(status.PausedUntil);
            await h.RunAsync();
            Assert.Single(h.Syriatel.Sent);
        }
    }

    [Theory]
    [InlineData(403, SmsError.Blocked, SmsState.Waiting)]
    [InlineData(404, SmsError.WrongAddress, SmsState.Waiting)]
    [InlineData(302, SmsError.WrongAddress, SmsState.Waiting)]
    [InlineData(500, SmsError.ServerError, SmsState.Unknown)]
    public async Task A_page_that_is_refused_waits_and_one_that_breaks_is_unknown(int httpStatus, SmsError error, SmsState state)
    {
        await using var h = await MessageHarness.CreateAsync();
        await h.Admin.CheckSmsAccountAsync();
        h.Syriatel.Status = httpStatus;
        await h.SendAsync(await h.MembersAsync(1));
        await h.RunAsync();
        var row = Assert.Single(await h.RowsAsync());
        Assert.Equal(state, row.State);
        Assert.Equal(error, row.Error ?? (await h.Admin.GetSmsStatusAsync()).PauseError);
        Assert.Single(h.Syriatel.Sent);
    }

    [Fact]
    public async Task No_answer_after_sending_is_unknown_and_never_sent_again_by_itself()
    {
        await using var h = await MessageHarness.CreateAsync();
        await h.Admin.CheckSmsAccountAsync();
        await h.SendAsync(await h.MembersAsync(1));
        h.Syriatel.Answer = async _ =>
        {
            await Task.Delay(TimeSpan.FromSeconds(8));
            return null;
        };
        await h.RunAsync();
        var row = Assert.Single(await h.RowsAsync());
        Assert.Equal((SmsState.Unknown, SmsError.NoAnswer), (row.State, row.Error!.Value));

        h.Syriatel.Answer = _ => Task.FromResult<string?>(null);
        h.Api.Time.Advance(TimeSpan.FromHours(2));
        await h.RunAsync();
        Assert.Single(h.Syriatel.Sent);

        // By hand only when he says that it may arrive twice.
        Assert.Equal(new SmsChangedDto(0, 1), await h.Admin.ResendSmsAsync(new SmsIdsRequest([row.Id])));
        Assert.Equal(new SmsChangedDto(1, 0), await h.Admin.ResendSmsAsync(new SmsIdsRequest([row.Id], MaybeSent: true)));
        await h.RunAsync();
        Assert.Equal(2, h.Syriatel.Sent.Count);
    }

    [Fact]
    public async Task Without_a_connection_the_messages_wait_and_go_out_when_it_is_back()
    {
        await using var h = await MessageHarness.CreateAsync();
        var good = h.Settings.Gateway!;
        await h.SaveAsync(s => s with { Gateway = good with { BaseAddress = "https://localhost:1/API/" } });
        await h.SendAsync(await h.MembersAsync(2));
        await h.RunAsync();
        Assert.All(await h.RowsAsync(), m => Assert.Equal(SmsState.Waiting, m.State));
        Assert.Equal(SmsError.NoConnection, (await h.Admin.GetSmsStatusAsync()).PauseError);

        await h.SaveAsync(s => s with { Gateway = good });
        await h.Admin.AcceptSmsCertificateAsync(new AcceptSmsCertificateRequest(h.Syriatel.Fingerprint));
        await h.RunAsync();
        Assert.Equal(2, h.Syriatel.Sent.Count);
        Assert.All(await h.RowsAsync(), m => Assert.Equal(SmsState.Sent, m.State));
    }

    [Fact]
    public async Task A_stop_in_the_middle_of_a_batch_sends_nobody_a_message_twice()
    {
        await using var h = await MessageHarness.CreateAsync();
        await h.Admin.CheckSmsAccountAsync();
        var members = await h.MembersAsync(5);
        await h.SendAsync(members);

        // The server is stopped while the second message is on its way.
        using var stop = new CancellationTokenSource();
        h.Syriatel.Answer = async _ =>
        {
            if (h.Syriatel.Sent.Count == 2)
            {
                await stop.CancelAsync();
                await Task.Delay(500);
            }

            return null;
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => h.RunAsync(stop.Token));
        h.Syriatel.Answer = _ => Task.FromResult<string?>(null);
        Assert.Equal([SmsState.Sent, SmsState.Unknown, SmsState.Waiting, SmsState.Waiting, SmsState.Waiting], (await h.RowsAsync()).Select(m => m.State));

        // The power went off while the third one was on its way: the claim stays in the database.
        var third = (await h.RowsAsync())[2].Id;
        await using (var db = h.Api.CreateDbContext())
        {
            var now = h.Api.Time.GetUtcNow().UtcDateTime;
            await db.SmsMessages.Where(m => m.Id == third).ExecuteUpdateAsync(s => s.SetProperty(m => m.State, SmsState.Sending).SetProperty(m => m.ClaimedAt, now));
        }

        await h.RunAsync();
        h.Api.Time.Advance(TimeSpan.FromMinutes(5));
        await h.RunAsync();
        var rows = await h.RowsAsync();
        Assert.Equal([SmsState.Unknown, SmsState.Unknown], rows.Skip(1).Take(2).Select(m => m.State));
        Assert.Equal(SmsError.Interrupted, rows[2].Error);
        Assert.Equal(4, h.Syriatel.Sent.Count);
        Assert.Equal(4, h.Syriatel.Sent.Select(c => c.To).Distinct().Count());
        Assert.DoesNotContain(h.Syriatel.Sent, c => c.To == members[2].Phone);
    }

    [Fact]
    public async Task Two_workers_never_send_one_message_twice()
    {
        await using var h = await MessageHarness.CreateAsync();
        await h.Admin.CheckSmsAccountAsync();
        await h.SendAsync(await h.MembersAsync(20));
        h.Syriatel.Answer = async _ =>
        {
            await Task.Delay(20);
            return null;
        };
        var tried = await Task.WhenAll(h.RunAsync(), h.RunAsync(), h.RunAsync());
        Assert.Equal(20, tried.Sum());
        Assert.Equal(20, h.Syriatel.Sent.Select(c => c.To).Distinct().Count());
        Assert.Equal(20, h.Syriatel.Sent.Count);
        Assert.All(await h.RowsAsync(), m => Assert.Equal((SmsState.Sent, 1), (m.State, m.Attempts)));
    }

    [Fact]
    public async Task Test_mode_writes_everything_down_and_sends_nothing()
    {
        await using var h = await MessageHarness.CreateAsync();
        await h.SaveAsync(s => s with { TestMode = true });
        var members = await h.MembersAsync(2);
        Assert.True((await h.SendAsync(members)).IsTest);
        var trial = await h.Admin.SendTrialSmsAsync(new SmsTrialRequest("0900 000 999", await h.TemplateAsync("welcome")));
        Assert.Equal(SmsState.Test, trial.State);
        await h.RunAsync();
        Assert.All(await h.RowsAsync(), m => Assert.Equal((SmsState.Test, true, null), (m.State, m.IsTest, m.SentAt)));
        Assert.Empty(h.Syriatel.Calls);

        // Switched to real: what was only tried stays where it is.
        await h.SaveAsync(s => s with { TestMode = false });
        await h.RunAsync();
        Assert.Empty(h.Syriatel.Sent);
        Assert.Equal(3, (await h.Admin.GetSmsLogAsync()).States[SmsState.Test]);
    }

    [Fact]
    public async Task A_free_text_goes_to_many_numbers_at_once_and_one_bad_number_does_not_stop_the_others()
    {
        await using var h = await MessageHarness.CreateAsync();
        await h.SaveAsync(s => s with { Way = SmsWay.FreeText });
        var members = await h.MembersAsync(4);
        var bad = "963" + members[1].Phone![1..];
        h.Syriatel.Answer = c => Task.FromResult<string?>(c.Page == "SendSMS.aspx" && c.To.Contains(bad, StringComparison.Ordinal) ? "Invalid mobile number" : null);
        await h.Admin.SendSmsAsync(new SmsSendRequest(SmsAudience.Picked, MemberIds: members.Select(m => m.Id).ToList(), Text: "النادي مغلق غدًا & بعد غد", RequestId: Guid.NewGuid()));
        await h.RunAsync();
        Assert.Equal(4, h.Syriatel.Sent[0].To.Split(';').Length);
        Assert.Equal("النادي مغلق غدًا & بعد غد", h.Syriatel.Sent[0].Query["msg"]);
        Assert.Equal(5, h.Syriatel.Sent.Count);
        Assert.Equal([SmsState.Sent, SmsState.Failed, SmsState.Sent, SmsState.Sent], (await h.RowsAsync()).Select(m => m.State));
    }

    [Fact]
    public async Task Members_who_want_none_or_have_no_mobile_are_left_out_and_a_shared_number_gets_one_message()
    {
        await using var h = await MessageHarness.CreateAsync();
        await h.SaveAsync(s => s with { Way = SmsWay.FreeText });
        var members = await h.MembersAsync(4);
        await UpdateAsync(members[1], u => u with { NoMessages = true });
        await UpdateAsync(members[2], u => u with { Phone = "011 000 0000" });
        await UpdateAsync(members[3], u => u with { Phone = members[0].Phone });
        var request = new SmsSendRequest(SmsAudience.Picked, MemberIds: members.Select(m => m.Id).ToList(), Text: "نص واحد", RequestId: Guid.NewGuid());
        var preview = await h.Admin.PreviewSmsAsync(request);
        Assert.Equal((1, 1, 1), (preview.Messages, preview.NoMessages, preview.SameNumber));
        Assert.Equal(members[2].Id, Assert.Single(preview.WithoutNumber).Id);
        Assert.Equal(["963" + members[0].Phone![1..]], (await h.Admin.GetSmsNumbersAsync(request)).Rows.Select(r => r.Number));

        // The template has the name in it: the two get one each.
        Assert.Equal(2, (await h.Admin.PreviewSmsAsync(request with { Text = null, TemplateId = await h.TemplateAsync() })).Messages);

        // The flag stays when an app that does not know it saves the member.
        await UpdateAsync(members[1], u => u with { Notes = "x" });
        Assert.True((await h.Admin.GetMemberAsync(members[1].Id)).NoMessages);

        async Task UpdateAsync(MemberDto m, Func<UpdateMemberRequest, UpdateMemberRequest> change) =>
            await h.Admin.UpdateMemberAsync(m.Id, change(new UpdateMemberRequest(m.FirstName, m.LastName, Phone: m.Phone, NationalNo: m.NationalNo)));
    }

    [Fact]
    public async Task Messages_wait_for_their_time_and_the_allowed_hours_and_can_be_cancelled()
    {
        await using var h = await MessageHarness.CreateAsync();
        var members = await h.MembersAsync(2);
        var day = h.Api.Today.ToDateTime(TimeOnly.MinValue);
        await h.SendAsync([members[0]], at: day.AddHours(15));
        await h.SendAsync([members[1]], at: day.AddHours(22)); // after the allowed hours: tomorrow at 9
        await h.RunAsync();
        Assert.Empty(h.Syriatel.Sent);
        h.Api.Time.SetToday(h.Api.Today, 15);
        await h.RunAsync();
        Assert.Equal(members[0].Phone, Assert.Single(h.Syriatel.Sent).To);
        h.Api.Time.SetToday(h.Api.Today, 23);
        await h.RunAsync();
        Assert.Single(h.Syriatel.Sent);
        Assert.Equal(new SmsChangedDto(1, 0), await h.Admin.CancelSmsAsync(new SmsIdsRequest([])));
        h.Api.Time.SetToday(h.Api.Today.AddDays(1), 10);
        await h.RunAsync();
        Assert.Single(h.Syriatel.Sent);
        Assert.Equal(SmsError.ByHand, (await h.RowsAsync())[1].Error);
    }

    [Fact]
    public async Task After_a_restore_the_waiting_messages_of_the_backup_are_not_sent_a_second_time()
    {
        await using var h = await MessageHarness.CreateAsync();
        await h.RunAsync(); // knows its database now
        await h.SendAsync(await h.MembersAsync(2));
        await using (var db = h.Api.CreateDbContext())
        {
            await db.SyncMeta.ExecuteUpdateAsync(s => s.SetProperty(m => m.Epoch, Guid.NewGuid()));
        }

        await h.RunAsync();
        Assert.Empty(h.Syriatel.Sent);
        Assert.All(await h.RowsAsync(), m => Assert.Equal((SmsState.Cancelled, SmsError.Restored), (m.State, m.Error!.Value)));
    }

    [Fact]
    public async Task The_password_is_in_no_answer_no_log_no_audit_row_and_not_readable_in_the_database()
    {
        await using var h = await MessageHarness.CreateAsync();

        // A server that says the password back in its answers, good and bad, and one that breaks.
        h.Syriatel.Answer = c => Task.FromResult<string?>($"{c.Page}: {FakeSyriatel.Password} {Uri.EscapeDataString(FakeSyriatel.Password)} is wrong");
        await h.SendAsync(await h.MembersAsync(2));
        await h.RunAsync();
        await h.Admin.CheckSmsAccountAsync();
        await h.Admin.SendTrialSmsAsync(new SmsTrialRequest("0900000999", await h.TemplateAsync()));
        h.Syriatel.Status = 500;
        await h.Admin.CheckSmsAccountAsync();
        await h.SaveAsync(s => s with { Gateway = s.Gateway! with { TimeoutSeconds = 6 } });
        await h.RunAsync();

        using var http = h.Api.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", h.Admin.AccessToken);
        var seen = new List<string>(h.Log.Lines);
        foreach (var path in new[] { "settings", "status", "options", "log", "templates", "rules", "totals?from=2026-01-01&to=2026-12-31" })
        {
            using var response = await http.GetAsync(new Uri("api/messages/" + path, UriKind.Relative));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            seen.Add(await response.Content.ReadAsStringAsync());
        }

        using var check = await http.PostAsync(new Uri("api/messages/settings/check", UriKind.Relative), null);
        seen.Add(await check.Content.ReadAsStringAsync());
        await using (var db = h.Api.CreateDbContext())
        {
            var settings = await db.SmsSettings.AsNoTracking().SingleAsync();
            seen.Add(System.Text.Encoding.UTF8.GetString(settings.Password!) + settings.PauseAnswer + settings.Gateway + settings.Account);
            seen.AddRange((await db.AuditLog.AsNoTracking().ToListAsync()).Select(a => System.Text.Json.JsonSerializer.Serialize(a)));
            seen.AddRange((await db.SmsMessages.AsNoTracking().ToListAsync()).Select(m => m.Answer + "|" + m.Text));
        }

        Assert.NotEmpty(h.Log.Lines);
        Assert.Contains(seen, s => s.Contains(SmsRedaction.Mark, StringComparison.Ordinal));
        foreach (var form in new[] { FakeSyriatel.Password, Uri.EscapeDataString(FakeSyriatel.Password), WebUtility.UrlEncode(FakeSyriatel.Password), WebUtility.HtmlEncode(FakeSyriatel.Password), "p\\u0026ss", "ss w+rd" })
        {
            Assert.DoesNotContain(seen, s => s.Contains(form, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task Who_may_not_send_or_manage_is_refused()
    {
        await using var h = await MessageHarness.CreateAsync();
        var reception = await h.Api.ReceptionAsync();
        foreach (var call in new Func<Task>[]
        {
            () => reception.GetSmsStatusAsync(), () => reception.GetSmsLogAsync(), () => reception.GetSmsOptionsAsync(),
            () => reception.SendSmsAsync(new SmsSendRequest(SmsAudience.All, Text: "x")), () => reception.GetSmsSettingsAsync(), () => reception.GetSmsTemplatesAsync(),
        })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Assert.ThrowsAsync<GymApiException>(call)).StatusCode);
        }
    }
}
