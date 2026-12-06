using Microsoft.EntityFrameworkCore.Metadata;

namespace Gym.Infrastructure.Sync;

/// <summary>
/// The tables a station keeps a copy of, and which app's station keeps each one (docs/PLAN.md, "Local-first storage and
/// sync"). Every row of these tables carries a change version (<see cref="RowVersion"/>, <c>row_version</c>) that a server
/// trigger takes from one sequence on each insert and update, and a delete leaves a tombstone: the change feed sends a
/// station what changed after the version it has.
/// </summary>
public static class SyncTables
{
    /// <summary>The shadow property (column <c>row_version</c>) on every synced table.</summary>
    public const string RowVersion = "RowVersion";

    public static IReadOnlyList<SyncTable> All { get; } =
    [
        new SyncTable<Position>("positions", ModelScope.Reception, ModelScope.Cafeteria),
        new SyncTable<WorkShift>("work_shifts", ModelScope.Reception, ModelScope.Cafeteria),
        new SyncTable<StaffMember>("staff", ModelScope.Reception, ModelScope.Cafeteria),
        new SyncTable<GymSettings>("settings", ModelScope.Reception, ModelScope.Cafeteria),
        new SyncTable<ExchangeRate>("exchange_rates", ModelScope.Reception, ModelScope.Cafeteria),
        new SyncTable<CurrencyChange>("currency_changes", ModelScope.Reception, ModelScope.Cafeteria),
        new SyncTable<Plan>("plans", ModelScope.Reception),
        new SyncTable<Member>("members", ModelScope.Reception),
        new SyncTable<Subscription>("subscriptions", ModelScope.Reception),
        new SyncTable<CheckIn>("check_ins", ModelScope.Reception),
        new SyncTable<ProductCategory>("product_categories", ModelScope.Cafeteria),
        new SyncTable<Product>("products", ModelScope.Cafeteria),
        new SyncTable<Shift>("shifts", ModelScope.Cafeteria),
        new SyncTable<Sale>("sales", ModelScope.Cafeteria),
        new SyncTable<SaleLine>("sale_lines", ModelScope.Cafeteria),
        new SyncTable<StockMovement>("stock_movements", ModelScope.Cafeteria),
        new SyncTable<StaffCard>("staff_cards", ModelScope.Reception),
        new SyncTable<ScheduleDay>("schedule_days", ModelScope.Reception),
        new SyncTable<AttendancePunch>("attendance_punches", ModelScope.Reception),
        new SyncTable<Fingerprint>("fingerprints", ModelScope.Reception),
        new SyncTable<PositionPermission>("position_permissions", ModelScope.Reception, ModelScope.Cafeteria),
        new SyncTable<StaffPermission>("staff_permissions", ModelScope.Reception, ModelScope.Cafeteria),
        new SyncTable<PaymentMethod>("payment_methods", ModelScope.Reception, ModelScope.Cafeteria),
        new SyncTable<CustomFieldDefinition>("custom_field_definitions", ModelScope.Reception, ModelScope.Cafeteria),
        new SyncTable<MemberFieldValue>("member_field_values", ModelScope.Reception),
        new SyncTable<DocumentTemplate>("document_templates", ModelScope.Reception),
        new SyncTable<DocumentTemplateVersion>("document_template_versions", ModelScope.Reception),
        new SyncTable<DocumentAcceptance>("document_acceptances", ModelScope.Reception),
    ];

    /// <summary>
    /// Columns never sent to a station: they stay empty there (a station never holds password hashes; H3: nor the
    /// acceptances' signature images, <c>has_signature</c> tells there is one).
    /// </summary>
    public static IReadOnlySet<(string Table, string Column)> Redacted { get; } = new HashSet<(string, string)>
    {
        ("staff", "password_hash"),
        ("document_acceptances", "signature"),
    };

    /// <summary>
    /// Values a station gets differently from the server's stored ones (H2): the fingerprint templates are decrypted (the
    /// server keeps them encrypted at rest; the stations' database is SQCipher-encrypted). A template the key cannot read is
    /// sent empty. Changes the (tracked, never saved) row in place.
    /// </summary>
    public static void ToStationView(object row, Storage.FingerprintCipher? cipher)
    {
        if (row is Fingerprint fingerprint && cipher is not null)
        {
            fingerprint.Template = cipher.TryDecrypt(fingerprint.Template) ?? [];
        }
    }

