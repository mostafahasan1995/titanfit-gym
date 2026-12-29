using System.Net;
using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.Infrastructure.Services;
using Gym.Tests.Station;
using Gym.UI;
using Microsoft.EntityFrameworkCore;

namespace Gym.Tests.Backups;

/// <summary>
/// v0.8 (owner, 2026-12-09) Reset data without a database: the plan covers every table of the server model exactly once
/// (deleted or kept) and deletes each table before the tables it points to; the page's lists, button, result and
/// messages; the sample API's password check and backup. The real deletes run in the integration tests (PostgreSQL).
/// </summary>
public sealed class DataResetTests
{
    private static IReadOnlyList<string> ModelTables()
    {
        using var db = RowCodecAndSchemaTests.ServerContext();
        return db.Model.GetEntityTypes().Select(e => e.GetTableName()).OfType<string>().Distinct().Order(StringComparer.Ordinal).ToList();
    }

    [Fact]
    public void Every_table_of_the_server_is_either_reset_or_kept_and_never_both()
    {
        var touched = DataResetPlan.Touched.ToList();
        var kept = DataResetPlan.Kept;
        var partial = DataResetPlan.Steps.Where(s => s.IsPartial).Select(s => s.Table).ToList();

        Assert.Equal(["document_acceptances", "fingerprints"], partial.Order(StringComparer.Ordinal));
        Assert.Empty(touched.Intersect(kept));
        Assert.Equal(ModelTables(), touched.Concat(kept).Order(StringComparer.Ordinal));
        Assert.Equal(DataResetPlan.Steps.Count, DataResetPlan.Steps.Select(s => s.Table).Distinct().Count());

        // The owner's list.
        foreach (var table in new[]
        {
            "members", "member_field_values", "member_changes", "subscriptions", "check_ins", "sales", "sale_lines", "stock_movements",
            "shifts", "attendance_punches", "punch_corrections", "schedule_days", "leaves", "overtime_requests", "overtime_approvals",
            "absence_reviews", "payroll_runs", "payroll_lines", "pay_adjustments", "penalties", "expenses", "sync_alerts", "sync_operations",
            "sms_messages", "sms_batches",
        })
        {
            Assert.Contains(DataResetPlan.Steps, s => s.Table == table && !s.IsPartial);
        }

        foreach (var table in new[]
        {
            "staff", "positions", "position_permissions", "staff_permissions", "work_shifts", "plans", "products", "product_categories",
            "settings", "exchange_rates", "custom_field_definitions", "document_templates", "staff_contracts", "audit_log",
            "sms_settings", "sms_templates", "sms_rules",
        })
        {
            Assert.Contains(table, kept);
        }
    }

    [Fact]
    public void Each_table_is_emptied_before_the_tables_it_points_to_and_no_kept_table_points_to_a_deleted_one()
    {
        using var db = RowCodecAndSchemaTests.ServerContext();
        var order = DataResetPlan.Steps.Select((s, i) => (s.Table, i)).ToDictionary(x => x.Table, x => x.i);
        var full = DataResetPlan.Steps.Where(s => !s.IsPartial).Select(s => s.Table).ToHashSet(StringComparer.Ordinal);
        foreach (var entity in db.Model.GetEntityTypes())
        {
            var table = entity.GetTableName()!;
            foreach (var key in entity.GetForeignKeys())
            {
                var principal = key.PrincipalEntityType.GetTableName()!;
                if (!full.Contains(principal) || principal == table)
                {
                    continue; // points to setup that stays (or to its own table: the private trainer links are cleared first)
                }

                Assert.True(order.ContainsKey(table), $"{table} (kept) points to {principal}, which is emptied");
                Assert.True(order[table] < order[principal], $"{table} must be emptied before {principal}");
            }
        }

        Assert.Equal("DELETE FROM fingerprints WHERE member_id IS NOT NULL", DataResetPlan.Steps.Single(s => s.Table == "fingerprints").Sql);
        Assert.Equal("DELETE FROM members", DataResetPlan.Steps.Single(s => s.Table == "members").Sql);
        Assert.Equal(("member_numbers", "sale_numbers"), (DataResetPlan.MemberNumbers, DataResetPlan.ReceiptNumbers));
    }

