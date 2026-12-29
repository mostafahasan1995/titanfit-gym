using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Gym.IntegrationTests.Database;

/// <summary>
/// The owner's rule: the gym's old data is not touched. A database with rows as v0.8.0 wrote them and as A2 wrote them (paid
/// payrolls with a net below zero, "other payment" vouchers, count differences) is upgraded: the migration only adds, every old
/// row stays as it was to the letter, and the old figures read as before. Only the lines the owner decided on are new: the cash
/// differences in the profit and the withdrawals beside it.
/// </summary>
public sealed class AccountingDecisionsMigrationTests : IAsyncLifetime
{
    private const string LastV08Migration = "20261210002832_StaffPhotos";
    private const string LastA2Migration = "20261228090000_UpdatePermission";
    private const string ThisMigration = "20261228220705_AccountingDecisions";

    private static readonly DateTimeOffset Now = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly string[] NewColumns = ["expenses.credit", "payroll_lines.carried_over"];

    private readonly TestDatabase database = TestDatabase.Create();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await database.DisposeAsync();

    [Fact]
    public async Task The_upgrade_only_adds_and_every_old_row_stays_as_it_was()
    {
        await SeedAsync();
        await using var db = database.CreateContext();
        var tables = await TablesAsync(db);
        var rows = await RowsAsync(db, tables);
        var columns = await ColumnsAsync(db);
        var rules = await RulesAsync(db);
        Assert.NotEqual("", rows["payroll_lines"]);
        Assert.NotEqual("", rows["vouchers"]);

        await db.GetService<IMigrator>().MigrateAsync(ThisMigration); // later ones have tests of their own

        // Every table, column, key, check and index of before is still there, word for word.
        Assert.Empty(tables.Except(await TablesAsync(db)));
        Assert.Equal(["cancelled_payrolls"], (await TablesAsync(db)).Except(tables));
        Assert.Empty(columns.Except(await ColumnsAsync(db)));
        Assert.Empty(rules.Except(await RulesAsync(db)));

        // The old tables got two columns with a default, and no new rule that an old row or an older app could break.
        var added = (await ColumnsAsync(db)).Except(columns).Where(c => !c.StartsWith("cancelled_payrolls.", StringComparison.Ordinal)).ToList();
        Assert.Equal(NewColumns, added.Select(c => c.Split(' ')[0]).Order(StringComparer.Ordinal));
        Assert.All(added, c => Assert.Matches(@" NO default 0(\.0+)?$", c));
        Assert.All((await RulesAsync(db)).Except(rules), r => Assert.StartsWith("cancelled_payrolls ", r, StringComparison.Ordinal));

        // Every old row, to the letter.
        var after = await RowsAsync(db, tables);
        Assert.All(tables, t => Assert.Equal(rows[t], after[t]));
    }

    /// <summary>
    /// By hand, in dollars. October, paid by v0.8.0 on 1 November: nets 500 and −100, one expense of 400. November, paid by A2 on
    /// 1 December from the main box: nets 500 and −50, one expense of 500. December: "other payments" of 40 and of 25 (cancelled),
    /// a cafeteria box counted 3 short, a bar box first counted with 50 (its opening balance) and later 2 over.
    /// </summary>
    [Fact]
    public async Task The_old_figures_read_as_before_except_the_lines_the_owner_decided_on()
    {
        await SeedAsync();
        await using (var upgrade = database.CreateContext())
        {
            await new DatabaseInitializer(upgrade).InitializeAsync();
        }

        await using var db = database.CreateContext();
        var clock = new GymClock(new TestTimeProvider(Now));
        var settings = new SettingsService(db, clock);
        var currencies = new CurrencyService(db, clock);
        var finance = new FinanceService(db, clock, settings, currencies);
        var sections = new SectionReportService(db, clock, settings, currencies);
        var payrolls = new PayrollService(db, clock, settings, currencies, new StaffService(db, clock, new PasswordHasher<StaffMember>()));
        var vouchers = new VoucherService(db, clock);
        var book = new CashBook(db, clock);

        // November has v0.8.0's own expense of 400, as it was: 0 − 400.
        var (november, end) = (new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));
        var old = await finance.ProfitAsync(november, end);
        Assert.Equal((400m, 0m, 0m, -400m), (old.Expenses, old.CashDifferences, old.Withdrawals, old.Profit));
        Assert.Equal((400m, -400m), ((await sections.ProfitAsync(november, end)).Salaries, (await sections.ProfitAsync(november, end)).Profit));

