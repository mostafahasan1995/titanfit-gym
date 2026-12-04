using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

// HR, attendance and finance (H1). Synced tables carry the row version; the others are server only (finance never goes to
// a station). Column names avoid SQL words (start_time, from_date...).

internal sealed class PositionConfiguration : IEntityTypeConfiguration<Position>
{
    public void Configure(EntityTypeBuilder<Position> b)
    {
        b.ToTable("positions");
        b.HasRowVersion();
        b.HasKey(p => p.Id);
        b.Property(p => p.Code).HasMaxLength(Position.CodeMaxLength);
        b.Property(p => p.NameEn).HasMaxLength(Position.NameMaxLength);
        b.Property(p => p.NameAr).HasMaxLength(Position.NameMaxLength);
        b.Property(p => p.StaffType).HasConversion<string>().HasMaxLength(32);
        b.Property(p => p.ShiftGroup).HasConversion<string>().HasMaxLength(16);
        b.HasIndex(p => p.Code).IsUnique().HasDatabaseName("ux_positions_code");
    }
}

internal sealed class PositionTermsConfiguration : IEntityTypeConfiguration<PositionTerms>
{
    public void Configure(EntityTypeBuilder<PositionTerms> b)
    {
        b.ToTable("position_terms", t =>
        {
            t.HasCheckConstraint("ck_position_terms_salary", "monthly_salary >= 0");
            t.HasCheckConstraint("ck_position_terms_hours", "monthly_hours >= 1");
            t.HasCheckConstraint("ck_position_terms_multiplier", "overtime_multiplier > 0");
            t.HasCheckConstraint("ck_position_terms_leave", "annual_leave_days >= 0");
        });
        b.HasKey(t => t.Id);
        b.Property(t => t.Currency).HasConversion<string>().HasMaxLength(8);
        b.HasOne(t => t.Position).WithMany().HasForeignKey(t => t.PositionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(t => t.SetBy).WithMany().HasForeignKey(t => t.SetById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(t => new { t.PositionId, t.EffectiveMonth }).IsUnique().HasDatabaseName("ux_position_terms_month");
    }
}

internal sealed class WorkShiftConfiguration : IEntityTypeConfiguration<WorkShift>
{
    public void Configure(EntityTypeBuilder<WorkShift> b)
    {
        b.ToTable("work_shifts", t => t.HasCheckConstraint("ck_work_shifts_times", "end_time > start_time"));
        b.HasRowVersion();
        b.HasKey(s => s.Id);
        b.Property(s => s.NameEn).HasMaxLength(WorkShift.NameMaxLength);
        b.Property(s => s.NameAr).HasMaxLength(WorkShift.NameMaxLength);
        b.Property(s => s.Group).HasConversion<string>().HasMaxLength(16);
        b.Property(s => s.Start).HasColumnName("start_time");
        b.Property(s => s.End).HasColumnName("end_time");
        b.Ignore(s => s.Minutes);
    }
}

internal sealed class StaffCardConfiguration : IEntityTypeConfiguration<StaffCard>
{
    public void Configure(EntityTypeBuilder<StaffCard> b)
    {
        b.ToTable("staff_cards");
        b.HasRowVersion();
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).ValueGeneratedNever();
        b.Property(c => c.CardCode).HasMaxLength(StaffCardCode.TotalLength);
        b.Property(c => c.NationalNo).HasMaxLength(StaffCard.NationalNoMaxLength);
        b.HasOne<StaffMember>().WithOne().HasForeignKey<StaffCard>(c => c.Id).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(c => c.CardCode).IsUnique().HasDatabaseName("ux_staff_cards_card_code");
        b.HasIndex(c => c.NationalNo).IsUnique().HasDatabaseName("ux_staff_cards_national_no");
    }
}

internal sealed class StaffPayConfiguration : IEntityTypeConfiguration<StaffPay>
{
    public void Configure(EntityTypeBuilder<StaffPay> b)
    {
        b.ToTable("staff_pay", t => t.HasCheckConstraint("ck_staff_pay_allowance", "monthly_allowance >= 0"));
        b.HasKey(p => p.Id);
        b.Property(p => p.Id).ValueGeneratedNever();
        b.Property(p => p.Currency).HasConversion<string>().HasMaxLength(8);
        b.Property(p => p.Note).HasMaxLength(StaffPay.NoteMaxLength);
        b.HasOne<StaffMember>().WithOne().HasForeignKey<StaffPay>(p => p.Id).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(p => p.UpdatedById).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ScheduleDayConfiguration : IEntityTypeConfiguration<ScheduleDay>
{
    public void Configure(EntityTypeBuilder<ScheduleDay> b)
    {
        b.ToTable("schedule_days");
        b.HasRowVersion();
        b.HasKey(d => d.Id);
        b.Property(d => d.Note).HasMaxLength(ScheduleDay.NoteMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(d => d.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WorkShift>().WithMany().HasForeignKey(d => d.ShiftId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(d => d.SetById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(d => new { d.StaffId, d.Date }).IsUnique().HasDatabaseName("ux_schedule_days_staff_date");
    }
}

internal sealed class AttendancePunchConfiguration : IEntityTypeConfiguration<AttendancePunch>
{
    public void Configure(EntityTypeBuilder<AttendancePunch> b)
    {
        b.ToTable("attendance_punches");
        b.HasRowVersion();
        b.HasKey(p => p.Id);
        b.Property(p => p.Method).HasConversion<string>().HasMaxLength(16);
        b.Property(p => p.Station).HasMaxLength(AttendancePunch.StationMaxLength);
        b.Property(p => p.Note).HasMaxLength(AttendancePunch.NoteMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(p => p.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(p => p.EnteredById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(p => new { p.StaffId, p.At });
        b.HasIndex(p => p.At);
    }
}

internal sealed class PunchCorrectionConfiguration : IEntityTypeConfiguration<PunchCorrection>
{
    public void Configure(EntityTypeBuilder<PunchCorrection> b)
    {
        b.ToTable("punch_corrections");
        b.HasKey(c => c.Id);
        b.Property(c => c.Action).HasConversion<string>().HasMaxLength(16);
        b.Property(c => c.Note).HasMaxLength(AttendancePunch.NoteMaxLength);
        b.HasOne<AttendancePunch>().WithMany().HasForeignKey(c => c.PunchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(c => c.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(c => c.ById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(c => c.At);
    }
}

internal sealed class OvertimeRequestConfiguration : IEntityTypeConfiguration<OvertimeRequest>
{
    public void Configure(EntityTypeBuilder<OvertimeRequest> b)
    {
        b.ToTable("overtime_requests", t => t.HasCheckConstraint("ck_overtime_requests_times", "to_time > from_time"));
        b.HasKey(r => r.Id);
        b.Property(r => r.From).HasColumnName("from_time");
        b.Property(r => r.To).HasColumnName("to_time");
        b.Property(r => r.Note).HasMaxLength(OvertimeRequest.NoteMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(r => r.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(r => r.RequestedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(r => new { r.StaffId, r.Date });
        b.HasIndex(r => r.Date);
    }
}

internal sealed class OvertimeApprovalConfiguration : IEntityTypeConfiguration<OvertimeApproval>
{
    public void Configure(EntityTypeBuilder<OvertimeApproval> b)
    {
        b.ToTable("overtime_approvals", t => t.HasCheckConstraint("ck_overtime_approvals_minutes", "minutes >= 0"));
        b.HasKey(a => a.Id);
        b.Property(a => a.Note).HasMaxLength(OvertimeRequest.NoteMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(a => a.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(a => a.ApprovedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(a => new { a.StaffId, a.Date }).IsUnique().HasDatabaseName("ux_overtime_approvals_staff_date");
    }
}

internal sealed class LeaveConfiguration : IEntityTypeConfiguration<Leave>
{
    public void Configure(EntityTypeBuilder<Leave> b)
    {
        b.ToTable("leaves", t => t.HasCheckConstraint("ck_leaves_dates", "to_date >= from_date"));
        b.HasKey(l => l.Id);
        b.Property(l => l.Type).HasConversion<string>().HasMaxLength(16);
        b.Property(l => l.From).HasColumnName("from_date");
        b.Property(l => l.To).HasColumnName("to_date");
        b.Property(l => l.Reason).HasMaxLength(Leave.ReasonMaxLength);
        b.Property(l => l.AttachmentFile).HasMaxLength(200);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(l => l.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(l => l.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(l => new { l.StaffId, l.From });
    }
}

internal sealed class AbsenceReviewConfiguration : IEntityTypeConfiguration<AbsenceReview>
{
    public void Configure(EntityTypeBuilder<AbsenceReview> b)
    {
        b.ToTable("absence_reviews");
        b.HasKey(r => r.Id);
        b.Property(r => r.Justification).HasMaxLength(AbsenceReview.JustificationMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(r => r.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(r => r.ReviewedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(r => new { r.StaffId, r.Date }).IsUnique().HasDatabaseName("ux_absence_reviews_staff_date");
    }
}

internal sealed class PenaltyConfiguration : IEntityTypeConfiguration<Penalty>
{
    public void Configure(EntityTypeBuilder<Penalty> b)
    {
        b.ToTable("penalties", t => t.HasCheckConstraint("ck_penalties_value", "deduction_value >= 0"));
        b.HasKey(p => p.Id);
        b.Property(p => p.Step).HasConversion<string>().HasMaxLength(16);
        b.Property(p => p.Reason).HasMaxLength(Penalty.ReasonMaxLength);
        b.Property(p => p.Currency).HasConversion<string>().HasMaxLength(8);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(p => p.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(p => p.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(p => new { p.StaffId, p.Date });
    }
}

internal sealed class PayAdjustmentConfiguration : IEntityTypeConfiguration<PayAdjustment>
{
    public void Configure(EntityTypeBuilder<PayAdjustment> b)
    {
        b.ToTable("pay_adjustments", t =>
        {
            t.HasCheckConstraint("ck_pay_adjustments_amount", "amount > 0");
            t.HasCheckConstraint("ck_pay_adjustments_month", "month BETWEEN 1 AND 12");
        });
        b.HasKey(a => a.Id);
        b.Property(a => a.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(a => a.Currency).HasConversion<string>().HasMaxLength(8);
        b.Property(a => a.Reason).HasMaxLength(PayAdjustment.ReasonMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(a => a.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(a => a.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(a => new { a.Year, a.Month });
    }
}

internal sealed class PayrollRunConfiguration : IEntityTypeConfiguration<PayrollRun>
{
    public void Configure(EntityTypeBuilder<PayrollRun> b)
    {
        b.ToTable("payroll_runs", t => t.HasCheckConstraint("ck_payroll_runs_month", "month BETWEEN 1 AND 12"));
        b.HasKey(r => r.Id);
        b.Property(r => r.Currency).HasConversion<string>().HasMaxLength(8);
        b.Property(r => r.Note).HasMaxLength(PayrollRun.NoteMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(r => r.PaidById).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(r => r.Lines).WithOne().HasForeignKey(l => l.RunId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(r => new { r.Year, r.Month }).IsUnique().HasDatabaseName("ux_payroll_runs_month");
    }
}

internal sealed class PayrollLineConfiguration : IEntityTypeConfiguration<PayrollLine>
{
    public void Configure(EntityTypeBuilder<PayrollLine> b)
    {
        b.ToTable("payroll_lines");
        b.HasKey(l => l.Id);
        b.Property(l => l.StaffName).HasMaxLength(StaffMember.NameMaxLength);
        b.Property(l => l.PositionNameEn).HasMaxLength(Position.NameMaxLength);
        b.Property(l => l.PositionNameAr).HasMaxLength(Position.NameMaxLength);
        b.Property(l => l.Notices).HasMaxLength(300);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(l => l.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(l => new { l.RunId, l.StaffId }).IsUnique().HasDatabaseName("ux_payroll_lines_staff");
    }
}

internal sealed class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
{
    public void Configure(EntityTypeBuilder<ExpenseCategory> b)
    {
        b.ToTable("expense_categories");
        b.HasKey(c => c.Id);
        b.Property(c => c.Code).HasMaxLength(32);
        b.Property(c => c.NameEn).HasMaxLength(ExpenseCategory.NameMaxLength);
        b.Property(c => c.NameAr).HasMaxLength(ExpenseCategory.NameMaxLength);
        b.HasIndex(c => c.Code).IsUnique().HasDatabaseName("ux_expense_categories_code");
    }
}

internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> b)
    {
        b.ToTable("expenses", t => t.HasCheckConstraint("ck_expenses_amount", "amount >= 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Currency).HasConversion<string>().HasMaxLength(8);
        b.Property(x => x.Note).HasMaxLength(Expense.NoteMaxLength);
        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PayrollRun>().WithMany().HasForeignKey(x => x.PayrollRunId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.Date);
    }
}

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> b)
    {
        b.ToTable("role_permissions");
        b.HasRowVersion();
        b.HasKey(p => p.Id);
        b.Property(p => p.Role).HasConversion<string>().HasMaxLength(32);
        b.Property(p => p.Name).HasMaxLength(RolePermission.NameMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(p => p.UpdatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(p => new { p.Role, p.Name }).IsUnique().HasDatabaseName("ux_role_permissions_name");
    }
}

internal sealed class FingerprintConfiguration : IEntityTypeConfiguration<Fingerprint>
{
    public void Configure(EntityTypeBuilder<Fingerprint> b)
    {
        b.ToTable("fingerprints", t => t.HasCheckConstraint("ck_fingerprints_owner", "(staff_id IS NULL) <> (member_id IS NULL)"));
        b.HasRowVersion();
        b.HasKey(f => f.Id);
        b.Property(f => f.Owner).HasConversion<string>().HasMaxLength(16);
        b.Property(f => f.Finger).HasConversion<string>().HasMaxLength(16);
        b.Property(f => f.Format).HasMaxLength(Fingerprint.FormatMaxLength);
        b.Property(f => f.Device).HasMaxLength(Fingerprint.DeviceMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(f => f.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Member>().WithMany().HasForeignKey(f => f.MemberId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(f => f.EnrolledById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(f => new { f.StaffId, f.Finger }).IsUnique().HasDatabaseName("ux_fingerprints_staff_finger");
        b.HasIndex(f => new { f.MemberId, f.Finger }).IsUnique().HasDatabaseName("ux_fingerprints_member_finger");
    }
}
