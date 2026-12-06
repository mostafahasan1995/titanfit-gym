using System.Text.Json;
using Gym.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore.Storage;

namespace Gym.Station;

/// <summary>
/// Applies an operation to the station's own database with the same services the server uses (the same rules: the
/// renewal dates, the check-in result, the stock, the shift), at the time it was made. The server applies it again when
/// it arrives and its result replaces the station's.
/// </summary>
internal static class LocalOperations
{
    /// <summary>The photo file name of a photo taken on this station and not sent yet.</summary>
    public static string PendingPhotoFile(Guid opId, string contentType) =>
        "pending-" + opId.ToString("N") + (PhotoStore.ExtensionFor(contentType) ?? ".jpg");

    /// <summary>Applies <paramref name="entry"/> inside the caller's transaction; returns the local result (a DTO) or null.</summary>
    public static async Task<object?> ApplyAsync(GymDbContext db, StationStore store, OutboxEntry entry, TimeZoneInfo zone, CancellationToken ct)
    {
        var clock = new GymClock(new PinnedTimeProvider(entry.At, zone));
        using var document = JsonDocument.Parse(entry.Payload);
        var payload = document.RootElement;
        var settings = new SettingsService(db, clock);
        var rates = new ExchangeRateService(db, clock, settings);
        var members = new MemberService(db, clock, settings, rates);
        switch (entry.Kind)
        {
            case SyncOpKinds.CheckIn:
                return await new CheckInService(db, clock, settings).CheckInAsync(Read<CheckInRequest>(payload), entry.StaffId, ct);

            case SyncOpKinds.MemberCreate:
            {
                var create = Read<MemberCreateOp>(payload);
                return await members.CreateAsync(create.Member, entry.StaffId, create.MemberId, create.QrCode, Pinned(entry, create.Price), ct);
            }

            case SyncOpKinds.MemberUpdate:
            {
                var update = Read<MemberUpdateOp>(payload);
                return await members.UpdateAsync(update.MemberId, update.Member, ct);
            }

            case SyncOpKinds.MemberRenew:
            {
                var renew = Read<MemberRenewOp>(payload);
                return await members.RenewAsync(renew.MemberId, renew.PlanId, renew.Payment, entry.StaffId, Pinned(entry, renew.Price), ct);
            }

            case SyncOpKinds.TrainerService:
            {
                var service = Read<TrainerServiceOp>(payload);
                return await members.AddPrivateServiceAsync(service.TrainerId, service.Months, service.Payment, entry.StaffId, Pinned(entry, service.Price), ct);
            }

            case SyncOpKinds.MemberQr:
            {
                var qr = Read<MemberQrOp>(payload);
                return await members.ReissueQrCodeAsync(qr.MemberId, qr.QrCode, ct);
            }

            case SyncOpKinds.MemberPhoto:
            {
                var photo = Read<MemberPhotoOp>(payload);
                var member = await db.Members.FirstOrDefaultAsync(m => m.Id == photo.MemberId, ct)
                    ?? throw new NotFoundException("member_not_found", $"Member {photo.MemberId} does not exist.");
                var file = PendingPhotoFile(entry.OpId, photo.ContentType);
                member.PhotoFile = file;
                member.UpdatedAt = clock.UtcNow;
                await db.SaveChangesAsync(ct);
                await Bookkeeping.PutPhotoAsync(
                    db.Database.GetDbConnection(), db.Database.CurrentTransaction?.GetDbTransaction(), photo.MemberId, file, photo.Data ?? [], ct);
                return null;
            }

            case SyncOpKinds.TrainerLink:
            {
                var link = Read<TrainerLinkOp>(payload);
                var client = await db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.Id == link.MemberId, ct);
                if (client?.PrivateTrainerId != link.TrainerId)
                {
                    await members.LinkClientAsync(link.TrainerId, link.MemberId, ct);
                }

                return null;
            }

            case SyncOpKinds.TrainerUnlink:
            {
                var link = Read<TrainerLinkOp>(payload);
                var client = await db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.Id == link.MemberId, ct);
                if (client?.PrivateTrainerId == link.TrainerId)
                {
                    await members.UnlinkClientAsync(link.TrainerId, link.MemberId, ct);
                }

                return null;
            }

            case SyncOpKinds.SaleCreate:
            {
                var sale = Read<SaleCreateOp>(payload);
                return await new SalesService(db, clock, new StockService(db, clock), rates)
                    .CreateAsync(sale.Sale, entry.StaffId, new SaleOptions(entry.Offline, sale.LocalNumber, entry.Offline ? sale.Prices : null), ct);
            }

            case SyncOpKinds.StockIn:
                return await new StockService(db, clock).StockInAsync(Read<StockInRequest>(payload), entry.StaffId, ct);

            case SyncOpKinds.StockAdjust:
                return await new StockService(db, clock).AdjustAsync(Read<StockAdjustOp>(payload).For(entry.Offline), entry.StaffId, entry.Offline, ct);

            case SyncOpKinds.AttendancePunch:
                return await new AttendanceService(db, clock).PunchAsync(Read<AttendancePunchOp>(payload).Punch, ct);

            case SyncOpKinds.MemberDelete:
            {
                var delete = Read<MemberDeleteOp>(payload);
                await members.DeleteAsync(delete.MemberId, delete.Note, entry.StaffId, null, ct);
                return null;
            }

            case SyncOpKinds.MemberRestore:
                await members.RestoreAsync(Read<MemberRestoreOp>(payload).MemberId, entry.StaffId, null, ct);
                return null;

            case SyncOpKinds.ShiftOpen:
                return await new ShiftService(db, clock, settings, new CurrencyService(db, clock)).OpenAsync(Read<OpenShiftRequest>(payload), entry.StaffId, ct);

            case SyncOpKinds.ShiftClose:
            {
                // H2: closed here at once (also offline); the server closes it again as of this time when it arrives.
                var close = Read<ShiftCloseOp>(payload);
                var shifts = new ShiftService(db, clock, settings, new CurrencyService(db, clock));
                var id = close.ShiftId is { } given && await db.Shifts.AnyAsync(s => s.Id == given, ct)
                    ? given
                    : await shifts.ShiftToCloseAsync(null, entry.StaffId, ct);
                return await shifts.CloseAsync(id, close.Close, entry.StaffId, isAdmin: true, new ShiftCloseOptions(entry.Offline, null), ct);
            }

            case SyncOpKinds.DocumentAccept:
                // H3: recorded here at once (also offline) with the station's id; the server records the same id when it arrives.
                return await new DocumentService(db, clock).AcceptAsync(Read<AcceptDocumentRequest>(payload), entry.StaffId, null, ct);

            default:
                throw new DomainException("invalid_operation", $"Unknown operation '{entry.Kind}'.");
        }
    }

    /// <summary>The same rule as the server: an operation made offline keeps the price this station charged.</summary>
    private static PinnedPrice? Pinned(OutboxEntry entry, PinnedPrice? price) => entry.Offline ? price : null;

    public static T Read<T>(JsonElement payload) =>
        payload.Deserialize<T>(GymJson.Options) ?? throw new DomainException("invalid_operation", "The operation has no data.");
}
