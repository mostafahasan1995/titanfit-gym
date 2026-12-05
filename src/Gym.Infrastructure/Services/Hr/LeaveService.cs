using Gym.Infrastructure.Storage;

namespace Gym.Infrastructure.Services;

/// <summary>
/// Leave (H1): annual (from the yearly balance: the position's days + the employee's extra days; below 0 is allowed and
/// shown), sick (paid, a reason or a photo of the report) and unpaid. A leave counts its planned working days. Server only.
/// </summary>
public sealed class LeaveService(GymDbContext db, GymClock clock, PhotoStore photos)
{
    public async Task<IReadOnlyList<LeaveDto>> ListAsync(DateOnly? from, DateOnly? to, int? staffId, CancellationToken ct = default)
    {
        var query = db.Leaves.AsNoTracking();
        if (from is { } f)
        {
            query = query.Where(l => l.To >= f);
        }

        if (to is { } t)
        {
            query = query.Where(l => l.From <= t);
        }

        if (staffId is { } id)
        {
            query = query.Where(l => l.StaffId == id);
        }

        var leaves = await query.OrderByDescending(l => l.From).ThenByDescending(l => l.Id).Take(1000).ToListAsync(ct);
        return await ToDtosAsync(db, clock, leaves, ct);
    }

    public async Task<LeaveDto> CreateAsync(SaveLeaveRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var leave = new Leave { CreatedById = byId, CreatedAt = clock.UtcNow };
        await ApplyAsync(leave, request, ct);
        db.Leaves.Add(leave);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync(db, clock, [leave], ct))[0];
    }

    public async Task<LeaveDto> UpdateAsync(int id, SaveLeaveRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var leave = await FindAsync(id, ct);
        await ApplyAsync(leave, request, ct);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync(db, clock, [leave], ct))[0];
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var leave = await FindAsync(id, ct);
        db.Leaves.Remove(leave);
        await db.SaveChangesAsync(ct);
        photos.Delete(leave.AttachmentFile);
    }

    /// <summary>The photo of the medical report (JPEG or PNG, up to 5 MB); replaces the old one.</summary>
    public async Task SetAttachmentAsync(int id, Stream content, string? contentType, long? length, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var extension = PhotoStore.ExtensionFor(contentType)
            ?? throw new DomainException("unsupported_photo_type", "Send the photo as image/jpeg or image/png.");
        if (length > PhotoStore.MaxBytes)
        {
            throw new DomainException("photo_too_large", "The photo can be at most 5 MB.");
        }

        var leave = await FindAsync(id, ct);
        var file = await photos.SaveAsync(Guid.NewGuid(), content, extension, ct);
        var old = leave.AttachmentFile;
        leave.AttachmentFile = file;
        await db.SaveChangesAsync(ct);
        photos.Delete(old);
    }

    /// <summary>The full path of the leave's photo (404 <c>no_attachment</c> without one).</summary>
    public async Task<string> AttachmentPathAsync(int id, CancellationToken ct = default)
    {
        var leave = await FindAsync(id, ct);
        return photos.GetPath(leave.AttachmentFile) ?? throw new NotFoundException("no_attachment", "This leave has no photo.");
    }

    /// <summary>The annual leave balances of a year (the active staff, or one).</summary>
    public async Task<IReadOnlyList<LeaveBalanceDto>> BalancesAsync(int year, int? staffId, CancellationToken ct = default)
    {
        var (from, _) = PayrollRules.Month(year, 1);
        var to = new DateOnly(year, 12, 31);
        var calendar = await HrCalendar.LoadAsync(db, clock, from, to, ct, withPunches: false);
        var leaves = await db.Leaves.AsNoTracking().Where(l => l.To >= from && l.From <= to).ToListAsync(ct);
        var pay = await db.StaffPay.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var termsMonth = PayrollRules.MonthOf(clock.Today) < PayrollRules.MonthOf(to) ? clock.Today : to;
        var people = staffId is { } id ? new List<StaffMember> { calendar.Staff(id) } : calendar.AllStaff.Where(s => s.IsActive).ToList();
        var types = await db.LeaveTypes.AsNoTracking().OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync(ct);

        // H2: the annual balance counts every type "from the annual balance", the unpaid days every unpaid type, the sick
        // days the built-in sick leave; ByType has the days of each type taken.
        int Taken(StaffMember person, Func<Leave, bool> which) => leaves
            .Where(l => l.StaffId == person.Id && which(l))
            .Sum(l => calendar.WorkingDays(person, l.From < from ? from : l.From, l.To > to ? to : l.To));
        IReadOnlyList<LeaveTypeDaysDto> ByType(StaffMember person) => types
            .Select(t => new LeaveTypeDaysDto(t.Id, t.NameEn, t.NameAr, t.Paid, t.FromAnnualBalance, Taken(person, l => calendar.TypeOf(l)?.Id == t.Id)))
            .Where(d => d.Days > 0)
            .ToList();
        return people
            .Select(p => new LeaveBalanceDto(
                p.Id, p.FullName, year, calendar.TermsOn(p, termsMonth)?.AnnualLeaveDays ?? HrDefaults.AnnualLeaveDays, pay.GetValueOrDefault(p.Id)?.ExtraLeaveDays ?? 0,
                Taken(p, l => calendar.FlagsOf(l).FromAnnualBalance),
                Taken(p, l => calendar.TypeOf(l) is { } t ? t.Code == LeaveTypeCodes.Sick : l.Type == LeaveType.Sick),
                Taken(p, l => !calendar.FlagsOf(l).Paid),
                ByType(p)))
            .OrderBy(b => b.StaffName, StringComparer.Ordinal)
            .ToList();
    }

    private async Task ApplyAsync(Leave leave, SaveLeaveRequest request, CancellationToken ct)
    {
        if (!await db.Staff.AnyAsync(s => s.Id == request.StaffId, ct))
        {
            throw new NotFoundException("staff_not_found", $"Staff member {request.StaffId} does not exist.");
        }

        if (request.To < request.From)
        {
            throw new DomainException("invalid_dates", "The leave must end on or after its first day.");
        }

        if (request.To.DayNumber - request.From.DayNumber > 366)
        {
            throw new DomainException("invalid_dates", "A leave can be at most a year long.");
        }

        // One leave a day: a day already on leave (of any type) cannot be taken again.
        var self = leave.Id;
        if (await db.Leaves.AnyAsync(l => l.StaffId == request.StaffId && l.Id != self && l.From <= request.To && l.To >= request.From, ct))
        {
            throw new ConflictException("overlapping_leave", "These days overlap another leave of this staff member.");
        }

        // H2: a leave type of the list (it wins), else the built-in type of the kind.
        LeaveTypeEntry? type;
        if (request.LeaveTypeId is { } typeId)
        {
            type = await db.LeaveTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == typeId, ct)
                ?? throw new NotFoundException("leave_type_not_found", $"Leave type {typeId} does not exist.");
        }
        else
        {
            var code = LeaveTypeCodes.CodeOf(Guard.Defined(request.Type, "Leave type"));
            type = await db.LeaveTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Code == code, ct);
        }

        leave.StaffId = request.StaffId;
        leave.Type = type?.BuiltIn ?? type?.Kind ?? Guard.Defined(request.Type, "Leave type");
        leave.LeaveTypeId = type?.Id;
        leave.From = request.From;
        leave.To = request.To;
        leave.Reason = Guard.Optional(request.Reason, "Reason", Leave.ReasonMaxLength);
    }

    /// <summary>Leaves as DTOs (their planned working days counted on the schedule).</summary>
    internal static async Task<List<LeaveDto>> ToDtosAsync(GymDbContext db, GymClock clock, IReadOnlyList<Leave> leaves, CancellationToken ct)
    {
        if (leaves.Count == 0)
        {
            return [];
        }

        var calendar = await HrCalendar.LoadAsync(db, clock, leaves.Min(l => l.From), leaves.Max(l => l.To), ct, withPunches: false);
        return leaves.Select(l =>
        {
            var type = calendar.TypeOf(l);
            var (paid, fromBalance) = calendar.FlagsOf(l);
            return new LeaveDto(
                l.Id, l.StaffId, calendar.NameOf(l.StaffId), l.Type, l.From, l.To, calendar.WorkingDays(calendar.Staff(l.StaffId), l.From, l.To), l.Reason,
                l.AttachmentFile is not null, calendar.NameOf(l.CreatedById), l.CreatedAt, type?.Id, type?.NameEn, type?.NameAr, paid, fromBalance);
        }).ToList();
    }

    private async Task<Leave> FindAsync(int id, CancellationToken ct) =>
        await db.Leaves.FindAsync([id], ct) ?? throw new NotFoundException("leave_not_found", $"Leave {id} does not exist.");
}
