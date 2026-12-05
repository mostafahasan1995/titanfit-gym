using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.Station;
using Gym.UI;

namespace Gym.Tests.Station;

/// <summary>
/// The owner's conflict rules as the stations and the admin see them (the server side runs in the integration tests):
/// offline stock may go below zero, online not; the alerts read right in both languages; numbers wait for the sync.
/// </summary>
public sealed class ConflictRulesTests
{
    [Fact]
    public void Offline_changes_may_leave_the_stock_below_zero_online_ones_may_not()
    {
        Assert.Equal(-5, StockRules.AdjustmentDelta(3, -5, null, allowNegative: true));
        var refused = Assert.Throws<DomainException>(() => StockRules.AdjustmentDelta(3, -5, null));
        Assert.Equal("negative_stock", refused.Code);
        Assert.Throws<DomainException>(() => StockRules.AdjustmentDelta(3, null, -1, allowNegative: true));
    }

    [Theory]
    [InlineData(SyncOpKinds.CheckIn, SyncScopeNames.Reception)]
    [InlineData(SyncOpKinds.MemberCreate, SyncScopeNames.Reception)]
    [InlineData(SyncOpKinds.TrainerService, SyncScopeNames.Reception)]
    [InlineData(SyncOpKinds.SaleCreate, SyncScopeNames.Cafeteria)]
    [InlineData(SyncOpKinds.ShiftOpen, SyncScopeNames.Cafeteria)]
    [InlineData(SyncOpKinds.ShiftClose, SyncScopeNames.Cafeteria)]
    [InlineData("shift.reopen", null)]
    public void Every_operation_belongs_to_one_station_app(string kind, string? scope) => Assert.Equal(scope, SyncOpKinds.ScopeOf(kind));

    [Fact]
    public void Only_a_change_made_online_and_refused_at_once_goes_back_to_the_screen()
    {
        var entry = new OutboxEntry(1, Guid.NewGuid(), SyncOpKinds.SaleCreate, DateTime.UtcNow, 4, "Ahmad", false, "{}", null, 0, null);
        var refused = new SyncOpResultDto(entry.OpId, SyncOpStatus.Rejected, "insufficient_stock", "Not enough stock.");
        Assert.True(new WriteResult(entry, null, refused).Refused);
        Assert.False(new WriteResult(entry with { Offline = true }, null, refused).Refused);
        Assert.True(new WriteResult(entry, null, refused with { Status = SyncOpStatus.Applied }).Applied);
        Assert.False(new WriteResult(entry, null, null).Applied);
    }

    [Fact]
    public void A_shift_closes_also_offline_and_the_indicator_shows_since_when_changes_wait()
    {
        // H2 (owner, 2026-12-05): the close goes through the outbox like a sale; the L1 block is gone.
        var sync = new Gym.Client.Sample.SampleSyncStatus();
        Assert.True(((ISyncStatus)sync).CanCloseShift);
        Assert.Null(sync.OldestPendingAt);
        sync.SimulateOffline(2);
        Assert.True(((ISyncStatus)sync).CanCloseShift);
        Assert.NotNull(sync.OldestPendingAt);
        Assert.True(sync.OldestPendingAt > sync.LastSyncAt, "the oldest waiting change was made after the last sync");
        sync.SimulateOnline();
        Assert.Null(sync.OldestPendingAt);
    }

    [Fact]
    public void A_stocktake_applied_late_uses_the_change_counted_against_that_PC()
    {
        // Counted 20 where the PC had 30: applied at once the server sets 20; applied later it takes 10 off (the other
        // till's sales meanwhile still count).
        var counted = new StockAdjustOp(new StockAdjustmentRequest(10, CountedQuantity: 20, Note: "count"), CountedDelta: -10);
        Assert.Equal(20, counted.For(offline: false).CountedQuantity);
        Assert.Null(counted.For(offline: false).Delta);
        Assert.Equal(-10, counted.For(offline: true).Delta);
        Assert.Null(counted.For(offline: true).CountedQuantity);
        Assert.Equal("count", counted.For(offline: true).Note);

        var change = new StockAdjustOp(new StockAdjustmentRequest(10, Delta: 4));
        Assert.Equal(change.Adjustment, change.For(offline: true));
    }

