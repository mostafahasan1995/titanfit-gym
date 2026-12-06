using System.Globalization;
using System.Text.Json;
using Gym.Infrastructure.Services;
using Gym.Infrastructure.Storage;

namespace Gym.Infrastructure.Sync;

/// <summary>
/// Applies the operations a station sends (<c>POST /api/sync/push</c>), in order, each once: an operation id that was
/// applied before is answered with its first result and changes nothing (idempotent). Each operation runs in its own
/// transaction together with its record, through the same services as the online requests, at the time it was made on
/// the station (maybe offline), with the server's rules:
/// <list type="bullet">
/// <item>Renewals chain by the renewal rule in arrival order; a renewal whose start differs from the one the station
/// showed (another renewal came first) gets an alert: both payments count.</item>
/// <item>Member data edits: the last edit wins, the other is kept in the change log (<see cref="MemberEditService"/>).</item>
/// <item>Sales made offline go through even below zero stock (an alert); online sales keep <c>insufficient_stock</c>.</item>
/// <item>A refused operation is answered with its error code; the station lists it as "needs attention" and the admin
/// gets an alert. Nothing is dropped silently. Any error of one operation (not only a rule) refuses that operation only:
/// the others are still applied, so one bad operation never blocks a station. Only a database that cannot be reached
/// now (a transient error) fails the whole push: the station sends it again later.</item>
/// <item>Sales made offline that arrive after the cashier closed the shift (on another till) are kept and alert the
/// admin (<see cref="AlertKinds.SalesAfterShiftClose"/>).</item>
/// </list>
/// </summary>
public sealed class SyncApplyService(GymDbContext db, GymClock clock, PhotoStore photos)
{
    public const int MaxBatch = 200;

    /// <summary>A station clock ahead by more than this is not trusted: the server's time is used.</summary>
    public static readonly TimeSpan MaxClockAhead = TimeSpan.FromMinutes(5);

    public async Task<PushResult> PushAsync(SyncPushRequest request, int submittedById, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!SyncScopeNames.IsValid(request.Scope))
        {
            throw new DomainException("invalid_scope", $"Unknown sync scope '{request.Scope}'.");
        }

        if (request.Operations is null || request.Operations.Count > MaxBatch)
        {
            throw new DomainException("validation", $"Send 1 to {MaxBatch} operations at a time.");
        }

        // A station name or id longer than the columns is cut (it is free text from station.json).
        request = request with
        {
            StationId = Truncate(request.StationId?.Trim(), SyncOperationRecord.StationMaxLength) ?? "",
            StationName = Truncate(request.StationName?.Trim(), SyncOperationRecord.StationMaxLength) ?? "",
        };
        var effects = new LiveEffects();
        var results = new List<SyncOpResultDto>(request.Operations.Count);
        foreach (var op in request.Operations)
        {
            results.Add(await ApplyOneAsync(request, op, submittedById, effects, ct));
        }

