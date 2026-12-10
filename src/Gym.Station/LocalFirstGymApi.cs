using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Gym.Infrastructure.Storage;

namespace Gym.Station;

/// <summary>What a local-first station needs to open its database and talk to the server.</summary>
/// <param name="DatabasePath">The station database file (<c>%ProgramData%\TitanFit\local\reception.db</c>).</param>
/// <param name="Scope">Reception or Cafeteria.</param>
/// <param name="Key">The database key (DPAPI on the gym PCs).</param>
/// <param name="Remote">The server (also the sync transport).</param>
/// <param name="AppPermission">
/// The permission that opens this app (H2: <c>app.reception</c> / <c>app.cafeteria</c>); an offline login without it is
/// not remembered and the sync revokes one that lost it.
/// </param>
public sealed record LocalFirstOptions(
    string DatabasePath,
    ModelScope Scope,
    IStationKeySource Key,
    GymApiClient Remote,
    string AppPermission,
    TimeProvider? Time = null)
{
    /// <summary>The app permission of a station scope.</summary>
    public static string AppPermissionFor(ModelScope scope) =>
        scope == ModelScope.Cafeteria ? PermissionNames.AppCafeteria : PermissionNames.AppReception;
}

/// <summary>
/// The <see cref="IGymApi"/> of a Reception or Cafeteria PC (docs/PLAN.md, "Local-first storage and sync"): every read comes
/// from the station's encrypted database (the same services as the server, so the same search, statuses and totals);
/// every change is applied there and queued, and sent to the server at once (online: the screen gets the server's answer,
/// its numbers or its refusal, like before) or when the connection is back. Admin-only and setup calls go to the server.
/// The pages do not change: they call <c>Context.Api</c> as before.
/// </summary>
public sealed partial class LocalFirstGymApi : ILocalFirstApi, IAsyncDisposable
{
    private readonly StationStore store;
    private readonly SyncEngine engine;
    private readonly GymApiClient remote;
    private readonly string appPermission;
    private readonly TimeProvider time;
    private StaffDto? me;
    private string? currentUsername;
    private StationLive? live;
    private IGymApi? serverApi;

