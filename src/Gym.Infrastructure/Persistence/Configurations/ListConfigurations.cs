using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

// The dynamic lists of H2. Synced (row version): payment methods, custom field definitions, member field values. Server
// only: pay item types, pay rules, leave types, staff field values. The new columns of older tables are configured here
// too (EF applies every configuration of an entity).

internal sealed class PayItemTypeConfiguration : IEntityTypeConfiguration<PayItemType>
{
    public void Configure(EntityTypeBuilder<PayItemType> b)
    {
        b.ToTable("pay_item_types");
        b.HasKey(t => t.Id);
        b.Property(t => t.Code).HasMaxLength(PayItemType.CodeMaxLength);
        b.Property(t => t.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(t => t.NameEn).HasMaxLength(PayItemType.NameMaxLength);
        b.Property(t => t.NameAr).HasMaxLength(PayItemType.NameMaxLength);
        b.HasIndex(t => t.Code).IsUnique().HasDatabaseName("ux_pay_item_types_code");
    }
}

internal sealed class PayRuleConfiguration : IEntityTypeConfiguration<PayRule>
{
    public void Configure(EntityTypeBuilder<PayRule> b)
    {
        b.ToTable("pay_rules", t =>
        {
            t.HasCheckConstraint("ck_pay_rules_value", "(amount IS NULL) <> (percent IS NULL)");
            t.HasCheckConstraint("ck_pay_rules_amount", "amount IS NULL OR amount > 0");
            t.HasCheckConstraint("ck_pay_rules_percent", "percent IS NULL OR (percent > 0 AND percent <= 100)");
            t.HasCheckConstraint("ck_pay_rules_months", "to_month IS NULL OR to_month >= from_month");
        });
        b.HasKey(r => r.Id);
        b.Property(r => r.Percent).HasPrecision(7, 3);
        b.Property(r => r.Currency).HasConversion<string>().HasMaxLength(8);
        b.Property(r => r.Scope).HasConversion<string>().HasMaxLength(16);
        b.Property(r => r.Note).HasMaxLength(PayRule.NoteMaxLength);
        b.HasOne(r => r.Type).WithMany().HasForeignKey(r => r.TypeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Position>().WithMany().HasForeignKey(r => r.PositionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(r => r.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(r => r.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(r => r.UpdatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(r => r.FromMonth);
    }
}

internal sealed class LeaveTypeEntryConfiguration : IEntityTypeConfiguration<LeaveTypeEntry>
{
    public void Configure(EntityTypeBuilder<LeaveTypeEntry> b)
    {
        b.ToTable("leave_types");
        b.HasKey(t => t.Id);
        b.Property(t => t.Code).HasMaxLength(LeaveTypeEntry.CodeMaxLength);
        b.Property(t => t.NameEn).HasMaxLength(LeaveTypeEntry.NameMaxLength);
        b.Property(t => t.NameAr).HasMaxLength(LeaveTypeEntry.NameMaxLength);
        b.Ignore(t => t.BuiltIn);
        b.Ignore(t => t.Kind);
        b.HasIndex(t => t.Code).IsUnique().HasDatabaseName("ux_leave_types_code");
    }
}

internal sealed class PaymentMethodConfiguration : IEntityTypeConfiguration<PaymentMethod>
{
    public void Configure(EntityTypeBuilder<PaymentMethod> b)
    {
        b.ToTable("payment_methods");
        b.HasRowVersion();
        b.HasKey(m => m.Id);
        b.Property(m => m.Code).HasMaxLength(PaymentMethod.CodeMaxLength);
        b.Property(m => m.NameEn).HasMaxLength(PaymentMethod.NameMaxLength);
        b.Property(m => m.NameAr).HasMaxLength(PaymentMethod.NameMaxLength);
        b.HasIndex(m => m.Code).IsUnique().HasDatabaseName("ux_payment_methods_code");
    }
}

internal sealed class CustomFieldDefinitionConfiguration : IEntityTypeConfiguration<CustomFieldDefinition>
{
    public void Configure(EntityTypeBuilder<CustomFieldDefinition> b)
    {
        b.ToTable("custom_field_definitions");
        b.HasRowVersion();
        b.HasKey(d => d.Id);
        b.Property(d => d.Entity).HasConversion<string>().HasMaxLength(16);
        b.Property(d => d.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(d => d.LabelEn).HasMaxLength(CustomFieldDefinition.LabelMaxLength);
        b.Property(d => d.LabelAr).HasMaxLength(CustomFieldDefinition.LabelMaxLength);
        b.Property(d => d.Options).HasMaxLength(CustomFieldDefinition.OptionsMaxLength);
        b.HasIndex(d => new { d.Entity, d.SortOrder });
    }
}

internal sealed class MemberFieldValueConfiguration : IEntityTypeConfiguration<MemberFieldValue>
{
    public void Configure(EntityTypeBuilder<MemberFieldValue> b)
    {
        b.ToTable("member_field_values");
        b.HasRowVersion();
        b.HasKey(v => v.Id);
        b.Property(v => v.Value).HasMaxLength(MemberFieldValue.ValueMaxLength);
        b.HasOne<Member>().WithMany().HasForeignKey(v => v.MemberId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<CustomFieldDefinition>().WithMany().HasForeignKey(v => v.DefinitionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(v => new { v.MemberId, v.DefinitionId }).IsUnique().HasDatabaseName("ux_member_field_values_field");
    }
}

internal sealed class StaffFieldValueConfiguration : IEntityTypeConfiguration<StaffFieldValue>
{
    public void Configure(EntityTypeBuilder<StaffFieldValue> b)
    {
        b.ToTable("staff_field_values");
        b.HasKey(v => v.Id);
        b.Property(v => v.Value).HasMaxLength(MemberFieldValue.ValueMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(v => v.StaffId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<CustomFieldDefinition>().WithMany().HasForeignKey(v => v.DefinitionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(v => new { v.StaffId, v.DefinitionId }).IsUnique().HasDatabaseName("ux_staff_field_values_field");
    }
}

// The H2 columns of older tables.

internal sealed class SubscriptionPaymentMethodConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> b) =>
        b.HasOne<PaymentMethod>().WithMany().HasForeignKey(s => s.PaymentMethodId).OnDelete(DeleteBehavior.Restrict);
}

internal sealed class SalePaymentMethodConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> b) =>
        b.HasOne<PaymentMethod>().WithMany().HasForeignKey(s => s.PaymentMethodId).OnDelete(DeleteBehavior.Restrict);
}

internal sealed class ExpensePaymentMethodConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> b) =>
        b.HasOne<PaymentMethod>().WithMany().HasForeignKey(x => x.PaymentMethodId).OnDelete(DeleteBehavior.Restrict);
}

internal sealed class LeaveTypeIdConfiguration : IEntityTypeConfiguration<Leave>
{
    public void Configure(EntityTypeBuilder<Leave> b) =>
        b.HasOne<LeaveTypeEntry>().WithMany().HasForeignKey(l => l.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
}

internal sealed class PayAdjustmentTypeConfiguration : IEntityTypeConfiguration<PayAdjustment>
{
    public void Configure(EntityTypeBuilder<PayAdjustment> b) =>
        b.HasOne<PayItemType>().WithMany().HasForeignKey(a => a.TypeId).OnDelete(DeleteBehavior.Restrict);
}
