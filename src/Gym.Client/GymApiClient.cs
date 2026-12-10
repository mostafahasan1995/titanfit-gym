using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client;

/// <summary>
/// Typed client for the Gym.Api server. The apps talk only to the API, never to the database.
/// Set <see cref="HttpClient.BaseAddress"/> to the server, e.g. <c>http://admin-pc:5080/</c>. After
/// <see cref="LoginAsync"/> the token is sent with every request. Errors throw <see cref="GymApiException"/>.
/// </summary>
public sealed partial class GymApiClient(HttpClient http) : IGymApi, ISyncTransport
{
    private Uri? server;

    /// <summary>The bearer token of the logged-in staff member, or null.</summary>
    public string? AccessToken { get; set; }

    public Uri? BaseAddress => server ?? http.BaseAddress;

    /// <summary>
    /// Talks to the server at another address from now on (H2: a station found its server again by LAN discovery after
    /// the address changed). The login token stays.
    /// </summary>
    public void ChangeServer(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        server = address.AbsoluteUri.EndsWith('/') ? address : new Uri(address.AbsoluteUri + "/");
    }

    /// <inheritdoc />
    public event EventHandler? SessionExpired;

    // Health and login

    /// <summary>Calls <c>GET /health</c>.</summary>
    public async Task<HealthResponse> GetHealthAsync(CancellationToken cancellationToken = default)
    {
        var health = await http.GetFromJsonAsync<HealthResponse>(Resolve("health"), GymJson.Options, cancellationToken).ConfigureAwait(false);
        return health ?? throw new InvalidOperationException("The server returned an empty health response.");
    }

    public async Task<LoginResponse> LoginAsync(string username, string password, CancellationToken ct = default)
    {
        var login = await PostAsync<LoginResponse>("api/auth/login", new LoginRequest(username, password), ct).ConfigureAwait(false);
        AccessToken = login.Token;
        return login;
    }

    public void Logout() => AccessToken = null;

    public Task<StaffDto> GetMeAsync(CancellationToken ct = default) => GetAsync<StaffDto>("api/auth/me", ct);

    /// <summary>Changes the logged-in user's password. Log in again afterwards.</summary>
    public Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/auth/change-password", new ChangePasswordRequest(currentPassword, newPassword), ct);

    public Task<SetupStatusResponse> GetSetupStatusAsync(CancellationToken ct = default) => GetAsync<SetupStatusResponse>("api/setup/status", ct);

    /// <summary>First run: creates the first admin and logs in as him.</summary>
    public async Task<LoginResponse> SetupAdminAsync(SetupAdminRequest request, CancellationToken ct = default)
    {
        var login = await PostAsync<LoginResponse>("api/setup/admin", request, ct).ConfigureAwait(false);
        AccessToken = login.Token;
        return login;
    }

    // Members