    private LocalFirstGymApi(StationStore store, SyncEngine engine, GymApiClient remote, string appPermission, TimeProvider time)
    {
        this.store = store;
        this.engine = engine;
        this.remote = remote;
        this.appPermission = appPermission;
        this.time = time;
        engine.SessionRevoked += (_, _) => SessionExpired?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? SessionExpired;

    public static async Task<LocalFirstGymApi> OpenAsync(LocalFirstOptions options, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var time = options.Time ?? TimeProvider.System;
        var store = await StationStore.OpenAsync(options.DatabasePath, options.Scope, options.Key, ct);
        var engine = await SyncEngine.CreateAsync(store, options.Remote, time, ct);
        engine.AppPermission = options.AppPermission;
        var api = new LocalFirstGymApi(store, engine, options.Remote, options.AppPermission, time);
        api.AttachNetwork();
        engine.Start();
        return api;
    }

    public StationStore Store => store;

    /// <inheritdoc />
    public IGymApi Server => serverApi ??= OnlineGymApi.Create(remote, engine);

    public SyncEngine Engine => engine;

    public ISyncStatus Sync => engine;

    /// <summary>The station name sent with the operations (from station.json).</summary>
    public string StationName
    {
        get => engine.StationName;
        set => engine.StationName = value;
    }

    public string? AccessToken
    {
        get => remote.AccessToken;
        set => remote.AccessToken = value;
    }

    public Uri? BaseAddress => remote.BaseAddress;

    public ILiveConnection WrapLive(ILiveConnection server)
    {
        live = new StationLive(server, engine);
        return live;
    }

    public async Task<bool> EnsureInitialSyncAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var done = await store.GetMetaAsync(MetaKeys.InitialSyncDone, ct) == "1";
        if (done && string.IsNullOrEmpty(remote.AccessToken))
        {
            // Signed in offline on a PC that has its copy: work with it, sync in the background when the server is back.
            engine.RequestSync();
            return true;
        }

        progress?.Report("data");
        if (!await engine.SyncNowAsync(ct))
        {
            return done;
        }

        if (store.Scope == ModelScope.Reception)
        {
            var photos = 0;
            int got;
            while ((got = await engine.DownloadPhotosAsync(100, ct)) > 0)
            {
                photos += got;
                progress?.Report("photos " + photos.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        await store.SetMetaAsync(MetaKeys.InitialSyncDone, "1", ct);
        return true;
    }

    public async ValueTask DisposeAsync()
    {
        await engine.DisposeAsync();
        store.Dispose();
    }

    // Health, login, first run

    public Task<HealthResponse> GetHealthAsync(CancellationToken cancellationToken = default) => remote.GetHealthAsync(cancellationToken);

    /// <summary>
    /// Online: the server's login; the password is remembered on this PC (a protected verifier) for an offline login, and
    /// kept in memory for this session to log in again when the token runs out. Server unreachable: only staff who signed
    /// in online on this PC before, with the same password (<c>offline_login_unavailable</c> for anyone else); H2: his
    /// permissions come from this PC's copy (the app opens only with its app permission).
    /// </summary>
    public async Task<LoginResponse> LoginAsync(string username, string password, CancellationToken ct = default)
    {
        try
        {
            var login = await remote.LoginAsync(username, password, ct);
            engine.MarkOnline();
            me = login.Staff;
            currentUsername = username;
            engine.SetCredentials(username, password);
            await using (var connection = store.OpenConnection())
            {
                if (login.Access?.Allows(appPermission) == true)
                {
                    await Bookkeeping.RememberLoginAsync(connection, username, login.Staff, password, engine.UtcNow, TokenClaims.Stamp(login.Token), ct);
                }
                else
                {
                    await Bookkeeping.ForgetLoginAsync(connection, username, ct);
                }
            }

            engine.RequestSync();
            return login;
        }
        catch (GymApiException e) when (e.StatusCode == HttpStatusCode.Unauthorized)
        {
            await using (var connection = store.OpenConnection())
            {
                await Bookkeeping.ForgetLoginAsync(connection, username, ct);
            }

            throw;
        }
        catch (Exception e) when (SyncEngine.IsServerFailure(e, ct))
        {
            // No answer, or an error page (a 5xx while the server restarts): the offline login, as when it is unplugged.
            engine.MarkOffline();
            Bookkeeping.OfflineLogin? offline;
            bool known;
            await using (var connection = store.OpenConnection())
            {
                known = await Bookkeeping.HasLoginAsync(connection, username, ct);
                offline = known ? await Bookkeeping.VerifyLoginAsync(connection, username, password, ct) : null;
            }

            if (!known)
            {
                throw new GymApiException(
                    HttpStatusCode.ServiceUnavailable, "offline_login_unavailable",
                    "The server cannot be reached. Only staff who signed in on this PC before can sign in while offline.");
            }

            if (offline is null)
            {
                throw new GymApiException(HttpStatusCode.Unauthorized, "invalid_login", "Wrong username or password.");
            }

            var staff = await ReadAsync(db => db.Staff.AsNoTracking().FirstOrDefaultAsync(s => s.Id == offline.StaffId, ct), ct);
            me = staff is null
                ? new StaffDto(offline.StaffId, offline.FullName, null, StaffType.Reception, true, StaffMember.NormalizeUsername(username), offline.Role, true, engine.UtcNow, null)
                : StaffService.ToDto(staff) with { Role = offline.Role, CanLogIn = true };
            currentUsername = username;
            engine.SetCredentials(username, password);
            return new LoginResponse("", engine.UtcNow.AddHours(12), me, await LocalAccessAsync(offline.StaffId, ct));
        }
    }

    public void Logout()
    {
        remote.Logout();
        engine.SetCredentials(null, null);
        me = null;
        currentUsername = null;
    }

    public Task<StaffDto> GetMeAsync(CancellationToken ct = default) =>
        Task.FromResult(me ?? throw new GymApiException(HttpStatusCode.Unauthorized, null, "Not logged in."));

    public async Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct = default)
    {
        await engine.OnlineAsync(async c =>
        {
            await remote.ChangePasswordAsync(currentPassword, newPassword, c);
            return true;
        }, ct);
        if (me is not null && currentUsername is not null)
        {
            // The password change gave the login a new security stamp: it is taken at the next login of the sync.
            await using var connection = store.OpenConnection();
            await Bookkeeping.RememberLoginAsync(connection, currentUsername, me, newPassword, engine.UtcNow, null, ct);
            engine.SetCredentials(currentUsername, newPassword);
        }
    }

    public Task<SetupStatusResponse> GetSetupStatusAsync(CancellationToken ct = default) => remote.GetSetupStatusAsync(ct);

    public Task<LoginResponse> SetupAdminAsync(SetupAdminRequest request, CancellationToken ct = default) => remote.SetupAdminAsync(request, ct);

    // Members (Reception)

    public Task<PagedResult<MemberSummary>> SearchMembersAsync(
        string? query = null, SubscriptionStatus? status = null, MemberType? type = null, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        ReadAsync((db, clock) => Members(db, clock).SearchAsync(query, status, type, page, pageSize, ct), ct);

    public Task<MemberDto> GetMemberAsync(Guid id, CancellationToken ct = default) =>
        ReadAsync((db, clock) => Members(db, clock).GetAsync(id, ct), ct);

    public async Task<MemberDto> CreateMemberAsync(CreateMemberRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = Guid.CreateVersion7();
        var price = request.PlanId is { } planId ? await PlanPriceAsync(planId, ct) : null;
        var result = await WriteAsync(
            SyncOpKinds.MemberCreate, new MemberCreateOp(id, MemberQrCode.Generate(), request, price),
            Member.JoinNames(request.FirstName, request.FatherName, request.LastName), ct: ct);
        var member = result.Applied ? await GetMemberAsync(id, ct) : (MemberDto)result.Local!;
        Announce(result, () => live?.PublishMemberChanged(id, MemberChangeKind.Created));
        return member;
    }

    /// <summary>
    /// The edit carries the member's version from when the form loaded him (<see cref="UpdateMemberRequest.BaseVersion"/>,
    /// <see cref="MemberDto.Version"/>): a change that came from another PC while the form was open is then seen as a
    /// conflict. Without it, the version on this PC now.
    /// </summary>
    public async Task<MemberDto> UpdateMemberAsync(Guid id, UpdateMemberRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var baseVersion = request.BaseVersion ?? await ReadAsync(
            db => db.Members.AsNoTracking().Where(m => m.Id == id).Select(m => EF.Property<long>(m, SyncTables.RowVersion)).FirstOrDefaultAsync(ct), ct);
        var result = await WriteAsync(
            SyncOpKinds.MemberUpdate, new MemberUpdateOp(id, request with { BaseVersion = null }, baseVersion > 0 ? baseVersion : null),
            Member.JoinNames(request.FirstName, request.FatherName, request.LastName), ct: ct);
        Announce(result, () => live?.PublishMemberChanged(id, MemberChangeKind.Updated));
        return await GetMemberAsync(id, ct);
    }

    public async Task<SubscriptionDto> RenewMemberAsync(Guid id, int planId, PaymentRequest? payment = null, CancellationToken ct = default)
    {
        var expected = await ExpectedStartAsync(id, SubscriptionKind.Membership, ct);
        var result = await WriteAsync(
            SyncOpKinds.MemberRenew, new MemberRenewOp(id, planId, payment, expected, await PlanPriceAsync(planId, ct)), await NameOfAsync(id, ct), ct: ct);
        Announce(result, () => live?.PublishMemberChanged(id, MemberChangeKind.Renewed));
        return await ServerSubscriptionAsync(id, result, ct);
    }

    public Task<IReadOnlyList<SubscriptionDto>> GetMemberSubscriptionsAsync(Guid id, CancellationToken ct = default) =>
        ReadAsync((db, clock) => Members(db, clock).GetSubscriptionsAsync(id, ct), ct);

    public async Task<QrCodeResponse> ReissueQrCodeAsync(Guid id, CancellationToken ct = default)
    {
        var code = MemberQrCode.Generate();
        var result = await WriteAsync(SyncOpKinds.MemberQr, new MemberQrOp(id, code), await NameOfAsync(id, ct), ct: ct);
        Announce(result, () => live?.PublishMemberChanged(id, MemberChangeKind.QrCodeReissued));
        return new QrCodeResponse(result.Server?.Outcome?.QrCode ?? code);
    }

    public async Task UploadMemberPhotoAsync(Guid id, byte[] image, string contentType, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (PhotoStore.ExtensionFor(contentType) is null)
        {
            throw new GymApiException(HttpStatusCode.BadRequest, "unsupported_photo_type", "Send the photo as image/jpeg or image/png.");
        }

        if (image.Length > PhotoStore.MaxBytes)
        {
            throw new GymApiException(HttpStatusCode.BadRequest, "photo_too_large", "The photo can be at most 5 MB.");
        }

        var result = await WriteAsync(SyncOpKinds.MemberPhoto, new MemberPhotoOp(id, contentType, image), await NameOfAsync(id, ct), ct: ct);
        Announce(result, () => live?.PublishMemberChanged(id, MemberChangeKind.PhotoChanged));
    }

    public async Task<byte[]?> GetMemberPhotoAsync(Guid id, CancellationToken ct = default)
    {
        await using var connection = store.OpenConnection();
        return await Bookkeeping.PhotoAsync(connection, id, ct) is { Bytes.Length: > 0 } photo ? photo.Bytes : null;
    }

    /// <summary>
    /// v0.8: a staff photo from this Reception PC's copy (downloaded with the sync, so the kiosk card has it offline too);
    /// null when he has none or it has not arrived yet. A Cafeteria PC keeps no photos: it asks the server.
    /// </summary>
    public async Task<byte[]?> GetStaffPhotoAsync(int id, CancellationToken ct = default)
    {
        if (store.Scope != ModelScope.Reception)
        {
            return await engine.OnlineAsync(c => remote.GetStaffPhotoAsync(id, c), ct);
        }

        await using var connection = store.OpenConnection();
        return await Bookkeeping.StaffPhotoAsync(connection, id, ct) is { Length: > 0 } bytes ? bytes : null;
    }

    /// <summary>v0.8: the staff photo is set in the Admin app (needs the server).</summary>
    public Task<StaffDto> UploadStaffPhotoAsync(int id, byte[] image, string contentType, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UploadStaffPhotoAsync(id, image, contentType, c), ct);

    public Task<StaffDto> DeleteStaffPhotoAsync(int id, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.DeleteStaffPhotoAsync(id, c), ct);

    /// <summary>A member or staff photo URL is answered from this PC's photo cache; any other URL from the server.</summary>
    public async Task<byte[]> GetBytesAsync(string relativeUrl, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(relativeUrl);
        if (PhotoUrl().Match(relativeUrl) is { Success: true } match && Guid.TryParse(match.Groups[1].Value, out var memberId))
        {
            return await GetMemberPhotoAsync(memberId, ct)
                ?? throw new GymApiException(HttpStatusCode.NotFound, "photo_not_found", "This member has no photo on this PC yet.");
        }

        if (store.Scope == ModelScope.Reception
            && StaffPhotoUrl().Match(relativeUrl) is { Success: true } staffMatch
            && int.TryParse(staffMatch.Groups[1].Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var staffId))
        {
            return await GetStaffPhotoAsync(staffId, ct)
                ?? throw new GymApiException(HttpStatusCode.NotFound, "photo_not_found", "This staff member has no photo on this PC yet.");
        }

        return await engine.OnlineAsync(c => remote.GetBytesAsync(relativeUrl, c), ct);
    }

    // Check-in

    public async Task<CheckInResultDto> CheckInAsync(CheckInRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var summary = request.Code ?? (request.MemberNo is { } number ? MemberNumber.Format(number) : null);
        var result = await WriteAsync(SyncOpKinds.CheckIn, request, summary, waitForServer: false, ct: ct);
        var checkIn = (CheckInResultDto)result.Local!;
        if (!checkIn.SameEntry)
        {
            live?.PublishCheckIn(checkIn);
        }

        return checkIn;
    }

    public Task<IReadOnlyList<CheckInResultDto>> GetCheckInsAsync(DateOnly? from = null, DateOnly? to = null, Guid? memberId = null, CancellationToken ct = default) =>
        ReadAsync((db, clock) => new CheckInService(db, clock, new SettingsService(db, clock))
            .ListAsync(from ?? clock.Today, to ?? from ?? clock.Today, memberId, ct), ct);

    // Plans

    public Task<IReadOnlyList<PlanDto>> GetPlansAsync(bool includeInactive = false, CancellationToken ct = default) =>
        ReadAsync((db, clock) => new PlanService(db, new SettingsService(db, clock)).ListAsync(includeInactive, ct), ct);

    public Task<PlanDto> CreatePlanAsync(SavePlanRequest request, CancellationToken ct = default) => OnlineThenSync(c => remote.CreatePlanAsync(request, c), ct);

    public Task<PlanDto> UpdatePlanAsync(int id, SavePlanRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UpdatePlanAsync(id, request, c), ct);

    // Private trainers

    public Task<IReadOnlyList<PrivateTrainerDto>> GetPrivateTrainersAsync(CancellationToken ct = default) =>
        ReadAsync((db, clock) => Members(db, clock).ListPrivateTrainersAsync(ct), ct);

    public Task<IReadOnlyList<MemberSummary>> GetPrivateTrainerClientsAsync(Guid trainerId, CancellationToken ct = default) =>
        ReadAsync((db, clock) => Members(db, clock).ListClientsAsync(trainerId, ct), ct);

    public async Task LinkClientAsync(Guid trainerId, Guid memberId, CancellationToken ct = default)
    {
        var result = await WriteAsync(SyncOpKinds.TrainerLink, new TrainerLinkOp(trainerId, memberId), await NameOfAsync(memberId, ct), ct: ct);
        Announce(result, () => live?.PublishMemberChanged(memberId, MemberChangeKind.TrainerLinkChanged));
    }

    public async Task UnlinkClientAsync(Guid trainerId, Guid memberId, CancellationToken ct = default)
    {
        var result = await WriteAsync(SyncOpKinds.TrainerUnlink, new TrainerLinkOp(trainerId, memberId), await NameOfAsync(memberId, ct), ct: ct);
        Announce(result, () => live?.PublishMemberChanged(memberId, MemberChangeKind.TrainerLinkChanged));
    }

    public async Task<SubscriptionDto> AddPrivateServiceAsync(Guid trainerId, int months, PaymentRequest? payment = null, CancellationToken ct = default)
    {
        var expected = await ExpectedStartAsync(trainerId, SubscriptionKind.PrivateTraining, ct);
        var fee = await GetSettingsAsync(ct);
        var price = months is >= 1 and <= MemberService.MaxPrivateServiceMonths
            ? new PinnedPrice(PrivateTrainingRules.CalculatePrice(months, fee.PrivateTrainingMonthlyFee), fee.InputCurrency)
            : null;
        var result = await WriteAsync(
            SyncOpKinds.TrainerService, new TrainerServiceOp(trainerId, months, payment, expected, price), await NameOfAsync(trainerId, ct), ct: ct);
        Announce(result, () => live?.PublishMemberChanged(trainerId, MemberChangeKind.PrivateServiceChanged));
        return await ServerSubscriptionAsync(trainerId, result, ct);
    }

    // Staff and ratings (Admin, online)

    public Task<IReadOnlyList<StaffDto>> GetStaffAsync(StaffType? type = null, bool includeInactive = true, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetStaffAsync(type, includeInactive, c), ct);

    public Task<StaffDto> GetStaffMemberAsync(int id, CancellationToken ct = default) => engine.OnlineAsync(c => remote.GetStaffMemberAsync(id, c), ct);

    public Task<StaffDto> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct = default) => OnlineThenSync(c => remote.CreateStaffAsync(request, c), ct);

    public Task<StaffDto> UpdateStaffAsync(int id, UpdateStaffRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UpdateStaffAsync(id, request, c), ct);

    public Task ResetStaffPasswordAsync(int id, string newPassword, CancellationToken ct = default) =>
        OnlineThenSync(async c =>
        {
            await remote.ResetStaffPasswordAsync(id, newPassword, c);
            return true;
        }, ct);

    public Task<IReadOnlyList<RatingDto>> GetRatingsAsync(int staffId, CancellationToken ct = default) => engine.OnlineAsync(c => remote.GetRatingsAsync(staffId, c), ct);

    public Task<RatingDto> SetRatingAsync(int staffId, int year, int month, SetRatingRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.SetRatingAsync(staffId, year, month, request, c), ct);

    public Task<IReadOnlyList<RatingDto>> GetMonthRatingsAsync(int year, int month, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetMonthRatingsAsync(year, month, c), ct);

    // Cafeteria: categories and products

    public Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeInactive = false, CancellationToken ct = default) =>
        ReadAsync((db, clock) => Products(db, clock).ListCategoriesAsync(includeInactive, ct), ct);

    public Task<CategoryDto> CreateCategoryAsync(SaveCategoryRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.CreateCategoryAsync(request, c), ct);

    public Task<CategoryDto> UpdateCategoryAsync(int id, SaveCategoryRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UpdateCategoryAsync(id, request, c), ct);

    public Task<IReadOnlyList<ProductDto>> GetProductsAsync(string? query = null, int? categoryId = null, bool includeInactive = false, CancellationToken ct = default) =>
        ReadAsync((db, clock) => Products(db, clock).ListAsync(query, categoryId, includeInactive, ct), ct);

    public Task<ProductDto> GetProductAsync(int id, CancellationToken ct = default) => ReadAsync((db, clock) => Products(db, clock).GetAsync(id, ct), ct);

    public async Task<ProductDto?> FindProductByBarcodeAsync(string barcode, CancellationToken ct = default)
    {
        try
        {
            return await ReadAsync((db, clock) => Products(db, clock).GetByBarcodeAsync(barcode, ct), ct);
        }
        catch (GymApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <summary>A new item needs the server (its id); the item is on this PC right after.</summary>
    public Task<ProductDto> CreateProductAsync(SaveProductRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.CreateProductAsync(request, c), ct);

    public Task<ProductDto> UpdateProductAsync(int id, SaveProductRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UpdateProductAsync(id, request, c), ct);

    // Cafeteria: stock

    public Task<IReadOnlyList<StockLevelDto>> GetStockAsync(bool lowOnly = false, CancellationToken ct = default) =>
        ReadAsync((db, clock) => new StockService(db, clock).GetLevelsAsync(null, lowOnly, ct), ct);

    public async Task<StockLevelDto> StockInAsync(StockInRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await WriteAsync(SyncOpKinds.StockIn, request, await ProductNameAsync(request.ProductId, ct), ct: ct);
        var level = await LevelAsync(request.ProductId, ct);
        Announce(result, () => live?.PublishStock([level]));
        return level;
    }

    /// <summary>
    /// A counted quantity is sent with the change from this PC's stock (what the person counted against): applied at once
    /// the server sets the counted quantity; applied later (offline, or the server did not answer) it applies the change,
    /// so the other till's sales meanwhile still count (<see cref="StockAdjustOp.For"/>).
    /// </summary>
    public async Task<StockLevelDto> AdjustStockAsync(StockAdjustmentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        int? countedDelta = null;
        if (request.CountedQuantity is { } counted && request.Delta is null)
        {
            countedDelta = counted - (await LevelAsync(request.ProductId, ct)).Stock;
        }

        var result = await WriteAsync(SyncOpKinds.StockAdjust, new StockAdjustOp(request, countedDelta), await ProductNameAsync(request.ProductId, ct), ct: ct);
        var level = await LevelAsync(request.ProductId, ct);
        Announce(result, () => live?.PublishStock([level]));
        return level;
    }

    public Task<IReadOnlyList<StockMovementDto>> GetStockMovementsAsync(int? productId = null, DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default) =>
        ReadAsync((db, clock) => new StockService(db, clock).ListMovementsAsync(productId, from ?? clock.Today.AddDays(-30), to ?? clock.Today, ct), ct);

    // Cafeteria: sales and shifts

    /// <summary>
    /// A sale gets this station's receipt number at once (printed when offline); online the server applies it at once
    /// (its stock rule, its official number), offline it waits (the stock may go below zero; the admin gets an alert).
    /// </summary>
    public async Task<ReceiptDto> CreateSaleAsync(CreateSaleRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string localNumber;
        await using (var connection = store.OpenConnection())
        {
            localNumber = await store.NextReceiptNumberAsync(connection, null, ct);
        }

        var items = request.Lines?.Sum(l => l.Quantity) ?? 0;
        var ids = request.Lines?.Select(l => l.ProductId).Distinct().ToList() ?? [];
        var prices = await ReadAsync(
            db => db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).Select(p => new SaleLinePrice(p.Id, p.Price, p.PriceCurrency)).ToListAsync(ct), ct);
        var result = await WriteAsync(
            SyncOpKinds.SaleCreate, new SaleCreateOp(request, localNumber, prices),
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{localNumber} · {items}"), ct: ct);
        var receipt = (ReceiptDto)result.Local!;
        if (result.Applied && result.Server!.Outcome?.SaleId is { } saleId)
        {
            receipt = await TryReadAsync((db, clock) => Sales(db, clock).GetReceiptAsync(saleId, ct), ct) ?? receipt;
        }

        if (!result.Applied)
        {
            live?.PublishSale(receipt);
            live?.PublishStock(await ReadAsync((db, clock) => new StockService(db, clock).GetLevelsAsync(receipt.Lines.Select(l => l.ProductId).ToList(), false, ct), ct));
        }

        return receipt;
    }

    public Task<ReceiptDto> GetSaleAsync(long id, CancellationToken ct = default) => ReadAsync((db, clock) => Sales(db, clock).GetReceiptAsync(id, ct), ct);

    public Task<IReadOnlyList<SaleSummaryDto>> GetSalesAsync(DateOnly? from = null, DateOnly? to = null, int? cashierId = null, CancellationToken ct = default) =>
        ReadAsync(async (db, clock) => await Sales(db, clock).ListAsync(from ?? clock.Today, to ?? from ?? clock.Today, await AllSalesAsync(db, clock, ct) ? cashierId : Me.Id, ct), ct);

    public async Task<ShiftDto> OpenShiftAsync(OpenShiftRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await WriteAsync(SyncOpKinds.ShiftOpen, request, request.Station, ct: ct);
        if (result.Applied && result.Server!.Outcome?.ShiftId is { } shiftId
            && await TryReadAsync((db, clock) => Shifts(db, clock).GetAsync(shiftId, ct), ct) is { } shift)
        {
            return shift;
        }

        return (ShiftDto)result.Local!;
    }

    public Task<ShiftDto?> GetCurrentShiftAsync(CancellationToken ct = default) =>
        ReadAsync((db, clock) => Shifts(db, clock).GetCurrentAsync(Me.Id, ct), ct);

    /// <summary>
    /// H2 (owner, 2026-12-05): closed on this PC at once, also offline (the summary and the report come from this PC's copy:
    /// "closed offline at …"), and sent through the outbox after the sales made before it, so the server's cash count
    /// has them; online the server's summary comes back (with "synced at"). A shift opened offline is sent without its
    /// provisional id: the server closes the cashier's open shift.
    /// </summary>
    public async Task<ShiftSummaryDto> CloseShiftAsync(int id, CloseShiftRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await WriteAsync(SyncOpKinds.ShiftClose, new ShiftCloseOp(id > 0 ? id : null, request), StationName, ct: ct);
        var summary = (ShiftSummaryDto)result.Local!;
        if (result.Applied && result.Server!.Outcome?.ShiftId is { } shiftId
            && await TryReadAsync(async (db, clock) => await Shifts(db, clock).GetSummaryAsync(shiftId, Me.Id, await AllSalesAsync(db, clock, ct), ct), ct) is { } synced)
        {
            return synced;
        }

        return summary;
    }

    public Task<ShiftSummaryDto> GetShiftSummaryAsync(int id, CancellationToken ct = default) =>
        ReadAsync(async (db, clock) => await Shifts(db, clock).GetSummaryAsync(id, Me.Id, await AllSalesAsync(db, clock, ct), ct), ct);

    public Task<IReadOnlyList<ShiftDto>> GetShiftsAsync(DateOnly? from = null, DateOnly? to = null, int? cashierId = null, CancellationToken ct = default) =>
        ReadAsync(async (db, clock) => await Shifts(db, clock).ListAsync(from ?? clock.Today, to ?? from ?? clock.Today, await AllSalesAsync(db, clock, ct) ? cashierId : Me.Id, ct), ct);

    // Admin (online)

    public Task<DashboardDto> GetDashboardAsync(CancellationToken ct = default) => engine.OnlineAsync(remote.GetDashboardAsync, ct);

    public Task<SubscriptionReportDto> GetSubscriptionReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetSubscriptionReportAsync(from, to, c), ct);

    public Task<AttendanceReportDto> GetAttendanceReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetAttendanceReportAsync(from, to, c), ct);

    public Task<SalesReportDto> GetSalesReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetSalesReportAsync(from, to, c), ct);

