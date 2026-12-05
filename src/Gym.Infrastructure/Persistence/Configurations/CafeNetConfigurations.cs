using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

// H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)"): stock counts (server only), the settings of the weekly report
// and the discovery answer, the offline shift close. The extra settings and shift columns are configured here, next to
// their own configurations (EF applies both).

internal sealed class StockCountConfiguration : IEntityTypeConfiguration<StockCount>
{
    public void Configure(EntityTypeBuilder<StockCount> b)
    {
        b.ToTable("stock_counts");
        b.HasKey(c => c.Id);
        b.Property(c => c.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(c => c.Currency).HasConversion<string>().HasMaxLength(8);
        b.Property(c => c.Note).HasMaxLength(StockCount.NoteMaxLength);
        b.HasOne<ProductCategory>().WithMany().HasForeignKey(c => c.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(c => c.StartedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(c => c.ClosedById).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(c => c.Lines).WithOne().HasForeignKey(l => l.CountId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(c => c.StartedAt);
        b.HasIndex(c => c.ClosedAt);
    }
}

internal sealed class StockCountLineConfiguration : IEntityTypeConfiguration<StockCountLine>
{
    public void Configure(EntityTypeBuilder<StockCountLine> b)
    {
        b.ToTable("stock_count_lines", t =>
        {
            t.HasCheckConstraint("ck_stock_count_lines_counted", "counted_quantity IS NULL OR counted_quantity >= 0");
            t.HasCheckConstraint("ck_stock_count_lines_price", "unit_price >= 0");
        });
        b.HasKey(l => l.Id);
        b.HasOne(l => l.Product).WithMany().HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(l => l.CountedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(l => new { l.CountId, l.ProductId }).IsUnique().HasDatabaseName("ux_stock_count_lines_product");
    }
}

/// <summary>The H2 settings: the gym name (discovery) and the weekly report's first day.</summary>
internal sealed class SettingsH2Configuration : IEntityTypeConfiguration<GymSettings>
{
    public void Configure(EntityTypeBuilder<GymSettings> b)
    {
        b.Property(s => s.GymName).HasMaxLength(GymSettings.GymNameMaxLength).HasDefaultValue(GymSettings.DefaultGymName);
        b.Property(s => s.WeekStartsOn).HasConversion<string>().HasMaxLength(16)
            .HasDefaultValue(GymSettings.DefaultWeekStartsOn).HasSentinel((DayOfWeek)(-1));
    }
}
