using Gym.Infrastructure.Sync;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace Gym.Infrastructure.Persistence;

/// <summary>
/// What differs on a station's SQLite database, without changing a table or a column: no PostgreSQL sequences (the
/// member number and the receipt number of a row made on the station are provisional negative numbers until the
/// server's copy arrives), and keys of rows made on the station are provisional negative numbers too, so they never
/// clash with the server's keys (always positive).
/// </summary>
internal static class StationModel
{
    /// <summary>The entity types a station's database leaves out (other app's tables and the server's bookkeeping).</summary>
    public static IEnumerable<Type> IgnoredTypes(ModelScope scope)
    {
        var kept = SyncTables.For(scope).Select(t => t.ClrType).ToHashSet();
        return GymEntityTypes.All.Where(t => !kept.Contains(t));
    }

    public static void Adjust(ModelBuilder modelBuilder)
    {
        modelBuilder.Model.RemoveSequence(GymDbContext.MemberNumberSequence);
        modelBuilder.Model.RemoveSequence(GymDbContext.SaleNumberSequence);
        modelBuilder.Model.RemoveSequence(GymDbContext.SyncVersionSequence);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToList())
        {
            var builder = modelBuilder.Entity(entityType.ClrType);
            foreach (var property in entityType.GetProperties().ToList())
            {
                if (property.GetDefaultValueSql() is { } sql && sql.Contains("nextval", StringComparison.Ordinal))
                {
                    property.SetDefaultValueSql(null);
                    builder.Property(property.Name).ValueGeneratedOnAdd().HasValueGenerator(GeneratorFor(property.ClrType));
                }
            }

            if (entityType.FindPrimaryKey() is { Properties: [var key] } && key.ValueGenerated == Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAdd
                && (key.ClrType == typeof(int) || key.ClrType == typeof(long)))
            {
                builder.Property(key.Name).HasValueGenerator(GeneratorFor(key.ClrType));
            }
        }
    }

    private static Type GeneratorFor(Type type) =>
        type == typeof(int) ? typeof(ProvisionalIntGenerator)
        : type == typeof(long) ? typeof(ProvisionalLongGenerator)
        : throw new InvalidOperationException($"No provisional values for {type}.");
}

/// <summary>Every entity type of the model (the server's tables).</summary>
internal static class GymEntityTypes
{
    public static IReadOnlyList<Type> All { get; } =
    [
        typeof(Member), typeof(Subscription), typeof(Plan), typeof(CheckIn), typeof(StaffMember), typeof(StaffRating),
        typeof(ProductCategory), typeof(Product), typeof(StockMovement), typeof(Sale), typeof(SaleLine), typeof(Shift),
        typeof(GymSettings), typeof(ExchangeRate), typeof(CurrencyChange),
        typeof(Position), typeof(PositionTerms), typeof(WorkShift), typeof(StaffCard), typeof(StaffPay), typeof(ScheduleDay),
        typeof(AttendancePunch), typeof(PunchCorrection), typeof(OvertimeRequest), typeof(OvertimeApproval), typeof(Leave),
        typeof(AbsenceReview), typeof(Penalty), typeof(PayAdjustment), typeof(PayrollRun), typeof(PayrollLine), typeof(CancelledPayroll),
        typeof(ExpenseCategory), typeof(Expense), typeof(Fingerprint),
        typeof(SyncOperationRecord), typeof(SyncAlert), typeof(MemberChange), typeof(SyncTombstone), typeof(SyncMeta),
        typeof(PositionPermission), typeof(StaffPermission), typeof(AuditEntry),
        typeof(StockCount), typeof(StockCountLine),
        typeof(PayItemType), typeof(PayRule), typeof(LeaveTypeEntry), typeof(PaymentMethod), typeof(CustomFieldDefinition),
        typeof(MemberFieldValue), typeof(StaffFieldValue),
        typeof(DocumentTemplate), typeof(DocumentTemplateVersion), typeof(DocumentAcceptance), typeof(StaffContract),
        typeof(Section), typeof(CashBox), typeof(CashMovement), typeof(CashTransfer), typeof(Voucher), typeof(MonthClose),
        typeof(Warehouse), typeof(StockDocument), typeof(StockDocumentLine), typeof(ProductCost), typeof(Supplier), typeof(Purchase),
        typeof(PurchaseLine), typeof(Person), typeof(DebtMovement), typeof(PayrollDebt), typeof(Refund), typeof(RefundLine),
        typeof(CashCollection), typeof(CashCollectionLine),
        typeof(SmsSettings), typeof(SmsTemplate), typeof(SmsRule), typeof(SmsBatch), typeof(SmsMessage),
    ];
}

/// <summary>
/// The provisional values of one station database: negative, counting down from below the lowest one in use, so a key
/// or number made on the station is never one the server gives (the server's are positive).
/// </summary>
public sealed class ProvisionalValues(long lowestInUse)
{
    private long next = Math.Min(lowestInUse, 0);

    public long Next() => Interlocked.Decrement(ref next);
}

internal sealed class ProvisionalLongGenerator : ValueGenerator<long>
{
    public override bool GeneratesTemporaryValues => false;

    public override long Next(EntityEntry entry) => ProvisionalSource(entry).Next();

    internal static ProvisionalValues ProvisionalSource(EntityEntry entry) =>
        (entry.Context as GymDbContext)?.Provisional
        ?? throw new InvalidOperationException("A station database context needs its provisional values (GymDbContext.Provisional).");
}

internal sealed class ProvisionalIntGenerator : ValueGenerator<int>
{
    public override bool GeneratesTemporaryValues => false;

    public override int Next(EntityEntry entry) => checked((int)ProvisionalLongGenerator.ProvisionalSource(entry).Next());
}
