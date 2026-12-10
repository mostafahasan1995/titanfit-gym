using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client;

/// <summary>
/// Everything the apps can ask the server, one method per endpoint (docs/PLAN.md, "API overview").
/// <see cref="GymApiClient"/> talks to the real server; <see cref="Sample.SampleGymApi"/> answers from memory
/// (smoke screenshots in CI, no server needed). Errors throw <see cref="GymApiException"/>.
/// </summary>
public partial interface IGymApi
{
    /// <summary>The bearer token of the logged-in staff member, or null.</summary>
    string? AccessToken { get; set; }

    /// <summary>The server, e.g. <c>http://admin-pc:5080/</c>.</summary>
    Uri? BaseAddress { get; }

    /// <summary>
    /// A request sent with a token was refused with 401: the token was revoked (staff deactivated, password or
    /// role changed) or expired. The apps go back to the login screen. Raised on any thread.
    /// </summary>
    event EventHandler? SessionExpired;

    // Health, login, first run

    Task<HealthResponse> GetHealthAsync(CancellationToken cancellationToken = default);

    /// <summary>Logs in and keeps the token for the next requests. Wrong login: 401 with code <c>invalid_login</c>.</summary>
    Task<LoginResponse> LoginAsync(string username, string password, CancellationToken ct = default);

    void Logout();