    /// <summary>The tables of a station app (the server has them all).</summary>
    public static IReadOnlyList<SyncTable> For(ModelScope scope) =>
        scope == ModelScope.Server ? All : All.Where(t => t.Scopes.Contains(scope)).ToList();

    /// <summary>The tables of a scope name (<c>reception</c> / <c>cafeteria</c>).</summary>
    public static IReadOnlyList<SyncTable> For(string scope) => For(ScopeOf(scope));

    public static ModelScope ScopeOf(string? scope) => scope switch
    {
        SyncScopeNames.Reception => ModelScope.Reception,
        SyncScopeNames.Cafeteria => ModelScope.Cafeteria,
        _ => throw new DomainException("invalid_scope", $"Unknown sync scope '{scope}'."),
    };

    public static string NameOf(ModelScope scope) => scope switch
    {
        ModelScope.Reception => SyncScopeNames.Reception,
        ModelScope.Cafeteria => SyncScopeNames.Cafeteria,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Only a station scope has a name."),
    };

    public static SyncTable? Find(string table) => All.FirstOrDefault(t => t.Name == table);

    /// <summary>The columns of a table in a model, sorted by name (the shadow <c>row_version</c> included).</summary>
    public static IReadOnlyList<SyncColumn> Columns(IEntityType entityType)
    {
        ArgumentNullException.ThrowIfNull(entityType);
        var table = StoreObjectIdentifier.Table(entityType.GetTableName()!, entityType.GetSchema());
        return entityType.GetProperties()
            .Select(p => new SyncColumn(p.GetColumnName(table) ?? throw new InvalidOperationException($"{p.Name} has no column."), p))
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .ToList();
    }
}

/// <summary>A column of a synced table and its property in the model.</summary>
public sealed record SyncColumn(string Name, IProperty Property);

/// <summary>A synced table: its name, its entity type and the station apps that keep it.</summary>
public abstract class SyncTable(string name, Type clrType, IReadOnlyList<ModelScope> scopes)
{
    public string Name { get; } = name;

    public Type ClrType { get; } = clrType;

    public IReadOnlyList<ModelScope> Scopes { get; } = scopes;

    public IEntityType EntityType(DbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Model.FindEntityType(ClrType) ?? throw new InvalidOperationException($"The model has no {Name} table.");
    }

    /// <summary>The rows changed after <paramref name="since"/> (tracked, so the version can be read), oldest change first.</summary>
    public abstract Task<List<object>> ChangedAsync(GymDbContext db, long since, int limit, CancellationToken ct);

    /// <summary>The highest change version in the table (0 when empty).</summary>
    public abstract Task<long> MaxVersionAsync(GymDbContext db, CancellationToken ct);

    /// <summary>Every row (tracked), for the comparisons in the tests and the station's checks.</summary>
    public abstract Task<List<object>> AllAsync(GymDbContext db, CancellationToken ct);

    /// <summary>The number of rows.</summary>
    public abstract Task<int> CountAsync(GymDbContext db, CancellationToken ct);
}

public sealed class SyncTable<T>(string name, params ModelScope[] scopes) : SyncTable(name, typeof(T), scopes)
    where T : class
{
    public override async Task<List<object>> ChangedAsync(GymDbContext db, long since, int limit, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        var rows = await db.Set<T>()
            .Where(e => EF.Property<long>(e, SyncTables.RowVersion) > since)
            .OrderBy(e => EF.Property<long>(e, SyncTables.RowVersion))
            .Take(limit)
            .ToListAsync(ct);
        return rows.Cast<object>().ToList();
    }

    public override async Task<long> MaxVersionAsync(GymDbContext db, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        return await db.Set<T>().MaxAsync(e => (long?)EF.Property<long>(e, SyncTables.RowVersion), ct) ?? 0;
    }

    public override async Task<List<object>> AllAsync(GymDbContext db, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        return (await db.Set<T>().ToListAsync(ct)).Cast<object>().ToList();
    }

    public override Task<int> CountAsync(GymDbContext db, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Set<T>().CountAsync(ct);
    }
}
