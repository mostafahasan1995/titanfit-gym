using System.Globalization;
using System.Net;
using Gym.Client;

namespace Gym.IntegrationTests.Api;

/// <summary>
/// v0.8 (owner, 2026-12-09) "Reset data" on the real API and PostgreSQL with the real pg_dump: full administrators only,
/// the own password, a backup first (a failed one deletes nothing), every activity table emptied, the setup untouched,
/// the member and receipt numbers from 1 again, a new database epoch for the stations and one audit row.
/// </summary>
public sealed class DataResetTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    private static readonly byte[] Template = [0x46, 0x50, 0x10, 0x20, 0x30, 0x40, 0x50, 0x60, 0x70];

    /// <summary>Every table the reset touches or keeps (the plan), plus the partial tables' member and staff rows.</summary>
    private static IEnumerable<string> AllTables => DataResetPlan.Touched.Concat(DataResetPlan.Kept);

    [Fact]
    public async Task A_reset_backs_up_first_then_deletes_the_activity_keeps_the_setup_and_starts_the_numbers_again()
    {
        Assert.False(string.IsNullOrEmpty(ApiFactory.PgDump), $"Set {ApiFactory.PgDumpVariable} to a pg_dump of PostgreSQL 17.");
        fx.Time.Set(TestTimeProvider.DefaultStart);
        var admin = await fx.AdminAsync();
        var (staff, product) = await ActivityAsync(admin);

        // v0.8 part 3: the staff keep their photos (setup); only the members' photos go.
        var staffPhoto = await admin.UploadStaffPhotoAsync(staff.Id, TestData.TinyJpeg, "image/jpeg");
        var before = await CountsAsync();
        foreach (var table in new[]
        {
            "members", "subscriptions", "check_ins", "member_field_values", "sales", "sale_lines", "stock_movements", "shifts", "stock_counts",
            "attendance_punches", "schedule_days", "leaves", "overtime_requests", "penalties", "pay_adjustments", "expenses", "payroll_runs",
            "staff_ratings", "member:fingerprints", "member:document_acceptances", "staff:fingerprints", "staff:document_acceptances",
        })
        {
            Assert.True(before[table] > 0, $"the test made no {table}");
        }

        var epoch = await EpochAsync();
        var photos = Directory.GetFiles(Path.Combine(fx.DataPath, "photos")).Where(f => !Path.GetFileName(f).StartsWith("staff-", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(photos);
        var staffFiles = Directory.GetFiles(Path.Combine(fx.DataPath, "photos"), "staff-*");
        Assert.NotEmpty(staffFiles);

        var result = await admin.ResetDataAsync(new ResetDataRequest(ApiFactory.AdminPassword));

        // The backup came first and is in the backup folder (the daily backup's code).
        Assert.Matches("^titanfit-\\d{8}-\\d{4}(-\\d+)?\\.dump$", result.BackupFileName);
        Assert.Contains(await admin.GetBackupsAsync(), b => b.Name == result.BackupFileName);
        Assert.Equal((before["members"], before["subscriptions"], before["check_ins"], before["sales"]),
            ((long)result.Members, (long)result.Payments, (long)result.CheckIns, (long)result.Sales));
        var log = await File.ReadAllTextAsync(Path.Combine(fx.DataPath, "logs", "backup.log"));
        Assert.Contains("OK before-reset", log, StringComparison.Ordinal);

        // Everything listed is gone; the members' rows of the shared tables too, the staff's stay.
        var after = await CountsAsync();
        foreach (var step in DataResetPlan.Steps.Where(s => !s.IsPartial))
        {
            Assert.True(after[step.Table] == 0, $"{step.Table} still has {after[step.Table]} rows");
        }

        Assert.Equal(0, after[DataResetPlan.Tombstones]);
        Assert.Equal((0L, 0L), (after["member:fingerprints"], after["member:document_acceptances"]));
        Assert.Equal((before["staff:fingerprints"], before["staff:document_acceptances"]), (after["staff:fingerprints"], after["staff:document_acceptances"]));
        Assert.Equal(result.RowsDeleted, DataResetPlan.Steps.Select(s => s.IsPartial ? "member:" + s.Table : s.Table).Sum(t => before[t]));

        // The setup is all still there; the audit log has one row more.
        foreach (var table in DataResetPlan.Kept.Where(t => t != "audit_log"))
        {
            Assert.True(before[table] == after[table], $"{table}: {before[table]} rows before, {after[table]} after");
        }

        Assert.Equal(before["audit_log"] + 1, after["audit_log"]);
        var audit = Assert.Single(await admin.GetAuditLogAsync(entity: AuditEntities.Database));
        var owner = (await admin.GetStaffAsync()).Single(s => s.Username == ApiFactory.AdminUsername);
        Assert.Equal((AuditActions.DataReset, result.BackupFileName, (int?)owner.Id), (audit.Action, audit.EntityId, audit.StaffId));
        Assert.Contains($"members {before["members"]}", audit.Detail, StringComparison.Ordinal);

        // A new epoch: every station clears its copy at its next sync (the change feed says so).
        var newEpoch = await EpochAsync();
        Assert.NotEqual(epoch, newEpoch);
        Assert.Equal(newEpoch, (await admin.GetSyncChangesAsync("reception", 0, 10)).Epoch);
        Assert.Equal(newEpoch, (await admin.GetSyncChangesAsync("cafeteria", 0, 10)).Epoch);

        // The members' photos are deleted from the photos folder; the staff photos stay with the staff.
        Assert.All(photos, file => Assert.False(File.Exists(file), $"{file} is still there"));
        Assert.All(staffFiles, file => Assert.True(File.Exists(file), $"{file} was deleted"));
        Assert.Equal(staffPhoto.PhotoUrl, (await admin.GetStaffMemberAsync(staff.Id)).PhotoUrl);
        Assert.Equal(TestData.TinyJpeg, await admin.GetStaffPhotoAsync(staff.Id));

        // The numbers start again from 1; the item's stock is 0; the setup works as before (logins, plans, items).
        var first = await admin.NewMemberAsync(firstName: "After", lastName: "Reset");
        Assert.Equal(1, first.MemberNo);
        Assert.Equal(0, (await admin.GetProductsAsync()).Single(p => p.Id == product.Id).Stock);
        await admin.StockInAsync(new StockInRequest(product.Id, 5));
        var receipt = await admin.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(product.Id, 1)]));
        Assert.Equal(1, receipt.Number);
        var again = fx.Anonymous();
        Assert.Equal(staff.Id, (await again.LoginAsync(staff.Username!, ApiFactory.StaffPassword)).Staff.Id);
    }

    [Fact]
    public async Task A_wrong_password_is_refused_before_any_backup_and_deletes_nothing()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddHours(2));
        var admin = await fx.AdminAsync();
        var member = await admin.NewMemberAsync(firstName: "Wrong", lastName: "Password");
        var backups = (await admin.GetBackupsAsync()).Count;
        var epoch = await EpochAsync();

        var refused = await Assert.ThrowsAsync<GymApiException>(() => admin.ResetDataAsync(new ResetDataRequest("not-the-password")));

        Assert.Equal((HttpStatusCode.BadRequest, ResetDataCodes.WrongPassword), (refused.StatusCode, refused.Code));
        Assert.Equal(member.Id, (await admin.GetMemberAsync(member.Id)).Id);
        Assert.Equal(backups, (await admin.GetBackupsAsync()).Count);
        Assert.Equal(epoch, await EpochAsync());
        Assert.Empty(await admin.GetAuditLogAsync(entity: AuditEntities.Database, from: TestTimeProvider.DefaultStart.AddHours(2).UtcDateTime));
    }

    [Fact]
    public async Task A_failed_backup_stops_the_reset_and_nothing_is_deleted()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddHours(3));
        var admin = await fx.AdminAsync();
        var member = await admin.NewMemberAsync(firstName: "Backup", lastName: "Failed");
        var counts = await CountsAsync();
        var epoch = await EpochAsync();

        // The backup drive was unplugged after it was chosen.
        var drive = Path.Combine(Path.GetTempPath(), "titanfit-reset-drive-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(drive);
        await admin.UpdateBackupSettingsAsync(new SaveBackupSettingsRequest(drive, new TimeOnly(2, 0), 30));
        Directory.Delete(drive);
        try
        {
            var refused = await Assert.ThrowsAsync<GymApiException>(() => admin.ResetDataAsync(new ResetDataRequest(ApiFactory.AdminPassword)));

            Assert.Equal((HttpStatusCode.BadRequest, ResetDataCodes.BackupFailed), (refused.StatusCode, refused.Code));
            Assert.Contains(drive, refused.Message, StringComparison.Ordinal);
            Assert.Equal(member.Id, (await admin.GetMemberAsync(member.Id)).Id);
            Assert.Equal(counts, await CountsAsync());
            Assert.Equal(epoch, await EpochAsync());
            Assert.Equal(BackupWarning.LastFailed, (await admin.GetBackupStatusAsync()).Warning);
        }
        finally
        {
            await admin.UpdateBackupSettingsAsync(new SaveBackupSettingsRequest(null, new TimeOnly(2, 0), 30));
        }
    }

    [Fact]
    public async Task Only_a_full_administrator_may_reset_even_a_position_with_every_permission_may_not()
    {
        var admin = await fx.AdminAsync();
        var head = (await admin.GetPositionPermissionsAsync()).Single(p => p.Code == PositionCodes.HeadTrainer);
        var username = "head" + Guid.NewGuid().ToString("N")[..6];
        await admin.CreateStaffAsync(new CreateStaffRequest("Head " + username, StaffType.ClubTrainer, Username: username, Password: ApiFactory.StaffPassword, PositionId: head.PositionId));
        await admin.SetPositionPermissionsAsync(head.PositionId, new SetPositionPermissionsRequest(PermissionCatalog.Names));
        var client = fx.Anonymous();
        await client.LoginAsync(username, ApiFactory.StaffPassword);
        var reception = await fx.ReceptionAsync();
        var member = await admin.NewMemberAsync(firstName: "Not", lastName: "Allowed");

        foreach (var login in new[] { client, reception })
        {
            var refused = await Assert.ThrowsAsync<GymApiException>(() => login.ResetDataAsync(new ResetDataRequest(ApiFactory.StaffPassword)));
            Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (refused.StatusCode, refused.Code));
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await Assert.ThrowsAsync<GymApiException>(() =>
            fx.Anonymous().ResetDataAsync(new ResetDataRequest(ApiFactory.AdminPassword)))).StatusCode);
        Assert.Equal(member.Id, (await admin.GetMemberAsync(member.Id)).Id);
        await admin.SetPositionPermissionsAsync(head.PositionId, new SetPositionPermissionsRequest([]));
    }

    /// <summary>A little of every kind of activity (and some setup that must stay: a staff login, his finger, his acceptance).</summary>
    private async Task<(StaffDto Staff, ProductDto Product)> ActivityAsync(GymApiClient admin)
    {
        var planId = await admin.PlanIdAsync(1);
        var weight = await admin.CreateCustomFieldAsync(new SaveCustomFieldRequest(CustomFieldEntity.Member, "Weight", "الوزن", CustomFieldKind.Number));
        var trainer = await admin.NewMemberAsync(type: MemberType.PrivateTrainer, firstName: "Coach", lastName: "Private");
        var member = await admin.CreateMemberAsync(new CreateMemberRequest(
            "Reset", "Member", NationalNo: TestData.NationalNo(), PlanId: planId, Fields: [new(weight.Id, "80")]));
        await admin.LinkClientAsync(trainer.Id, member.Id);
        await admin.AddPrivateServiceAsync(trainer.Id, 1);
        await admin.UploadMemberPhotoAsync(member.Id, TestData.TinyJpeg, "image/jpeg");
        await admin.CheckInAsync(new CheckInRequest("Reception 1", Code: member.QrCode));
        await admin.RenewMemberAsync(member.Id, planId);
        await admin.EnrollMemberFingerprintAsync(member.Id, new EnrollFingerprintRequest(FingerPosition.RightThumb, "zkfinger10", Template));
        var privacy = (await admin.GetDocumentTemplatesAsync()).Single(t => t.Code == DocumentCodes.PrivacyPolicy);
        await admin.RecordAcceptanceAsync(new AcceptDocumentRequest(privacy.Id, MemberId: member.Id));
        await admin.UpdateMemberAsync(member.Id, new UpdateMemberRequest("Reset", "Member", "Omar", NationalNo: member.NationalNo, Phone: member.Phone));

        // Setup that stays: a staff login with a finger and an acceptance of the company policy.
        var (_, staff) = await fx.StaffAsync(StaffRole.Reception);
        await admin.RecordAcceptanceAsync(new AcceptDocumentRequest(privacy.Id, StaffId: staff.Id));
        await admin.EnrollStaffFingerprintAsync(staff.Id, new EnrollFingerprintRequest(FingerPosition.LeftThumb, "zkfinger10", Template));

        // Cafeteria: stock in, a sale (it opens a shift), a stock count applied.
        var product = await admin.NewProductAsync(stock: 10);
        await admin.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(product.Id, 2)]));
        var count = await admin.StartStockCountAsync(new StartStockCountRequest());
        await admin.SetCountedQuantityAsync(count.Id, product.Id, new SetCountedQuantityRequest(7));
        await admin.ApplyStockCountAsync(count.Id, new ApplyStockCountRequest("Reset test"));

        // Staff activity and money.
        await admin.AddManualPunchAsync(new ManualPunchRequest(staff.Id, fx.Time.GetUtcNow().UtcDateTime.AddHours(-2), "Forgot to scan"));
        await admin.SetScheduleDayAsync(staff.Id, fx.Today.AddDays(1), new SetScheduleDayRequest(null, IsDayOff: true, Note: "Swap"));
        await admin.CreateLeaveAsync(new SaveLeaveRequest(staff.Id, LeaveType.Annual, fx.Today.AddDays(3), fx.Today.AddDays(4), "Trip"));
        await admin.CreateOvertimeRequestAsync(new CreateOvertimeRequest(staff.Id, fx.Today, new TimeOnly(16, 0), new TimeOnly(18, 0)));
        await admin.CreatePenaltyAsync(new CreatePenaltyRequest(staff.Id, PenaltyStep.Warning, fx.Today, "Late"));
        await admin.CreatePayAdjustmentAsync(new SavePayAdjustmentRequest(staff.Id, fx.Today.Year, fx.Today.Month, PayAdjustmentKind.Bonus, 5m, "Extra"));
        var maintenance = (await admin.GetExpenseCategoriesAsync()).Single(c => c.Code == ExpenseCategoryCodes.Maintenance);
        await admin.CreateExpenseAsync(new SaveExpenseRequest(maintenance.Id, fx.Today, 30m, "Paint"));
        var coach = await admin.CreateStaffAsync(new CreateStaffRequest("Coach Reset", StaffType.ClubTrainer));
        await admin.SetRatingAsync(coach.Id, fx.Today.Year, fx.Today.Month, new SetRatingRequest(4, "Good classes"));
        await admin.PayPayrollAsync(2026, 10, new PayPayrollRequest(new DateOnly(2026, 11, 1)));
        return (staff, product);
    }

    /// <summary>Row counts of every table of the plan, and the members' / staff's rows of the two shared tables.</summary>
    private async Task<Dictionary<string, long>> CountsAsync()
    {
        await using var db = fx.CreateDbContext();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        var queries = AllTables.Distinct().Select(t => (t, $"SELECT count(*) FROM {t}"))
            .Concat(new[] { "fingerprints", "document_acceptances" }.SelectMany(t => new[]
            {
                ("member:" + t, $"SELECT count(*) FROM {t} WHERE member_id IS NOT NULL"),
                ("staff:" + t, $"SELECT count(*) FROM {t} WHERE staff_id IS NOT NULL"),
            }));
        foreach (var (name, sql) in queries)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            counts[name] = Convert.ToInt64(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
        }

        return counts;
    }

    private async Task<Guid> EpochAsync()
    {
        await using var db = fx.CreateDbContext();
        return await db.SyncMeta.AsNoTracking().Select(m => m.Epoch).SingleAsync();
    }
}