    public Task<SettingsDto> GetSettingsAsync(CancellationToken ct = default) => ReadAsync((db, clock) => new SettingsService(db, clock).GetDtoAsync(ct), ct);

    public Task<SettingsDto> UpdateSettingsAsync(SettingsDto settings, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UpdateSettingsAsync(settings, c), ct);

    public Task<CurrencyChangeResultDto> ChangeInputCurrencyAsync(ChangeCurrencyRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.ChangeInputCurrencyAsync(request, c), ct);

    public Task<IReadOnlyList<CurrencyChangeDto>> GetCurrencyChangesAsync(CancellationToken ct = default) => engine.OnlineAsync(remote.GetCurrencyChangesAsync, ct);

    // Exchange rate: offline the last rate this PC got is used.

    public Task<ExchangeRateStatusDto> GetExchangeRateAsync(CancellationToken ct = default) =>
        ReadAsync((db, clock) => new ExchangeRateService(db, clock, new SettingsService(db, clock)).GetStatusAsync(ct), ct);

    public Task<ExchangeRateDto> SetExchangeRateAsync(SetExchangeRateRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.SetExchangeRateAsync(request, c), ct);

    public Task<IReadOnlyList<ExchangeRateDto>> GetExchangeRatesAsync(DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetExchangeRatesAsync(from, to, c), ct);

