using Gym.Client;

namespace Gym.IntegrationTests.Api;

/// <summary>The figures of an independent review of A1: bills with their returns, kept rates, counts of goods, payroll debts, reports.</summary>
public sealed class AccountingReviewTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    private const int Main = 1;
    private const int Cafeteria = 3;

    private static async Task<string?> CodeAsync(Func<Task> call) => (await Assert.ThrowsAsync<GymApiException>(call)).Code;

    private static async Task<ProductDto> ItemAsync(GymApiClient client, decimal price = 2m, ProductUnit unit = ProductUnit.Piece) =>
        await client.CreateProductAsync(new SaveProductRequest(
            "Item " + Guid.NewGuid().ToString("N")[..6], "صنف", (await client.GetCategoriesAsync())[0].Id, price, Unit: unit));

    private static Task<SupplierDto> SupplierAsync(GymApiClient admin) => admin.CreateSupplierAsync(new SaveSupplierRequest("Supplier " + Guid.NewGuid().ToString("N")[..6]));

    private static async Task<decimal> OwedAsync(GymApiClient admin, int supplier) => (await admin.GetSuppliersAsync()).Single(s => s.Id == supplier).Balance.Usd;

    private static async Task<int> BoxAsync(GymApiClient admin) =>
        (await admin.CreateCashBoxAsync(new SaveCashBoxRequest("Box " + Guid.NewGuid().ToString("N")[..6], "صندوق"))).Id;

    private static async Task<decimal> UsdAsync(GymApiClient admin, int box) => (await admin.GetCashBoxesAsync()).Single(b => b.Id == box).Balance.Usd;

    // H4

    [Fact]
    public async Task Cancelling_a_bill_also_cancels_its_returns()
    {
        fx.Time.SetToday(new DateOnly(2027, 2, 3));
        var admin = await fx.AdminAsync();
        var item = await ItemAsync(admin);
        var supplier = await SupplierAsync(admin);
        var bill = (await admin.CreatePurchaseBillAsync(new CreatePurchaseBillRequest(supplier.Id, Currency.Usd, Main, [new(item.Id, 10m, 100m)]))).Item;
        var back = (await admin.CreatePurchaseReturnAsync(new CreatePurchaseReturnRequest(supplier.Id, Currency.Usd, Main, [new(item.Id, 4m, 100m)], bill.Id))).Item;

        await admin.CancelPurchaseAsync(bill.Id, new CancelRequest("Wrong supplier"));

        Assert.Equal(0m, (await admin.GetWarehouseStockAsync()).Rows.SingleOrDefault(r => r.ProductId == item.Id)?.Total ?? 0m);
        Assert.Equal(0m, await OwedAsync(admin, supplier.Id));
        Assert.Equal(0m, (await admin.GetPurchasesReportAsync(fx.Today, fx.Today)).Total);
        Assert.Equal("Wrong supplier", (await admin.GetPurchaseAsync(back.Id)).Summary.Cancelled?.Reason);
        Assert.Equal("purchase_cancelled", await CodeAsync(() => admin.CreatePurchaseReturnAsync(
            new CreatePurchaseReturnRequest(supplier.Id, Currency.Usd, Main, [new(item.Id, 1m, 100m)], bill.Id))));
    }

    // H5

    [Fact]
    public async Task An_expense_keeps_the_value_of_its_own_day_when_the_rate_changes_later()
    {
        var admin = await fx.AdminAsync();
        var day = new DateOnly(2027, 2, 10);
        fx.Time.SetToday(day);
        await admin.SetExchangeRateAsync(new SetExchangeRateRequest(13_000m));
        var category = (await admin.GetExpenseCategoriesAsync()).First(c => c.Code != ExpenseCategoryCodes.Salaries).Id;
        var expense = await admin.CreateExpenseAsync(new SaveExpenseRequest(category, day, 1_300_000m, "Paint", SectionId: 2, Currency: Currency.Syp));
        Assert.Equal(13_000m, expense.ExchangeRate);
        Assert.Equal(100m, (await admin.GetProfitReportAsync(day, day)).Expenses);

        fx.Time.SetToday(day.AddDays(3));
        await admin.SetExchangeRateAsync(new SetExchangeRateRequest(26_000m));
        await admin.CreateVoucherAsync(new CreateVoucherRequest( // typed later, still of that day
            VoucherPurpose.Expense, await BoxAsync(admin), Currency.Syp, 2_600_000m, day, Reason: "Lamps", ExpenseCategoryId: category, SectionId: 1));

        var profit = await admin.GetProfitReportAsync(day, day);
        Assert.Equal((300m, -300m), (profit.Expenses, profit.Profit));
        var sections = await admin.GetSectionProfitAsync(day, day);
        Assert.Equal((200m, 100m), (sections.Sections.Single(s => s.SectionId == 1).Expenses, sections.Sections.Single(s => s.SectionId == 2).Expenses));
    }

    // H6

    [Fact]
    public async Task A_stock_count_is_compared_with_the_stock_at_the_moment_of_counting()
    {
        fx.Time.SetToday(new DateOnly(2027, 2, 15));
        var admin = await fx.AdminAsync();
        var item = await admin.NewProductAsync(price: 2m, stock: 10);
        var count = await admin.StartStockCountAsync(new StartStockCountRequest(WarehouseId: Cafeteria));
        fx.Time.Advance(TimeSpan.FromMinutes(5));
        await admin.CreateSaleAsync(new CreateSaleRequest("Till", [new(item.Id, 2)]));
        fx.Time.Advance(TimeSpan.FromMinutes(5));

        count = await admin.SetCountedQuantityAsync(count.Id, item.Id, new SetCountedQuantityRequest(8m));
        Assert.Equal((8m, 0m), (count.Lines.Single(l => l.ProductId == item.Id).SystemQuantity, count.Lines.Single(l => l.ProductId == item.Id).Difference));
        await admin.ApplyStockCountAsync(count.Id, new ApplyStockCountRequest());

        Assert.Equal(8m, (await admin.GetProductAsync(item.Id)).Stock);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_offline_sale_made_before_the_count_is_not_taken_from_the_counted_stock(bool afterApply)
    {
        fx.Time.SetToday(new DateOnly(2027, 2, 16), afterApply ? 12 : 9);
        var admin = await fx.AdminAsync();
        var (cashier, staff) = await fx.StaffAsync(StaffRole.Cashier);
        var item = await admin.NewProductAsync(price: 2m, stock: 10);
        var count = await admin.StartStockCountAsync(new StartStockCountRequest(WarehouseId: Cafeteria));
        fx.Time.Advance(TimeSpan.FromMinutes(5));
        var sale = new SyncOperationDto(
            Guid.NewGuid(), SyncOpKinds.SaleCreate, fx.Time.GetUtcNow().UtcDateTime, staff.Id, true,
            System.Text.Json.JsonSerializer.SerializeToElement(new SaleCreateOp(new CreateSaleRequest("Till 9", [new(item.Id, 2)]), "C-" + staff.Id), GymJson.Options));
        fx.Time.Advance(TimeSpan.FromMinutes(5));
        await admin.SetCountedQuantityAsync(count.Id, item.Id, new SetCountedQuantityRequest(8m)); // the two sold are already gone
        fx.Time.Advance(TimeSpan.FromMinutes(5));

        async Task SyncAsync() =>
            Assert.Equal(SyncOpStatus.Applied, Assert.Single((await cashier.PushSyncAsync(new SyncPushRequest("till-c" + staff.Id, "Till 9", SyncScopeNames.Cafeteria, [sale]))).Results).Status);
        if (!afterApply)
        {
            await SyncAsync();
        }

        await admin.ApplyStockCountAsync(count.Id, new ApplyStockCountRequest());
        if (afterApply)
        {
            fx.Time.Advance(TimeSpan.FromMinutes(5));
            await SyncAsync();
        }

        Assert.Equal(8m, (await admin.GetProductAsync(item.Id)).Stock);
        Assert.Equal((8m, 0m), (await admin.GetStockCountAsync(count.Id)).Lines.Where(l => l.ProductId == item.Id).Select(l => (l.SystemQuantity, l.Difference ?? 0m)).Single());
    }

    // M4

    [Fact]
    public async Task The_payroll_takes_no_more_debt_than_the_net_and_pays_nobody_below_zero()
    {
        fx.Time.SetToday(new DateOnly(2026, 9, 20));
        var admin = await fx.AdminAsync();
        var (_, staff) = await fx.StaffAsync(StaffRole.Reception);
        var (_, other) = await fx.StaffAsync(StaffRole.Reception);
        var box = await BoxAsync(admin);

        PayrollLineDto Of(PayrollDto p, StaffDto who) => p.Lines.Single(l => l.StaffId == who.Id);
        var draft = await admin.GetPayrollAsync(2026, 9);
        await admin.CreatePayAdjustmentAsync(new SavePayAdjustmentRequest(staff.Id, 2026, 9, PayAdjustmentKind.Bonus, 100m - Of(draft, staff).Net, "Net of 100"));
        await admin.CreatePayAdjustmentAsync(new SavePayAdjustmentRequest(other.Id, 2026, 9, PayAdjustmentKind.Bonus, 50m - Of(draft, other).Net, "Net of 50"));
        await admin.CreateVoucherAsync(new CreateVoucherRequest(VoucherPurpose.StaffAdvance, box, Currency.Usd, 300m, StaffId: staff.Id));

        draft = await admin.SetPayrollDebtAsync(2026, 9, staff.Id, new SetPayrollDebtRequest(300m));
        Assert.Equal((100m, 100m, 0m), (Of(draft, staff).Net, Of(draft, staff).DebtDeduction, Of(draft, staff).ToPay));
        var paid = await admin.PayPayrollAsync(2026, 9, new PayPayrollRequest(CashBoxId: box));

        Assert.Equal(200m, (await admin.GetDebtorsAsync()).Single(d => d.StaffId == staff.Id).Balance.Usd);
        Assert.Equal(paid.Lines.Sum(l => Math.Max(0m, l.ToPay)), paid.TotalToPay);
        Assert.Equal(-300m - paid.TotalToPay, await UsdAsync(admin, box));
    }

    // M5

    [Fact]
    public async Task A_full_return_of_a_discounted_bill_leaves_nothing_owed_and_more_than_bought_warns()
    {
        fx.Time.SetToday(new DateOnly(2027, 2, 20));
        var admin = await fx.AdminAsync();
        var item = await ItemAsync(admin);
        var supplier = await SupplierAsync(admin);
        var bill = (await admin.CreatePurchaseBillAsync(new CreatePurchaseBillRequest(supplier.Id, Currency.Usd, Main, [new(item.Id, 10m, 100m)], Discount: 100m))).Item;
        Assert.Equal(900m, bill.Total);

        var first = await admin.CreatePurchaseReturnAsync(new CreatePurchaseReturnRequest(supplier.Id, Currency.Usd, Main, [new(item.Id, 3m, 100m)], bill.Id));
        var rest = await admin.CreatePurchaseReturnAsync(new CreatePurchaseReturnRequest(supplier.Id, Currency.Usd, Main, [new(item.Id, 7m, 100m)], bill.Id));
        Assert.Equal((270m, 630m), (first.Item.Total, rest.Item.Total));
        Assert.Empty(rest.Warnings);
        Assert.Equal(0m, await OwedAsync(admin, supplier.Id));

        var tooMany = await admin.CreatePurchaseReturnAsync(new CreatePurchaseReturnRequest(supplier.Id, Currency.Usd, Main, [new(item.Id, 2m, 100m)], bill.Id));
        Assert.Contains(tooMany.Warnings, w => w is { Kind: AccountingWarningKind.ReturnAboveBought, Value: 2m }); // saved, with a warning
    }

    // M6

    [Fact]
    public async Task The_sales_report_does_not_count_a_sale_on_account_as_money_taken()
    {
        fx.Time.SetToday(new DateOnly(2027, 2, 22));
        var admin = await fx.AdminAsync();
        var cashier = await fx.CashierAsync();
        var item = await admin.NewProductAsync(price: 6m, stock: 10);
        await cashier.CreateSaleAsync(new CreateSaleRequest("Till", [new(item.Id, 1)]));
        await cashier.CreateSaleAsync(new CreateSaleRequest("Till", [new(item.Id, 2)], OnAccount: new OnAccountRequest(PersonName: "Visitor " + item.Id)));

        var report = await admin.GetSalesReportAsync(fx.Today, fx.Today);

        Assert.Equal((18m, 6m, 1, 12m), (report.Total, report.Paid!.Usd, report.Paid.UsdCount, report.OnAccountTotal));
    }

    // M8

    [Fact]
    public async Task The_value_of_stock_in_grams_is_converted_once_for_the_whole_quantity()
    {
        fx.Time.SetToday(new DateOnly(2027, 2, 24));
        var admin = await fx.AdminAsync();
        await admin.SetExchangeRateAsync(new SetExchangeRateRequest(13_000m));
        var powder = await ItemAsync(admin, unit: ProductUnit.Gram);
        var supplier = await SupplierAsync(admin);
        await admin.CreatePurchaseBillAsync(new CreatePurchaseBillRequest(supplier.Id, Currency.Syp, Main, [new(powder.Id, 10_000m, 80m)]));

        Assert.Equal(61.54m, (await admin.GetWarehouseStockAsync()).Rows.Single(r => r.ProductId == powder.Id).Value);
    }
}
