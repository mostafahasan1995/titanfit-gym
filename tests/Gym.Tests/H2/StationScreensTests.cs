using System.Net;
using System.Windows;
using Gym.Cafeteria;
using Gym.Cafeteria.Inventory;
using Gym.Cafeteria.Receipts;
using Gym.Cafeteria.Sales;
using Gym.Client.Discovery;
using Gym.Contracts;
using Gym.Domain;
using Gym.Reception;
using Gym.Reception.Logic;
using Gym.Reception.Views;
using Gym.Tests.Cafeteria;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;
using Gym.UI.Station;

namespace Gym.Tests.H2;

/// <summary>
/// H2 / H3 stage 2, the station screens' logic (docs/PLAN.md "Dynamic staff, lists and network (H2)" and "Documents and
/// contracts (H3)"): the server picker, the sync chip, the deleted member's card, the custom fields, the terms status, the
/// payment methods, the stock count keypad and sheet, the shift closed offline, the signature image.
/// </summary>
public sealed class StationScreensTests
{
    private static readonly DateTime Noon = new(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid GymServer = new("6f1c2a9e-4b7d-4e21-9a35-0c8d5b7e1f42");
    private static readonly Guid TestServer = new("0b9d3e71-2c5a-4f8e-8d14-7a6e2c9f3b05");

    // Server picker

    [Fact]
    public void The_picker_lists_each_server_once_with_all_its_addresses_and_the_one_in_use_first()
    {
        var found = new[]
        {
            Server(TestServer, "OFFICE-LAPTOP", "Titan Fit · test", "192.168.1.23"),
            Server(GymServer, "TITANFIT-SERVER", "Titan Fit", "192.168.1.10"),
            Server(GymServer, "TITANFIT-SERVER", "Titan Fit", "10.0.0.4"),
        };

        var choices = ServerChoices.From(found, GymServer, new Uri("http://10.0.0.4:5080/"));

        Assert.Equal(2, choices.Count);
        var gym = choices[0];
        Assert.Equal(GymServer, gym.ServerId);
        Assert.True(gym.IsCurrent);
        Assert.Equal("TITANFIT-SERVER", gym.Machine);
        Assert.Equal("0.7.0", gym.Version);
        Assert.Equal(new Uri("http://10.0.0.4:5080/"), gym.Url);
        Assert.Equal("10.0.0.4:5080 · 192.168.1.10:5080", gym.AddressText);
        Assert.False(choices[1].IsCurrent);
    }

    [Fact]
    public void Without_a_known_id_the_server_at_the_saved_address_is_the_current_one()
    {
        var found = new[] { Server(GymServer, "TITANFIT-SERVER", "Titan Fit", "192.168.1.10"), Server(TestServer, "OFFICE-LAPTOP", "Office", "192.168.1.23") };

        var choices = ServerChoices.From(found, null, new Uri("http://192.168.1.23:5080/"));

        Assert.Equal(TestServer, choices[0].ServerId);
        Assert.True(choices[0].IsCurrent);
        Assert.False(choices[1].IsCurrent);
    }

    [Fact]
    public void Choosing_a_server_saves_its_address_and_id()
    {
        var choice = ServerChoices.From([Server(GymServer, "TITANFIT-SERVER", "Titan Fit", "192.168.1.10")], null, null)[0];

        var settings = ServerChoices.Apply(new StationSettings { ServerUrl = "http://old-pc:5080", StationName = "Reception 2" }, choice);

        Assert.Equal("http://192.168.1.10:5080", settings.ServerUrl);
        Assert.Equal(GymServer, settings.ServerId);
        Assert.Equal("Reception 2", settings.StationName);
    }

    [Fact]
    public void The_picker_status_says_how_many_servers_answered()
    {
        Assert.Equal("No server found", ServerChoices.Status(0, AppLanguage.English));
        Assert.Equal("1 server found", ServerChoices.Status(1, AppLanguage.English));
        Assert.Equal("Servers found: 3", ServerChoices.Status(3, AppLanguage.English));
        Assert.Contains("3", ServerChoices.Status(3, AppLanguage.Arabic), StringComparison.Ordinal);
    }

    [Fact]
    public void The_sample_network_has_the_gyms_server_and_a_test_laptop()
    {
        var choices = ServerChoices.From(SampleNetwork.Default, null, null);

        Assert.Equal(2, choices.Count);
        Assert.Contains(choices, c => c.Machine == "TITANFIT-SERVER" && c.AddressText == "192.168.1.10:5080");
    }

    // Sync chip

    [Fact]
    public void The_chip_says_reconnecting_right_after_the_server_stopped_answering_then_offline()
    {
        var now = DateTime.UtcNow;
        Assert.Equal(SyncChipState.Reconnecting, SyncChip.StateOf(false, false, 2, now.AddSeconds(-40), now, false));
        Assert.Equal(SyncChipState.Offline, SyncChip.StateOf(false, false, 2, now.AddMinutes(-25), now, false));
        Assert.Equal(SyncChipState.Offline, SyncChip.StateOf(false, false, 0, null, now, false));
        Assert.Equal(SyncChipState.Sending, SyncChip.StateOf(true, false, 3, now, now, false));
        Assert.Equal(SyncChipState.JustSynced, SyncChip.StateOf(true, false, 0, now, now, true));
        Assert.Equal(SyncChipState.Online, SyncChip.StateOf(true, false, 0, now, now, false));
    }

    [Fact]
    public void The_chip_shows_the_waiting_changes_and_the_last_sync_on_a_second_line()
    {
        var last = DateTime.UtcNow.AddMinutes(-2);

        var offline = SyncChip.For(SyncChipState.Offline, 3, last, last, AppLanguage.English);
        var reconnecting = SyncChip.For(SyncChipState.Reconnecting, 2, last, last, AppLanguage.English);
        var sending = SyncChip.For(SyncChipState.Sending, 3, last, last.AddMinutes(1), AppLanguage.English);
        var online = SyncChip.For(SyncChipState.Online, 0, last, null, AppLanguage.English);
        var never = SyncChip.For(SyncChipState.Offline, 0, null, null, AppLanguage.English);

        Assert.Equal("Offline · 3 waiting", offline.Text);
        Assert.Equal("Last sync " + SyncChip.When(last, AppLanguage.English), offline.SubText);
        Assert.Equal("Reconnecting · 2 waiting", reconnecting.Text);
        Assert.Equal("Sending · 3 waiting", sending.Text);
        Assert.StartsWith("Waiting since ", sending.SubText, StringComparison.Ordinal);
        Assert.Equal("Online", online.Text);
        Assert.StartsWith("Synced ", online.SubText, StringComparison.Ordinal);
        Assert.Equal("Not synced yet", never.SubText);
        Assert.Equal("جارٍ إعادة الاتصال…", SyncChip.For(SyncChipState.Reconnecting, 0, last, null, AppLanguage.Arabic).Text);
    }

    // The deleted member at check-in (H2)

    [Fact]
    public void A_deleted_member_gets_the_red_deleted_card_without_renew()
    {
        var card = CheckInCard.For(Deleted(), "13:00", AppLanguage.English);
        var arabic = CheckInCard.For(Deleted(), "13:00", AppLanguage.Arabic);

        Assert.Equal(CardTone.Bad, card.Tone);
        Assert.True(card.IsDeleted);
        Assert.False(card.ShowRenew);
        Assert.Equal("Member deleted", card.Headline);
        Assert.Equal("Deleted", card.StatusText);
        Assert.Equal("—", card.DaysNumber);
        Assert.Equal("عضو محذوف", arabic.Headline);
        Assert.Equal("Deleted", CheckInCard.ShortLabel(Deleted()).En);
        Assert.Equal(CardTone.Bad, CheckInCard.ToneOf(Deleted()));
    }

    [Fact]
    public void The_deleted_line_says_when_by_whom_and_the_note()
    {
        Assert.Equal(
            "Deleted on 27 Nov 2026 by Sara Mansour · duplicate",
            CheckInCard.DeletedText(new DeletedInfoDto(Noon, 2, "Sara Mansour", "duplicate"), AppLanguage.English));
        Assert.Equal("Deleted on 27 Nov 2026 by Sara Mansour", CheckInCard.DeletedText(new DeletedInfoDto(Noon, 2, "Sara Mansour", null), AppLanguage.English));
        Assert.Equal("Deleted on 27 Nov 2026", CheckInCard.DeletedText(new DeletedInfoDto(Noon, null, null, null), AppLanguage.English));
        Assert.Equal("", CheckInCard.DeletedText(null, AppLanguage.English));
        Assert.Contains("تشرين الثاني", CheckInCard.DeletedText(new DeletedInfoDto(Noon, 2, "سارة منصور", "سجل مكرر"), AppLanguage.Arabic), StringComparison.Ordinal);
    }

    // Custom fields (H2)

    [Fact]
    public void Custom_fields_show_their_values_in_words_and_check_what_is_typed()
    {
        var blood = Field(1, CustomFieldKind.Choice, "Blood type", "زمرة الدم", [new CustomFieldOptionDto("O+", "O positive", "O موجب")]);
        var weight = Field(2, CustomFieldKind.Number, "Weight", "الوزن");
        var check = Field(3, CustomFieldKind.Date, "Medical check", "الفحص الطبي");
        var note = Field(4, CustomFieldKind.Text, "Emergency", "طوارئ");

        Assert.Equal("O positive", MemberFields.Display(blood, "O+", AppLanguage.English));
        Assert.Equal("O موجب", MemberFields.Display(blood, "O+", AppLanguage.Arabic));
        Assert.Equal("3 Dec 2026", MemberFields.Display(check, "2026-12-03", AppLanguage.English));
        Assert.Null(MemberFields.Display(weight, " ", AppLanguage.English));
        Assert.Equal("03/12/2026", MemberFields.ForInput(check, "2026-12-03"));

        var typedWeight = MemberFields.Read(weight, "78,5", AppLanguage.English);
        var typedDay = MemberFields.Read(check, "3/12/2026", AppLanguage.English);
        var blank = MemberFields.Read(note, "  ", AppLanguage.English);
        Assert.Equal("78.5", typedWeight.Value);
        Assert.Null(typedWeight.Error);
        Assert.Equal("2026-12-03", typedDay.Value);
        Assert.Null(typedDay.Error);
        Assert.Null(blank.Value);
        Assert.Null(blank.Error);
        Assert.Equal("Type a number.", MemberFields.Read(weight, "heavy", AppLanguage.English).Error);
        Assert.Equal("Type a day as day/month/year.", MemberFields.Read(check, "soon", AppLanguage.English).Error);
        Assert.Equal("Choose one of the options.", MemberFields.Read(blood, "Z", AppLanguage.English).Error);
        Assert.Equal("زمرة الدم", MemberFields.Label(blood, AppLanguage.Arabic));
    }

    [Fact]
    public void Only_the_active_member_fields_are_shown_in_the_managers_order()
    {
        var fields = new[]
        {
            Field(5, CustomFieldKind.Text, "Second", "الثاني") with { SortOrder = 2 },
            Field(6, CustomFieldKind.Text, "Off", "معطل") with { IsActive = false },
            Field(7, CustomFieldKind.Text, "Staff only", "للموظفين") with { Entity = CustomFieldEntity.Staff },
            Field(8, CustomFieldKind.Text, "First", "الأول") with { SortOrder = 1 },
        };

        Assert.Equal(new[] { 8, 5 }, MemberFields.Active(fields).Select(f => f.Id).ToArray());
        var facts = MemberFields.Facts(fields, [new CustomFieldValueDto(8, "yes")], AppLanguage.English);
        Assert.Equal(2, facts.Count);
        Assert.Equal("First", facts[0].Label);
        Assert.Equal("yes", facts[0].Value);
        Assert.Equal("Second", facts[1].Label);
        Assert.Equal("—", facts[1].Value);
    }

    // Membership terms (H3)

    [Fact]
    public void The_terms_status_says_accepted_older_or_not_yet()
    {
        var current = Status(currentVersion: 3, acceptedVersion: 3);
        var older = Status(currentVersion: 3, acceptedVersion: 2);
        var never = Status(currentVersion: 3, acceptedVersion: null);

        Assert.Equal("Terms accepted · version 3 on 27 Nov 2026", TermsStatus.Line(current, AppLanguage.English));
        Assert.Equal("Accepted version 2 on 27 Nov 2026 · the terms are now version 3", TermsStatus.Line(older, AppLanguage.English));
        Assert.Equal("Terms not accepted yet", TermsStatus.Line(never, AppLanguage.English));
        Assert.Equal(PillTone.Good, TermsStatus.Tone(current));
        Assert.Equal(PillTone.Warning, TermsStatus.Tone(older));
        Assert.Equal(PillTone.Neutral, TermsStatus.Tone(never));
        Assert.False(TermsStatus.AskAtRenewal(current));
        Assert.True(TermsStatus.AskAtRenewal(older));
        Assert.True(TermsStatus.AskAtRenewal(never));
        Assert.False(TermsStatus.AskAtRenewal(null));
        Assert.Same(older, TermsStatus.Terms([Status(1, null) with { Code = DocumentCodes.PrivacyPolicy }, older]));
    }

    // Payment methods (H2)

    [Fact]
    public void Cash_comes_first_and_is_sent_as_no_method()
    {
        var all = new[]
        {
            new PaymentMethodDto(3, PaymentMethodCodes.Transfer, "Transfer", "تحويل", 3, true),
            new PaymentMethodDto(1, PaymentMethodCodes.Cash, "Cash", "نقدًا", 5, true),
            new PaymentMethodDto(2, PaymentMethodCodes.Card, "Card", "بطاقة", 2, true),
            new PaymentMethodDto(4, null, "Old voucher", "قسيمة قديمة", 1, false),
        };

        var offered = PaymentMethods.Offered(all);

        Assert.Equal(new[] { 1, 2, 3 }, offered.Select(m => m.Id).ToArray());
        Assert.Null(PaymentMethods.IdToSend(offered[0]));
        Assert.Equal(2, PaymentMethods.IdToSend(offered[1]));
        Assert.Null(PaymentMethods.IdToSend(null));
        Assert.Equal("بطاقة", PaymentMethods.Name(offered[1], AppLanguage.Arabic));
        Assert.Equal("Cash", PaymentMethods.NameOf(null, all, AppLanguage.English));
        Assert.Equal("Old voucher", PaymentMethods.NameOf(4, all, AppLanguage.English));
    }

    // The Cafeteria sidebar by permissions (H2)

    [Fact]
    public void The_cafeteria_pages_follow_the_cafeteria_permissions()
    {
        var cashier = new AccessDto(false, [PermissionNames.AppCafeteria, PermissionNames.CafeteriaSell, PermissionNames.CafeteriaStock]);

        Assert.True(CafeteriaPermissions.CanOpen("cashier", cashier));
        Assert.True(CafeteriaPermissions.CanOpen("receipts", cashier));
        Assert.True(CafeteriaPermissions.CanOpen("stock", cashier));
        Assert.False(CafeteriaPermissions.CanOpen("stock-count", cashier));
        Assert.True(CafeteriaPermissions.CanOpen("stock-count", AccessDto.Administrator));
        Assert.True(CafeteriaPermissions.CanOpen("controls", AccessDto.None));
        Assert.Equal(PermissionNames.CafeteriaStockCount, CafeteriaPermissions.ForPage("stock-count"));
    }

    // Stock count (H2)

    [Fact]
    public void The_keypad_takes_digits_back_and_clear_without_a_leading_zero()
    {
        var entry = new KeypadEntry();
        Assert.Null(entry.Value);
        entry.Digit(0);
        entry.Digit(1);
        entry.Digit(2);
        Assert.Equal("12", entry.Text);
        Assert.Equal(12, entry.Value);
        entry.Back();
        Assert.Equal(1, entry.Value);
        for (var i = 0; i < 10; i++)
        {
            entry.Digit(9);
        }

        Assert.Equal(KeypadEntry.MaxDigits, entry.Text.Length);
        entry.Clear();
        Assert.True(entry.IsEmpty);
        entry.Set(7);
        Assert.Equal("7", entry.Text);
        entry.Set(null);
        Assert.True(entry.IsEmpty);
        Assert.Throws<ArgumentOutOfRangeException>(() => entry.Digit(10));
    }

    [Fact]
    public void The_count_sheet_filters_finds_scans_and_goes_to_the_next_item_to_count()
    {
        var lines = new[]
        {
            Line(1, "Water", "مياه", "6211", 12, 12),
            Line(2, "Protein bar", "لوح بروتين", "6212", 8, null),
            Line(3, "Shake", "شيك", "6213", 5, 3),
            Line(4, "Coffee", "قهوة", null, 4, null),
        };

        Assert.Equal(new[] { 2, 4 }, StockCountSheet.Filter(lines, CountFilter.NotCounted, null).Select(l => l.ProductId).ToArray());
        Assert.Equal(new[] { 3 }, StockCountSheet.Filter(lines, CountFilter.Differences, null).Select(l => l.ProductId).ToArray());
        Assert.Equal(new[] { 2 }, StockCountSheet.Filter(lines, CountFilter.All, "بروتين").Select(l => l.ProductId).ToArray());
        Assert.Equal(new[] { 3 }, StockCountSheet.Filter(lines, CountFilter.All, "6213").Select(l => l.ProductId).ToArray());
        Assert.Equal(3, StockCountSheet.FindByBarcode(lines, " 6213 ")?.ProductId);
        Assert.Null(StockCountSheet.FindByBarcode(lines, "9999"));
        Assert.Equal(2, StockCountSheet.NextToCount(lines, null)?.ProductId);
        Assert.Equal(4, StockCountSheet.NextToCount(lines, 2)?.ProductId);
        Assert.Equal(2, StockCountSheet.NextToCount(lines, 4)?.ProductId);
        Assert.Null(StockCountSheet.NextToCount([lines[0], lines[2]], 1));
    }

    [Fact]
    public void The_difference_shows_live_in_quantity_and_value()
    {
        var line = Line(2, "Protein bar", "لوح بروتين", "6212", 8, null);

        var less = StockCountSheet.Preview(line, 6);
        var more = StockCountSheet.Preview(line, 11);
        var none = StockCountSheet.Preview(line, null);
        Assert.Equal(-2, less.Difference);
        Assert.Equal(-3.00m, less.Value);
        Assert.Equal(3, more.Difference);
        Assert.Equal(4.50m, more.Value);
        Assert.Null(none.Difference);
        Assert.Equal(0m, none.Value);
        Assert.Equal("−2", StockCountSheet.DifferenceText(-2));
        Assert.Equal("+3", StockCountSheet.DifferenceText(3));
        Assert.Equal("0", StockCountSheet.DifferenceText(0));
        Assert.Equal("—", StockCountSheet.DifferenceText(null));
        Assert.Equal(PillTone.Bad, StockCountSheet.DifferenceTone(-2));
        Assert.Equal(PillTone.Good, StockCountSheet.DifferenceTone(3));
        Assert.Equal("Applied", StockCountSheet.StatusText(StockCountStatus.Applied).En);
    }

    // The shift closed offline (H2)

    [Fact]
    public void A_shift_closed_offline_says_when_it_closed_and_when_it_reached_the_server()
    {
        var closed = Noon.AddDays(-1);
        var shift = new ShiftDto(12, 4, "أحمد قاسم", "Cafeteria 1", closed.AddHours(-8), closed, 20m, 120m, null, Currency.Usd, true, Noon);

        var synced = ShiftCloseInfo.OfflineLine(shift, AppLanguage.English);
        var waiting = ShiftCloseInfo.OfflineLine(shift with { CloseSyncedAt = null }, AppLanguage.English);

        Assert.Equal(
            "Closed offline at " + SyncChip.When(closed, AppLanguage.English) + " · synced at " + SyncChip.When(Noon, AppLanguage.English), synced);
        Assert.Equal("Closed offline at " + SyncChip.When(closed, AppLanguage.English) + " · waiting to sync", waiting);
        Assert.Null(ShiftCloseInfo.OfflineLine(shift with { ClosedOffline = false }, AppLanguage.English));
        Assert.Null(ShiftCloseInfo.OfflineLine(shift with { ClosedAt = null }, AppLanguage.English));
    }

    [Fact]
    public void The_shift_report_of_an_offline_close_has_the_sync_row()
    {
        var closed = Noon.AddDays(-1);
        var shift = new ShiftDto(12, 4, "أحمد قاسم", "Cafeteria 1", closed.AddHours(-8), closed, 20m, 120m, null, Currency.Usd, true, Noon);
        var summary = new ShiftSummaryDto(shift, 3, 100m, 120m, 0m, []);

        var rows = ReceiptLayout.ForShift(summary, AppLanguage.English, Noon).Rows;
        var waiting = ReceiptLayout.ForShift(summary with { Shift = shift with { CloseSyncedAt = null } }, AppLanguage.English, Noon).Rows;
        var online = ReceiptLayout.ForShift(summary with { Shift = shift with { ClosedOffline = false } }, AppLanguage.English, Noon).Rows;

        Assert.Contains(rows, r => r.Text == "Closed offline" && r.Value == "Synced " + DateText.DateAndTime(Noon, AppLanguage.English));
        Assert.Contains(waiting, r => r.Text == "Closed offline" && r.Value == "Waiting to sync");
        Assert.DoesNotContain(online, r => r.Text == "Closed offline");
    }

    [Fact]
    public void A_receipt_paid_by_card_prints_the_method()
    {
        var receipt = new ReceiptDto(
            1, 1042, Noon, "Cafeteria 1", 4, "أحمد قاسم", 7, [new ReceiptLineDto(1, "Water", "مياه", 2, 0.25m, 0.50m)], 0.50m, null, null,
            Currency.Usd, 0.50m, null, Currency.Usd, null, 2);

        var card = ReceiptLayout.ForSale(receipt, AppLanguage.English, "Card").Rows;
        var cash = ReceiptLayout.ForSale(receipt with { PaymentMethodId = null }, AppLanguage.English, "Card").Rows;

        Assert.Contains(card, r => r.Value == "Card");
        Assert.DoesNotContain(cash, r => r.Value == "Card");
    }

    // The signature (H3)

    [Fact]
    public void The_signature_is_a_small_png_on_white()
    {
        Sta.Run(() =>
        {
            var png = SignatureImage.Png(SignatureImage.SampleStrokes(), new Size(560, 140));

            Assert.True(png.Length is > 100 and <= SignatureImage.MaxBytes);
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4).ToArray());
            Assert.Equal(3, SignatureImage.SampleStrokes().Count);
        });
    }

    private static DiscoveredServer Server(Guid id, string machine, string gym, string ip) =>
        new(new DiscoveryReply(id, machine, gym, 5080, [ip], "0.7.0"), IPAddress.Parse(ip));

    private static CheckInResultDto Deleted() => new(
        1, CheckInResult.MemberDeleted, false, Noon, "Reception 1", CheckInMethod.QrCode, Guid.NewGuid(), 231, "#00231", "Yazan Al-Halabi",
        MemberType.Regular, null, null, 0, 0, null);

    private static CustomFieldDto Field(int id, CustomFieldKind kind, string en, string ar, IReadOnlyList<CustomFieldOptionDto>? options = null) =>
        new(id, CustomFieldEntity.Member, en, ar, kind, options ?? [], id, true);

    private static AcceptanceStatusDto Status(int currentVersion, int? acceptedVersion)
    {
        DocumentAcceptanceDto? latest = acceptedVersion is { } version
            ? new DocumentAcceptanceDto(
                Guid.NewGuid(), 3, DocumentCodes.MemberTerms, "Membership terms", "شروط العضوية", 30 + version, version, version == currentVersion,
                Guid.NewGuid(), "Omar", null, null, DocumentLanguage.Ar, AcceptanceContext.Registration, Noon, "Reception 1", "Sara", false, null)
            : null;
        return new AcceptanceStatusDto(3, DocumentCodes.MemberTerms, "Membership terms", "شروط العضوية", 30 + currentVersion, currentVersion, latest);
    }

    private static StockCountLineDto Line(int id, string en, string ar, string? barcode, int system, int? counted) =>
        new(id, en, ar, 1, "Drinks", "مشروبات", barcode, system, counted, 1.50m, system);
}
