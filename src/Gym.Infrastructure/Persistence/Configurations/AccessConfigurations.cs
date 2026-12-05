using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

// Permissions per position and per staff member (synced to both station scopes) and the audit log (server only). H2.

internal sealed class PositionPermissionConfiguration : IEntityTypeConfiguration<PositionPermission>
{
    public void Configure(EntityTypeBuilder<PositionPermission> b)
    {
        b.ToTable("position_permissions");
        b.HasRowVersion();
        b.HasKey(p => p.Id);
        b.Property(p => p.Name).HasMaxLength(PositionPermission.NameMaxLength);
        b.HasOne<Position>().WithMany().HasForeignKey(p => p.PositionId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(p => p.GrantedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(p => new { p.PositionId, p.Name }).IsUnique().HasDatabaseName("ux_position_permissions_name");
    }
}

internal sealed class StaffPermissionConfiguration : IEntityTypeConfiguration<StaffPermission>
{
    public void Configure(EntityTypeBuilder<StaffPermission> b)
    {
        b.ToTable("staff_permissions");
        b.HasRowVersion();
        b.HasKey(p => p.Id);
        b.Property(p => p.Name).HasMaxLength(PositionPermission.NameMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(p => p.StaffId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(p => p.SetById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(p => new { p.StaffId, p.Name }).IsUnique().HasDatabaseName("ux_staff_permissions_name");
    }
}

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> b)
    {
        b.ToTable("audit_log");
        b.HasKey(a => a.Id);
        b.Property(a => a.Action).HasMaxLength(AuditEntry.ActionMaxLength);
        b.Property(a => a.Entity).HasMaxLength(AuditEntry.EntityMaxLength);
        b.Property(a => a.EntityId).HasMaxLength(AuditEntry.EntityIdMaxLength);
        b.Property(a => a.Station).HasMaxLength(AuditEntry.StationMaxLength);
        b.Property(a => a.Note).HasMaxLength(AuditEntry.NoteMaxLength);
        b.Property(a => a.Detail).HasMaxLength(AuditEntry.DetailMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(a => a.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(a => a.At);
        b.HasIndex(a => new { a.Entity, a.EntityId });
    }
}
