using System.Diagnostics;

namespace Gym.Station;

/// <summary>
/// Opens a Reception or Cafeteria PC's local-first API on its encrypted database in <c>%ProgramData%\TitanFit\local</c>
/// (the key protected with DPAPI for this PC), and the app's <c>--self-test</c> check of that database.
/// </summary>
public static class StationApp
{
    /// <summary>The station's database file for an app scope.</summary>
    public static string DatabasePath(ModelScope scope) => Path.Combine(StationFolder.DefaultPath, StationStore.FileName(scope));

    /// <summary>Opens (or creates) the station database and its API for the server at <paramref name="server"/>.</summary>
    public static LocalFirstGymApi Open(Uri server, ModelScope scope)
    {
        ArgumentNullException.ThrowIfNull(server);
        // An unreachable server fails the connection in 3 s (the PC works offline at once); a slow answer gets 10 s.
        var remote = new GymApiClient(StationHttp.CreateClient(server));

        // The app starts on the UI thread before its window exists: the file is opened on a pool thread (no UI context).
        var options = new LocalFirstOptions(
            DatabasePath(scope), scope, new DpapiStationKey(StationFolder.DefaultPath), remote, LocalFirstOptions.AppPermissionFor(scope));
        return Task.Run(() => LocalFirstGymApi.OpenAsync(options)).GetAwaiter().GetResult();
    }

    /// <summary>
    /// The self-test check: the real station database opens (created when missing) with its DPAPI key, SQLCipher is the
    /// SQLite library, the file is not readable as plain SQLite, a wrong key cannot open it, and the folder is locked.
    /// </summary>
    public static string SelfTest(ModelScope scope)
    {
        var watch = Stopwatch.StartNew();
        var path = DatabasePath(scope);
        var key = new DpapiStationKey(StationFolder.DefaultPath);
        string cipher;
        string action;
        using (var store = Task.Run(() => StationStore.OpenAsync(path, scope, key)).GetAwaiter().GetResult())
        {
            cipher = Task.Run(() => store.CipherVersionAsync()).GetAwaiter().GetResult();
            action = store.SchemaAction;
            using var db = store.CreateContext();
            var tables = SyncTables.For(scope).Count(t => db.Model.FindEntityType(t.ClrType) is not null);
            if (tables != SyncTables.For(scope).Count)
            {
                throw new InvalidOperationException($"The station model has {tables} of {SyncTables.For(scope).Count} tables.");
            }
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (StationStore.LooksUnencrypted(path))
        {
            throw new InvalidOperationException($"{path} is not encrypted (it starts with the plain SQLite header).");
        }

        var wrongKeyRefused = false;
        try
        {
            using var wrong = Task.Run(() => StationStore.OpenAsync(path, scope, new FixedStationKey(new byte[32]))).GetAwaiter().GetResult();
        }
#pragma warning disable CA1031 // Any failure here is the expected one: the file cannot be read without its key.
        catch (Exception)
#pragma warning restore CA1031
        {
            wrongKeyRefused = true;
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (!wrongKeyRefused)
        {
            throw new InvalidOperationException($"{path} opened with a wrong key.");
        }

        var folder = StationFolder.Check(StationFolder.DefaultPath);
        return $"SQLCipher {cipher}, {Path.GetFileName(path)} {action}, encrypted (a wrong key is refused), {key.Describe()}, folder {folder}, {watch.ElapsedMilliseconds} ms";
    }
}
