using Gym.Infrastructure.Backups;
using Gym.Infrastructure.Storage;
using Gym.Infrastructure.Sync;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Gym.Infrastructure.Services;

/// <summary>One statement of the reset: the table and the rows it deletes (all of them, or only the members' rows).</summary>
/// <param name="Table">The table (snake_case, as in the database).</param>
/// <param name="Where">Null: every row. Otherwise the condition of the rows that go (the others are setup and stay).</param>
public sealed record DataResetStep(string Table, string? Where = null)
{
    public string Sql => Where is null ? $"DELETE FROM {Table}" : $"DELETE FROM {Table} WHERE {Where}";

    /// <summary>Only some rows go (the members' fingerprints and document acceptances; the staff's stay).</summary>
    public bool IsPartial => Where is not null;
}

/// <summary>
/// What "Reset data" deletes and what it keeps (v0.8, owner 2026-12-09; docs/PLAN.md "v0.8 (owner, 2026-12-09)"). Every
/// table of the server database is in exactly one of <see cref="Steps"/> (deleted, children before their parents) or
/// <see cref="Kept"/>; a unit test checks that against the EF model, so a new table has to be placed here.
/// </summary>
public static class DataResetPlan
{
    /// <summary>The member numbers (#00001 again after a reset).</summary>
    public const string MemberNumbers = GymDbContext.MemberNumberSequence;

    /// <summary>The receipt numbers of the cafeteria sales (1 again after a reset).</summary>
    public const string ReceiptNumbers = GymDbContext.SaleNumberSequence;

    /// <summary>The deletes in order: each table before the tables it points to.</summary>
    public static IReadOnlyList<DataResetStep> Steps { get; } =
    [
        // The stations' traces on the server: alerts, the member change log, the operations each station sent (the
        // outbox echoes). A station's copy is rebuilt from scratch anyway (a new epoch below).
        new("sync_alerts"),
        new("member_changes"),
        new("sync_operations"),

        // A1, the money and goods records: refunds, debts, cash movements (every box holds 0 again), transfers, the collections
        // of the boxes (A2), expenses and
        // the vouchers they point to, purchase bills, stock documents, the people who bought on account, closed months.
        new("refund_lines"),
        new("refunds"),
        new("debt_movements"),
        new("payroll_debts"),
        new("cash_movements"),
        new("cash_transfers"),
        new("cash_collection_lines"),
        new("cash_collections"),
        new("expenses"),
        new("vouchers"),
        new("purchase_lines"),
        new("purchases"),
        new("stock_document_lines"),
        new("stock_documents"),
        new("month_closes"),

        // The messages sent to the members (v0.9).
        new("sms_messages"),
        new("sms_batches"),

        // Members with everything that hangs on them: acceptances of the documents, fingerprints, custom field values,
        // check-ins, payments (memberships and private training), trainer links.
        new("document_acceptances", "member_id IS NOT NULL"),
        new("fingerprints", "member_id IS NOT NULL"),
        new("member_field_values"),
        new("check_ins"),
        new("subscriptions"),
        new("members"),

        // Cafeteria: stock counts, stock movements (the stock becomes 0), sales and their lines, shifts.
        new("stock_count_lines"),
        new("stock_counts"),
        new("stock_movements"),
        new("sale_lines"),
        new("sales"),
        new("shifts"),
        new("people"),

        // Staff activity: punches and their corrections, schedule day changes, leave, overtime, absence reviews.
        new("punch_corrections"),
        new("attendance_punches"),
        new("schedule_days"),
        new("leaves"),
        new("overtime_approvals"),
        new("overtime_requests"),
        new("absence_reviews"),

        // Money: payrolls and payslips, bonuses and deductions, penalties (the expenses went above).
        new("payroll_lines"),
        new("payroll_runs"),
        new("cancelled_payrolls"),
        new("pay_adjustments"),
        new("penalties"),

        // The trainers' monthly ratings (activity, not setup).
        new("staff_ratings"),
    ];

    /// <summary>
    /// The setup that stays: staff and their logins, positions and pay terms, permissions, work shifts, cards, pay extras,
    /// plans, items and categories, settings and gym hours, exchange rates and currency changes, the lists and custom
    /// field definitions (and the staff's values), the pay rules, document templates and staff contracts, the audit log. A1:
    /// the sections, cash boxes, warehouses, suppliers (their opening balance becomes 0) and item costs. v0.9: the messages'
    /// templates, automatic messages and settings.
    /// The staff's fingerprints and document acceptances stay too (only the members' rows of those tables go).
    /// </summary>
    public static IReadOnlyList<string> Kept { get; } =
    [
        "staff", "staff_cards", "staff_pay", "staff_permissions", "staff_field_values", "positions", "position_terms",
        "position_permissions", "work_shifts", "plans", "products", "product_categories", "settings", "exchange_rates",
        "currency_changes", "pay_item_types", "pay_rules", "leave_types", "payment_methods", "custom_field_definitions",
        "expense_categories", "document_templates", "document_template_versions", "staff_contracts", "audit_log",
        "sync_meta", "sections", "cash_boxes", "warehouses", "suppliers", "product_costs",
        "sms_templates", "sms_rules", "sms_settings",
    ];

