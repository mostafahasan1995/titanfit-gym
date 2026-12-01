using Microsoft.EntityFrameworkCore.Storage;

namespace Gym.Infrastructure.Services;

/// <summary>
/// A transaction that joins the one already open on the context, if any: a station's operation is applied on the server
/// (and on the station) in one transaction together with its record, so a service must not start a second one.
/// </summary>
internal static class Transactions
{
    public static async Task<JoinedTransaction> BeginAsync(GymDbContext db, CancellationToken ct) =>
        db.Database.CurrentTransaction is not null
            ? new JoinedTransaction(null)
            : new JoinedTransaction(await db.Database.BeginTransactionAsync(ct));
}

/// <summary>Commits and disposes only a transaction it started itself.</summary>
internal sealed class JoinedTransaction(IDbContextTransaction? owned) : IAsyncDisposable
{
    public Task CommitAsync(CancellationToken ct) => owned?.CommitAsync(ct) ?? Task.CompletedTask;

    public ValueTask DisposeAsync() => owned?.DisposeAsync() ?? ValueTask.CompletedTask;
}

/// <summary>Row locks are PostgreSQL's; SQLite (a station) writes one transaction at a time anyway.</summary>
internal static class Locks
{
    public static bool IsPostgres(GymDbContext db) => !db.IsSqlite;
}
