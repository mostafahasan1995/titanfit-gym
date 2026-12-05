namespace Gym.Infrastructure.Persistence;

// The dynamic lists of H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)").
public sealed partial class GymDbContext
{
    public DbSet<PayItemType> PayItemTypes => Set<PayItemType>();

    public DbSet<PayRule> PayRules => Set<PayRule>();

    public DbSet<LeaveTypeEntry> LeaveTypes => Set<LeaveTypeEntry>();

    /// <summary>Synced to every station.</summary>
    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();

    /// <summary>Synced to every station.</summary>
    public DbSet<CustomFieldDefinition> CustomFields => Set<CustomFieldDefinition>();

    /// <summary>Synced to the Reception PCs.</summary>
    public DbSet<MemberFieldValue> MemberFieldValues => Set<MemberFieldValue>();

    public DbSet<StaffFieldValue> StaffFieldValues => Set<StaffFieldValue>();
}
