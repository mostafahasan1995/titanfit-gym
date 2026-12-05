using Gym.Infrastructure.Sync;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Gym.Infrastructure.Persistence;

/// <summary>
/// The database model. On the server: PostgreSQL, every table (<see cref="ModelScope.Server"/>). On a station PC: the
/// same model on the local encrypted SQLite database, only the tables of the app (<see cref="ModelScope.Reception"/> or
/// <see cref="ModelScope.Cafeteria"/>): the same tables and columns, built from the same configurations (docs/PLAN.md,
/// "Local-first storage and sync"). Table and column names are snake_case.
/// </summary>
public sealed partial class GymDbContext : DbContext
{
    /// <summary>Gives <see cref="Member.MemberNo"/>; safe when 2 reception PCs register at the same time.</summary>
    public const string MemberNumberSequence = "member_numbers";

    /// <summary>Gives <see cref="Sale.Number"/> (the receipt number).</summary>
    public const string SaleNumberSequence = "sale_numbers";

    /// <summary>Gives the change version of every row of a synced table (<see cref="SyncColumns.RowVersion"/>), see <see cref="SyncTables"/>.</summary>
    public const string SyncVersionSequence = "sync_versions";

    public const string NpgsqlProvider = "Npgsql.EntityFrameworkCore.PostgreSQL";
    public const string SqliteProvider = "Microsoft.EntityFrameworkCore.Sqlite";

    public GymDbContext(DbContextOptions<GymDbContext> options)
        : this(options, ModelScope.Server)
    {
    }

    public GymDbContext(DbContextOptions<GymDbContext> options, ModelScope scope)
        : base(options)
    {
        Scope = scope;
    }

    /// <summary>Which tables this model has: all of them (server) or a station app's.</summary>
    public ModelScope Scope { get; }

    /// <summary>True on a station's local SQLite database.</summary>
    public bool IsSqlite => string.Equals(Database.ProviderName, SqliteProvider, StringComparison.Ordinal);

    /// <summary>
    /// Station only: gives the provisional (negative) keys and numbers of rows made on the station until the server's copy
    /// arrives, so they never clash with the server's rows.
    /// </summary>
    public ProvisionalValues? Provisional { get; set; }

    public DbSet<Member> Members => Set<Member>();

    public DbSet<Subscription> Subscriptions => Set<Subscription>();

    public DbSet<Plan> Plans => Set<Plan>();

    public DbSet<CheckIn> CheckIns => Set<CheckIn>();

    public DbSet<StaffMember> Staff => Set<StaffMember>();

    public DbSet<StaffRating> StaffRatings => Set<StaffRating>();

    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<Sale> Sales => Set<Sale>();

    public DbSet<SaleLine> SaleLines => Set<SaleLine>();

    public DbSet<Shift> Shifts => Set<Shift>();

    public DbSet<GymSettings> Settings => Set<GymSettings>();

    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();

    public DbSet<CurrencyChange> CurrencyChanges => Set<CurrencyChange>();

    // HR, attendance and finance (H1). Synced: positions, work shifts, staff cards, schedule days, punches, role
    // permissions, fingerprints. Server only: the rest (money and HR decisions).

    public DbSet<Position> Positions => Set<Position>();

    public DbSet<PositionTerms> PositionTerms => Set<PositionTerms>();

    public DbSet<WorkShift> WorkShifts => Set<WorkShift>();

    public DbSet<StaffCard> StaffCards => Set<StaffCard>();

    public DbSet<StaffPay> StaffPay => Set<StaffPay>();

    public DbSet<ScheduleDay> ScheduleDays => Set<ScheduleDay>();

    public DbSet<AttendancePunch> AttendancePunches => Set<AttendancePunch>();

    public DbSet<PunchCorrection> PunchCorrections => Set<PunchCorrection>();

    public DbSet<OvertimeRequest> OvertimeRequests => Set<OvertimeRequest>();

    public DbSet<OvertimeApproval> OvertimeApprovals => Set<OvertimeApproval>();

    public DbSet<Leave> Leaves => Set<Leave>();

    public DbSet<AbsenceReview> AbsenceReviews => Set<AbsenceReview>();

    public DbSet<Penalty> Penalties => Set<Penalty>();

    public DbSet<PayAdjustment> PayAdjustments => Set<PayAdjustment>();

    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();

    public DbSet<PayrollLine> PayrollLines => Set<PayrollLine>();

    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();

    public DbSet<Expense> Expenses => Set<Expense>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<Fingerprint> Fingerprints => Set<Fingerprint>();

    // Server only (the sync bookkeeping).

    public DbSet<SyncOperationRecord> SyncOperations => Set<SyncOperationRecord>();

    public DbSet<SyncAlert> SyncAlerts => Set<SyncAlert>();

    public DbSet<MemberChange> MemberChanges => Set<MemberChange>();

    public DbSet<SyncTombstone> SyncTombstones => Set<SyncTombstone>();

    public DbSet<SyncMeta> SyncMeta => Set<SyncMeta>();

    /// <summary>Money columns: US dollars with cents, pounds and rates with 2 decimals (numeric(14,2)).</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        configurationBuilder.Properties<decimal>().HavePrecision(14, 2);
        if (IsSqlite)
        {
            // SQLite keeps no time zone: times are UTC like on the server (the column stays TEXT).
            configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        if (!IsSqlite)
        {
            modelBuilder.HasSequence<int>(MemberNumberSequence).StartsAt(1).IncrementsBy(1);
            modelBuilder.HasSequence<long>(SaleNumberSequence).StartsAt(1).IncrementsBy(1);
            modelBuilder.HasSequence<long>(SyncVersionSequence).StartsAt(1).IncrementsBy(1);
        }

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GymDbContext).Assembly);

        if (Scope != ModelScope.Server)
        {
            foreach (var type in StationModel.IgnoredTypes(Scope))
            {
                modelBuilder.Ignore(type);
            }
        }

        if (IsSqlite)
        {
            StationModel.Adjust(modelBuilder);
        }
    }
}

/// <summary>Reads a DateTime from SQLite as UTC (the server's timestamps are UTC).</summary>
internal sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
    {
    }
}

/// <summary>The tables a <see cref="GymDbContext"/> has.</summary>
public enum ModelScope
{
    /// <summary>Every table (the server's PostgreSQL database).</summary>
    Server = 0,

    /// <summary>A Reception PC: members, subscriptions, plans, check-ins, staff (logins), settings, rates.</summary>
    Reception = 1,

    /// <summary>A Cafeteria PC: categories, products, stock, sales, shifts, staff (logins), settings, rates. No member data.</summary>
    Cafeteria = 2,
}

/// <summary>
/// EF keeps one model per context type; the model differs by provider (each provider has its own internal services) and
/// by <see cref="GymDbContext.Scope"/>, so the scope is part of the cache key.
/// </summary>
public sealed class GymModelCacheKeyFactory : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime) =>
        context is GymDbContext gym ? (context.GetType(), gym.Scope, designTime) : (object)(context.GetType(), designTime);
}