    Task<StaffDto> GetMeAsync(CancellationToken ct = default);

    Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct = default);

    Task<SetupStatusResponse> GetSetupStatusAsync(CancellationToken ct = default);

    /// <summary>First run: creates the first admin and logs in as him.</summary>
    Task<LoginResponse> SetupAdminAsync(SetupAdminRequest request, CancellationToken ct = default);

    // Members

    Task<PagedResult<MemberSummary>> SearchMembersAsync(
        string? query = null, SubscriptionStatus? status = null, MemberType? type = null, int page = 1, int pageSize = 20, CancellationToken ct = default);

    Task<MemberDto> GetMemberAsync(Guid id, CancellationToken ct = default);

    Task<MemberDto> CreateMemberAsync(CreateMemberRequest request, CancellationToken ct = default);

    Task<MemberDto> UpdateMemberAsync(Guid id, UpdateMemberRequest request, CancellationToken ct = default);

    /// <summary>Renews with a plan; <paramref name="payment"/> says the currency (null = US dollars).</summary>
    Task<SubscriptionDto> RenewMemberAsync(Guid id, int planId, PaymentRequest? payment = null, CancellationToken ct = default);

    Task<IReadOnlyList<SubscriptionDto>> GetMemberSubscriptionsAsync(Guid id, CancellationToken ct = default);

    /// <summary>Creates a new QR code for the member. The old one stops working.</summary>
    Task<QrCodeResponse> ReissueQrCodeAsync(Guid id, CancellationToken ct = default);

    /// <param name="contentType">image/jpeg or image/png.</param>
    Task UploadMemberPhotoAsync(Guid id, byte[] image, string contentType, CancellationToken ct = default);

    /// <summary>The member's photo, or null when he has none.</summary>
    Task<byte[]?> GetMemberPhotoAsync(Guid id, CancellationToken ct = default);

    /// <summary>Downloads a relative URL returned by the server, such as a <c>PhotoUrl</c>.</summary>
    Task<byte[]> GetBytesAsync(string relativeUrl, CancellationToken ct = default);

    // Check-in

    Task<CheckInResultDto> CheckInAsync(CheckInRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<CheckInResultDto>> GetCheckInsAsync(DateOnly? from = null, DateOnly? to = null, Guid? memberId = null, CancellationToken ct = default);

    // Plans

    Task<IReadOnlyList<PlanDto>> GetPlansAsync(bool includeInactive = false, CancellationToken ct = default);

    Task<PlanDto> CreatePlanAsync(SavePlanRequest request, CancellationToken ct = default);

    Task<PlanDto> UpdatePlanAsync(int id, SavePlanRequest request, CancellationToken ct = default);

    // Private trainers

    Task<IReadOnlyList<PrivateTrainerDto>> GetPrivateTrainersAsync(CancellationToken ct = default);

    Task<IReadOnlyList<MemberSummary>> GetPrivateTrainerClientsAsync(Guid trainerId, CancellationToken ct = default);

    Task LinkClientAsync(Guid trainerId, Guid memberId, CancellationToken ct = default);

    Task UnlinkClientAsync(Guid trainerId, Guid memberId, CancellationToken ct = default);

    /// <summary>Buys or renews the private training service (months × the fixed monthly fee).</summary>
    Task<SubscriptionDto> AddPrivateServiceAsync(Guid trainerId, int months, PaymentRequest? payment = null, CancellationToken ct = default);

    // Staff and ratings

    Task<IReadOnlyList<StaffDto>> GetStaffAsync(StaffType? type = null, bool includeInactive = true, CancellationToken ct = default);

    Task<StaffDto> GetStaffMemberAsync(int id, CancellationToken ct = default);

    Task<StaffDto> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct = default);

    Task<StaffDto> UpdateStaffAsync(int id, UpdateStaffRequest request, CancellationToken ct = default);

    Task ResetStaffPasswordAsync(int id, string newPassword, CancellationToken ct = default);

    /// <summary>v0.8: a new staff photo (image/jpeg or image/png, max 5 MB; permission <c>staff</c>). Returns him with the new <c>PhotoUrl</c>.</summary>
    Task<StaffDto> UploadStaffPhotoAsync(int id, byte[] image, string contentType, CancellationToken ct = default);

    /// <summary>v0.8: removes the staff photo (permission <c>staff</c>).</summary>
    Task<StaffDto> DeleteStaffPhotoAsync(int id, CancellationToken ct = default);

    /// <summary>v0.8: the staff photo, or null when he has none (a Reception PC answers from its own copy, also offline).</summary>
    Task<byte[]?> GetStaffPhotoAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<RatingDto>> GetRatingsAsync(int staffId, CancellationToken ct = default);

    Task<RatingDto> SetRatingAsync(int staffId, int year, int month, SetRatingRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<RatingDto>> GetMonthRatingsAsync(int year, int month, CancellationToken ct = default);

    // Cafeteria: categories and products

    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeInactive = false, CancellationToken ct = default);

    Task<CategoryDto> CreateCategoryAsync(SaveCategoryRequest request, CancellationToken ct = default);

    Task<CategoryDto> UpdateCategoryAsync(int id, SaveCategoryRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<ProductDto>> GetProductsAsync(string? query = null, int? categoryId = null, bool includeInactive = false, CancellationToken ct = default);

    Task<ProductDto> GetProductAsync(int id, CancellationToken ct = default);

    /// <summary>The product with this barcode, or null.</summary>
    Task<ProductDto?> FindProductByBarcodeAsync(string barcode, CancellationToken ct = default);

    Task<ProductDto> CreateProductAsync(SaveProductRequest request, CancellationToken ct = default);

    Task<ProductDto> UpdateProductAsync(int id, SaveProductRequest request, CancellationToken ct = default);

    // Cafeteria: stock

    Task<IReadOnlyList<StockLevelDto>> GetStockAsync(bool lowOnly = false, CancellationToken ct = default);

    Task<StockLevelDto> StockInAsync(StockInRequest request, CancellationToken ct = default);

    Task<StockLevelDto> AdjustStockAsync(StockAdjustmentRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<StockMovementDto>> GetStockMovementsAsync(int? productId = null, DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default);

    // Cafeteria: sales and shifts

    Task<ReceiptDto> CreateSaleAsync(CreateSaleRequest request, CancellationToken ct = default);

    Task<ReceiptDto> GetSaleAsync(long id, CancellationToken ct = default);

    Task<IReadOnlyList<SaleSummaryDto>> GetSalesAsync(DateOnly? from = null, DateOnly? to = null, int? cashierId = null, CancellationToken ct = default);

    Task<ShiftDto> OpenShiftAsync(OpenShiftRequest request, CancellationToken ct = default);

    /// <summary>The logged-in cashier's open shift, or null.</summary>
    Task<ShiftDto?> GetCurrentShiftAsync(CancellationToken ct = default);

    Task<ShiftSummaryDto> CloseShiftAsync(int id, CloseShiftRequest request, CancellationToken ct = default);

    Task<ShiftSummaryDto> GetShiftSummaryAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<ShiftDto>> GetShiftsAsync(DateOnly? from = null, DateOnly? to = null, int? cashierId = null, CancellationToken ct = default);

    // Admin

    Task<DashboardDto> GetDashboardAsync(CancellationToken ct = default);

    Task<SubscriptionReportDto> GetSubscriptionReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default);

    Task<AttendanceReportDto> GetAttendanceReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default);

    Task<SalesReportDto> GetSalesReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default);

    Task<SettingsDto> GetSettingsAsync(CancellationToken ct = default);

    /// <summary>Saves the settings in the current input currency (409 <c>currency_changed</c> when it changed meanwhile).</summary>
    Task<SettingsDto> UpdateSettingsAsync(SettingsDto settings, CancellationToken ct = default);

    /// <summary>
    /// Switches the input currency (Admin) and converts every price at one rate. To US dollars a rate is required
    /// (<c>exchange_rate_required</c>); the same currency again: <c>currency_unchanged</c>.
    /// </summary>
    Task<CurrencyChangeResultDto> ChangeInputCurrencyAsync(ChangeCurrencyRequest request, CancellationToken ct = default);

    /// <summary>The changes of the input currency, newest first (Admin).</summary>
    Task<IReadOnlyList<CurrencyChangeDto>> GetCurrencyChangesAsync(CancellationToken ct = default);

    // Exchange rate (Syrian pounds for 1 US dollar)

    /// <summary>The rate in use (the newest one) and whether it is today's. Any staff.</summary>
    Task<ExchangeRateStatusDto> GetExchangeRateAsync(CancellationToken ct = default);

    /// <summary>Enters today's rate (Admin). Code <c>invalid_exchange_rate</c> when it is not above 0.</summary>
    Task<ExchangeRateDto> SetExchangeRateAsync(SetExchangeRateRequest request, CancellationToken ct = default);

    /// <summary>The rates entered, newest first (Admin).</summary>
    Task<IReadOnlyList<ExchangeRateDto>> GetExchangeRatesAsync(DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default);

    /// <summary>"Keep same rate" (Admin): today's entry with the value of the rate in use. <c>no_exchange_rate</c> without one.</summary>
    Task<ExchangeRateDto> KeepExchangeRateAsync(CancellationToken ct = default);

    /// <summary>The rate status without a login, for the daily reminder on the server PC (403 <c>local_only</c> from another PC).</summary>
    Task<ExchangeRateStatusDto> GetRateReminderStatusAsync(CancellationToken ct = default);

    // Backups (Admin)

    /// <summary>Last run, last good backup, next run and the warning to show.</summary>
    Task<BackupStatusDto> GetBackupStatusAsync(CancellationToken ct = default);

    /// <summary>The backup files in the backup folder, newest first.</summary>
    Task<IReadOnlyList<BackupFileDto>> GetBackupsAsync(CancellationToken ct = default);

    /// <summary>Backs up the database now. A failed run comes back with <c>Succeeded = false</c>; 409 <c>backup_running</c> while one runs.</summary>
    Task<BackupRunDto> RunBackupAsync(CancellationToken ct = default);

    Task<BackupSettingsDto> GetBackupSettingsAsync(CancellationToken ct = default);

    /// <summary>The folder must exist and be writable on the server PC (codes <c>backup_folder_missing</c>, <c>backup_folder_not_writable</c>).</summary>
    Task<BackupSettingsDto> UpdateBackupSettingsAsync(SaveBackupSettingsRequest request, CancellationToken ct = default);

    /// <summary>H2: the server's fingerprint key id (to compare with a saved copy) and how many older keys it still reads.</summary>
    Task<FingerprintKeyDto> GetFingerprintKeyAsync(CancellationToken ct = default);

    /// <summary>H2: the fingerprint key as a file (<see cref="FingerprintKeyFile"/>) to keep elsewhere, e.g. on a USB stick.</summary>
    Task<byte[]> ExportFingerprintKeyAsync(CancellationToken ct = default);

    /// <summary>
    /// H2: imports a fingerprint key file (exported, or the copy next to a backup); it becomes the server's key and the stored
    /// templates are encrypted with it (400 <c>fingerprint_key_invalid</c> for another file).
    /// </summary>
    Task<FingerprintKeyImportDto> ImportFingerprintKeyAsync(ImportFingerprintKeyRequest request, CancellationToken ct = default);

    // Alerts and the member change log (Admin)

    /// <summary>The admin's alerts (stations' conflicts and refused operations), newest first; by default only the open ones.</summary>
    Task<IReadOnlyList<AlertDto>> GetAlertsAsync(bool includeResolved = false, CancellationToken ct = default);

    /// <summary>Marks an alert as seen.</summary>
    Task ResolveAlertAsync(long id, CancellationToken ct = default);

    /// <summary>The member's data change log, newest first.</summary>
    Task<IReadOnlyList<MemberChangeDto>> GetMemberChangesAsync(Guid memberId, CancellationToken ct = default);

    // HR, attendance and finance (H1, docs/PLAN.md "HR, attendance and finance (H1)"). Finance is Admin only.

    // HR: gym hours, positions and their pay terms, work shifts

    /// <summary>The gym hours (A R).</summary>
    Task<HrSettingsDto> GetHrSettingsAsync(CancellationToken ct = default);

    /// <summary>Changes the gym hours (A).</summary>
    Task<HrSettingsDto> UpdateHrSettingsAsync(HrSettingsDto settings, CancellationToken ct = default);

    /// <summary>The positions with their staff count and the pay terms in effect this month (A), by sort order.</summary>
    Task<IReadOnlyList<PositionDto>> GetPositionsAsync(bool includeInactive = false, CancellationToken ct = default);

    Task<PositionDto> CreatePositionAsync(SavePositionRequest request, CancellationToken ct = default);

    /// <summary>Edits a position; a new staff type is applied to all its staff (A).</summary>
    Task<PositionDto> UpdatePositionAsync(int id, SavePositionRequest request, CancellationToken ct = default);

    /// <summary>The position's pay terms history, newest month first (A).</summary>
    Task<IReadOnlyList<PositionTermsDto>> GetPositionTermsAsync(int positionId, CancellationToken ct = default);

    /// <summary>New pay terms from a month on, for all the position's staff; paid months never change (A).</summary>
    Task<PositionTermsDto> SetPositionTermsAsync(int positionId, SetPositionTermsRequest request, CancellationToken ct = default);

    /// <summary>The work shifts with their staff count (A R), trainers first, by start time.</summary>
    Task<IReadOnlyList<WorkShiftDto>> GetWorkShiftsAsync(bool includeInactive = false, CancellationToken ct = default);

    Task<WorkShiftDto> CreateWorkShiftAsync(SaveWorkShiftRequest request, CancellationToken ct = default);

    Task<WorkShiftDto> UpdateWorkShiftAsync(int id, SaveWorkShiftRequest request, CancellationToken ct = default);

    // HR: employees (staff with their HR data), attendance cards, schedule

    /// <summary>Every staff member with his HR data and pay extras (A).</summary>
    Task<IReadOnlyList<EmployeeDto>> GetEmployeesAsync(bool includeInactive = true, CancellationToken ct = default);

    Task<EmployeeDto> GetEmployeeAsync(int staffId, CancellationToken ct = default);

    /// <summary>Position, weekly shift and day off, national number, employment dates (A).</summary>
    Task<EmployeeDto> UpdateEmploymentAsync(int staffId, UpdateEmploymentRequest request, CancellationToken ct = default);

    /// <summary>The employee's own allowance, overtime multiplier and extra leave days (A).</summary>
    Task<EmployeeDto> SetStaffPayAsync(int staffId, SaveStaffPayRequest request, CancellationToken ct = default);

    /// <summary>The staff member's attendance QR card for printing, or null when none was issued (A).</summary>
    Task<AttendanceCardDto?> GetAttendanceCardAsync(int staffId, CancellationToken ct = default);

    /// <summary>Issues a new attendance QR card; the old one stops working (A).</summary>
    Task<AttendanceCardDto> IssueAttendanceCardAsync(int staffId, CancellationToken ct = default);

    /// <summary>Each staff member's planned days (shift or day off, changes, leave), by day then name (A R).</summary>
    Task<IReadOnlyList<ScheduleDayDto>> GetScheduleAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default);

    /// <summary>Changes one day of a staff member's schedule (A).</summary>
    Task<ScheduleDayDto> SetScheduleDayAsync(int staffId, DateOnly date, SetScheduleDayRequest request, CancellationToken ct = default);

    /// <summary>Takes a day back to the weekly schedule (A).</summary>
    Task ClearScheduleDayAsync(int staffId, DateOnly date, CancellationToken ct = default);

    // Staff attendance

    /// <summary>
    /// A scan at the attendance kiosk (A, or R with <see cref="PermissionNames.StaffAttendance"/>): records an in or out
    /// punch; a second scan within 2 minutes is the same punch. Works offline on a Reception PC (outbox).
    /// </summary>
    Task<PunchResultDto> PunchAsync(PunchRequest request, CancellationToken ct = default);

    /// <summary>Who is in now and today's latest punches (A, or R with <see cref="PermissionNames.StaffAttendance"/>).</summary>
    Task<AttendanceTodayDto> GetAttendanceTodayAsync(CancellationToken ct = default);

    /// <summary>The punches, newest first (A).</summary>
    Task<IReadOnlyList<PunchDto>> GetPunchesAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default);

    /// <summary>Each staff member's days (A); <paramref name="issuesOnly"/>: only missing outs and absences.</summary>
    Task<IReadOnlyList<AttendanceDayDto>> GetAttendanceDaysAsync(
        DateOnly from, DateOnly to, int? staffId = null, bool issuesOnly = false, CancellationToken ct = default);

    /// <summary>Every employee's month: hours against the target, late and early minutes, overtime, absences, leave (A).</summary>
    Task<AttendanceMonthDto> GetAttendanceMonthAsync(int year, int month, CancellationToken ct = default);

    /// <summary>Adds a punch (e.g. the missing out) with a note; audited (A).</summary>
    Task<PunchDto> AddManualPunchAsync(ManualPunchRequest request, CancellationToken ct = default);

    /// <summary>Moves a punch to another time with a note; audited (A).</summary>
    Task<PunchDto> MovePunchAsync(long id, MovePunchRequest request, CancellationToken ct = default);

    /// <summary>Removes a punch (a wrong scan) with a note; audited (A).</summary>
    Task VoidPunchAsync(long id, VoidPunchRequest request, CancellationToken ct = default);

    /// <summary>The manual corrections, newest first (A).</summary>
    Task<IReadOnlyList<PunchCorrectionDto>> GetPunchCorrectionsAsync(
        DateOnly? from = null, DateOnly? to = null, int? staffId = null, CancellationToken ct = default);

    /// <summary>
    /// A scan at the kiosk on the server PC (<c>Gym.Admin.exe --attendance-kiosk</c>): no login, from the server PC itself
    /// only (403 <c>local_only</c> from another PC).
    /// </summary>
    Task<PunchResultDto> KioskPunchAsync(PunchRequest request, CancellationToken ct = default);

    /// <summary>Today at the kiosk on the server PC (no login, server PC only).</summary>
    Task<AttendanceTodayDto> GetKioskTodayAsync(CancellationToken ct = default);

    /// <summary>The staff fingerprint templates for matching at the kiosk on the server PC (no login, server PC only).</summary>
    Task<IReadOnlyList<FingerprintTemplateDto>> GetKioskFingerprintsAsync(CancellationToken ct = default);

    /// <summary>v0.8: a staff photo for the kiosk card on the server PC (no login, server PC only); null without a photo.</summary>
    Task<byte[]?> GetKioskStaffPhotoAsync(int id, CancellationToken ct = default);

    // Overtime

    /// <summary>The days with overtime recorded or requested, by day then name (A).</summary>
    Task<IReadOnlyList<OvertimeDayDto>> GetOvertimeAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default);

    /// <summary>Asks a staff member beforehand to work overtime that day between two times (A).</summary>
    Task<OvertimeRequestDto> CreateOvertimeRequestAsync(CreateOvertimeRequest request, CancellationToken ct = default);

    Task DeleteOvertimeRequestAsync(int id, CancellationToken ct = default);

    /// <summary>Approves a day's overtime afterwards (all of it, or some minutes) (A).</summary>
    Task<OvertimeDayDto> ApproveOvertimeAsync(int staffId, DateOnly date, ApproveOvertimeRequest request, CancellationToken ct = default);

    /// <summary>Takes the approval back (A).</summary>
    Task RemoveOvertimeApprovalAsync(int staffId, DateOnly date, CancellationToken ct = default);

    // Leave and absences

    /// <summary>The leaves overlapping the days, newest first (A).</summary>
    Task<IReadOnlyList<LeaveDto>> GetLeavesAsync(DateOnly? from = null, DateOnly? to = null, int? staffId = null, CancellationToken ct = default);

    Task<LeaveDto> CreateLeaveAsync(SaveLeaveRequest request, CancellationToken ct = default);

    Task<LeaveDto> UpdateLeaveAsync(int id, SaveLeaveRequest request, CancellationToken ct = default);

    Task DeleteLeaveAsync(int id, CancellationToken ct = default);

    /// <summary>A photo of the medical report (image/jpeg or image/png, max 5 MB) (A).</summary>
    Task UploadLeaveAttachmentAsync(int id, byte[] image, string contentType, CancellationToken ct = default);

    /// <summary>The leave's photo, or null (A).</summary>
    Task<byte[]?> GetLeaveAttachmentAsync(int id, CancellationToken ct = default);

    /// <summary>The annual leave balances of a year (A).</summary>
    Task<IReadOnlyList<LeaveBalanceDto>> GetLeaveBalancesAsync(int year, int? staffId = null, CancellationToken ct = default);

    /// <summary>The absences (planned working days without a punch or leave), newest first (A).</summary>
    Task<IReadOnlyList<AbsenceDto>> GetAbsencesAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default);

    /// <summary>Marks an absence justified (no deduction) or not (one day deducted) (A).</summary>
    Task<AbsenceDto> SetAbsenceJustificationAsync(int staffId, DateOnly date, JustifyAbsenceRequest request, CancellationToken ct = default);

    // Penalties and one-off bonuses / deductions (A)

    /// <summary>The penalty steps recorded, newest first.</summary>
    Task<IReadOnlyList<PenaltyDto>> GetPenaltiesAsync(int? staffId = null, CancellationToken ct = default);

    /// <summary>Each staff member's last step, the suggested next step and the reminders.</summary>
    Task<IReadOnlyList<PenaltyStatusDto>> GetPenaltyOverviewAsync(CancellationToken ct = default);

    Task<PenaltyDto> CreatePenaltyAsync(CreatePenaltyRequest request, CancellationToken ct = default);

    /// <summary>Removes a recorded step (a dismissal's end of employment stays: reactivate in Staff).</summary>
    Task DeletePenaltyAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<PayAdjustmentDto>> GetPayAdjustmentsAsync(int year, int month, int? staffId = null, CancellationToken ct = default);

    Task<PayAdjustmentDto> CreatePayAdjustmentAsync(SavePayAdjustmentRequest request, CancellationToken ct = default);

    Task DeletePayAdjustmentAsync(int id, CancellationToken ct = default);

    // Payroll (A)

    /// <summary>The months with a payroll (paid ones and the drafts up to this month), newest first.</summary>
    Task<IReadOnlyList<PayrollSummaryDto>> GetPayrollsAsync(CancellationToken ct = default);

    /// <summary>A month's payroll: the live draft, or the frozen paid one.</summary>
    Task<PayrollDto> GetPayrollAsync(int year, int month, CancellationToken ct = default);

    /// <summary>"Paid": freezes the month and records it as a Salaries expense (409 <c>payroll_paid</c> when already paid).</summary>
    Task<PayrollDto> PayPayrollAsync(int year, int month, PayPayrollRequest request, CancellationToken ct = default);

    /// <summary>One employee's payslip for a month.</summary>
    Task<PayslipDto> GetPayslipAsync(int year, int month, int staffId, CancellationToken ct = default);

    // Expenses and profit (A)

    Task<IReadOnlyList<ExpenseCategoryDto>> GetExpenseCategoriesAsync(bool includeInactive = false, CancellationToken ct = default);

    Task<ExpenseCategoryDto> CreateExpenseCategoryAsync(SaveExpenseCategoryRequest request, CancellationToken ct = default);

    Task<ExpenseCategoryDto> UpdateExpenseCategoryAsync(int id, SaveExpenseCategoryRequest request, CancellationToken ct = default);

    /// <summary>The expenses over local days (both included), newest first.</summary>
    Task<IReadOnlyList<ExpenseDto>> GetExpensesAsync(DateOnly from, DateOnly to, int? categoryId = null, CancellationToken ct = default);

    Task<ExpenseDto> CreateExpenseAsync(SaveExpenseRequest request, CancellationToken ct = default);

    /// <summary>Edits an expense (not one from a payroll: <c>expense_from_payroll</c>).</summary>
    Task<ExpenseDto> UpdateExpenseAsync(long id, SaveExpenseRequest request, CancellationToken ct = default);

    Task DeleteExpenseAsync(long id, CancellationToken ct = default);

    /// <summary>Revenue − expenses over local days, with each month (A).</summary>
    Task<ProfitReportDto> GetProfitReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default);

    // Permissions

    /// <summary>What the Reception role may do (A R C; the stations read their copy, also offline).</summary>
    Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken ct = default);

    /// <summary>Ticks or unticks the Reception role's permissions (A).</summary>
    Task<IReadOnlyList<PermissionDto>> SetPermissionsAsync(SetPermissionsRequest request, CancellationToken ct = default);

    // Fingerprints (the reader model is not confirmed: enrolment and matching come with it)

    Task<IReadOnlyList<FingerprintDto>> GetStaffFingerprintsAsync(int staffId, CancellationToken ct = default);

    /// <summary>Enrols a staff member's finger (A).</summary>
    Task<FingerprintDto> EnrollStaffFingerprintAsync(int staffId, EnrollFingerprintRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<FingerprintDto>> GetMemberFingerprintsAsync(Guid memberId, CancellationToken ct = default);

    /// <summary>Enrols a member's finger (A, or R with <see cref="PermissionNames.MembersEdit"/>; needs the server).</summary>
    Task<FingerprintDto> EnrollMemberFingerprintAsync(Guid memberId, EnrollFingerprintRequest request, CancellationToken ct = default);

    /// <summary>Removes an enrolled finger (A; R a member's).</summary>
    Task DeleteFingerprintAsync(long id, CancellationToken ct = default);

    /// <summary>The templates of staff or members for matching on the PC (A R).</summary>
    Task<IReadOnlyList<FingerprintTemplateDto>> GetFingerprintTemplatesAsync(FingerprintOwner owner, CancellationToken ct = default);
}

/// <summary>
/// The stations' sync with the server (docs/PLAN.md, "Local-first storage and sync"): pull the change feed, push the
/// outbox. <see cref="GymApiClient"/> implements it.
/// </summary>
public interface ISyncTransport
{
    string? AccessToken { get; set; }

    Task<SyncChangesDto> GetSyncChangesAsync(string scope, long since, int limit, CancellationToken ct = default);

    Task<SyncPushResponse> PushSyncAsync(SyncPushRequest request, CancellationToken ct = default);

    /// <summary>A member's photo by its server URL, or null when he has none.</summary>
    Task<byte[]?> GetMemberPhotoAsync(Guid id, CancellationToken ct = default);

    /// <summary>v0.8: a staff photo (for the Reception PC's kiosk card), or null when he has none.</summary>
    Task<byte[]?> GetStaffPhotoAsync(int id, CancellationToken ct = default) => Task.FromResult<byte[]?>(null);

    Task<LoginResponse> LoginAsync(string username, string password, CancellationToken ct = default);

    Task<HealthResponse> GetHealthAsync(CancellationToken cancellationToken = default);
}