    [Theory]
    [InlineData(AppLanguage.English)]
    [InlineData(AppLanguage.Arabic)]
    public void The_alerts_explain_the_conflict_rules_in_both_languages(AppLanguage language)
    {
        var at = new DateTime(2026, 12, 1, 9, 30, 0, DateTimeKind.Utc);
        var renewed = new AlertDto(1, AlertKinds.RenewedTwice, at, "Reception 2", Guid.NewGuid(), "Lina Haddad", 412, null, null, null, "Rana", SyncOpKinds.MemberRenew, null,
            "kind=Membership;shown=2026-12-04;start=2027-01-05;end=2027-02-05", null);
        var (title, text) = AlertMessages.Describe(renewed, language);
        Assert.Contains("Lina Haddad (#00412)", title, StringComparison.Ordinal);
        Assert.Contains(DateText.ShortDate(new DateOnly(2027, 1, 5), language), text, StringComparison.Ordinal);
        Assert.Contains(DateText.ShortDate(new DateOnly(2026, 12, 4), language), text, StringComparison.Ordinal);

        var stock = renewed with { Kind = AlertKinds.NegativeStock, MemberId = null, MemberName = null, ProductNameEn = "Water", ProductNameAr = "ماء", Detail = "stock=-2" };
        (title, text) = AlertMessages.Describe(stock, language);
        Assert.Contains(language == AppLanguage.Arabic ? "ماء" : "Water", title, StringComparison.Ordinal);
        Assert.Contains("-2", text, StringComparison.Ordinal);

        var refused = renewed with { Kind = AlertKinds.OperationRejected, OpKind = SyncOpKinds.MemberCreate, Code = "duplicate_national_no", Detail = "Another member already has this national number." };
        (title, text) = AlertMessages.Describe(refused, language);
        Assert.Contains(language == AppLanguage.Arabic ? BidiText.Ltr("Reception 2") : "Reception 2", title, StringComparison.Ordinal);
        Assert.Contains(SyncText.KindMemberCreate.For(language), title, StringComparison.Ordinal);
        Assert.Contains(ErrorText.DuplicateNationalNo.For(language), text, StringComparison.Ordinal);

        // Offline sales that came in after the shift was closed: the cashier, the till, how many and their total.
        var late = renewed with
        {
            Kind = AlertKinds.SalesAfterShiftClose, Station = "Cafeteria 2", MemberId = null, MemberName = null, MemberNo = null, StaffName = "Heba",
            OpKind = SyncOpKinds.SaleCreate, Detail = "shift=12;currency=Usd;count=3;total=7.5",
        };
        (title, text) = AlertMessages.Describe(late, language);
        Assert.Contains("Heba", title, StringComparison.Ordinal);
        Assert.Equal(AlertMessages.LateSalesTitle.Format(language, "Heba"), title);
        Assert.Contains(language == AppLanguage.Arabic ? BidiText.Ltr("Cafeteria 2") : "Cafeteria 2", text, StringComparison.Ordinal);
        Assert.Contains(Money.Format(Currency.Usd, 7.5m, language), text, StringComparison.Ordinal);
        Assert.Contains(language == AppLanguage.Arabic ? "3 مبيعات" : "3 sales", text, StringComparison.Ordinal);

        foreach (var kind in new[] { AlertKinds.MemberEditConflict, AlertKinds.QrCodeReplaced })
        {
            (title, text) = AlertMessages.Describe(renewed with { Kind = kind }, language);
            Assert.Contains("Lina Haddad", title, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(text));
        }
    }

    [Fact]
    public void The_change_log_shows_what_each_edit_changed()
    {
        var before = new UpdateMemberRequest("Lina", "Haddad", Phone: "0944000001");
        var applied = new MemberChangeDto(2, Guid.NewGuid(), DateTime.UtcNow, DateTime.UtcNow, "Reception 1", "Sara", "Applied", before with { Phone = "0944000002" }, before);
        Assert.Equal(new[] { "Phone: 0944000001 → 0944000002" }, AlertMessages.ChangedFields(applied, AppLanguage.English));
        Assert.Equal(new[] { "الهاتف: 0944000001 ← 0944000002" }, AlertMessages.ChangedFields(applied, AppLanguage.Arabic));

        var overridden = applied with { Outcome = "Overridden", Previous = null, Values = before with { Phone = "0955000999" } };
        Assert.Contains("Phone: 0955000999", AlertMessages.ChangedFields(overridden, AppLanguage.English));
        Assert.Equal(AlertMessages.OutcomeOverridden.For(AppLanguage.Arabic), AlertMessages.Outcome("Overridden", AppLanguage.Arabic));
    }

    [Fact]
    public void A_refusal_reads_in_the_staff_language()
    {
        Assert.Equal(ErrorText.NotFound.For(AppLanguage.Arabic), SyncText.Refusal("product_not_found", "Product 99 does not exist.", AppLanguage.Arabic));
        Assert.Equal(ErrorText.DuplicateNationalNo.For(AppLanguage.Arabic), SyncText.Refusal("duplicate_national_no", "x", AppLanguage.Arabic));
        Assert.Equal(SyncText.RefusedNotAllowed.For(AppLanguage.Arabic), SyncText.Refusal("not_allowed", "The manager has not allowed this.", AppLanguage.Arabic));
        Assert.Equal(SyncText.RefusedNotAllowed.En, SyncText.Refusal("not_allowed", "The manager has not allowed this.", AppLanguage.English));
        Assert.Equal(SyncText.RefusedInvalidTemplate.For(AppLanguage.Arabic), SyncText.Refusal("invalid_template", "Bad template.", AppLanguage.Arabic));
        var english = SyncText.Refusal("some_new_rule", "Not allowed now.", AppLanguage.Arabic);
        Assert.Equal(BidiText.Ltr("Not allowed now."), english);
        Assert.Equal("Not allowed now.", SyncText.Refusal("some_new_rule", "Not allowed now.", AppLanguage.English));
    }

    [Fact]
    public void Numbers_made_offline_say_they_wait_for_the_server()
    {
        Assert.Equal("#00412", SyncText.MemberNumberText("#00412", AppLanguage.English));
        Assert.Equal(SyncText.MemberNoPending.For(AppLanguage.Arabic), SyncText.MemberNumberText(MemberNumber.Format(-3), AppLanguage.Arabic));
        Assert.Equal("1042", SyncText.ReceiptNumber(1042, "7KQ2-00042", AppLanguage.English));
        Assert.Equal("7KQ2-00042 (offline)", SyncText.ReceiptNumber(-17, "7KQ2-00042", AppLanguage.English));
    }
}