    /// <summary>Server bookkeeping emptied at the end: the deletes above leave a tombstone per row, useless after the new epoch.</summary>
    public const string Tombstones = "sync_tombstones";

    /// <summary>The tables some or all of whose rows go.</summary>
    public static IEnumerable<string> Touched => Steps.Select(s => s.Table).Append(Tombstones).Distinct(StringComparer.Ordinal);
}

/// <summary>
/// "Reset data" (v0.8, owner 2026-12-09): a full administrator (the endpoint checks it) types his own password again; the
/// server takes a backup with the daily backup's code first (a failed backup stops everything), then in one transaction
/// deletes every row of <see cref="DataResetPlan.Steps"/>, restarts the member and receipt numbers, gives the database a
/// new epoch (every Reception and Cafeteria PC clears its copy and loads everything again at its next sync, as after a
/// restore) and writes one audit row. The members' photos and the leave report photos are deleted after the commit.
/// </summary>
public sealed class DataResetService(
    GymDbContext db,
    GymClock clock,
    IPasswordHasher<StaffMember> hasher,
    BackupService backups,
    PhotoStore photos,
    ILogger<DataResetService> logger)
{
    /// <summary>
    /// Resets the activity data. Throws <c>wrong_password</c> (nothing done), <c>backup_running</c> (another backup runs;
    /// nothing done) or <c>reset_backup_failed</c> (the backup failed; nothing deleted).
    /// </summary>
    public async Task<ResetDataResultDto> ResetAsync(int staffId, string? password, CancellationToken ct = default)
    {
        var staff = await db.Staff.AsNoTracking().FirstOrDefaultAsync(s => s.Id == staffId, ct)
            ?? throw new ForbiddenException("not_allowed", "Only an administrator can reset the data.");
        if (staff.PasswordHash is null
            || hasher.VerifyHashedPassword(staff, staff.PasswordHash, password ?? "") == PasswordVerificationResult.Failed)
        {
            throw new DomainException(ResetDataCodes.WrongPassword, "The password is not right. Nothing was deleted.");
        }

        // The same backup as the daily one (pg_dump, the fingerprint key copy next to it); nothing is deleted without it.
        var backup = await backups.RunAsync(BackupTrigger.BeforeReset, ct);
        if (!backup.Succeeded || backup.FileName is not { } backupFile)
        {
            logger.LogWarning("Reset data refused: the backup before it failed ({Code}).", backup.ErrorCode);
            throw new DomainException(
                ResetDataCodes.BackupFailed,
                $"The backup before the reset failed, so nothing was deleted. {backup.Error}".Trim(),
                new Dictionary<string, object?> { ["backupErrorCode"] = backup.ErrorCode });
        }

        var now = clock.UtcNow;
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        List<string> files;
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            // The files to delete once the rows are gone for good (after the commit).
            files = await db.Members.Where(m => m.PhotoFile != null).Select(m => m.PhotoFile!).ToListAsync(ct);
            files.AddRange(await db.Leaves.Where(l => l.AttachmentFile != null).Select(l => l.AttachmentFile!).ToListAsync(ct));

            // A client points to his private trainer (another member): the links go first.
            await db.Database.ExecuteSqlRawAsync("UPDATE members SET private_trainer_id = NULL WHERE private_trainer_id IS NOT NULL", ct);
            await db.Database.ExecuteSqlRawAsync("UPDATE suppliers SET opening_usd = 0, opening_syp = 0", ct); // A1: we owe nobody anything any more
            foreach (var step in DataResetPlan.Steps)
            {
                counts[step.Table] = counts.GetValueOrDefault(step.Table) + await db.Database.ExecuteSqlRawAsync(step.Sql, ct);
            }

            await db.Database.ExecuteSqlRawAsync($"DELETE FROM {DataResetPlan.Tombstones}", ct);
            await db.Database.ExecuteSqlRawAsync($"ALTER SEQUENCE {DataResetPlan.MemberNumbers} RESTART WITH 1", ct);
            await db.Database.ExecuteSqlRawAsync($"ALTER SEQUENCE {DataResetPlan.ReceiptNumbers} RESTART WITH 1", ct);

            // A new identity for the stations (the restore's mechanism): each one clears its copy at its next sync.
            var epoch = Guid.NewGuid();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO sync_meta (id, epoch) VALUES ({SyncMeta.SingletonId}, {epoch}) ON CONFLICT (id) DO UPDATE SET epoch = EXCLUDED.epoch", ct);

            var total = counts.Values.Sum();
            AuditService.Add(
                db, now, staffId, AuditActions.DataReset, AuditEntities.Database, backupFile, null, null,
                $"Backup {backupFile}; {total} rows deleted: " + string.Join(", ", counts.Where(c => c.Value > 0).Select(c => $"{c.Key} {c.Value}")));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        foreach (var file in files.Distinct(StringComparer.Ordinal))
        {
            photos.Delete(file);
        }

        logger.LogWarning("Reset data by staff {StaffId}: {Rows} rows deleted after the backup {Backup}.", staffId, counts.Values.Sum(), backupFile);
        return new ResetDataResultDto(
            now,
            backupFile,
            counts.GetValueOrDefault("members"),
            counts.GetValueOrDefault("subscriptions"),
            counts.GetValueOrDefault("check_ins"),
            counts.GetValueOrDefault("sales"),
            counts.Values.Sum());
    }
}
