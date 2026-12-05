using System.Data;

namespace Gym.Infrastructure.Sync;

/// <summary>
/// The change feed for the stations (<c>GET /api/sync/changes?scope=&amp;since=&amp;limit=</c>): the rows of a scope's tables
/// changed after a version, in version order, a page at a time, and the deletes (tombstones).
/// <para>
/// Why nothing is ever missed: every insert and update of a synced row takes a new version from one sequence (a trigger),
/// and the API applies writes one request at a time (<c>WriteGate</c>), so a version is never committed after a higher
/// one; the page is read in one snapshot (repeatable read), so all its tables are read at the same moment.
/// </para>
/// </summary>
public sealed class ChangeFeedService(GymDbContext db, Storage.FingerprintCipher? cipher = null)
{
    public const int DefaultPageSize = 500;
    public const int MaxPageSize = 2000;

    public async Task<SyncChangesDto> GetChangesAsync(string scope, long since, int limit, CancellationToken ct = default)
    {
        var tables = SyncTables.For(scope);
        limit = Math.Clamp(limit, 1, MaxPageSize);
        since = Math.Max(since, 0);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var epoch = await db.SyncMeta.AsNoTracking().Select(m => (Guid?)m.Epoch).FirstOrDefaultAsync(ct) ?? Guid.Empty;
        var rows = new List<SyncRowDto>();
        var more = false;
        long maxVersion = 0;
        foreach (var table in tables)
        {
            var columns = SyncTables.Columns(table.EntityType(db));
            var changed = await table.ChangedAsync(db, since, limit, ct);
            more |= changed.Count == limit;
            foreach (var row in changed)
            {
                SyncTables.ToStationView(row, cipher);
                var entry = db.Entry(row);
                var version = (long)entry.Property(SyncTables.RowVersion).CurrentValue!;
                rows.Add(new SyncRowDto(table.Name, version, RowCodec.Encode(entry, table, columns)));
            }

            db.ChangeTracker.Clear();
            maxVersion = Math.Max(maxVersion, await table.MaxVersionAsync(db, ct));
        }

        var names = tables.Select(t => t.Name).ToList();
        var tombstones = await db.SyncTombstones.AsNoTracking()
            .Where(t => t.Version > since && names.Contains(t.TableName))
            .OrderBy(t => t.Version)
            .Take(limit)
            .Select(t => new SyncTombstoneDto(t.TableName, t.Version, t.RowKey))
            .ToListAsync(ct);
        more |= tombstones.Count == limit;
        maxVersion = Math.Max(maxVersion, await db.SyncTombstones.Where(t => names.Contains(t.TableName)).MaxAsync(t => (long?)t.Version, ct) ?? 0);
        await transaction.CommitAsync(ct);

        // The lowest `limit` versions of all tables together: every row up to the last one kept is in this page.
        var merged = rows.Select(r => new FeedItem(r.Version, r, null))
            .Concat(tombstones.Select(t => new FeedItem(t.Version, null, t)))
            .OrderBy(x => x.Version)
            .ToList();
        if (merged.Count > limit)
        {
            more = true;
            merged = merged.Take(limit).ToList();
        }

        var next = merged.Count > 0 ? merged[^1].Version : since;
        return new SyncChangesDto(
            epoch,
            since,
            next,
            more,
            maxVersion,
            merged.Where(x => x.Row is not null).Select(x => x.Row!).ToList(),
            merged.Where(x => x.Tombstone is not null).Select(x => x.Tombstone!).ToList());
    }

    private sealed record FeedItem(long Version, SyncRowDto? Row, SyncTombstoneDto? Tombstone);
}