    public Task<ExchangeRateDto> KeepExchangeRateAsync(CancellationToken ct = default) => OnlineThenSync(remote.KeepExchangeRateAsync, ct);

    public Task<ExchangeRateStatusDto> GetRateReminderStatusAsync(CancellationToken ct = default) => remote.GetRateReminderStatusAsync(ct);

    // Backups, alerts (Admin, online)

    public Task<BackupStatusDto> GetBackupStatusAsync(CancellationToken ct = default) => engine.OnlineAsync(remote.GetBackupStatusAsync, ct);

    public Task<IReadOnlyList<BackupFileDto>> GetBackupsAsync(CancellationToken ct = default) => engine.OnlineAsync(remote.GetBackupsAsync, ct);

    public Task<BackupRunDto> RunBackupAsync(CancellationToken ct = default) => engine.OnlineAsync(remote.RunBackupAsync, ct);

    public Task<BackupSettingsDto> GetBackupSettingsAsync(CancellationToken ct = default) => engine.OnlineAsync(remote.GetBackupSettingsAsync, ct);

    public Task<BackupSettingsDto> UpdateBackupSettingsAsync(SaveBackupSettingsRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.UpdateBackupSettingsAsync(request, c), ct);

    public Task<FingerprintKeyDto> GetFingerprintKeyAsync(CancellationToken ct = default) => engine.OnlineAsync(remote.GetFingerprintKeyAsync, ct);

