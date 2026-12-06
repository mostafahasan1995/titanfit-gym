using System.Text.Json;

namespace Gym.Contracts;

/// <summary>
/// The scopes of the station databases (docs/PLAN.md, "Local-first storage and sync"): what a Reception PC or a Cafeteria
/// PC keeps on its own encrypted database. A Cafeteria PC never holds member data.
/// </summary>
public static class SyncScopeNames
{
    public const string Reception = "reception";
    public const string Cafeteria = "cafeteria";

    public static bool IsValid(string? scope) => scope is Reception or Cafeteria;
}

/// <summary>The operations a station queues in its outbox and sends to <c>POST /api/sync/push</c>.</summary>
public static class SyncOpKinds
{
    public const string CheckIn = "check-in";
    public const string MemberCreate = "member.create";
    public const string MemberUpdate = "member.update";
    public const string MemberRenew = "member.renew";
    public const string MemberQr = "member.qr";
    public const string MemberPhoto = "member.photo";
    public const string TrainerLink = "trainer.link";
    public const string TrainerUnlink = "trainer.unlink";
    public const string TrainerService = "trainer.service";
    public const string SaleCreate = "sale.create";
    public const string StockIn = "stock.in";
    public const string StockAdjust = "stock.adjust";
    public const string ShiftOpen = "shift.open";

    /// <summary>A staff punch at the reception attendance kiosk (H1; <see cref="AttendancePunchOp"/>).</summary>
    public const string AttendancePunch = "attendance.punch";

    /// <summary>A member deleted (soft) on a Reception PC (H2; <see cref="MemberDeleteOp"/>).</summary>
    public const string MemberDelete = "member.delete";

    /// <summary>A deleted member restored on a Reception PC (H2; <see cref="MemberRestoreOp"/>).</summary>
    public const string MemberRestore = "member.restore";

    /// <summary>A cafeteria shift closed on the PC (H2, also offline; <see cref="ShiftCloseOp"/>).</summary>
    public const string ShiftClose = "shift.close";

    /// <summary>A member's acceptance of a document or a staff acknowledgement, recorded on a Reception PC (H3, also offline; <see cref="AcceptDocumentRequest"/> with its id).</summary>
    public const string DocumentAccept = "document.accept";

    /// <summary>The scope an operation belongs to (who may send it), or null for an unknown kind.</summary>
    public static string? ScopeOf(string? kind) => kind switch
    {
        CheckIn or MemberCreate or MemberUpdate or MemberRenew or MemberQr or MemberPhoto or TrainerLink or TrainerUnlink or TrainerService
            or AttendancePunch or MemberDelete or MemberRestore or DocumentAccept => SyncScopeNames.Reception,
        SaleCreate or StockIn or StockAdjust or ShiftOpen or ShiftClose => SyncScopeNames.Cafeteria,
        _ => null,
    };
}

/// <summary>
/// One queued operation. <see cref="OpId"/> is generated on the station: the server applies an operation once, so sending
/// it again changes nothing. <see cref="At"/> is when it was made (UTC); <see cref="Offline"/>: made while the station could
/// not reach the server. <see cref="Payload"/> is the operation's own record (see the <c>...Op</c> records below).
/// </summary>
public sealed record SyncOperationDto(Guid OpId, string Kind, DateTime At, int StaffId, bool Offline, JsonElement Payload);

/// <summary>Operations in the order they were made on the station.</summary>
public sealed record SyncPushRequest(string StationId, string StationName, string Scope, IReadOnlyList<SyncOperationDto> Operations);

public enum SyncOpStatus
{
    Applied,
    Rejected,
}

/// <summary>What the server made of an applied operation (the ids and numbers it gave).</summary>
public sealed record SyncOpOutcome(
    Guid? MemberId = null,
    int? MemberNo = null,
    string? QrCode = null,
    int? SubscriptionId = null,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    long? CheckInId = null,
    long? SaleId = null,
    long? ReceiptNumber = null,
    int? ShiftId = null,
    string? PhotoFile = null,
    bool Changed = true,
    long? PunchId = null);

