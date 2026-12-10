namespace Gym.Station;

/// <summary>
/// HR, attendance and finance (H1) on a station. Local-first on a Reception PC: the attendance punch goes through the
/// outbox (also offline, the same service as the server's on this PC's copy), and today at the kiosk, the permissions,
/// the fingerprint templates, the gym hours and the shifts are read from this PC's copy. The schedule comes from the
/// server when it answers (with the leave), else from this PC's copy. Everything else (the manager's pages, finance) needs
/// the server; finance never comes to a station.
/// </summary>
public sealed partial class LocalFirstGymApi
{
    public Task<HrSettingsDto> GetHrSettingsAsync(CancellationToken ct = default) =>
        ReadAsync((db, clock) => new HrService(db, clock, new SettingsService(db, clock)).GetSettingsAsync(ct), ct);

    public Task<HrSettingsDto> UpdateHrSettingsAsync(HrSettingsDto settings, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UpdateHrSettingsAsync(settings, c), ct);

    public Task<IReadOnlyList<PositionDto>> GetPositionsAsync(bool includeInactive = false, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetPositionsAsync(includeInactive, c), ct);

    public Task<PositionDto> CreatePositionAsync(SavePositionRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.CreatePositionAsync(request, c), ct);

    public Task<PositionDto> UpdatePositionAsync(int id, SavePositionRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UpdatePositionAsync(id, request, c), ct);

    public Task<IReadOnlyList<PositionTermsDto>> GetPositionTermsAsync(int positionId, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetPositionTermsAsync(positionId, c), ct);

    public Task<PositionTermsDto> SetPositionTermsAsync(int positionId, SetPositionTermsRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.SetPositionTermsAsync(positionId, request, c), ct);

    public Task<IReadOnlyList<WorkShiftDto>> GetWorkShiftsAsync(bool includeInactive = false, CancellationToken ct = default) =>
        ReadAsync((db, clock) => new HrService(db, clock, new SettingsService(db, clock)).ListShiftsAsync(includeInactive, ct), ct);

    public Task<WorkShiftDto> CreateWorkShiftAsync(SaveWorkShiftRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.CreateWorkShiftAsync(request, c), ct);

    public Task<WorkShiftDto> UpdateWorkShiftAsync(int id, SaveWorkShiftRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UpdateWorkShiftAsync(id, request, c), ct);

    public Task<IReadOnlyList<EmployeeDto>> GetEmployeesAsync(bool includeInactive = true, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetEmployeesAsync(includeInactive, c), ct);

    public Task<EmployeeDto> GetEmployeeAsync(int staffId, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetEmployeeAsync(staffId, c), ct);

    public Task<EmployeeDto> UpdateEmploymentAsync(int staffId, UpdateEmploymentRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UpdateEmploymentAsync(staffId, request, c), ct);

    public Task<EmployeeDto> SetStaffPayAsync(int staffId, SaveStaffPayRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.SetStaffPayAsync(staffId, request, c), ct);

    public Task<AttendanceCardDto?> GetAttendanceCardAsync(int staffId, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetAttendanceCardAsync(staffId, c), ct);

    public Task<AttendanceCardDto> IssueAttendanceCardAsync(int staffId, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.IssueAttendanceCardAsync(staffId, c), ct);

