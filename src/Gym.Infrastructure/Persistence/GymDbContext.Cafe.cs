namespace Gym.Infrastructure.Persistence;

/// <summary>H2: the cafeteria stock counts (server only).</summary>
public sealed partial class GymDbContext
{
    public DbSet<StockCount> StockCounts => Set<StockCount>();

    public DbSet<StockCountLine> StockCountLines => Set<StockCountLine>();
}
