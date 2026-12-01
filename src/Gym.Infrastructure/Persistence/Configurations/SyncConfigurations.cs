using Gym.Infrastructure.Sync;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>The change version every synced row carries (<c>row_version</c>), set by a server trigger on each write.</summary>
internal static class SyncColumns
{
    /// <summary>
    /// A shadow property (not on the domain class): on the server a trigger sets it from the sequence
    /// <see cref="GymDbContext.SyncVersionSequence"/> on every insert and update; on a station it is the server's value
    /// (0 for a row made on the station that the server has not sent back yet).
    /// </summary>
    public static void HasRowVersion<T>(this EntityTypeBuilder<T> b)
        where T : class
    {
        b.Property<long>(SyncTables.RowVersion).HasDefaultValue(0L).ValueGeneratedOnAddOrUpdate();
        b.HasIndex(SyncTables.RowVersion);
    }
}

internal sealed class SyncOperationConfiguration : IEntityTypeConfiguration<SyncOperationRecord>
{
    public void Configure(EntityTypeBuilder<SyncOperationRecord> b)
    {
        b.ToTable("sync_operations");
        b.HasKey(o => o.Id);
        b.Property(o => o.Id).ValueGeneratedNever();
        b.Property(o => o.Kind).HasMaxLength(SyncOperationRecord.KindMaxLength);
        b.Property(o => o.Scope).HasMaxLength(16);
        b.Property(o => o.StationId).HasMaxLength(SyncOperationRecord.StationMaxLength);
        b.Property(o => o.StationName).HasMaxLength(SyncOperationRecord.StationMaxLength);
        b.Property(o => o.Status).HasMaxLength(SyncOperationRecord.StatusMaxLength);
        b.Property(o => o.ErrorCode).HasMaxLength(SyncOperationRecord.CodeMaxLength);
        b.Property(o => o.ErrorMessage).HasMaxLength(SyncOperationRecord.MessageMaxLength);
        b.HasIndex(o => o.ReceivedAt);
        b.HasIndex(o => new { o.StationId, o.ReceivedAt });
    }
}

internal sealed class SyncAlertConfiguration : IEntityTypeConfiguration<SyncAlert>
{
    public void Configure(EntityTypeBuilder<SyncAlert> b)
    {
        b.ToTable("sync_alerts");
        b.HasKey(a => a.Id);
        b.Property(a => a.Kind).HasMaxLength(SyncAlert.KindMaxLength);
        b.Property(a => a.Station).HasMaxLength(SyncOperationRecord.StationMaxLength);
        b.Property(a => a.OpKind).HasMaxLength(SyncOperationRecord.KindMaxLength);
        b.Property(a => a.Code).HasMaxLength(SyncOperationRecord.CodeMaxLength);
        b.Property(a => a.Detail).HasMaxLength(SyncAlert.DetailMaxLength);
        b.HasIndex(a => a.At);
        b.HasIndex(a => a.ResolvedAt);
    }
}

internal sealed class MemberChangeConfiguration : IEntityTypeConfiguration<MemberChange>
{
    public void Configure(EntityTypeBuilder<MemberChange> b)
    {
        b.ToTable("member_changes");
        b.HasKey(c => c.Id);
        b.Property(c => c.Station).HasMaxLength(SyncOperationRecord.StationMaxLength);
        b.Property(c => c.StationId).HasMaxLength(SyncOperationRecord.StationMaxLength);
        b.Property(c => c.Outcome).HasMaxLength(MemberChange.OutcomeMaxLength);
        b.HasIndex(c => new { c.MemberId, c.EditedAt });
    }
}

internal sealed class SyncTombstoneConfiguration : IEntityTypeConfiguration<SyncTombstone>
{
    public void Configure(EntityTypeBuilder<SyncTombstone> b)
    {
        b.ToTable("sync_tombstones");
        b.HasKey(t => t.Version);
        b.Property(t => t.Version).ValueGeneratedNever();
        b.Property(t => t.TableName).HasMaxLength(64);
        b.Property(t => t.RowKey).HasMaxLength(64);
    }
}

internal sealed class SyncMetaConfiguration : IEntityTypeConfiguration<SyncMeta>
{
    public void Configure(EntityTypeBuilder<SyncMeta> b)
    {
        b.ToTable("sync_meta", t => t.HasCheckConstraint("ck_sync_meta_single_row", $"id = {SyncMeta.SingletonId}"));
        b.HasKey(m => m.Id);
        b.Property(m => m.Id).ValueGeneratedNever();
    }
}
