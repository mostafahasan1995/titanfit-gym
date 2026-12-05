using System.Net;
using Gym.Client;
using Gym.IntegrationTests.Api;
using Xunit.Abstractions;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// H2 dynamic lists on real stations: the payment methods and custom fields come to the PCs; a member's custom fields are
/// set and changed offline on a Reception PC (they ride the member's create and edit) and the payments made offline keep
/// their method; a Cafeteria PC sells by card offline. After the sync every PC holds the server's rows.
/// </summary>
public sealed class ListSyncTests(ApiFactory fx, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_reception_pc_sets_member_fields_and_payment_methods_offline_and_matches_the_server()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(3));
        var admin = await fx.AdminAsync();
        var (_, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        var blood = await admin.CreateCustomFieldAsync(new SaveCustomFieldRequest(
            CustomFieldEntity.Member, "Blood type", "زمرة الدم", CustomFieldKind.Choice, [new("a", "A+", "A+"), new("o", "O+", "O+")]));
        var weight = await admin.CreateCustomFieldAsync(new SaveCustomFieldRequest(CustomFieldEntity.Member, "Weight", "الوزن", CustomFieldKind.Number, SortOrder: 2));
        await admin.CreateCustomFieldAsync(new SaveCustomFieldRequest(CustomFieldEntity.Staff, "Bank", "البنك", CustomFieldKind.Text));
        var card = (await admin.GetPaymentMethodsAsync()).Single(m => m.Code == PaymentMethodCodes.Card);
        var known = await admin.NewMemberAsync();
        var planId = await admin.PlanIdAsync(1);

        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception L");
        try
        {
            await station.LoginAsync(receptionist.Username!, ApiFactory.StaffPassword);
            Assert.Equal(2, (await station.Api.GetCustomFieldsAsync(CustomFieldEntity.Member)).Count);
            Assert.Equal(PaymentMethodCodes.All, (await station.Api.GetPaymentMethodsAsync()).Select(m => m.Code!));
            station.Offline = true;

            var created = await station.Api.CreateMemberAsync(new CreateMemberRequest(
                "Offline", "Fields", NationalNo: TestData.NationalNo(), PlanId: planId, Payment: new PaymentRequest(PaymentMethodId: card.Id),
                Fields: [new(blood.Id, "o"), new(weight.Id, "80,5")]));
            Assert.Equal([new CustomFieldValueDto(blood.Id, "o"), new CustomFieldValueDto(weight.Id, "80.5")], created.Fields);
            var edited = await station.Api.UpdateMemberAsync(known.Id, new UpdateMemberRequest(
                known.FirstName, known.LastName, known.FatherName, NationalNo: known.NationalNo, Phone: known.Phone, Fields: [new(blood.Id, "a")]));
            Assert.Equal("a", Assert.Single(edited.Fields!).Value);
            var renewal = await station.Api.RenewMemberAsync(known.Id, planId, new PaymentRequest(PaymentMethodId: card.Id));
            Assert.Equal(card.Id, renewal.PaymentMethodId);
            var wrong = await Assert.ThrowsAsync<GymApiException>(() => station.Api.UpdateMemberAsync(known.Id, new UpdateMemberRequest(
                known.FirstName, known.LastName, Fields: [new(blood.Id, "B-")])));
            Assert.Equal((HttpStatusCode.BadRequest, "invalid_field_value"), (wrong.StatusCode, wrong.Code));
            Assert.Equal(3, station.Api.Sync.PendingCount);

            station.Offline = false;
            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.Equal(0, station.Api.Sync.PendingCount);
            Assert.Empty(station.Api.Sync.Attention);

            Assert.Equal([new CustomFieldValueDto(blood.Id, "o"), new CustomFieldValueDto(weight.Id, "80.5")], (await admin.GetMemberAsync(created.Id)).Fields);
            Assert.Equal(card.Id, Assert.Single(await admin.GetMemberSubscriptionsAsync(created.Id)).PaymentMethodId);
            Assert.Equal("a", Assert.Single((await admin.GetMemberAsync(known.Id)).Fields!).Value);
            Assert.Equal([card.Id, (int?)null], (await admin.GetMemberSubscriptionsAsync(known.Id)).Select(s => s.PaymentMethodId));
            var change = (await admin.GetMemberChangesAsync(known.Id)).Single(c => c.Values.Fields is not null);
            Assert.Equal(("Reception L", "a"), (change.Station, Assert.Single(change.Values.Fields!).Value));

            var compared = await Compare.AssertSameAsync(fx, station);
            var server = await Compare.ServerAsync(fx, ModelScope.Reception);
            foreach (var table in new[] { "member_field_values", "custom_field_definitions", "payment_methods" })
            {
                Assert.NotEmpty(server.Single(t => t.Table == table).Rows);
            }

            Assert.Equal(3, server.Single(t => t.Table == "custom_field_definitions").Rows.Count); // the staff field too (definitions only)
            output.WriteLine($"Offline: a new member with 2 fields paid by card, an edit of a field, a renewal by card; {compared} reception rows identical.");
        }
        finally
        {
            station.Offline = false;
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    [Fact]
    public async Task A_cafeteria_pc_sells_by_card_offline_and_the_server_keeps_the_method()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(4));
        var admin = await fx.AdminAsync();
        var (_, cashier) = await fx.StaffAsync(StaffRole.Cashier);
        var card = (await admin.GetPaymentMethodsAsync()).Single(m => m.Code == PaymentMethodCodes.Card);
        var product = await admin.NewProductAsync(price: 3m, stock: 10);

        var station = await StationHarness.OpenAsync(fx, ModelScope.Cafeteria, "Cafeteria L");
        try
        {
            await station.LoginAsync(cashier.Username!, ApiFactory.StaffPassword);
            Assert.Contains(await station.Api.GetPaymentMethodsAsync(), m => m.Id == card.Id);
            station.Offline = true;
            var receipt = await station.Api.CreateSaleAsync(new CreateSaleRequest("Cafeteria L", [new(product.Id, 2)], 10m, new PaymentRequest(PaymentMethodId: card.Id)));
            Assert.Equal(card.Id, receipt.PaymentMethodId);

            station.Offline = false;
            Assert.True(await station.Api.Sync.SyncNowAsync());
            var sale = Assert.Single(await admin.GetSalesAsync(fx.Today, fx.Today, cashier.Id));
            Assert.Equal(card.Id, sale.PaymentMethodId);
            Assert.Equal(card.Id, (await admin.GetSaleAsync(sale.Id)).PaymentMethodId);
            var compared = await Compare.AssertSameAsync(fx, station);
            output.WriteLine($"An offline sale by card arrived with its method; {compared} cafeteria rows identical.");
        }
        finally
        {
            station.Offline = false;
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }
}