        return new PushResult(new SyncPushResponse(results), effects);
    }

    private async Task<SyncOpResultDto> ApplyOneAsync(
        SyncPushRequest request, SyncOperationDto op, int submittedById, LiveEffects effects, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var existing = await db.SyncOperations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == op.OpId, ct);
        if (existing is { Status: SyncStatuses.Applied })
        {
            existing.Attempts++;
            db.SyncOperations.Update(existing);
            await db.SaveChangesAsync(ct);
            var stored = existing.Result is { } json ? JsonSerializer.Deserialize<SyncOpOutcome>(json, GymJson.Options) : null;
            return new SyncOpResultDto(op.OpId, SyncOpStatus.Applied, Outcome: stored, Duplicate: true);
        }

        var now = clock.UtcNow;
        var at = DateTime.SpecifyKind(op.At, DateTimeKind.Utc);
        if (at > now + MaxClockAhead || at == default)
        {
            at = now;
        }
        else if (at > now)
        {
            at = now;
        }

        var scope = SyncOpKinds.ScopeOf(op.Kind);
        var staffId = scope is null ? submittedById : await StaffForAsync(op.StaffId, scope, submittedById, ct);
        var record = new SyncOperationRecord
        {
            Id = op.OpId,
            Kind = Truncate(op.Kind, SyncOperationRecord.KindMaxLength) ?? "",
            Scope = scope ?? request.Scope,
            StationId = Truncate(request.StationId, SyncOperationRecord.StationMaxLength) ?? "",
            StationName = Truncate(request.StationName, SyncOperationRecord.StationMaxLength) ?? "",
            StaffId = staffId,
            SubmittedById = submittedById,
            ClientAt = at,
            ReceivedAt = existing?.ReceivedAt ?? now,
            Offline = op.Offline,
            Attempts = (existing?.Attempts ?? 0) + 1,
            // A photo or a signature image is not kept twice (it is in its own row).
            Payload = op.Kind is SyncOpKinds.MemberPhoto or SyncOpKinds.DocumentAccept ? null : op.Payload.GetRawText(),
        };

        var oldPhotos = new List<string>();
        try
        {
            if (scope is null)
            {
                throw new DomainException("invalid_operation", $"Unknown operation '{op.Kind}'.");
            }

            var permissions = new PermissionService(db, clock);
            if (!await permissions.AllowsAsync(submittedById, PermissionService.ForScope(scope), ct))
            {
                throw new ForbiddenException("not_allowed", "This login may not send these operations.");
            }

            // The permissions the manager set (H2: position ± overrides): the staff member who made the operation needs it.
            if (PermissionService.ForOperation(op.Kind) is { } permission && !await permissions.AllowsAsync(staffId, permission, ct))
            {
                throw new ForbiddenException("not_allowed", "The manager has not allowed this for this login.");
            }

            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var context = new OpContext(request, op, clock.At(at), at, staffId, effects, oldPhotos);
            var outcome = await ApplyKindAsync(context, ct);
            record.Status = SyncStatuses.Applied;
            record.Result = JsonSerializer.Serialize(outcome, GymJson.Options);
            if (existing is null)
            {
                db.SyncOperations.Add(record);
            }
            else
            {
                db.SyncOperations.Update(record);
            }

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            oldPhotos.ForEach(photos.Delete);
            return new SyncOpResultDto(op.OpId, SyncOpStatus.Applied, Outcome: outcome);
        }
        catch (Exception ex) when (ex is not OperationCanceledException && !IsTransient(ex))
        {
            // Rolled back (the transaction is disposed); the refusal is recorded and the next operation goes on.
            db.ChangeTracker.Clear();
            var (code, message) = ex switch
            {
                DomainException domain => (domain.Code, domain.Message),
                DbUpdateException failed when DbErrors.IsUniqueViolation(failed, out var constraint) => (DbErrors.ToConflict(constraint).Code, DbErrors.ToConflict(constraint).Message),
                _ => ("invalid_operation", ex.Message),
            };
            record.Status = SyncStatuses.Rejected;
            record.ErrorCode = Truncate(code, SyncOperationRecord.CodeMaxLength);
            record.ErrorMessage = Truncate(message, SyncOperationRecord.MessageMaxLength);
            if (existing is null)
            {
                db.SyncOperations.Add(record);
                db.SyncAlerts.Add(new SyncAlert
                {
                    Kind = AlertKinds.OperationRejected,
                    At = now,
                    Station = record.StationName,
                    OpId = op.OpId,
                    OpKind = record.Kind,
                    MemberId = MemberOf(op),
                    StaffId = staffId,
                    Code = record.ErrorCode,
                    Detail = Truncate(message, SyncAlert.DetailMaxLength),
                });
            }
            else
            {
                db.SyncOperations.Update(record);
            }

            await db.SaveChangesAsync(ct);
            return new SyncOpResultDto(op.OpId, SyncOpStatus.Rejected, code, message);
        }
    }

    private async Task<SyncOpOutcome> ApplyKindAsync(OpContext c, CancellationToken ct)
    {
        switch (c.Op.Kind)
        {
            case SyncOpKinds.CheckIn:
            {
                var request = Payload<CheckInRequest>(c.Op);
                var result = await new CheckInService(db, c.Clock, new SettingsService(db, c.Clock)).CheckInAsync(request, c.StaffId, ct);
                if (!result.SameEntry)
                {
                    c.Effects.CheckIns.Add(result with { StationId = c.Request.StationId });
                }

                // A scan within 2 minutes of an entry (maybe another station's) is that entry: nothing new is recorded.
                return new SyncOpOutcome(MemberId: result.MemberId, CheckInId: result.Id);
            }

            case SyncOpKinds.MemberCreate:
            {
                var create = Payload<MemberCreateOp>(c.Op);
                if (await db.Members.AnyAsync(m => m.Id == create.MemberId, ct))
                {
                    throw new ConflictException("duplicate_member", "A member with this id already exists.");
                }

                var code = MemberQrCode.Normalize(create.QrCode);
                var replaced = !MemberQrCode.IsWellFormed(code) || await db.Members.AnyAsync(m => m.QrCode == code, ct);
                var member = await Members(c.Clock).CreateAsync(create.Member, c.StaffId, create.MemberId, replaced ? null : code, Pinned(c, create.Price), ct);
                if (replaced)
                {
                    db.SyncAlerts.Add(Alert(c, AlertKinds.QrCodeReplaced, member.Id));
                }

                c.Effects.Members.Add((member.Id, MemberChangeKind.Created));
                return new SyncOpOutcome(MemberId: member.Id, MemberNo: member.MemberNo, QrCode: member.QrCode);
            }

            case SyncOpKinds.MemberUpdate:
            {
                var update = Payload<MemberUpdateOp>(c.Op);
                var edit = await new MemberEditService(db, clock).ApplyAsync(
                    update.MemberId,
                    update.Member,
                    new MemberEditService.Source(
                        c.Request.StationName, c.StaffId, c.At, c.Op.OpId, update.BaseVersion, string.IsNullOrEmpty(c.Request.StationId) ? null : c.Request.StationId),
                    ct);
                c.Effects.Members.Add((update.MemberId, MemberChangeKind.Updated));
                return new SyncOpOutcome(MemberId: update.MemberId, Changed: edit.Applied);
            }

            case SyncOpKinds.MemberRenew:
            {
                var renew = Payload<MemberRenewOp>(c.Op);
                var subscription = await Members(c.Clock).RenewAsync(renew.MemberId, renew.PlanId, renew.Payment, c.StaffId, Pinned(c, renew.Price), ct);
                CheckChained(c, renew.MemberId, renew.ExpectedStart, subscription);
                c.Effects.Members.Add((renew.MemberId, MemberChangeKind.Renewed));
                return new SyncOpOutcome(MemberId: renew.MemberId, SubscriptionId: subscription.Id, StartDate: subscription.StartDate, EndDate: subscription.EndDate);
            }

            case SyncOpKinds.TrainerService:
            {
                var service = Payload<TrainerServiceOp>(c.Op);
                var subscription = await Members(c.Clock).AddPrivateServiceAsync(service.TrainerId, service.Months, service.Payment, c.StaffId, Pinned(c, service.Price), ct);
                CheckChained(c, service.TrainerId, service.ExpectedStart, subscription);
                c.Effects.Members.Add((service.TrainerId, MemberChangeKind.PrivateServiceChanged));
                return new SyncOpOutcome(MemberId: service.TrainerId, SubscriptionId: subscription.Id, StartDate: subscription.StartDate, EndDate: subscription.EndDate);
            }

            case SyncOpKinds.MemberQr:
            {
                var qr = Payload<MemberQrOp>(c.Op);
                var code = MemberQrCode.Normalize(qr.QrCode);
                var replaced = !MemberQrCode.IsWellFormed(code) || await db.Members.AnyAsync(m => m.QrCode == code && m.Id != qr.MemberId, ct);
                var result = await Members(c.Clock).ReissueQrCodeAsync(qr.MemberId, replaced ? null : code, ct);
                if (replaced)
                {
                    db.SyncAlerts.Add(Alert(c, AlertKinds.QrCodeReplaced, qr.MemberId));
                }

                c.Effects.Members.Add((qr.MemberId, MemberChangeKind.QrCodeReissued));
                return new SyncOpOutcome(MemberId: qr.MemberId, QrCode: result.QrCode);
            }

            case SyncOpKinds.MemberPhoto:
            {
                var photo = Payload<MemberPhotoOp>(c.Op);
                var extension = PhotoStore.ExtensionFor(photo.ContentType)
                    ?? throw new DomainException("unsupported_photo_type", "Send the photo as image/jpeg or image/png.");
                var members = Members(c.Clock);
                await members.EnsureExistsAsync(photo.MemberId, ct);
                using var bytes = new MemoryStream(photo.Data ?? []);
                var file = await photos.SaveAsync(photo.MemberId, bytes, extension, ct);
                if (await members.SetPhotoAsync(photo.MemberId, file, ct) is { } old)
                {
                    c.OldPhotos.Add(old);
                }

                c.Effects.Members.Add((photo.MemberId, MemberChangeKind.PhotoChanged));
                return new SyncOpOutcome(MemberId: photo.MemberId, PhotoFile: file);
            }

            case SyncOpKinds.TrainerLink:
            {
                var link = Payload<TrainerLinkOp>(c.Op);
                var client = await db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.Id == link.MemberId, ct)
                    ?? throw new NotFoundException("member_not_found", $"Member {link.MemberId} does not exist.");
                if (client.PrivateTrainerId == link.TrainerId)
                {
                    return new SyncOpOutcome(MemberId: link.MemberId, Changed: false);
                }

                await Members(c.Clock).LinkClientAsync(link.TrainerId, link.MemberId, ct);
                c.Effects.Members.Add((link.MemberId, MemberChangeKind.TrainerLinkChanged));
                return new SyncOpOutcome(MemberId: link.MemberId);
            }

            case SyncOpKinds.TrainerUnlink:
            {
                var link = Payload<TrainerLinkOp>(c.Op);
                var client = await db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.Id == link.MemberId, ct)
                    ?? throw new NotFoundException("member_not_found", $"Member {link.MemberId} does not exist.");
                if (client.PrivateTrainerId != link.TrainerId)
                {
                    // Already unlinked (e.g. on the other reception PC): nothing to do.
                    return new SyncOpOutcome(MemberId: link.MemberId, Changed: false);
                }

                await Members(c.Clock).UnlinkClientAsync(link.TrainerId, link.MemberId, ct);
                c.Effects.Members.Add((link.MemberId, MemberChangeKind.TrainerLinkChanged));
                return new SyncOpOutcome(MemberId: link.MemberId);
            }

            case SyncOpKinds.SaleCreate:
            {
                var sale = Payload<SaleCreateOp>(c.Op);
                var stock = new StockService(db, c.Clock);
                var receipt = await new SalesService(db, c.Clock, stock, Rates(c.Clock))
                    .CreateAsync(sale.Sale, c.StaffId, new SaleOptions(c.Op.Offline, sale.LocalNumber, c.Op.Offline ? sale.Prices : null), ct);
                var ids = receipt.Lines.Select(l => l.ProductId).Distinct().ToList();
                if (c.Op.Offline)
                {
                    await AlertNegativeStockAsync(c, stock, ids, ct);
                    await AlertSaleAfterShiftCloseAsync(c, receipt, ct);
                }

                c.Effects.Receipts.Add(receipt);
                c.Effects.Products.UnionWith(ids);
                return new SyncOpOutcome(SaleId: receipt.Id, ReceiptNumber: receipt.Number, ShiftId: receipt.ShiftId);
            }

            case SyncOpKinds.StockIn:
            {
                var stockIn = Payload<StockInRequest>(c.Op);
                await new StockService(db, c.Clock).StockInAsync(stockIn, c.StaffId, ct);
                c.Effects.Products.Add(stockIn.ProductId);
                return new SyncOpOutcome();
            }

            case SyncOpKinds.StockAdjust:
            {
                var adjust = Payload<StockAdjustOp>(c.Op);
                var stock = new StockService(db, c.Clock);
                await stock.AdjustAsync(adjust.For(c.Op.Offline), c.StaffId, allowNegative: c.Op.Offline, ct);
                if (c.Op.Offline)
                {
                    await AlertNegativeStockAsync(c, stock, [adjust.Adjustment.ProductId], ct);
                }

                c.Effects.Products.Add(adjust.Adjustment.ProductId);
                return new SyncOpOutcome();
            }

            case SyncOpKinds.AttendancePunch:
            {
                // A staff punch at the reception kiosk (maybe offline), applied as of its time with the 2-minute same punch rule.
                var punch = Payload<AttendancePunchOp>(c.Op);
                var result = await new AttendanceService(db, c.Clock).PunchAsync(punch.Punch, ct);
                if (result.Outcome == PunchOutcome.Recorded && result.Punch is { } recorded)
                {
                    c.Effects.Punches.Add(recorded with { StationId = c.Request.StationId });
                }

                return new SyncOpOutcome(PunchId: result.Punch?.Id);
            }

            case SyncOpKinds.MemberDelete:
            {
                var delete = Payload<MemberDeleteOp>(c.Op);
                var changed = await Members(c.Clock).DeleteAsync(delete.MemberId, delete.Note, c.StaffId, c.Request.StationName, ct);
                c.Effects.Members.Add((delete.MemberId, MemberChangeKind.Deleted));
                return new SyncOpOutcome(MemberId: delete.MemberId, Changed: changed);
            }

            case SyncOpKinds.MemberRestore:
            {
                var restore = Payload<MemberRestoreOp>(c.Op);
                var changed = await Members(c.Clock).RestoreAsync(restore.MemberId, c.StaffId, c.Request.StationName, ct);
                c.Effects.Members.Add((restore.MemberId, MemberChangeKind.Restored));
                return new SyncOpOutcome(MemberId: restore.MemberId, Changed: changed);
            }

            case SyncOpKinds.ShiftOpen:
            {
                var open = Payload<OpenShiftRequest>(c.Op);
                var settings = new SettingsService(db, c.Clock);
                var shift = await new ShiftService(db, c.Clock, settings, new CurrencyService(db, c.Clock)).OpenAsync(open, c.StaffId, ct);
                return new SyncOpOutcome(ShiftId: shift.Id);
            }

            case SyncOpKinds.ShiftClose:
            {
                // H2: a close made on a cafeteria PC (maybe offline), applied as of its time; the server records when it got it.
                // Its permission, cafeteria.shift-close, is checked with the others (PermissionService.ForOperation).
                var close = Payload<ShiftCloseOp>(c.Op);
                var shifts = new ShiftService(db, c.Clock, new SettingsService(db, c.Clock), new CurrencyService(db, c.Clock));
                var shiftId = await shifts.ShiftToCloseAsync(close.ShiftId, c.StaffId, ct);
                // Another cashier's shift only with cafeteria.all-sales (H2).
                var allSales = await new PermissionService(db, clock).AllowsAsync(c.StaffId, PermissionNames.CafeteriaAllSales, ct);
                await shifts.CloseAsync(shiftId, close.Close, c.StaffId, allSales, new ShiftCloseOptions(c.Op.Offline, clock.UtcNow), ct);
                return new SyncOpOutcome(ShiftId: shiftId);
            }

            case SyncOpKinds.DocumentAccept:
            {
                // H3: an acceptance recorded on a Reception PC (maybe offline), as of its time, with the station's id.
                var accept = Payload<AcceptDocumentRequest>(c.Op);
                if (accept.Id is null)
                {
                    throw new DomainException("invalid_operation", "The acceptance has no id.");
                }

                var acceptance = await new DocumentService(db, c.Clock).AcceptAsync(accept, c.StaffId, c.Request.StationName, ct);
                return new SyncOpOutcome(MemberId: acceptance.MemberId);
            }

            default:
                throw new DomainException("invalid_operation", $"Unknown operation '{c.Op.Kind}'.");
        }
    }

    /// <summary>
    /// An operation made offline keeps the price the station charged (the money taken); an online one has today's price
    /// (the station had it anyway).
    /// </summary>
    private static PinnedPrice? Pinned(OpContext c, PinnedPrice? price) => c.Op.Offline ? price : null;

    /// <summary>A renewal that does not start on the day the station showed: another renewal of the same member came first.</summary>
    private void CheckChained(OpContext c, Guid memberId, DateOnly? expected, SubscriptionDto subscription)
    {
        if (expected is { } shown && shown != subscription.StartDate)
        {
            var alert = Alert(c, AlertKinds.RenewedTwice, memberId);
            alert.Detail = string.Create(
                CultureInfo.InvariantCulture,
                $"kind={subscription.Kind};shown={shown:yyyy-MM-dd};start={subscription.StartDate:yyyy-MM-dd};end={subscription.EndDate:yyyy-MM-dd}");
            db.SyncAlerts.Add(alert);
        }
    }

    private async Task AlertNegativeStockAsync(OpContext c, StockService stock, IReadOnlyCollection<int> productIds, CancellationToken ct)
    {
        var levels = await stock.CurrentStockAsync(productIds, ct);
        foreach (var (productId, quantity) in levels.Where(l => l.Value < 0))
        {
            var alert = Alert(c, AlertKinds.NegativeStock, null);
            alert.ProductId = productId;
            alert.Detail = string.Create(CultureInfo.InvariantCulture, $"stock={quantity}");
            db.SyncAlerts.Add(alert);
        }
    }

    /// <summary>
    /// A sale made offline during a shift that the cashier closed (on another till) before the sale arrived: it is kept
    /// (in the cashier's open or next shift) and the admin gets one alert per closed shift, till and currency with the
    /// number of such sales and their total.
    /// </summary>
    private async Task AlertSaleAfterShiftCloseAsync(OpContext c, ReceiptDto receipt, CancellationToken ct)
    {
        var closed = await db.Shifts.AsNoTracking()
            .Where(s => s.CashierId == c.StaffId && s.Id != receipt.ShiftId && s.OpenedAt <= c.At && s.ClosedAt != null && s.ClosedAt > c.At)
            .OrderByDescending(s => s.ClosedAt)
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync(ct);
        if (closed is not { } shiftId)
        {
            return;
        }

        var station = Truncate(c.Request.StationName, SyncOperationRecord.StationMaxLength);
        var prefix = string.Create(CultureInfo.InvariantCulture, $"shift={shiftId};currency={receipt.PriceCurrency};");
        var alert = await db.SyncAlerts
            .Where(a => a.Kind == AlertKinds.SalesAfterShiftClose && a.ResolvedAt == null && a.StaffId == c.StaffId && a.Station == station
                        && a.Detail != null && a.Detail.StartsWith(prefix))
            .FirstOrDefaultAsync(ct);
        if (alert is null)
        {
            alert = Alert(c, AlertKinds.SalesAfterShiftClose, null);
            db.SyncAlerts.Add(alert);
        }

        var (count, total) = LateSales(alert.Detail);
        alert.At = clock.UtcNow;
        alert.Detail = string.Create(CultureInfo.InvariantCulture, $"{prefix}count={count + 1};total={RowCodec.Normalize(total + receipt.Total)}");
    }

    private static (int Count, decimal Total) LateSales(string? detail)
    {
        var parts = (detail ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .Where(p => p.Length == 2)
            .ToDictionary(p => p[0], p => p[1], StringComparer.Ordinal);
        var count = parts.TryGetValue("count", out var c) && int.TryParse(c, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
        var total = parts.TryGetValue("total", out var t) && decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out var sum) ? sum : 0m;
        return (count, total);
    }

    /// <summary>A database that cannot be reached right now (the push fails; the station sends it again later).</summary>
    private static bool IsTransient(Exception error)
    {
        for (var e = error; e is not null; e = e.InnerException)
        {
            if (e is TimeoutException or System.Data.Common.DbException { IsTransient: true })
            {
                return true;
            }
        }

        return false;
    }

    private SyncAlert Alert(OpContext c, string kind, Guid? memberId) => new()
    {
        Kind = kind,
        At = clock.UtcNow,
        Station = Truncate(c.Request.StationName, SyncOperationRecord.StationMaxLength),
        OpId = c.Op.OpId,
        OpKind = Truncate(c.Op.Kind, SyncOperationRecord.KindMaxLength),
        MemberId = memberId,
        StaffId = c.StaffId,
    };

    /// <summary>Who made the operation: the staff member the station says, when he may do it; otherwise who sent it.</summary>
    private async Task<int> StaffForAsync(int requested, string scope, int submittedById, CancellationToken ct)
    {
        if (requested == submittedById)
        {
            return requested;
        }

        var allowed = await new PermissionService(db, clock).AllowsAsync(requested, PermissionService.ForScope(scope), ct);
        return allowed ? requested : submittedById;
    }

    private static T Payload<T>(SyncOperationDto op) =>
        op.Payload.Deserialize<T>(GymJson.Options) ?? throw new DomainException("invalid_operation", "The operation has no data.");

    /// <summary>The member an operation is about (for the alert of a refused one), when its payload names one.</summary>
    private static Guid? MemberOf(SyncOperationDto op)
    {
        if (op.Payload.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var name in new[] { "memberId", "trainerId" })
        {
            if (op.Payload.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out var id))
            {
                return id;
            }
        }

        return null;
    }

    private MemberService Members(GymClock at)
    {
        var settings = new SettingsService(db, at);
        return new MemberService(db, at, settings, new ExchangeRateService(db, at, settings));
    }

    private ExchangeRateService Rates(GymClock at) => new(db, at, new SettingsService(db, at));

    private static string? Truncate(string? text, int max) => text is { Length: > 0 } t && t.Length > max ? t[..max] : text;

    private sealed record OpContext(
        SyncPushRequest Request, SyncOperationDto Op, GymClock Clock, DateTime At, int StaffId, LiveEffects Effects, List<string> OldPhotos);
}

/// <summary>What the pushed operations changed, for the live events the API sends afterwards.</summary>
public sealed class LiveEffects
{
    public List<(Guid MemberId, MemberChangeKind Kind)> Members { get; } = [];

    public List<CheckInResultDto> CheckIns { get; } = [];

    public List<ReceiptDto> Receipts { get; } = [];

    public HashSet<int> Products { get; } = [];

    public List<PunchDto> Punches { get; } = [];
}

public sealed record PushResult(SyncPushResponse Response, LiveEffects Effects);