    public Task<byte[]> ExportFingerprintKeyAsync(CancellationToken ct = default) => engine.OnlineAsync(remote.ExportFingerprintKeyAsync, ct);

    public Task<FingerprintKeyImportDto> ImportFingerprintKeyAsync(ImportFingerprintKeyRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.ImportFingerprintKeyAsync(request, c), ct);

    public Task<IReadOnlyList<AlertDto>> GetAlertsAsync(bool includeResolved = false, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetAlertsAsync(includeResolved, c), ct);

    public Task ResolveAlertAsync(long id, CancellationToken ct = default) =>
        engine.OnlineAsync(async c =>
        {
            await remote.ResolveAlertAsync(id, c);
            return true;
        }, ct);

    public Task<IReadOnlyList<MemberChangeDto>> GetMemberChangesAsync(Guid memberId, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetMemberChangesAsync(memberId, c), ct);

    // Plumbing

    private StaffDto Me => me ?? throw new GymApiException(HttpStatusCode.Unauthorized, null, "Not logged in.");

    /// <summary>Every cashier's sales and shifts (H2: <c>cafeteria.all-sales</c>, from this PC's copy).</summary>
    private Task<bool> AllSalesAsync(GymDbContext db, GymClock clock, CancellationToken ct) =>
        new PermissionService(db, clock).AllowsAsync(Me.Id, PermissionNames.CafeteriaAllSales, ct);