    public async Task<IReadOnlyList<ScheduleDayDto>> GetScheduleAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default)
    {
        if (store.Scope == ModelScope.Reception && !Sync.IsOnline)
        {
            return await ReadAsync((db, clock) => new HrService(db, clock, new SettingsService(db, clock)).ScheduleAsync(from, to, staffId, ct), ct);
        }

        return await engine.OnlineAsync(c => remote.GetScheduleAsync(from, to, staffId, c), ct);
    }

    public Task<ScheduleDayDto> SetScheduleDayAsync(int staffId, DateOnly date, SetScheduleDayRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.SetScheduleDayAsync(staffId, date, request, c), ct);

    public Task ClearScheduleDayAsync(int staffId, DateOnly date, CancellationToken ct = default) =>
        OnlineThenSync(async c =>
        {
            await remote.ClearScheduleDayAsync(staffId, date, c);
            return true;
        }, ct);

    /// <summary>A scan at the reception kiosk: saved on this PC at once (also offline) and sent to the server.</summary>
    public async Task<PunchResultDto> PunchAsync(PunchRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (store.Scope != ModelScope.Reception)
        {
            return await OnlineThenSync(c => remote.PunchAsync(request, c), ct);
        }

        var summary = request.Code ?? request.NationalNo ?? (request.FingerprintId is { } id ? "fingerprint " + id.ToString(System.Globalization.CultureInfo.InvariantCulture) : null);
        var result = await WriteAsync(SyncOpKinds.AttendancePunch, new AttendancePunchOp(request), summary, waitForServer: false, ct: ct);
        var punch = (PunchResultDto)result.Local!;
        if (punch is { Outcome: PunchOutcome.Recorded, Punch: { } recorded })
        {
            live?.PublishPunch(recorded);
        }

        return punch;
    }

    public async Task<AttendanceTodayDto> GetAttendanceTodayAsync(CancellationToken ct = default)
    {
        if (store.Scope != ModelScope.Reception)
        {
            return await engine.OnlineAsync(remote.GetAttendanceTodayAsync, ct);
        }

        await EnsureAllowedAsync(PermissionNames.StaffAttendance, ct);
        return await ReadAsync((db, clock) => new AttendanceService(db, clock).TodayAsync(ct), ct);
    }

    public Task<IReadOnlyList<PunchDto>> GetPunchesAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetPunchesAsync(from, to, staffId, c), ct);

    public Task<IReadOnlyList<AttendanceDayDto>> GetAttendanceDaysAsync(
        DateOnly from, DateOnly to, int? staffId = null, bool issuesOnly = false, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetAttendanceDaysAsync(from, to, staffId, issuesOnly, c), ct);

    public Task<AttendanceMonthDto> GetAttendanceMonthAsync(int year, int month, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetAttendanceMonthAsync(year, month, c), ct);

    public Task<PunchDto> AddManualPunchAsync(ManualPunchRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.AddManualPunchAsync(request, c), ct);

    public Task<PunchDto> MovePunchAsync(long id, MovePunchRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.MovePunchAsync(id, request, c), ct);

    public Task VoidPunchAsync(long id, VoidPunchRequest request, CancellationToken ct = default) =>
        OnlineThenSync(async c =>
        {
            await remote.VoidPunchAsync(id, request, c);
            return true;
        }, ct);

    public Task<IReadOnlyList<PunchCorrectionDto>> GetPunchCorrectionsAsync(
        DateOnly? from = null, DateOnly? to = null, int? staffId = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetPunchCorrectionsAsync(from, to, staffId, c), ct);

    public Task<PunchResultDto> KioskPunchAsync(PunchRequest request, CancellationToken ct = default) => remote.KioskPunchAsync(request, ct);

    public Task<AttendanceTodayDto> GetKioskTodayAsync(CancellationToken ct = default) => remote.GetKioskTodayAsync(ct);

    public Task<IReadOnlyList<FingerprintTemplateDto>> GetKioskFingerprintsAsync(CancellationToken ct = default) => remote.GetKioskFingerprintsAsync(ct);

    public Task<byte[]?> GetKioskStaffPhotoAsync(int id, CancellationToken ct = default) => remote.GetKioskStaffPhotoAsync(id, ct);

    public Task<IReadOnlyList<OvertimeDayDto>> GetOvertimeAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetOvertimeAsync(from, to, staffId, c), ct);

    public Task<OvertimeRequestDto> CreateOvertimeRequestAsync(CreateOvertimeRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CreateOvertimeRequestAsync(request, c), ct);

    public Task DeleteOvertimeRequestAsync(int id, CancellationToken ct = default) =>
        OnlineOnly(c => remote.DeleteOvertimeRequestAsync(id, c), ct);

    public Task<OvertimeDayDto> ApproveOvertimeAsync(int staffId, DateOnly date, ApproveOvertimeRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.ApproveOvertimeAsync(staffId, date, request, c), ct);

    public Task RemoveOvertimeApprovalAsync(int staffId, DateOnly date, CancellationToken ct = default) =>
        OnlineOnly(c => remote.RemoveOvertimeApprovalAsync(staffId, date, c), ct);

    public Task<IReadOnlyList<LeaveDto>> GetLeavesAsync(DateOnly? from = null, DateOnly? to = null, int? staffId = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetLeavesAsync(from, to, staffId, c), ct);

    public Task<LeaveDto> CreateLeaveAsync(SaveLeaveRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CreateLeaveAsync(request, c), ct);

    public Task<LeaveDto> UpdateLeaveAsync(int id, SaveLeaveRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.UpdateLeaveAsync(id, request, c), ct);

    public Task DeleteLeaveAsync(int id, CancellationToken ct = default) => OnlineOnly(c => remote.DeleteLeaveAsync(id, c), ct);

    public Task UploadLeaveAttachmentAsync(int id, byte[] image, string contentType, CancellationToken ct = default) =>
        OnlineOnly(c => remote.UploadLeaveAttachmentAsync(id, image, contentType, c), ct);

    public Task<byte[]?> GetLeaveAttachmentAsync(int id, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetLeaveAttachmentAsync(id, c), ct);

    public Task<IReadOnlyList<LeaveBalanceDto>> GetLeaveBalancesAsync(int year, int? staffId = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetLeaveBalancesAsync(year, staffId, c), ct);

    public Task<IReadOnlyList<AbsenceDto>> GetAbsencesAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetAbsencesAsync(from, to, staffId, c), ct);

    public Task<AbsenceDto> SetAbsenceJustificationAsync(int staffId, DateOnly date, JustifyAbsenceRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.SetAbsenceJustificationAsync(staffId, date, request, c), ct);

    public Task<IReadOnlyList<PenaltyDto>> GetPenaltiesAsync(int? staffId = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetPenaltiesAsync(staffId, c), ct);

    public Task<IReadOnlyList<PenaltyStatusDto>> GetPenaltyOverviewAsync(CancellationToken ct = default) =>
        engine.OnlineAsync(remote.GetPenaltyOverviewAsync, ct);

    public Task<PenaltyDto> CreatePenaltyAsync(CreatePenaltyRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.CreatePenaltyAsync(request, c), ct);

    public Task DeletePenaltyAsync(int id, CancellationToken ct = default) => OnlineOnly(c => remote.DeletePenaltyAsync(id, c), ct);

    public Task<IReadOnlyList<PayAdjustmentDto>> GetPayAdjustmentsAsync(int year, int month, int? staffId = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetPayAdjustmentsAsync(year, month, staffId, c), ct);

    public Task<PayAdjustmentDto> CreatePayAdjustmentAsync(SavePayAdjustmentRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CreatePayAdjustmentAsync(request, c), ct);

    public Task DeletePayAdjustmentAsync(int id, CancellationToken ct = default) => OnlineOnly(c => remote.DeletePayAdjustmentAsync(id, c), ct);

    public Task<IReadOnlyList<PayrollSummaryDto>> GetPayrollsAsync(CancellationToken ct = default) => engine.OnlineAsync(remote.GetPayrollsAsync, ct);

    public Task<PayrollDto> GetPayrollAsync(int year, int month, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetPayrollAsync(year, month, c), ct);

    public Task<PayrollDto> PayPayrollAsync(int year, int month, PayPayrollRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.PayPayrollAsync(year, month, request, c), ct);

    public Task<PayslipDto> GetPayslipAsync(int year, int month, int staffId, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetPayslipAsync(year, month, staffId, c), ct);

    public Task<IReadOnlyList<ExpenseCategoryDto>> GetExpenseCategoriesAsync(bool includeInactive = false, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetExpenseCategoriesAsync(includeInactive, c), ct);

    public Task<ExpenseCategoryDto> CreateExpenseCategoryAsync(SaveExpenseCategoryRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CreateExpenseCategoryAsync(request, c), ct);

    public Task<ExpenseCategoryDto> UpdateExpenseCategoryAsync(int id, SaveExpenseCategoryRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.UpdateExpenseCategoryAsync(id, request, c), ct);

    public Task<IReadOnlyList<ExpenseDto>> GetExpensesAsync(DateOnly from, DateOnly to, int? categoryId = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetExpensesAsync(from, to, categoryId, c), ct);

    public Task<ExpenseDto> CreateExpenseAsync(SaveExpenseRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CreateExpenseAsync(request, c), ct);

    public Task<ExpenseDto> UpdateExpenseAsync(long id, SaveExpenseRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.UpdateExpenseAsync(id, request, c), ct);

    public Task DeleteExpenseAsync(long id, CancellationToken ct = default) => OnlineOnly(c => remote.DeleteExpenseAsync(id, c), ct);

    public Task<ProfitReportDto> GetProfitReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetProfitReportAsync(from, to, c), ct);

    public Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken ct = default) =>
        store.Scope == ModelScope.Reception
            ? ReadAsync((db, clock) => new PermissionService(db, clock).ListAsync(ct), ct)
            : engine.OnlineAsync(remote.GetPermissionsAsync, ct);

    public Task<IReadOnlyList<PermissionDto>> SetPermissionsAsync(SetPermissionsRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.SetPermissionsAsync(request, c), ct);

    public Task<IReadOnlyList<FingerprintDto>> GetStaffFingerprintsAsync(int staffId, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetStaffFingerprintsAsync(staffId, c), ct);

    public Task<FingerprintDto> EnrollStaffFingerprintAsync(int staffId, EnrollFingerprintRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.EnrollStaffFingerprintAsync(staffId, request, c), ct);

    public Task<IReadOnlyList<FingerprintDto>> GetMemberFingerprintsAsync(Guid memberId, CancellationToken ct = default) =>
        store.Scope == ModelScope.Reception
            ? ReadAsync((db, clock) => new FingerprintService(db, clock).ListAsync(null, memberId, ct), ct)
            : engine.OnlineAsync(c => remote.GetMemberFingerprintsAsync(memberId, c), ct);

    public async Task<FingerprintDto> EnrollMemberFingerprintAsync(Guid memberId, EnrollFingerprintRequest request, CancellationToken ct = default)
    {
        await EnsureAllowedAsync(PermissionNames.MembersEdit, ct);
        return await OnlineThenSync(c => remote.EnrollMemberFingerprintAsync(memberId, request, c), ct);
    }

    public Task DeleteFingerprintAsync(long id, CancellationToken ct = default) =>
        OnlineThenSync(async c =>
        {
            await remote.DeleteFingerprintAsync(id, c);
            return true;
        }, ct);

    public Task<IReadOnlyList<FingerprintTemplateDto>> GetFingerprintTemplatesAsync(FingerprintOwner owner, CancellationToken ct = default) =>
        store.Scope == ModelScope.Reception
            ? ReadAsync((db, clock) => new FingerprintService(db, clock).TemplatesAsync(owner, ct), ct)
            : engine.OnlineAsync(c => remote.GetFingerprintTemplatesAsync(owner, c), ct);

    /// <summary>A server call without an answer (the station keeps no copy of it).</summary>
    private Task OnlineOnly(Func<CancellationToken, Task> call, CancellationToken ct) =>
        engine.OnlineAsync(async c =>
        {
            await call(c);
            return true;
        }, ct);
}