    public Task<PagedResult<MemberSummary>> SearchMembersAsync(
        string? query = null, SubscriptionStatus? status = null, MemberType? type = null, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        GetAsync<PagedResult<MemberSummary>>("api/members" + Query(("q", query), ("status", status), ("type", type), ("page", page), ("pageSize", pageSize)), ct);

    public Task<MemberDto> GetMemberAsync(Guid id, CancellationToken ct = default) => GetAsync<MemberDto>($"api/members/{id}", ct);

    public Task<MemberDto> CreateMemberAsync(CreateMemberRequest request, CancellationToken ct = default) => PostAsync<MemberDto>("api/members", request, ct);

    public Task<MemberDto> UpdateMemberAsync(Guid id, UpdateMemberRequest request, CancellationToken ct = default) =>
        SendAsync<MemberDto>(HttpMethod.Put, $"api/members/{id}", request, ct);

    public Task<SubscriptionDto> RenewMemberAsync(Guid id, int planId, PaymentRequest? payment = null, CancellationToken ct = default) =>
        PostAsync<SubscriptionDto>($"api/members/{id}/renew", new RenewRequest(planId, payment), ct);

    public Task<IReadOnlyList<SubscriptionDto>> GetMemberSubscriptionsAsync(Guid id, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<SubscriptionDto>>($"api/members/{id}/subscriptions", ct);

    /// <summary>Creates a new QR code for the member. The old one stops working.</summary>
    public Task<QrCodeResponse> ReissueQrCodeAsync(Guid id, CancellationToken ct = default) =>
        PostAsync<QrCodeResponse>($"api/members/{id}/qr-code", null, ct);

    /// <param name="contentType">image/jpeg or image/png.</param>
    public async Task UploadMemberPhotoAsync(Guid id, byte[] image, string contentType, CancellationToken ct = default)
    {
        using var content = new ByteArrayContent(image);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var response = await SendCoreAsync(HttpMethod.Put, $"api/members/{id}/photo", content, ct).ConfigureAwait(false);
    }

    /// <summary>The member's photo, or null when he has none.</summary>
    public async Task<byte[]?> GetMemberPhotoAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            return await GetBytesAsync($"api/members/{id}/photo", ct).ConfigureAwait(false);
        }
        catch (GymApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <summary>The bytes at a relative URL, or null for a 404 (no photo).</summary>
    private async Task<byte[]?> GetBytesOrNullAsync(string relativeUrl, CancellationToken ct)
    {
        try
        {
            return await GetBytesAsync(relativeUrl, ct).ConfigureAwait(false);
        }
        catch (GymApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <summary>Downloads a relative URL returned by the server, such as a <c>PhotoUrl</c>.</summary>
    public async Task<byte[]> GetBytesAsync(string relativeUrl, CancellationToken ct = default)
    {
        using var response = await SendCoreAsync(HttpMethod.Get, relativeUrl, null, ct).ConfigureAwait(false);
        return await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
    }

    // Check-in

    public Task<CheckInResultDto> CheckInAsync(CheckInRequest request, CancellationToken ct = default) =>
        PostAsync<CheckInResultDto>("api/check-ins", request, ct);

    public Task<IReadOnlyList<CheckInResultDto>> GetCheckInsAsync(DateOnly? from = null, DateOnly? to = null, Guid? memberId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<CheckInResultDto>>("api/check-ins" + Query(("from", from), ("to", to), ("memberId", memberId)), ct);

    // Plans

    public Task<IReadOnlyList<PlanDto>> GetPlansAsync(bool includeInactive = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PlanDto>>("api/plans" + Query(("includeInactive", includeInactive)), ct);

    public Task<PlanDto> CreatePlanAsync(SavePlanRequest request, CancellationToken ct = default) => PostAsync<PlanDto>("api/plans", request, ct);

    public Task<PlanDto> UpdatePlanAsync(int id, SavePlanRequest request, CancellationToken ct = default) =>
        SendAsync<PlanDto>(HttpMethod.Put, $"api/plans/{id}", request, ct);

    // Private trainers

    public Task<IReadOnlyList<PrivateTrainerDto>> GetPrivateTrainersAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PrivateTrainerDto>>("api/private-trainers", ct);

    public Task<IReadOnlyList<MemberSummary>> GetPrivateTrainerClientsAsync(Guid trainerId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<MemberSummary>>($"api/private-trainers/{trainerId}/clients", ct);

    public Task LinkClientAsync(Guid trainerId, Guid memberId, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, $"api/private-trainers/{trainerId}/clients/{memberId}", null, ct);

    public Task UnlinkClientAsync(Guid trainerId, Guid memberId, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"api/private-trainers/{trainerId}/clients/{memberId}", null, ct);

    /// <summary>Buys or renews the private training service (months × the fixed monthly fee).</summary>
    public Task<SubscriptionDto> AddPrivateServiceAsync(Guid trainerId, int months, PaymentRequest? payment = null, CancellationToken ct = default) =>
        PostAsync<SubscriptionDto>($"api/private-trainers/{trainerId}/service", new PrivateServiceRequest(months, payment), ct);

    // Staff and ratings

    public Task<IReadOnlyList<StaffDto>> GetStaffAsync(StaffType? type = null, bool includeInactive = true, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<StaffDto>>("api/staff" + Query(("type", type), ("includeInactive", includeInactive)), ct);

    public Task<StaffDto> GetStaffMemberAsync(int id, CancellationToken ct = default) => GetAsync<StaffDto>($"api/staff/{id}", ct);

    public Task<StaffDto> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct = default) => PostAsync<StaffDto>("api/staff", request, ct);

    public Task<StaffDto> UpdateStaffAsync(int id, UpdateStaffRequest request, CancellationToken ct = default) =>
        SendAsync<StaffDto>(HttpMethod.Put, $"api/staff/{id}", request, ct);

    public Task ResetStaffPasswordAsync(int id, string newPassword, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, $"api/staff/{id}/password", new ResetPasswordRequest(newPassword), ct);

    /// <param name="contentType">image/jpeg or image/png.</param>
    public async Task<StaffDto> UploadStaffPhotoAsync(int id, byte[] image, string contentType, CancellationToken ct = default)
    {
        using var content = new ByteArrayContent(image);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var response = await SendCoreAsync(HttpMethod.Put, FormattableString.Invariant($"api/staff/{id}/photo"), content, ct).ConfigureAwait(false);
        return await response.Content.ReadFromJsonAsync<StaffDto>(GymJson.Options, ct).ConfigureAwait(false)
            ?? throw new GymApiException(response.StatusCode, "empty_response", "The server returned an empty response.");
    }

    public Task<StaffDto> DeleteStaffPhotoAsync(int id, CancellationToken ct = default) =>
        SendAsync<StaffDto>(HttpMethod.Delete, FormattableString.Invariant($"api/staff/{id}/photo"), null, ct);

    /// <summary>The staff photo, or null when he has none.</summary>
    public Task<byte[]?> GetStaffPhotoAsync(int id, CancellationToken ct = default) =>
        GetBytesOrNullAsync(FormattableString.Invariant($"api/staff/{id}/photo"), ct);

    public Task<IReadOnlyList<RatingDto>> GetRatingsAsync(int staffId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<RatingDto>>($"api/staff/{staffId}/ratings", ct);

    public Task<RatingDto> SetRatingAsync(int staffId, int year, int month, SetRatingRequest request, CancellationToken ct = default) =>
        SendAsync<RatingDto>(HttpMethod.Put, FormattableString.Invariant($"api/staff/{staffId}/ratings/{year}/{month}"), request, ct);

    public Task<IReadOnlyList<RatingDto>> GetMonthRatingsAsync(int year, int month, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<RatingDto>>("api/staff/ratings" + Query(("year", year), ("month", month)), ct);

    // Cafeteria: categories and products

    public Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeInactive = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<CategoryDto>>("api/product-categories" + Query(("includeInactive", includeInactive)), ct);

    public Task<CategoryDto> CreateCategoryAsync(SaveCategoryRequest request, CancellationToken ct = default) =>
        PostAsync<CategoryDto>("api/product-categories", request, ct);

    public Task<CategoryDto> UpdateCategoryAsync(int id, SaveCategoryRequest request, CancellationToken ct = default) =>
        SendAsync<CategoryDto>(HttpMethod.Put, $"api/product-categories/{id}", request, ct);

    public Task<IReadOnlyList<ProductDto>> GetProductsAsync(string? query = null, int? categoryId = null, bool includeInactive = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ProductDto>>("api/products" + Query(("q", query), ("categoryId", categoryId), ("includeInactive", includeInactive)), ct);

    public Task<ProductDto> GetProductAsync(int id, CancellationToken ct = default) => GetAsync<ProductDto>($"api/products/{id}", ct);

    /// <summary>The product with this barcode, or null.</summary>
    public async Task<ProductDto?> FindProductByBarcodeAsync(string barcode, CancellationToken ct = default)
    {
        try
        {
            return await GetAsync<ProductDto>($"api/products/by-barcode/{Uri.EscapeDataString(barcode)}", ct).ConfigureAwait(false);
        }
        catch (GymApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public Task<ProductDto> CreateProductAsync(SaveProductRequest request, CancellationToken ct = default) => PostAsync<ProductDto>("api/products", request, ct);

    public Task<ProductDto> UpdateProductAsync(int id, SaveProductRequest request, CancellationToken ct = default) =>
        SendAsync<ProductDto>(HttpMethod.Put, $"api/products/{id}", request, ct);

    // Cafeteria: stock

    public Task<IReadOnlyList<StockLevelDto>> GetStockAsync(bool lowOnly = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<StockLevelDto>>("api/stock" + Query(("lowOnly", lowOnly)), ct);

    public Task<StockLevelDto> StockInAsync(StockInRequest request, CancellationToken ct = default) => PostAsync<StockLevelDto>("api/stock/in", request, ct);

    public Task<StockLevelDto> AdjustStockAsync(StockAdjustmentRequest request, CancellationToken ct = default) =>
        PostAsync<StockLevelDto>("api/stock/adjustments", request, ct);

    public Task<IReadOnlyList<StockMovementDto>> GetStockMovementsAsync(int? productId = null, DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<StockMovementDto>>("api/stock/movements" + Query(("productId", productId), ("from", from), ("to", to)), ct);

    // Cafeteria: sales and shifts

    public Task<ReceiptDto> CreateSaleAsync(CreateSaleRequest request, CancellationToken ct = default) => PostAsync<ReceiptDto>("api/sales", request, ct);

    public Task<ReceiptDto> GetSaleAsync(long id, CancellationToken ct = default) =>
        GetAsync<ReceiptDto>(FormattableString.Invariant($"api/sales/{id}"), ct);

    public Task<IReadOnlyList<SaleSummaryDto>> GetSalesAsync(DateOnly? from = null, DateOnly? to = null, int? cashierId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<SaleSummaryDto>>("api/sales" + Query(("from", from), ("to", to), ("cashierId", cashierId)), ct);

    public Task<ShiftDto> OpenShiftAsync(OpenShiftRequest request, CancellationToken ct = default) => PostAsync<ShiftDto>("api/shifts/open", request, ct);

    /// <summary>The logged-in cashier's open shift, or null.</summary>
    public async Task<ShiftDto?> GetCurrentShiftAsync(CancellationToken ct = default)
    {
        using var response = await SendCoreAsync(HttpMethod.Get, "api/shifts/current", null, ct).ConfigureAwait(false);
        return response.StatusCode == HttpStatusCode.NoContent
            ? null
            : await response.Content.ReadFromJsonAsync<ShiftDto>(GymJson.Options, ct).ConfigureAwait(false);
    }

    public Task<ShiftSummaryDto> CloseShiftAsync(int id, CloseShiftRequest request, CancellationToken ct = default) =>
        PostAsync<ShiftSummaryDto>($"api/shifts/{id}/close", request, ct);

    public Task<ShiftSummaryDto> GetShiftSummaryAsync(int id, CancellationToken ct = default) =>
        GetAsync<ShiftSummaryDto>($"api/shifts/{id}/summary", ct);

    public Task<IReadOnlyList<ShiftDto>> GetShiftsAsync(DateOnly? from = null, DateOnly? to = null, int? cashierId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ShiftDto>>("api/shifts" + Query(("from", from), ("to", to), ("cashierId", cashierId)), ct);

    // Admin

    public Task<DashboardDto> GetDashboardAsync(CancellationToken ct = default) => GetAsync<DashboardDto>("api/dashboard", ct);

    public Task<SubscriptionReportDto> GetSubscriptionReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
        GetAsync<SubscriptionReportDto>("api/reports/subscriptions" + Query(("from", from), ("to", to)), ct);

    public Task<AttendanceReportDto> GetAttendanceReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
        GetAsync<AttendanceReportDto>("api/reports/attendance" + Query(("from", from), ("to", to)), ct);

    public Task<SalesReportDto> GetSalesReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
        GetAsync<SalesReportDto>("api/reports/sales" + Query(("from", from), ("to", to)), ct);

    public Task<SettingsDto> GetSettingsAsync(CancellationToken ct = default) => GetAsync<SettingsDto>("api/settings", ct);

    public Task<SettingsDto> UpdateSettingsAsync(SettingsDto settings, CancellationToken ct = default) =>
        SendAsync<SettingsDto>(HttpMethod.Put, "api/settings", settings, ct);

    public Task<CurrencyChangeResultDto> ChangeInputCurrencyAsync(ChangeCurrencyRequest request, CancellationToken ct = default) =>
        SendAsync<CurrencyChangeResultDto>(HttpMethod.Put, "api/settings/currency", request, ct);

    public Task<IReadOnlyList<CurrencyChangeDto>> GetCurrencyChangesAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<CurrencyChangeDto>>("api/settings/currency-changes", ct);

    public Task<ExchangeRateDto> KeepExchangeRateAsync(CancellationToken ct = default) => PostAsync<ExchangeRateDto>("api/exchange-rates/keep", null, ct);

    public Task<ExchangeRateStatusDto> GetRateReminderStatusAsync(CancellationToken ct = default) =>
        GetAsync<ExchangeRateStatusDto>("api/exchange-rates/reminder", ct);

    public Task<ExchangeRateStatusDto> GetExchangeRateAsync(CancellationToken ct = default) =>
        GetAsync<ExchangeRateStatusDto>("api/exchange-rates/current", ct);

    public Task<ExchangeRateDto> SetExchangeRateAsync(SetExchangeRateRequest request, CancellationToken ct = default) =>
        PostAsync<ExchangeRateDto>("api/exchange-rates", request, ct);

    public Task<IReadOnlyList<ExchangeRateDto>> GetExchangeRatesAsync(DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ExchangeRateDto>>("api/exchange-rates" + Query(("from", from), ("to", to)), ct);

    // Backups

    public Task<BackupStatusDto> GetBackupStatusAsync(CancellationToken ct = default) => GetAsync<BackupStatusDto>("api/backups/status", ct);

    public Task<IReadOnlyList<BackupFileDto>> GetBackupsAsync(CancellationToken ct = default) => GetAsync<IReadOnlyList<BackupFileDto>>("api/backups", ct);

    public Task<BackupRunDto> RunBackupAsync(CancellationToken ct = default) => PostAsync<BackupRunDto>("api/backups", null, ct);

    public Task<BackupSettingsDto> GetBackupSettingsAsync(CancellationToken ct = default) => GetAsync<BackupSettingsDto>("api/backups/settings", ct);

    public Task<BackupSettingsDto> UpdateBackupSettingsAsync(SaveBackupSettingsRequest request, CancellationToken ct = default) =>
        SendAsync<BackupSettingsDto>(HttpMethod.Put, "api/backups/settings", request, ct);

    public Task<FingerprintKeyDto> GetFingerprintKeyAsync(CancellationToken ct = default) => GetAsync<FingerprintKeyDto>("api/backups/fingerprint-key", ct);

    public Task<byte[]> ExportFingerprintKeyAsync(CancellationToken ct = default) => GetBytesAsync("api/backups/fingerprint-key/file", ct);

    public Task<FingerprintKeyImportDto> ImportFingerprintKeyAsync(ImportFingerprintKeyRequest request, CancellationToken ct = default) =>
        SendAsync<FingerprintKeyImportDto>(HttpMethod.Put, "api/backups/fingerprint-key", request, ct);

    // Alerts and the member change log

    public Task<IReadOnlyList<AlertDto>> GetAlertsAsync(bool includeResolved = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<AlertDto>>("api/alerts" + Query(("all", includeResolved)), ct);

    public Task ResolveAlertAsync(long id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, FormattableString.Invariant($"api/alerts/{id}/resolve"), null, ct);

    public Task<IReadOnlyList<MemberChangeDto>> GetMemberChangesAsync(Guid memberId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<MemberChangeDto>>($"api/members/{memberId}/changes", ct);

    // HR, attendance and finance (H1)

    public Task<HrSettingsDto> GetHrSettingsAsync(CancellationToken ct = default) => GetAsync<HrSettingsDto>("api/hr/settings", ct);

    public Task<HrSettingsDto> UpdateHrSettingsAsync(HrSettingsDto settings, CancellationToken ct = default) =>
        SendAsync<HrSettingsDto>(HttpMethod.Put, "api/hr/settings", settings, ct);

    public Task<IReadOnlyList<PositionDto>> GetPositionsAsync(bool includeInactive = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PositionDto>>("api/positions" + Query(("includeInactive", includeInactive)), ct);

    public Task<PositionDto> CreatePositionAsync(SavePositionRequest request, CancellationToken ct = default) =>
        PostAsync<PositionDto>("api/positions", request, ct);

    public Task<PositionDto> UpdatePositionAsync(int id, SavePositionRequest request, CancellationToken ct = default) =>
        SendAsync<PositionDto>(HttpMethod.Put, FormattableString.Invariant($"api/positions/{id}"), request, ct);

    public Task<IReadOnlyList<PositionTermsDto>> GetPositionTermsAsync(int positionId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PositionTermsDto>>(FormattableString.Invariant($"api/positions/{positionId}/terms"), ct);

    public Task<PositionTermsDto> SetPositionTermsAsync(int positionId, SetPositionTermsRequest request, CancellationToken ct = default) =>
        PostAsync<PositionTermsDto>(FormattableString.Invariant($"api/positions/{positionId}/terms"), request, ct);

    public Task<IReadOnlyList<WorkShiftDto>> GetWorkShiftsAsync(bool includeInactive = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<WorkShiftDto>>("api/work-shifts" + Query(("includeInactive", includeInactive)), ct);

    public Task<WorkShiftDto> CreateWorkShiftAsync(SaveWorkShiftRequest request, CancellationToken ct = default) =>
        PostAsync<WorkShiftDto>("api/work-shifts", request, ct);

    public Task<WorkShiftDto> UpdateWorkShiftAsync(int id, SaveWorkShiftRequest request, CancellationToken ct = default) =>
        SendAsync<WorkShiftDto>(HttpMethod.Put, FormattableString.Invariant($"api/work-shifts/{id}"), request, ct);

    public Task<IReadOnlyList<EmployeeDto>> GetEmployeesAsync(bool includeInactive = true, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<EmployeeDto>>("api/staff/hr" + Query(("includeInactive", includeInactive)), ct);

    public Task<EmployeeDto> GetEmployeeAsync(int staffId, CancellationToken ct = default) =>
        GetAsync<EmployeeDto>(FormattableString.Invariant($"api/staff/{staffId}/hr"), ct);

    public Task<EmployeeDto> UpdateEmploymentAsync(int staffId, UpdateEmploymentRequest request, CancellationToken ct = default) =>
        SendAsync<EmployeeDto>(HttpMethod.Put, FormattableString.Invariant($"api/staff/{staffId}/hr"), request, ct);

    public Task<EmployeeDto> SetStaffPayAsync(int staffId, SaveStaffPayRequest request, CancellationToken ct = default) =>
        SendAsync<EmployeeDto>(HttpMethod.Put, FormattableString.Invariant($"api/staff/{staffId}/pay"), request, ct);

    public async Task<AttendanceCardDto?> GetAttendanceCardAsync(int staffId, CancellationToken ct = default)
    {
        try
        {
            return await GetAsync<AttendanceCardDto>(FormattableString.Invariant($"api/staff/{staffId}/attendance-card"), ct).ConfigureAwait(false);
        }
        catch (GymApiException e) when (e.StatusCode == HttpStatusCode.NotFound && e.Code == "no_attendance_card")
        {
            return null;
        }
    }

    public Task<AttendanceCardDto> IssueAttendanceCardAsync(int staffId, CancellationToken ct = default) =>
        PostAsync<AttendanceCardDto>(FormattableString.Invariant($"api/staff/{staffId}/attendance-card"), null, ct);

    public Task<IReadOnlyList<ScheduleDayDto>> GetScheduleAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ScheduleDayDto>>("api/schedule" + Query(("from", from), ("to", to), ("staffId", staffId)), ct);

    public Task<ScheduleDayDto> SetScheduleDayAsync(int staffId, DateOnly date, SetScheduleDayRequest request, CancellationToken ct = default) =>
        SendAsync<ScheduleDayDto>(HttpMethod.Put, StaffDay("api/schedule", staffId, date), request, ct);

    public Task ClearScheduleDayAsync(int staffId, DateOnly date, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, StaffDay("api/schedule", staffId, date), null, ct);

    public Task<PunchResultDto> PunchAsync(PunchRequest request, CancellationToken ct = default) =>
        PostAsync<PunchResultDto>("api/attendance/punches", request, ct);

    public Task<AttendanceTodayDto> GetAttendanceTodayAsync(CancellationToken ct = default) => GetAsync<AttendanceTodayDto>("api/attendance/today", ct);

    public Task<IReadOnlyList<PunchDto>> GetPunchesAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PunchDto>>("api/attendance/punches" + Query(("from", from), ("to", to), ("staffId", staffId)), ct);

    public Task<IReadOnlyList<AttendanceDayDto>> GetAttendanceDaysAsync(
        DateOnly from, DateOnly to, int? staffId = null, bool issuesOnly = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<AttendanceDayDto>>(
            "api/attendance/days" + Query(("from", from), ("to", to), ("staffId", staffId), ("issuesOnly", issuesOnly)), ct);

    public Task<AttendanceMonthDto> GetAttendanceMonthAsync(int year, int month, CancellationToken ct = default) =>
        GetAsync<AttendanceMonthDto>(FormattableString.Invariant($"api/attendance/months/{year}/{month}"), ct);

    public Task<PunchDto> AddManualPunchAsync(ManualPunchRequest request, CancellationToken ct = default) =>
        PostAsync<PunchDto>("api/attendance/punches/manual", request, ct);

    public Task<PunchDto> MovePunchAsync(long id, MovePunchRequest request, CancellationToken ct = default) =>
        SendAsync<PunchDto>(HttpMethod.Put, FormattableString.Invariant($"api/attendance/punches/{id}"), request, ct);

    public Task VoidPunchAsync(long id, VoidPunchRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, FormattableString.Invariant($"api/attendance/punches/{id}/void"), request, ct);

    public Task<IReadOnlyList<PunchCorrectionDto>> GetPunchCorrectionsAsync(
        DateOnly? from = null, DateOnly? to = null, int? staffId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PunchCorrectionDto>>("api/attendance/corrections" + Query(("from", from), ("to", to), ("staffId", staffId)), ct);

    public Task<PunchResultDto> KioskPunchAsync(PunchRequest request, CancellationToken ct = default) =>
        PostAsync<PunchResultDto>("api/attendance/kiosk/punch", request, ct);

    public Task<AttendanceTodayDto> GetKioskTodayAsync(CancellationToken ct = default) => GetAsync<AttendanceTodayDto>("api/attendance/kiosk/today", ct);

    public Task<IReadOnlyList<FingerprintTemplateDto>> GetKioskFingerprintsAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<FingerprintTemplateDto>>("api/attendance/kiosk/fingerprints", ct);

    public Task<byte[]?> GetKioskStaffPhotoAsync(int id, CancellationToken ct = default) =>
        GetBytesOrNullAsync(FormattableString.Invariant($"api/attendance/kiosk/staff/{id}/photo"), ct);

    public Task<IReadOnlyList<OvertimeDayDto>> GetOvertimeAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<OvertimeDayDto>>("api/overtime" + Query(("from", from), ("to", to), ("staffId", staffId)), ct);

    public Task<OvertimeRequestDto> CreateOvertimeRequestAsync(CreateOvertimeRequest request, CancellationToken ct = default) =>
        PostAsync<OvertimeRequestDto>("api/overtime/requests", request, ct);

    public Task DeleteOvertimeRequestAsync(int id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, FormattableString.Invariant($"api/overtime/requests/{id}"), null, ct);

    public Task<OvertimeDayDto> ApproveOvertimeAsync(int staffId, DateOnly date, ApproveOvertimeRequest request, CancellationToken ct = default) =>
        SendAsync<OvertimeDayDto>(HttpMethod.Put, StaffDay("api/overtime/approvals", staffId, date), request, ct);

    public Task RemoveOvertimeApprovalAsync(int staffId, DateOnly date, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, StaffDay("api/overtime/approvals", staffId, date), null, ct);

    public Task<IReadOnlyList<LeaveDto>> GetLeavesAsync(DateOnly? from = null, DateOnly? to = null, int? staffId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<LeaveDto>>("api/leaves" + Query(("from", from), ("to", to), ("staffId", staffId)), ct);

    public Task<LeaveDto> CreateLeaveAsync(SaveLeaveRequest request, CancellationToken ct = default) => PostAsync<LeaveDto>("api/leaves", request, ct);

    public Task<LeaveDto> UpdateLeaveAsync(int id, SaveLeaveRequest request, CancellationToken ct = default) =>
        SendAsync<LeaveDto>(HttpMethod.Put, FormattableString.Invariant($"api/leaves/{id}"), request, ct);

    public Task DeleteLeaveAsync(int id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, FormattableString.Invariant($"api/leaves/{id}"), null, ct);

    public async Task UploadLeaveAttachmentAsync(int id, byte[] image, string contentType, CancellationToken ct = default)
    {
        using var content = new ByteArrayContent(image);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var response = await SendCoreAsync(HttpMethod.Put, FormattableString.Invariant($"api/leaves/{id}/attachment"), content, ct).ConfigureAwait(false);
    }

    public async Task<byte[]?> GetLeaveAttachmentAsync(int id, CancellationToken ct = default)
    {
        try
        {
            return await GetBytesAsync(FormattableString.Invariant($"api/leaves/{id}/attachment"), ct).ConfigureAwait(false);
        }
        catch (GymApiException e) when (e.StatusCode == HttpStatusCode.NotFound && e.Code == "no_attachment")
        {
            return null;
        }
    }

    public Task<IReadOnlyList<LeaveBalanceDto>> GetLeaveBalancesAsync(int year, int? staffId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<LeaveBalanceDto>>("api/leaves/balances" + Query(("year", year), ("staffId", staffId)), ct);

    public Task<IReadOnlyList<AbsenceDto>> GetAbsencesAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<AbsenceDto>>("api/absences" + Query(("from", from), ("to", to), ("staffId", staffId)), ct);

    public Task<AbsenceDto> SetAbsenceJustificationAsync(int staffId, DateOnly date, JustifyAbsenceRequest request, CancellationToken ct = default) =>
        SendAsync<AbsenceDto>(HttpMethod.Put, StaffDay("api/absences", staffId, date), request, ct);

    public Task<IReadOnlyList<PenaltyDto>> GetPenaltiesAsync(int? staffId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PenaltyDto>>("api/penalties" + Query(("staffId", staffId)), ct);

    public Task<IReadOnlyList<PenaltyStatusDto>> GetPenaltyOverviewAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PenaltyStatusDto>>("api/penalties/overview", ct);

    public Task<PenaltyDto> CreatePenaltyAsync(CreatePenaltyRequest request, CancellationToken ct = default) =>
        PostAsync<PenaltyDto>("api/penalties", request, ct);

    public Task DeletePenaltyAsync(int id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, FormattableString.Invariant($"api/penalties/{id}"), null, ct);

    public Task<IReadOnlyList<PayAdjustmentDto>> GetPayAdjustmentsAsync(int year, int month, int? staffId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PayAdjustmentDto>>("api/pay-adjustments" + Query(("year", year), ("month", month), ("staffId", staffId)), ct);

    public Task<PayAdjustmentDto> CreatePayAdjustmentAsync(SavePayAdjustmentRequest request, CancellationToken ct = default) =>
        PostAsync<PayAdjustmentDto>("api/pay-adjustments", request, ct);

    public Task DeletePayAdjustmentAsync(int id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, FormattableString.Invariant($"api/pay-adjustments/{id}"), null, ct);

    public Task<IReadOnlyList<PayrollSummaryDto>> GetPayrollsAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PayrollSummaryDto>>("api/payroll", ct);

    public Task<PayrollDto> GetPayrollAsync(int year, int month, CancellationToken ct = default) =>
        GetAsync<PayrollDto>(FormattableString.Invariant($"api/payroll/{year}/{month}"), ct);

    public Task<PayrollDto> PayPayrollAsync(int year, int month, PayPayrollRequest request, CancellationToken ct = default) =>
        PostAsync<PayrollDto>(FormattableString.Invariant($"api/payroll/{year}/{month}/pay"), request, ct);

    public Task<PayslipDto> GetPayslipAsync(int year, int month, int staffId, CancellationToken ct = default) =>
        GetAsync<PayslipDto>(FormattableString.Invariant($"api/payroll/{year}/{month}/staff/{staffId}"), ct);

    public Task<IReadOnlyList<ExpenseCategoryDto>> GetExpenseCategoriesAsync(bool includeInactive = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ExpenseCategoryDto>>("api/expense-categories" + Query(("includeInactive", includeInactive)), ct);

    public Task<ExpenseCategoryDto> CreateExpenseCategoryAsync(SaveExpenseCategoryRequest request, CancellationToken ct = default) =>
        PostAsync<ExpenseCategoryDto>("api/expense-categories", request, ct);

    public Task<ExpenseCategoryDto> UpdateExpenseCategoryAsync(int id, SaveExpenseCategoryRequest request, CancellationToken ct = default) =>
        SendAsync<ExpenseCategoryDto>(HttpMethod.Put, FormattableString.Invariant($"api/expense-categories/{id}"), request, ct);

    public Task<IReadOnlyList<ExpenseDto>> GetExpensesAsync(DateOnly from, DateOnly to, int? categoryId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ExpenseDto>>("api/expenses" + Query(("from", from), ("to", to), ("categoryId", categoryId)), ct);

    public Task<ExpenseDto> CreateExpenseAsync(SaveExpenseRequest request, CancellationToken ct = default) => PostAsync<ExpenseDto>("api/expenses", request, ct);

    public Task<ExpenseDto> UpdateExpenseAsync(long id, SaveExpenseRequest request, CancellationToken ct = default) =>
        SendAsync<ExpenseDto>(HttpMethod.Put, FormattableString.Invariant($"api/expenses/{id}"), request, ct);

    public Task DeleteExpenseAsync(long id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, FormattableString.Invariant($"api/expenses/{id}"), null, ct);

    public Task<ProfitReportDto> GetProfitReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
        GetAsync<ProfitReportDto>("api/reports/profit" + Query(("from", from), ("to", to)), ct);

    public Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PermissionDto>>("api/permissions", ct);

    public Task<IReadOnlyList<PermissionDto>> SetPermissionsAsync(SetPermissionsRequest request, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<PermissionDto>>(HttpMethod.Put, "api/permissions", request, ct);

    public Task<IReadOnlyList<FingerprintDto>> GetStaffFingerprintsAsync(int staffId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<FingerprintDto>>(FormattableString.Invariant($"api/staff/{staffId}/fingerprints"), ct);

    public Task<FingerprintDto> EnrollStaffFingerprintAsync(int staffId, EnrollFingerprintRequest request, CancellationToken ct = default) =>
        PostAsync<FingerprintDto>(FormattableString.Invariant($"api/staff/{staffId}/fingerprints"), request, ct);

    public Task<IReadOnlyList<FingerprintDto>> GetMemberFingerprintsAsync(Guid memberId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<FingerprintDto>>($"api/members/{memberId}/fingerprints", ct);

    public Task<FingerprintDto> EnrollMemberFingerprintAsync(Guid memberId, EnrollFingerprintRequest request, CancellationToken ct = default) =>
        PostAsync<FingerprintDto>($"api/members/{memberId}/fingerprints", request, ct);

    public Task DeleteFingerprintAsync(long id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, FormattableString.Invariant($"api/fingerprints/{id}"), null, ct);

    public Task<IReadOnlyList<FingerprintTemplateDto>> GetFingerprintTemplatesAsync(FingerprintOwner owner, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<FingerprintTemplateDto>>("api/fingerprints/templates" + Query(("owner", owner)), ct);

    // Sync (stations)

    public Task<SyncChangesDto> GetSyncChangesAsync(string scope, long since, int limit, CancellationToken ct = default) =>
        GetAsync<SyncChangesDto>("api/sync/changes" + Query(("scope", scope), ("since", since), ("limit", limit)), ct);

    public Task<SyncPushResponse> PushSyncAsync(SyncPushRequest request, CancellationToken ct = default) =>
        PostAsync<SyncPushResponse>("api/sync/push", request, ct);

    // Plumbing

    private Task<T> GetAsync<T>(string url, CancellationToken ct) => SendAsync<T>(HttpMethod.Get, url, null, ct);

    private Task<T> PostAsync<T>(string url, object? body, CancellationToken ct) => SendAsync<T>(HttpMethod.Post, url, body, ct);

    private async Task<T> SendAsync<T>(HttpMethod method, string url, object? body, CancellationToken ct)
    {
        using var content = body is null ? null : JsonContent.Create(body, body.GetType(), options: GymJson.Options);
        using var response = await SendCoreAsync(method, url, content, ct).ConfigureAwait(false);
        var result = await response.Content.ReadFromJsonAsync<T>(GymJson.Options, ct).ConfigureAwait(false);
        return result ?? throw new GymApiException(response.StatusCode, "empty_response", "The server returned an empty response.");
    }

    private async Task SendAsync(HttpMethod method, string url, object? body, CancellationToken ct)
    {
        using var content = body is null ? null : JsonContent.Create(body, body.GetType(), options: GymJson.Options);
        using var response = await SendCoreAsync(method, url, content, ct).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> SendCoreAsync(HttpMethod method, string url, HttpContent? content, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, Resolve(url)) { Content = content };
        if (!string.IsNullOrEmpty(AccessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AccessToken);
        }

        var sentToken = request.Headers.Authorization is not null;
        var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        GymApiException error;
        using (response)
        {
            error = await GymApiException.FromResponseAsync(response, ct).ConfigureAwait(false);
        }

        // A 401 on a request that carried a token means the login is no longer valid (not a wrong password).
        if (error.StatusCode == HttpStatusCode.Unauthorized && sentToken && !IsLoginUrl(url))
        {
            SessionExpired?.Invoke(this, EventArgs.Empty);
        }

        throw error;
    }

    /// <summary>A relative URL against the changed server (<see cref="ChangeServer"/>), else for the HttpClient's base address.</summary>
    private Uri Resolve(string url) => server is null ? new Uri(url, UriKind.RelativeOrAbsolute) : new Uri(server, url);

    /// <summary><c>{prefix}/{staffId}/{yyyy-MM-dd}</c>.</summary>
    private static string StaffDay(string prefix, int staffId, DateOnly date) =>
        string.Create(CultureInfo.InvariantCulture, $"{prefix}/{staffId}/{date:yyyy-MM-dd}");

    private static bool IsLoginUrl(string url) =>
        url.StartsWith("api/auth/login", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("api/setup/", StringComparison.OrdinalIgnoreCase);

    private static string Query(params (string Name, object? Value)[] parameters)
    {
        var parts = parameters
            .Where(p => p.Value is not null)
            .Select(p => Uri.EscapeDataString(p.Name) + "=" + Uri.EscapeDataString(Format(p.Value!)))
            .ToList();
        return parts.Count == 0 ? "" : "?" + string.Join("&", parts);
    }

    private static string Format(object value) => value switch
    {
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        bool flag => flag ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };
}

/// <summary>Body of <c>GET /health</c>. <see cref="ServerId"/> (H2): the server's stable id (null from an older server).</summary>
public sealed record HealthResponse(string Status, string Version, Guid? ServerId = null);