    [Fact]
    public void The_page_lists_what_goes_and_what_stays_and_the_button_needs_a_password()
    {
        Assert.Equal(8, ResetDataView.Deleted.Count);
        Assert.Equal(7, ResetDataView.Kept.Count);
        Assert.Empty(LocalTextAudit.FindProblems(typeof(ResetDataText).Assembly).Where(p => p.StartsWith("ResetDataText.", StringComparison.Ordinal)));
        Assert.Contains(ResetDataView.Deleted, t => t.En.Contains("stock becomes 0", StringComparison.Ordinal));
        Assert.Contains(ResetDataView.Kept, t => t.En.Contains("contracts", StringComparison.Ordinal));

        Assert.False(ResetDataView.CanReset(null));
        Assert.False(ResetDataView.CanReset(""));
        Assert.True(ResetDataView.CanReset(" x"));
    }

    [Fact]
    public void The_result_says_what_went_in_both_languages()
    {
        var result = new ResetDataResultDto(new DateTime(2026, 12, 9, 8, 30, 0, DateTimeKind.Utc), "titanfit-20261209-1030.dump", 24, 31, 1200, 45, 3512);

        var en = ResetDataView.Summary(result, AppLanguage.English);
        Assert.Contains("24 members, 31 payments, 1,200 check-ins and 45 sales deleted (3,512 records in all)", en, StringComparison.Ordinal);
        var ar = ResetDataView.Summary(result, AppLanguage.Arabic).Replace("\u200E", "", StringComparison.Ordinal).Replace("\u200F", "", StringComparison.Ordinal);
        Assert.Contains("مشتركًا", ar, StringComparison.Ordinal);
        Assert.Contains("1,200", ar, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ResetDataCodes.WrongPassword, ResetDataView.ErrorPlace.Password)]
    [InlineData(ResetDataCodes.BackupFailed, ResetDataView.ErrorPlace.Bar)]
    [InlineData("not_allowed", ResetDataView.ErrorPlace.Bar)]
    [InlineData("backup_running", ResetDataView.ErrorPlace.Bar)]
    [InlineData("something_else", ResetDataView.ErrorPlace.Bar)]
    public void Every_refusal_says_that_nothing_was_deleted_where_it_belongs(string code, ResetDataView.ErrorPlace place)
    {
        var (message, at, detail) = ResetDataView.Error(new GymApiException(HttpStatusCode.BadRequest, code, "The backup folder E: is not there."));

        Assert.Equal(place, at);
        Assert.Contains(message.Ar, c => c is >= '؀' and <= 'ۿ');
        Assert.Equal(code == ResetDataCodes.BackupFailed ? "The backup folder E: is not there." : null, detail);
    }

    [Fact]
    public async Task The_sample_checks_the_password_and_takes_a_backup_first()
    {
        var sample = new SampleGymApi();
        await sample.LoginAsync(SampleGymApi.UsernameFor(StaffRole.Admin), SampleGymApi.SamplePassword);
        var before = (await sample.GetBackupsAsync()).Count;

        var wrong = await Assert.ThrowsAsync<GymApiException>(() => sample.ResetDataAsync(new ResetDataRequest("nope")));
        Assert.Equal(ResetDataCodes.WrongPassword, wrong.Code);
        Assert.Equal(before, (await sample.GetBackupsAsync()).Count);

        sample.FailNextBackup = true;
        var failed = await Assert.ThrowsAsync<GymApiException>(() => sample.ResetDataAsync(new ResetDataRequest(SampleGymApi.SamplePassword)));
        Assert.Equal(ResetDataCodes.BackupFailed, failed.Code);

        var done = await sample.ResetDataAsync(new ResetDataRequest(SampleGymApi.SamplePassword));
        Assert.StartsWith("titanfit-", done.BackupFileName, StringComparison.Ordinal);
        Assert.Contains(await sample.GetBackupsAsync(), b => b.Name == done.BackupFileName);
        Assert.True(done.Members > 0 && done.RowsDeleted >= done.Members + done.Payments + done.CheckIns + done.Sales);

        var reception = new SampleGymApi();
        await reception.LoginAsync(SampleGymApi.UsernameFor(StaffRole.Reception), SampleGymApi.SamplePassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await Assert.ThrowsAsync<GymApiException>(() => reception.ResetDataAsync(new ResetDataRequest(SampleGymApi.SamplePassword)))).StatusCode);
    }

    [Fact]
    public void The_reset_backup_is_logged_as_before_reset()
    {
        Assert.Contains(BackupTrigger.BeforeReset, Enum.GetValues<BackupTrigger>());
        Assert.Equal("reset_backup_failed", ResetDataCodes.BackupFailed);
    }
}