/// <summary>
/// The result of one operation: applied (again: <see cref="Duplicate"/>), or refused with the error code and message (it
/// goes to the station's "needs attention" list, and the admin gets an alert).
/// </summary>
public sealed record SyncOpResultDto(Guid OpId, SyncOpStatus Status, string? Code = null, string? Message = null, SyncOpOutcome? Outcome = null, bool Duplicate = false);

public sealed record SyncPushResponse(IReadOnlyList<SyncOpResultDto> Results);

/// <summary>One changed row: the table, its change version and the row as <c>{ column: value }</c>.</summary>
public sealed record SyncRowDto(string Table, long Version, JsonElement Data);

/// <summary>A deleted row: the table, the version of the delete and the key.</summary>
public sealed record SyncTombstoneDto(string Table, long Version, string Key);

/// <summary>
/// A page of the change feed (<c>GET /api/sync/changes?scope=&amp;since=&amp;limit=</c>): the rows of the scope changed after
/// <see cref="Since"/>, in version order, up to <see cref="Next"/> (the next <c>since</c>). <see cref="Epoch"/> changes when
/// the server database was restored: the station loads everything again. <see cref="MaxVersion"/> is the newest version.
/// </summary>
public sealed record SyncChangesDto(
    Guid Epoch, long Since, long Next, bool HasMore, long MaxVersion, IReadOnlyList<SyncRowDto> Rows, IReadOnlyList<SyncTombstoneDto> Tombstones);

/// <summary>Live event: data changed on the server; stations pull the changes.</summary>
public sealed record SyncChangedEvent(long At);

// The operation payloads.

/// <summary>
/// The price a station charged (its price at that moment). The server keeps it for an operation made offline, so the money
/// recorded is the money taken, even when the admin changed the price before the operation reached the server.
/// </summary>
public sealed record PinnedPrice(decimal Price, Currency Currency);

/// <summary>The price of one item of a sale made on a station (see <see cref="PinnedPrice"/>).</summary>
public sealed record SaleLinePrice(int ProductId, decimal UnitPrice, Currency Currency);

/// <summary>New member made on a station: the member id and QR code come from the station (the QR works at once).</summary>
public sealed record MemberCreateOp(Guid MemberId, string QrCode, CreateMemberRequest Member, PinnedPrice? Price = null);

/// <summary>An edit of the member data. <see cref="BaseVersion"/>: the version of the member row the station edited.</summary>
public sealed record MemberUpdateOp(Guid MemberId, UpdateMemberRequest Member, long? BaseVersion = null);

/// <summary>A renewal. <see cref="ExpectedStart"/>: the start the station showed (another renewal first changes it).</summary>
public sealed record MemberRenewOp(Guid MemberId, int PlanId, PaymentRequest? Payment = null, DateOnly? ExpectedStart = null, PinnedPrice? Price = null);

/// <summary>A new QR code made on the station.</summary>
public sealed record MemberQrOp(Guid MemberId, string QrCode);

/// <summary>A new member photo (JPEG or PNG bytes).</summary>
public sealed record MemberPhotoOp(Guid MemberId, string ContentType, byte[] Data);

public sealed record TrainerLinkOp(Guid TrainerId, Guid MemberId);

public sealed record TrainerServiceOp(Guid TrainerId, int Months, PaymentRequest? Payment = null, DateOnly? ExpectedStart = null, PinnedPrice? Price = null);

/// <summary>
/// A staff punch made at the reception kiosk (also offline): applied as of the operation's time, with the 2-minute same
/// punch rule; the server's punch id comes back in <see cref="SyncOpOutcome.PunchId"/>.
/// </summary>
public sealed record AttendancePunchOp(PunchRequest Punch);

/// <summary>A member deleted (soft) on a station, with the note (H2).</summary>
public sealed record MemberDeleteOp(Guid MemberId, string? Note = null);

