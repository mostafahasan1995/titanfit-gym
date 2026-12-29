namespace Gym.Infrastructure.Persistence;

// Messages to the members' phones (v0.9, docs/PLAN.md "Messages"). Server only: no station has these tables.
public sealed partial class GymDbContext
{
    public DbSet<SmsSettings> SmsSettings => Set<SmsSettings>();

    public DbSet<SmsTemplate> SmsTemplates => Set<SmsTemplate>();

    public DbSet<SmsRule> SmsRules => Set<SmsRule>();

    public DbSet<SmsBatch> SmsBatches => Set<SmsBatch>();

    /// <summary>The queue and the log.</summary>
    public DbSet<SmsMessage> SmsMessages => Set<SmsMessage>();
}