        // December: 0 − 500, and new the differences −3 + 2 = −1: −501. The 40 taken stand beside it; the first count is no difference.
        var (first, last) = (new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        var profit = await finance.ProfitAsync(first, last);
        Assert.Equal((500m, -1m, 40m, -501m), (profit.Expenses, profit.CashDifferences, profit.Withdrawals, profit.Profit));
        var bySection = await sections.ProfitAsync(first, last);
        Assert.Equal((500m, -1m, 40m, -501m), (bySection.Salaries, bySection.CashDifferences, bySection.Withdrawals, bySection.Profit));
        Assert.Equal(-3m, bySection.Sections.Single(s => s.SectionId == AccountingIds.CafeteriaSection).CashDifferences);
        Assert.Equal(2m, bySection.Sections.Single(s => s.SectionId == AccountingIds.BarSection).CashDifferences);

        // Both months are paid as they were: nobody owes a minus that was forgiven then.
        foreach (var (month, minus) in new[] { (10, -100m), (11, -50m) })
        {
            var paid = await payrolls.GetAsync(2026, month);
            Assert.Equal((PayrollStatus.Paid, 500m, 500m, 0m), (paid.Status, paid.TotalNet, paid.TotalToPay, paid.TotalCarriedOver));
            Assert.Equal(minus, paid.Lines.Single(l => l.StaffId == 902).Net);
            Assert.Empty(paid.Cancelled!);
            Assert.Equal(minus, (await payrolls.PayslipAsync(2026, month, 902)).Line.Net);
        }

        Assert.Empty(await db.DebtMovements.ToListAsync());

        // The old "other payments" are listed with the withdrawals, still under their own purpose, and can be cancelled.
        var listed = await vouchers.ListAsync(first, last, null, VoucherPurpose.ManagementWithdrawal, null);
        Assert.Equal([1L, 2L], listed.Select(v => v.Number).Order());
        Assert.All(listed, v => Assert.Equal(VoucherPurpose.OtherPayment, v.Purpose));
        Assert.Equal(1_000m - 500m - 40m, (await book.BalanceAsync(AccountingIds.MainBox)).Usd);
        Assert.NotNull((await vouchers.CancelAsync(1, new CancelRequest("Typed twice"), 901)).Cancelled);
        Assert.Equal(500m, (await book.BalanceAsync(AccountingIds.MainBox)).Usd);
        Assert.Equal((0m, -501m), ((await finance.ProfitAsync(first, last)).Withdrawals, (await finance.ProfitAsync(first, last)).Profit));

        // An old payment can be cancelled too: A2's gives its 500 back to the box; v0.8.0's was in no box.
        var november2026 = (await payrolls.CancelAsync(2026, 11, new CancelPayrollRequest("Paid too early"), 901)).Item;
        Assert.Equal((PayrollStatus.Draft, 500m, 500m, 0m), (
            november2026.Status, november2026.Cancelled!.Single().TotalNet, november2026.Cancelled!.Single().PaidOut, november2026.Cancelled!.Single().CarriedOver));
        Assert.Equal(1_000m, (await book.BalanceAsync(AccountingIds.MainBox)).Usd);
        Assert.Equal(-1m, (await finance.ProfitAsync(first, last)).Profit);
        await payrolls.CancelAsync(2026, 10, new CancelPayrollRequest("Paid too early"), 901);
        Assert.Equal(1_000m, (await book.BalanceAsync(AccountingIds.MainBox)).Usd);
        Assert.Equal(0m, (await finance.ProfitAsync(november, end)).Profit);
        Assert.Empty(await db.DebtMovements.ToListAsync());
    }