    /// <summary>A staff member's effective permissions from this PC's copy (also offline; H2).</summary>
    private Task<AccessDto> LocalAccessAsync(int staffId, CancellationToken ct) =>
        ReadAsync((db, clock) => new PermissionService(db, clock).AccessAsync(staffId, ct), ct);

    private GymClock Clock => new(time);

    private static MemberService Members(GymDbContext db, GymClock clock)
    {
        var settings = new SettingsService(db, clock);
        return new MemberService(db, clock, settings, new ExchangeRateService(db, clock, settings));
    }

    private static ProductService Products(GymDbContext db, GymClock clock) => new(db, clock, new SettingsService(db, clock));

    private static SalesService Sales(GymDbContext db, GymClock clock) =>
        new(db, clock, new StockService(db, clock), new ExchangeRateService(db, clock, new SettingsService(db, clock)));

    private static ShiftService Shifts(GymDbContext db, GymClock clock) =>
        new(db, clock, new SettingsService(db, clock), new CurrencyService(db, clock));

    private Task<T> ReadAsync<T>(Func<GymDbContext, Task<T>> read, CancellationToken ct) => ReadAsync((db, _) => read(db), ct);

    /// <summary>A read on the local database; the services' business errors come back like the server's (code and status).</summary>
    private async Task<T> ReadAsync<T>(Func<GymDbContext, GymClock, Task<T>> read, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await using var db = store.CreateContext();
        try
        {
            return await read(db, Clock);
        }
        catch (DomainException e)
        {
            throw ToApiError(e);
        }
    }

