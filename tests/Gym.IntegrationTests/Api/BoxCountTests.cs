using System.Net;
using Gym.Client;

namespace Gym.IntegrationTests.Api;

/// <summary>
/// A count is compared with what the box holds at that moment, whoever's shift moved the money: after a count the box holds
/// what was counted, in every order of opening, selling, transferring and arriving late.
/// </summary>
public sealed class BoxCountTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    private static CurrencyAmounts Syp(decimal amount) => new(0m, amount);

    private static async Task<CashBoxDto> BoxAsync(GymApiClient admin, int id) => (await admin.GetCashBoxesAsync()).Single(b => b.Id == id);

    private static async Task<int> NewBoxAsync(GymApiClient admin, int? sectionId = 3) =>
        (await admin.CreateCashBoxAsync(new SaveCashBoxRequest("Box " + Guid.NewGuid().ToString("N")[..6], "صندوق", SectionId: sectionId))).Id;

    private void Later(int minutes = 5) => fx.Time.Advance(TimeSpan.FromMinutes(minutes));

    /// <summary>Counts a box once (a whole shift), so that it is no longer a box that was never counted.</summary>
    private async Task CountOnceAsync(int box, CurrencyAmounts amount)
    {
        var someone = await fx.CashierAsync();
        var shift = await someone.OpenShiftAsync(new OpenShiftRequest("Till", Opening: amount, CashBoxId: box));
        Later();
        await someone.CloseShiftAsync(shift.Id, new CloseShiftRequest(Counted: amount));
        Later();
    }

    private static Task<ReceiptDto> SellAsync(GymApiClient cashier, int product, int box, int quantity = 1, Currency currency = Currency.Usd) =>
        cashier.CreateSaleAsync(new CreateSaleRequest("Till", [new(product, quantity)], Payment: new PaymentRequest(currency, CashBoxId: box)));

    private static SyncOperationDto Op<T>(string kind, DateTime at, int staffId, T payload) =>
        new(Guid.NewGuid(), kind, at, staffId, true, System.Text.Json.JsonSerializer.SerializeToElement(payload, GymJson.Options));

    private static async Task PushAsync(GymApiClient client, params SyncOperationDto[] operations)
    {
        var response = await client.PushSyncAsync(new SyncPushRequest("till-" + Guid.NewGuid().ToString("N")[..8], "Till 9", SyncScopeNames.Cafeteria, operations));
        Assert.All(response.Results, r => Assert.Equal(SyncOpStatus.Applied, r.Status));
    }

    // H1

    [Fact]
    public async Task A_shift_opened_by_its_first_sale_starts_from_the_opening_balance_the_manager_typed()
    {
        var admin = await fx.AdminAsync();
        await admin.SetExchangeRateAsync(new SetExchangeRateRequest(10_000m));
        var cashier = await fx.CashierAsync();
        var box = await NewBoxAsync(admin);
        var item = await admin.NewProductAsync(price: 10m, stock: 5);
        await admin.SetOpeningBalanceAsync(box, new SetOpeningBalanceRequest(Syp(500_000m)));
        Later();

        var sale = await SellAsync(cashier, item.Id, box, currency: Currency.Syp);
        Later();
        var closed = await cashier.CloseShiftAsync(sale.ShiftId!.Value, new CloseShiftRequest(Counted: Syp(600_000m)));

        Assert.Equal(Syp(600_000m), (await BoxAsync(admin, box)).Balance);
        Assert.Equal((Syp(500_000m), Syp(600_000m), CurrencyAmounts.Zero), (closed.Cash!.Opening, closed.Cash.Expected, closed.Cash.Difference));
    }

    [Fact]
    public async Task An_older_apps_opening_amount_does_not_replace_what_was_counted_before()
    {
        var admin = await fx.AdminAsync();
        var cashier = await fx.CashierAsync();
        var box = await NewBoxAsync(admin);
        var item = await admin.NewProductAsync(price: 100m, stock: 5);
        await CountOnceAsync(box, new CurrencyAmounts(500m));

        var shift = await cashier.OpenShiftAsync(new OpenShiftRequest("Till", 0m, CashBoxId: box));
        Later();
        await SellAsync(cashier, item.Id, box);
        Later();
        var closed = await cashier.CloseShiftAsync(shift.Id, new CloseShiftRequest(600m));

        Assert.Equal(600m, (await BoxAsync(admin, box)).Balance.Usd);
        Assert.Equal((600m, 0m), (closed.ExpectedCash, closed.CashDifference));
    }

    [Fact]
    public async Task Cash_taken_between_two_shifts_shows_as_a_difference_at_the_opening()
    {
        var admin = await fx.AdminAsync();
        var cashier = await fx.CashierAsync();
        var box = await NewBoxAsync(admin);
        var item = await admin.NewProductAsync(price: 5m, stock: 5);
        await CountOnceAsync(box, new CurrencyAmounts(11m));

        var shift = await cashier.OpenShiftAsync(new OpenShiftRequest("Till", Opening: new CurrencyAmounts(2m), CashBoxId: box));
        Assert.Equal(2m, (await BoxAsync(admin, box)).Balance.Usd);
        Later();
        await SellAsync(cashier, item.Id, box);
        Later();
        var closed = await cashier.CloseShiftAsync(shift.Id, new CloseShiftRequest(Counted: new CurrencyAmounts(7m)));

        Assert.Equal(7m, (await BoxAsync(admin, box)).Balance.Usd);
        Assert.Equal((2m, 7m, 0m), (closed.Cash!.Opening.Usd, closed.Cash.Expected.Usd, closed.Cash.Difference!.Usd));
        Assert.Equal(-9m, closed.Cash.OpeningDifference?.Usd);
        var statement = await admin.GetCashBoxStatementAsync(box, fx.Today, fx.Today);
        Assert.Equal(-9m, Assert.Single(statement.Movements, m => m.Type == CashMovementType.CountDifference).Amount);
    }

    // H2

    [Fact]
    public async Task Two_open_shifts_on_one_box_are_both_counted_against_the_box()
    {
        var admin = await fx.AdminAsync();
        var (a, b) = (await fx.CashierAsync(), await fx.CashierAsync());
        var box = await NewBoxAsync(admin);
        var item = await admin.NewProductAsync(price: 10m, stock: 50);

        var first = await a.OpenShiftAsync(new OpenShiftRequest("Till", Opening: new CurrencyAmounts(100m), CashBoxId: box));
        Later();
        await SellAsync(a, item.Id, box, 5);
        Later();
        var second = (await SellAsync(b, item.Id, box, 3)).ShiftId!.Value; // A forgot to close
        Later();
        var closedA = await a.CloseShiftAsync(first.Id, new CloseShiftRequest(Counted: new CurrencyAmounts(180m)));
        Later();
        var closedB = await b.CloseShiftAsync(second, new CloseShiftRequest(Counted: new CurrencyAmounts(180m)));

        Assert.Equal(180m, (await BoxAsync(admin, box)).Balance.Usd);
        Assert.Equal((180m, 180m), (closedA.Cash!.Expected.Usd, closedB.Cash!.Expected.Usd));
        Assert.Equal((0m, 0m), (closedA.Cash.Difference!.Usd, closedB.Cash.Difference!.Usd));
        Assert.DoesNotContain((await admin.GetCashBoxStatementAsync(box, fx.Today, fx.Today)).Movements, m => m.Type == CashMovementType.CountDifference);
    }

    [Fact]
    public async Task An_offline_sale_that_arrives_after_its_cashier_closed_opens_no_shift_and_keeps_the_counted_balance()
    {
        var admin = await fx.AdminAsync();
        var (cashier, staff) = await fx.StaffAsync(StaffRole.Cashier);
        var box = await NewBoxAsync(admin);
        var item = await admin.NewProductAsync(price: 10m, stock: 50);
        var shift = await cashier.OpenShiftAsync(new OpenShiftRequest("Till", Opening: new CurrencyAmounts(100m), CashBoxId: box));
        Later();
        var soldAt = fx.Time.GetUtcNow().UtcDateTime;
        Later();
        await cashier.CloseShiftAsync(shift.Id, new CloseShiftRequest(Counted: new CurrencyAmounts(110m))); // 10 more than the server knows of
        Later();

        await PushAsync(cashier, Op(SyncOpKinds.SaleCreate, soldAt, staff.Id,
            new SaleCreateOp(new CreateSaleRequest("Till 9", [new(item.Id, 1)], Payment: new PaymentRequest(CashBoxId: box)), "L-" + staff.Id)));

        Assert.Null(await cashier.GetCurrentShiftAsync());
        Assert.Single(await admin.GetShiftsAsync(fx.Today, fx.Today, staff.Id));
        var late = await admin.GetSaleAsync(Assert.Single(await admin.GetSalesAsync(fx.Today, fx.Today, staff.Id)).Id);
        Assert.Null(late.ShiftId);
        Assert.Equal(110m, (await BoxAsync(admin, box)).Balance.Usd);
        var movements = (await admin.GetCashBoxStatementAsync(box, fx.Today, fx.Today)).Movements;
        var sale = Assert.Single(movements, m => m.Type == CashMovementType.Sale);
        Assert.Equal((-10m, CashMovementType.CountDifference), (movements.Single(m => m.AdjustsId == sale.Id).Amount, movements.Single(m => m.AdjustsId == sale.Id).Type));
        Assert.Contains(await admin.GetAlertsAsync(), x => x.Kind == AlertKinds.CashAfterCount && x.StaffName == staff.FullName);
    }

    // H3

    [Fact]
    public async Task A_close_made_offline_is_compared_with_the_balance_at_its_own_time()
    {
        fx.Time.SetToday(new DateOnly(2027, 1, 10), 21);
        var admin = await fx.AdminAsync();
        var (cashier, staff) = await fx.StaffAsync(StaffRole.Cashier);
        var box = await NewBoxAsync(admin);
        await CountOnceAsync(box, Syp(1_000_000m));
        var shift = await cashier.OpenShiftAsync(new OpenShiftRequest("Till 9", Opening: Syp(1_000_000m), CashBoxId: box));
        fx.Time.SetToday(new DateOnly(2027, 1, 10), 22);
        var closedAt = fx.Time.GetUtcNow().UtcDateTime;
        Later(30);
        await admin.CreateCashTransferAsync(new CreateCashTransferRequest(box, AccountingIds.MainBox, Currency.Syp, 900_000m));
        Later(30);

        await PushAsync(cashier, Op(SyncOpKinds.ShiftClose, closedAt, staff.Id, new ShiftCloseOp(shift.Id, new CloseShiftRequest(Counted: Syp(1_000_000m)))));

        Assert.Equal(Syp(100_000m), (await BoxAsync(admin, box)).Balance);
        var summary = await admin.GetShiftSummaryAsync(shift.Id);
        Assert.Equal((Syp(1_000_000m), CurrencyAmounts.Zero), (summary.Cash!.Expected, summary.Cash.Difference));
    }

    [Fact]
    public async Task An_opening_made_offline_is_compared_with_the_balance_at_its_own_time()
    {
        fx.Time.SetToday(new DateOnly(2027, 1, 11), 21);
        var admin = await fx.AdminAsync();
        var (cashier, staff) = await fx.StaffAsync(StaffRole.Cashier);
        var box = await NewBoxAsync(admin);
        await CountOnceAsync(box, Syp(1_000_000m));
        fx.Time.SetToday(new DateOnly(2027, 1, 11), 22);
        var openedAt = fx.Time.GetUtcNow().UtcDateTime;
        Later(30);
        await admin.CreateCashTransferAsync(new CreateCashTransferRequest(box, AccountingIds.MainBox, Currency.Syp, 900_000m));
        Later(30);

        await PushAsync(cashier, Op(SyncOpKinds.ShiftOpen, openedAt, staff.Id, new OpenShiftRequest("Till 9", Opening: Syp(1_000_000m), CashBoxId: box)));

        Assert.Equal(Syp(100_000m), (await BoxAsync(admin, box)).Balance);
        var summary = await admin.GetShiftSummaryAsync((await cashier.GetCurrentShiftAsync())!.Id);
        Assert.Equal((Syp(1_000_000m), Syp(100_000m)), (summary.Cash!.Opening, summary.Cash.Expected));
    }

    // M1

    [Fact]
    public async Task A_cashier_uses_only_the_drawers_of_the_sections_and_sees_only_their_own_balance()
    {
        var admin = await fx.AdminAsync();
        var (cashier, staff) = await fx.StaffAsync(StaffRole.Cashier);
        var item = await admin.NewProductAsync(price: 10m, stock: 50);
        await admin.SetOpeningBalanceAsync(AccountingIds.MainBox, new SetOpeningBalanceRequest(new CurrencyAmounts(5_000m)));
        await admin.SetOpeningBalanceAsync(AccountingIds.BarBox, new SetOpeningBalanceRequest(new CurrencyAmounts(70m)));
        var bankBefore = (await BoxAsync(admin, AccountingIds.BankBox)).Balance;
        Later();

        foreach (var forbidden in new[] { AccountingIds.MainBox, AccountingIds.BankBox })
        {
            var refused = await Assert.ThrowsAsync<GymApiException>(() => cashier.OpenShiftAsync(new OpenShiftRequest("Till", Opening: CurrencyAmounts.Zero, CashBoxId: forbidden)));
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
            Assert.Equal(AccountingIds.CafeteriaBox, (await SellAsync(cashier, item.Id, forbidden)).CashBoxId); // the sale is never refused
        }

        await PushAsync(cashier, Op(SyncOpKinds.SaleCreate, fx.Time.GetUtcNow().UtcDateTime, staff.Id,
            new SaleCreateOp(new CreateSaleRequest("Till 9", [new(item.Id, 1)], Payment: new PaymentRequest(CashBoxId: AccountingIds.MainBox)), "M-" + staff.Id)));
        var sales = await admin.GetSalesAsync(fx.Today, fx.Today, staff.Id);
        Assert.Equal(3, sales.Count);
        foreach (var sale in sales)
        {
            Assert.Equal(AccountingIds.CafeteriaBox, (await admin.GetSaleAsync(sale.Id)).CashBoxId);
        }

        Assert.Contains(await admin.GetAlertsAsync(), a => a.Kind == AlertKinds.CashBoxReplaced && a.StaffName == staff.FullName);
        Assert.Equal((5_000m, bankBefore), ((await BoxAsync(admin, AccountingIds.MainBox)).Balance.Usd, (await BoxAsync(admin, AccountingIds.BankBox)).Balance));

        var bar = (await cashier.GetWorkplaceAsync(AccountingIds.BarSection)).CashBox;
        Assert.Equal((true, CurrencyAmounts.Zero, (CashBoxCountDto?)null), (bar.BalanceHidden, bar.Balance, bar.LastCount));
        var own = (await cashier.GetWorkplaceAsync()).CashBox;
        Assert.Equal((false, 30m), (own.BalanceHidden, own.Balance.Usd));
        Assert.Equal(70m, (await admin.GetWorkplaceAsync(AccountingIds.BarSection)).CashBox.Balance.Usd);
    }

    // M2

    [Fact]
    public async Task One_person_can_have_an_open_shift_on_two_boxes_and_each_sale_goes_to_its_tills_box()
    {
        var admin = await fx.AdminAsync();
        var cashier = await fx.CashierAsync();
        var (bar, cafeteria) = (await NewBoxAsync(admin, 2), await NewBoxAsync(admin, 3));
        var item = await admin.NewProductAsync(price: 10m, stock: 50);
        var first = await cashier.OpenShiftAsync(new OpenShiftRequest("Cafeteria", Opening: CurrencyAmounts.Zero, CashBoxId: cafeteria));
        Later();
        var second = await cashier.OpenShiftAsync(new OpenShiftRequest("Bar", Opening: CurrencyAmounts.Zero, CashBoxId: bar));
        Assert.NotEqual(first.Id, second.Id); // a shift of its own, not the open one of the other box
        Assert.Equal((cafeteria, bar), (first.CashBoxId, second.CashBoxId));
        Later();

        var atBar = await SellAsync(cashier, item.Id, bar, 2);
        var atCafeteria = await SellAsync(cashier, item.Id, cafeteria);

        Assert.Equal((second.Id, bar), (atBar.ShiftId, atBar.CashBoxId));
        Assert.Equal((first.Id, cafeteria), (atCafeteria.ShiftId, atCafeteria.CashBoxId));
        Assert.Equal((20m, 10m), ((await BoxAsync(admin, bar)).Balance.Usd, (await BoxAsync(admin, cafeteria)).Balance.Usd));
        Assert.Equal(second.Id, (await cashier.OpenShiftAsync(new OpenShiftRequest("Bar", CashBoxId: bar))).Id); // one per box: the open one comes back
    }

    // M7

    [Fact]
    public async Task Correcting_an_expense_or_an_opening_balance_leaves_one_amount_in_the_old_statement()
    {
        var admin = await fx.AdminAsync();
        var box = await NewBoxAsync(admin);
        var day = new DateOnly(2026, 8, 6);
        var category = (await admin.GetExpenseCategoriesAsync()).First(c => c.Code != ExpenseCategoryCodes.Salaries).Id;
        await admin.SetOpeningBalanceAsync(box, new SetOpeningBalanceRequest(new CurrencyAmounts(500m), day));
        await admin.SetOpeningBalanceAsync(box, new SetOpeningBalanceRequest(new CurrencyAmounts(600m), day));
        Assert.Equal(600m, (await admin.GetCashBoxStatementAsync(box, day, day)).Closing.Usd);

        var expense = await admin.CreateExpenseAsync(new SaveExpenseRequest(category, day, 40m, "Paint", CashBoxId: box));
        await admin.UpdateExpenseAsync(expense.Id, new SaveExpenseRequest(category, day, 45m, "Paint", CashBoxId: box));
        Assert.Equal(555m, (await admin.GetCashBoxStatementAsync(box, day, day)).Closing.Usd);
        Assert.Equal(555m, (await BoxAsync(admin, box)).Balance.Usd);
    }
}