    private async Task SeedAsync()
    {
        await using var db = database.CreateContext();
        await db.GetService<IMigrator>().MigrateAsync(LastV08Migration);
        var lines = """
            INSERT INTO payroll_lines (run_id, staff_id, staff_name, monthly_salary, monthly_hours, overtime_multiplier, employed_days, days_in_month, base_salary,
                allowance, overtime_minutes, overtime_pay, bonuses, deductions, penalty_deductions, absence_days, absence_deduction, unpaid_leave_days,
                unpaid_leave_deduction, rule_allowances, rule_deductions, target_minutes, worked_minutes, notices) VALUES
            """;
        var v08 = $"""
            INSERT INTO staff (id, full_name, type, is_active, security_stamp, created_at) VALUES
              (900, 'Cashier', 'Cashier', true, gen_random_uuid(), now()), (901, 'Manager', 'Admin', true, gen_random_uuid(), now()),
              (902, 'Helper', 'Cashier', true, gen_random_uuid(), now());
            INSERT INTO expense_categories (id, code, name_en, name_ar, sort_order, is_active) VALUES (1, '{ExpenseCategoryCodes.Salaries}', 'Salaries', 'رواتب', 1, true);
            SELECT setval(pg_get_serial_sequence('expense_categories', 'id'), 20);
            INSERT INTO exchange_rates (date, syp_per_usd, entered_by_id, entered_at, kept) VALUES ('2026-10-01', 10000, 901, '2026-10-01 08:00Z', false);
            INSERT INTO payroll_runs (id, year, month, currency, paid_on, paid_at, paid_by_id) VALUES (1, 2026, 10, 'Usd', '2026-11-01', '2026-11-01 09:00Z', 901);
            {lines}
              (1, 900, 'Cashier', 500, 208, 1.5, 31, 31, 500, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, ''),
              (1, 902, 'Helper', 100, 208, 1.5, 31, 31, 100, 0, 0, 0, 0, 200, 0, 0, 0, 0, 0, 0, 0, 0, 0, '');
            INSERT INTO expenses (category_id, date, amount, currency, created_by_id, created_at, payroll_run_id) VALUES (1, '2026-11-01', 400, 'Usd', 901, '2026-11-01 09:00Z', 1);
            UPDATE payroll_runs SET expense_id = (SELECT id FROM expenses WHERE payroll_run_id = 1);
            """;
        await db.Database.ExecuteSqlRawAsync(v08); // test data only

        await db.GetService<IMigrator>().MigrateAsync(LastA2Migration);
        var a2 = $"""
            INSERT INTO payroll_runs (id, year, month, currency, paid_on, paid_at, paid_by_id) VALUES (2, 2026, 11, 'Usd', '2026-12-01', '2026-12-01 09:00Z', 901);
            SELECT setval(pg_get_serial_sequence('payroll_runs', 'id'), 20);
            {lines}
              (2, 900, 'Cashier', 500, 208, 1.5, 30, 30, 500, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, ''),
              (2, 902, 'Helper', 100, 208, 1.5, 30, 30, 100, 0, 0, 0, 0, 150, 0, 0, 0, 0, 0, 0, 0, 0, 0, '');
            INSERT INTO expenses (category_id, date, amount, currency, created_by_id, created_at, payroll_run_id, exchange_rate, cash_box_id) VALUES
              (1, '2026-12-01', 500, 'Usd', 901, '2026-12-01 09:00Z', 2, 10000, 1);
            UPDATE payroll_runs SET expense_id = (SELECT id FROM expenses WHERE payroll_run_id = 2) WHERE id = 2;
            INSERT INTO vouchers (id, kind, number, purpose, date, at, cash_box_id, currency, amount, exchange_rate, party_name, created_by_id, cancelled_at, cancelled_by_id, cancel_reason) VALUES
              (1, 'Payment', 1, 'OtherPayment', '2026-12-05', '2026-12-05 09:00Z', 1, 'Usd', 40, 10000, 'Owner', 901, NULL, NULL, NULL),
              (2, 'Payment', 2, 'OtherPayment', '2026-12-05', '2026-12-05 10:00Z', 1, 'Usd', 25, 10000, '', 901, '2026-12-05 11:00Z', 901, 'Typed twice');
            SELECT setval(pg_get_serial_sequence('vouchers', 'id'), 20);
            INSERT INTO shifts (id, cashier_id, station, opened_at, closed_at, opening_cash, closing_cash, closed_offline, cash_box_id, opening_usd, opening_syp, opening_counted,
                expected_usd, expected_syp, closing_usd, closing_syp) VALUES
              (1, 900, 'Bar', '2026-12-06 08:00Z', '2026-12-06 16:00Z', 50, 52, false, 3, 50, 0, true, 50, 0, 52, 0);
            SELECT setval(pg_get_serial_sequence('shifts', 'id'), 20);
            INSERT INTO cash_movements (id, cash_box_id, day, at, type, currency, amount, exchange_rate, staff_id, shift_id, voucher_id, payroll_run_id, expense_id, reverses_id) VALUES
              (1, 1, '2026-11-30', '2026-11-30 08:00Z', 'OpeningBalance', 'Usd', 1000, 10000, 901, NULL, NULL, NULL, NULL, NULL),
              (2, 1, '2026-12-01', '2026-12-01 09:00Z', 'Payroll', 'Usd', -500, 10000, 901, NULL, NULL, 2, (SELECT expense_id FROM payroll_runs WHERE id = 2), NULL),
              (3, 1, '2026-12-05', '2026-12-05 09:00Z', 'PaymentVoucher', 'Usd', -40, 10000, 901, NULL, 1, NULL, NULL, NULL),
              (4, 1, '2026-12-05', '2026-12-05 10:00Z', 'PaymentVoucher', 'Usd', -25, 10000, 901, NULL, 2, NULL, NULL, NULL),
              (5, 1, '2026-12-05', '2026-12-05 11:00Z', 'PaymentVoucher', 'Usd', 25, 10000, 901, NULL, 2, NULL, NULL, 4),
              (6, 4, '2026-12-01', '2026-12-01 08:00Z', 'OpeningBalance', 'Usd', 100, 10000, 901, NULL, NULL, NULL, NULL, NULL),
              (7, 4, '2026-12-06', '2026-12-06 09:00Z', 'CountDifference', 'Usd', -3, 10000, 900, NULL, NULL, NULL, NULL, NULL),
              (8, 3, '2026-12-06', '2026-12-06 08:00Z', 'OpeningBalance', 'Usd', 50, 10000, 900, 1, NULL, NULL, NULL, NULL),
              (9, 3, '2026-12-06', '2026-12-06 16:00Z', 'CountDifference', 'Usd', 2, 10000, 900, 1, NULL, NULL, NULL, NULL);
            SELECT setval(pg_get_serial_sequence('cash_movements', 'id'), 20);
            """;
        await db.Database.ExecuteSqlRawAsync(a2); // test data only
    }