    private async Task<T?> TryReadAsync<T>(Func<GymDbContext, GymClock, Task<T>> read, CancellationToken ct)
        where T : class
    {
        try
        {
            return await ReadAsync(read, ct);
        }
        catch (GymApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    private async Task<WriteResult> WriteAsync(string kind, object payload, string? summary, bool waitForServer = true, CancellationToken ct = default)
    {
        var staff = Me;
        await EnsureAllowedAsync(PermissionService.ForOperation(kind), ct);
        WriteResult result;
        try
        {
            result = await engine.WriteAsync(kind, payload, summary, staff.Id, staff.FullName, waitForServer, ct);
        }
        catch (DomainException e)
        {
            throw ToApiError(e);
        }
        catch (DbUpdateException e)
        {
            throw new GymApiException(HttpStatusCode.Conflict, "duplicate", "The data conflicts with an existing record: " + e.InnerException?.Message);
        }

        if (result.Refused)
        {
            var server = result.Server!;
            throw new GymApiException(StatusFor(server.Code), server.Code, server.Message ?? "The server refused this.");
        }

        return result;
    }

    /// <summary>
    /// The permissions the manager set (H2: the position's set ± his overrides), from this PC's copy (also offline): 403
    /// <c>not_allowed</c> when the login may not do it. A full administrator may do everything.
    /// </summary>
    private async Task EnsureAllowedAsync(string? permission, CancellationToken ct)
    {
        if (permission is null)
        {
            return;
        }

        var staffId = Me.Id;
        if (!(await LocalAccessAsync(staffId, ct)).Allows(permission))
        {
            throw new GymApiException(HttpStatusCode.Forbidden, "not_allowed", "The manager has not allowed this for this login.");
        }
    }

    /// <summary>An online-only change (admin data, a new item); this PC's copy gets it right after.</summary>
    private async Task<T> OnlineThenSync<T>(Func<CancellationToken, Task<T>> call, CancellationToken ct)
    {
        var result = await engine.OnlineAsync(call, ct);
        await engine.SyncNowAsync(ct);
        return result;
    }

    /// <summary>When the server applied it at once, the local copy already has the server's rows: the changes are announced by the server.</summary>
    private static void Announce(WriteResult result, Action announce)
    {
        if (!result.Applied)
        {
            announce();
        }
    }

    private async Task<DateOnly> ExpectedStartAsync(Guid memberId, SubscriptionKind kind, CancellationToken ct) =>
        await ReadAsync(async (db, clock) =>
        {
            var end = await db.Subscriptions.AsNoTracking()
                .Where(s => s.MemberId == memberId && s.Kind == kind)
                .MaxAsync(s => (DateOnly?)s.EndDate, ct);
            return SubscriptionRules.GetRenewalStartDate(end, clock.Today);
        }, ct);

    private async Task<SubscriptionDto> ServerSubscriptionAsync(Guid memberId, WriteResult result, CancellationToken ct)
    {
        if (result.Applied && result.Server!.Outcome?.SubscriptionId is { } id)
        {
            var list = await GetMemberSubscriptionsAsync(memberId, ct);
            if (list.FirstOrDefault(s => s.Id == id) is { } subscription)
            {
                return subscription;
            }
        }

        return (SubscriptionDto)result.Local!;
    }

    private Task<string?> NameOfAsync(Guid memberId, CancellationToken ct) =>
        ReadAsync<string?>(async db => (await db.Members.AsNoTracking().Where(m => m.Id == memberId)
                .Select(m => new { m.FirstName, m.FatherName, m.LastName })
                .FirstOrDefaultAsync(ct)) is { } m
            ? Member.JoinNames(m.FirstName, m.FatherName, m.LastName)
            : null, ct);

    /// <summary>The plan price this station charges now (kept by the server for a payment made offline).</summary>
    private Task<PinnedPrice?> PlanPriceAsync(int planId, CancellationToken ct) =>
        ReadAsync<PinnedPrice?>(db => db.Plans.AsNoTracking().Where(p => p.Id == planId).Select(p => new PinnedPrice(p.Price, p.PriceCurrency)).FirstOrDefaultAsync(ct), ct);

    private Task<string?> ProductNameAsync(int productId, CancellationToken ct) =>
        ReadAsync<string?>(db => db.Products.AsNoTracking().Where(p => p.Id == productId).Select(p => p.NameEn).FirstOrDefaultAsync(ct), ct);

    private async Task<StockLevelDto> LevelAsync(int productId, CancellationToken ct) =>
        (await ReadAsync((db, clock) => new StockService(db, clock).GetLevelsAsync([productId], false, ct), ct)).SingleOrDefault()
        ?? throw new GymApiException(HttpStatusCode.NotFound, "product_not_found", $"Product {productId} does not exist.");

    /// <summary>A business error of a local service, as the server would answer it (status, code, problem JSON).</summary>
    public static GymApiException ToApiError(DomainException error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var status = error switch
        {
            NotFoundException => HttpStatusCode.NotFound,
            ConflictException => HttpStatusCode.Conflict,
            ForbiddenException => HttpStatusCode.Forbidden,
            _ => HttpStatusCode.BadRequest,
        };
        var problem = new Dictionary<string, object?> { ["status"] = (int)status, ["title"] = error.Message, ["code"] = error.Code };
        if (error.Details is { } details)
        {
            foreach (var (key, value) in details)
            {
                problem[key] = value;
            }
        }

        return new GymApiException(status, error.Code, error.Message, JsonSerializer.Serialize(problem, GymJson.Options));
    }

    private static HttpStatusCode StatusFor(string? code) => code switch
    {
        null => HttpStatusCode.BadRequest,
        "not_allowed" => HttpStatusCode.Forbidden,
        _ when code.EndsWith("_not_found", StringComparison.Ordinal) => HttpStatusCode.NotFound,
        _ when code.StartsWith("duplicate", StringComparison.Ordinal) || code is "trainer_has_clients" or "shift_already_open" or "prices_changed"
            => HttpStatusCode.Conflict,
        _ => HttpStatusCode.BadRequest,
    };

    [GeneratedRegex(@"^/?api/members/([0-9a-fA-F-]{36})/photo", RegexOptions.CultureInvariant)]
    private static partial Regex PhotoUrl();

    [GeneratedRegex(@"^/?api/staff/([0-9]{1,9})/photo", RegexOptions.CultureInvariant)]
    private static partial Regex StaffPhotoUrl();
}