/// <summary>A deleted member restored on a station (H2).</summary>
public sealed record MemberRestoreOp(Guid MemberId);

/// <summary>A sale with the station's receipt number (<see cref="LocalNumber"/>, printed at once).</summary>
public sealed record SaleCreateOp(CreateSaleRequest Sale, string? LocalNumber = null, IReadOnlyList<SaleLinePrice>? Prices = null);

/// <summary>
/// A stock correction. A counted quantity also carries <see cref="CountedDelta"/>: the change from the stock this PC had
/// when the person counted. Applied at once (online) the counted quantity is set; applied later (made offline, or the
/// server did not answer in time) the change is used, so sales on the other till meanwhile are not wiped out.
/// </summary>
public sealed record StockAdjustOp(StockAdjustmentRequest Adjustment, int? CountedDelta = null)
{
    /// <summary>The correction to apply: the counted change when the operation is applied late (<paramref name="offline"/>).</summary>
    public StockAdjustmentRequest For(bool offline) =>
        offline && CountedDelta is { } delta && Adjustment.CountedQuantity is not null
            ? Adjustment with { Delta = delta, CountedQuantity = null }
            : Adjustment;
}

/// <summary>
/// A shift close made on a cafeteria PC (H2, also offline): the PC closes it at once on its copy and prints the report;
/// the server closes it as of the operation's time. <see cref="ShiftId"/> is the server's shift, or null for a shift
/// opened on the PC while offline (then the cashier's open shift on the server).
/// </summary>
public sealed record ShiftCloseOp(int? ShiftId, CloseShiftRequest Close);

/// <summary>The kinds of admin alerts (<see cref="AlertDto.Kind"/>).</summary>
public static class AlertKinds
{
    /// <summary>The same member renewed on two PCs while offline: both payments counted, one period after the other.</summary>
    public const string RenewedTwice = "renewed_twice";

    /// <summary>The same member's data edited on two PCs: the last edit is kept, the other one is in the change log.</summary>
    public const string MemberEditConflict = "member_edit_conflict";

    /// <summary>Offline sales left an item's stock below zero.</summary>
    public const string NegativeStock = "negative_stock";

    /// <summary>The server refused an operation made on a station (it is in that station's "needs attention" list).</summary>
    public const string OperationRejected = "operation_rejected";

    /// <summary>A member QR code made on a station was already in use: the server gave a new one (show the new QR).</summary>
    public const string QrCodeReplaced = "qr_code_replaced";

    /// <summary>
    /// Sales made offline on a till arrived after the cashier's shift was closed (on another till): they count in a later
    /// shift. Detail: <c>shift=;count=;total=;currency=</c>, one alert per closed shift, till and currency.
    /// </summary>
    public const string SalesAfterShiftClose = "sales_after_shift_close";
}

/// <summary>An alert for the admin (Admin app, Dashboard).</summary>
public sealed record AlertDto(
    long Id,
    string Kind,
    DateTime At,
    string? Station,
    Guid? MemberId,
    string? MemberName,
    int? MemberNo,
    int? ProductId,
    string? ProductNameEn,
    string? ProductNameAr,
    string? StaffName,
    string? OpKind,
    string? Code,
    string? Detail,
    DateTime? ResolvedAt);

/// <summary>
/// One edit of a member's data in the change log: when, where and by whom, what it set (<see cref="Values"/>), the data
/// before (<see cref="Previous"/>), and the <see cref="Outcome"/>: Applied, Overwritten (a later edit from another PC
/// replaced it) or Overridden (a later edit had already been applied; kept here only).
/// </summary>
public sealed record MemberChangeDto(
    long Id,
    Guid MemberId,
    DateTime EditedAt,
    DateTime RecordedAt,
    string? Station,
    string? StaffName,
    string Outcome,
    UpdateMemberRequest Values,
    UpdateMemberRequest? Previous);