    private static async Task<List<string>> TablesAsync(GymDbContext db) => await db.Database.SqlQueryRaw<string>(
        """
        SELECT table_name::text AS "Value" FROM information_schema.tables
        WHERE table_schema = 'public' AND table_type = 'BASE TABLE' AND table_name <> '__ef_migrations_history' ORDER BY 1
        """).ToListAsync();

    /// <summary>Every row of the tables as text, without the columns this upgrade adds.</summary>
    private static async Task<Dictionary<string, string>> RowsAsync(GymDbContext db, IEnumerable<string> tables)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var table in tables)
        {
            var added = string.Concat(NewColumns.Where(c => c.StartsWith(table + ".", StringComparison.Ordinal)).Select(c => $" - '{c.Split('.')[1]}'"));
            var sql = $"SELECT coalesce(string_agg(r, E'\\n' ORDER BY r), '') AS \"Value\" FROM (SELECT (to_jsonb(t){added})::text AS r FROM \"{table}\" t) x";
            result[table] = await db.Database.SqlQueryRaw<string>(sql).SingleAsync(); // names of this database's own tables
        }

        return result;
    }

    /// <summary>"table.column type(size) nullable default …".</summary>
    private static async Task<List<string>> ColumnsAsync(GymDbContext db) => await db.Database.SqlQueryRaw<string>(
        """
        SELECT table_name || '.' || column_name || ' ' || data_type || coalesce('(' || character_maximum_length || ')', '')
               || coalesce('(' || numeric_precision || ',' || numeric_scale || ')', '') || ' ' || is_nullable || ' default ' || coalesce(column_default, 'none') AS "Value"
        FROM information_schema.columns WHERE table_schema = 'public' AND table_name <> '__ef_migrations_history'
        """).ToListAsync();

    /// <summary>The keys, checks and indexes: "table name definition".</summary>
    private static async Task<List<string>> RulesAsync(GymDbContext db) => await db.Database.SqlQueryRaw<string>(
        """
        SELECT c.relname || ' ' || k.conname || ' ' || pg_get_constraintdef(k.oid) AS "Value"
        FROM pg_constraint k JOIN pg_class c ON c.oid = k.conrelid JOIN pg_namespace n ON n.oid = c.relnamespace
        WHERE n.nspname = 'public' AND k.contype IN ('p', 'u', 'c', 'f')
        UNION ALL
        SELECT tablename || ' ' || indexname || ' ' || indexdef FROM pg_indexes WHERE schemaname = 'public' AND tablename <> '__ef_migrations_history'
        """).ToListAsync();
}
