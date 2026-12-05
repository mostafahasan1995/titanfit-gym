namespace Gym.Infrastructure.Persistence;

/// <summary>H2: permissions per position and per staff member (synced), the audit log (server only).</summary>
public sealed partial class GymDbContext
{
    public DbSet<PositionPermission> PositionPermissions => Set<PositionPermission>();

    public DbSet<StaffPermission> StaffPermissions => Set<StaffPermission>();

    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();
}
