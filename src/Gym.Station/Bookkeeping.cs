using System.Data.Common;
using System.Globalization;
using Microsoft.AspNetCore.Identity;

namespace Gym.Station;

/// <summary>One operation waiting in the outbox (<c>local_outbox</c>), in the order it was made.</summary>
public sealed record OutboxEntry(
    long Seq, Guid OpId, string Kind, DateTime At, int StaffId, string? StaffName, bool Offline, string Payload, string? Summary, int Attempts, string? LastError,
    bool Acked = false, string? Outcome = null);

/// <summary>The station's bookkeeping tables: the outbox, the "needs attention" list, the offline logins, the photo cache.</summary>
internal static class Bookkeeping
{
    private const string OutboxColumns = "seq, op_id, kind, at, staff_id, staff_name, offline, payload, summary, attempts, last_error, acked, outcome";

    public static async Task<long> AddAsync(DbConnection connection, DbTransaction? transaction, OutboxEntry entry, CancellationToken ct)
    {
        await StationStore.ExecuteAsync(
            connection, transaction,
            "INSERT INTO local_outbox (op_id, kind, at, staff_id, staff_name, offline, payload, summary) VALUES ($op, $kind, $at, $staff, $name, $offline, $payload, $summary);",
            ct,
            ("$op", entry.OpId.ToString("D")), ("$kind", entry.Kind), ("$at", Time(entry.At)), ("$staff", entry.StaffId), ("$name", entry.StaffName),
            ("$offline", entry.Offline ? 1 : 0), ("$payload", entry.Payload), ("$summary", entry.Summary));
        return long.Parse(await StationStore.ScalarAsync(connection, transaction, "SELECT last_insert_rowid();", ct) ?? "0", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The operations in the outbox in order: not sent yet, and (with <paramref name="withAcked"/>) the ones the server
    /// applied whose rows have not been downloaded yet (their effect stays on this PC until then).
    /// </summary>
    public static async Task<IReadOnlyList<OutboxEntry>> PendingAsync(
        DbConnection connection, DbTransaction? transaction, CancellationToken ct, int limit = int.MaxValue, bool withAcked = false)
    {
        var list = new List<OutboxEntry>();
        await using var command = StationStore.Command(
            connection, transaction,
            $"SELECT {OutboxColumns} FROM local_outbox WHERE acked = 0 OR $withAcked = 1 ORDER BY seq LIMIT $limit;",
            ("$limit", limit), ("$withAcked", withAcked ? 1 : 0));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(new OutboxEntry(
                reader.GetInt64(0),
                Guid.Parse(reader.GetString(1)),
                reader.GetString(2),
                ParseTime(reader.GetString(3)),
                reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.GetInt64(6) != 0,
                reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.GetInt32(9),
                reader.IsDBNull(10) ? null : reader.GetString(10),
                reader.GetInt64(11) != 0,
                reader.IsDBNull(12) ? null : reader.GetString(12)));
        }

        return list;
    }

    /// <summary>The operations not sent yet.</summary>
    public static async Task<int> CountAsync(DbConnection connection, DbTransaction? transaction, CancellationToken ct) =>
        int.Parse(await StationStore.ScalarAsync(connection, transaction, "SELECT COUNT(*) FROM local_outbox WHERE acked = 0;", ct) ?? "0", CultureInfo.InvariantCulture);

    /// <summary>When the oldest operation still waiting was made (H2, the "N waiting" indicator), or null.</summary>
    public static async Task<DateTime?> OldestPendingAtAsync(DbConnection connection, DbTransaction? transaction, CancellationToken ct) =>
        await StationStore.ScalarAsync(connection, transaction, "SELECT at FROM local_outbox WHERE acked = 0 ORDER BY seq LIMIT 1;", ct) is { Length: > 0 } at
            ? ParseTime(at)
            : null;

    /// <summary>The server applied it; it leaves the outbox once its rows are downloaded.</summary>
    public static Task MarkAckedAsync(DbConnection connection, DbTransaction? transaction, Guid opId, string? outcome, CancellationToken ct) =>
        StationStore.ExecuteAsync(
            connection, transaction, "UPDATE local_outbox SET acked = 1, outcome = $outcome WHERE op_id = $op;", ct,
            ("$op", opId.ToString("D")), ("$outcome", outcome));

    public static Task RemoveAckedAsync(DbConnection connection, DbTransaction? transaction, CancellationToken ct) =>
        StationStore.ExecuteAsync(connection, transaction, "DELETE FROM local_outbox WHERE acked = 1;", ct);

    public static Task RemoveAsync(DbConnection connection, DbTransaction? transaction, Guid opId, CancellationToken ct) =>
        StationStore.ExecuteAsync(connection, transaction, "DELETE FROM local_outbox WHERE op_id = $op;", ct, ("$op", opId.ToString("D")));

    /// <summary>The station could not reach the server: the operation is sent later with the offline rules.</summary>
    public static Task MarkOfflineAsync(DbConnection connection, DbTransaction? transaction, Guid opId, CancellationToken ct) =>
        StationStore.ExecuteAsync(connection, transaction, "UPDATE local_outbox SET offline = 1 WHERE op_id = $op;", ct, ("$op", opId.ToString("D")));

    public static Task NoteAttemptAsync(DbConnection connection, DbTransaction? transaction, Guid opId, string? error, CancellationToken ct) =>
        StationStore.ExecuteAsync(
            connection, transaction, "UPDATE local_outbox SET attempts = attempts + 1, last_error = $error WHERE op_id = $op;", ct,
            ("$op", opId.ToString("D")), ("$error", error));

    /// <summary>The server refused it: it leaves the outbox for the "needs attention" list (never dropped silently).</summary>
    public static async Task MoveToAttentionAsync(DbConnection connection, DbTransaction? transaction, OutboxEntry entry, string? code, string? message, DateTime now, CancellationToken ct)
    {
        await StationStore.ExecuteAsync(
            connection, transaction,
            "INSERT OR REPLACE INTO local_attention (op_id, kind, at, staff_id, staff_name, payload, summary, code, message, rejected_at) " +
            "VALUES ($op, $kind, $at, $staff, $name, $payload, $summary, $code, $message, $rejected);",
            ct,
            ("$op", entry.OpId.ToString("D")), ("$kind", entry.Kind), ("$at", Time(entry.At)), ("$staff", entry.StaffId), ("$name", entry.StaffName),
            ("$payload", entry.Payload), ("$summary", entry.Summary), ("$code", code), ("$message", message), ("$rejected", Time(now)));
        await RemoveAsync(connection, transaction, entry.OpId, ct);
    }

    public static async Task<IReadOnlyList<AttentionItem>> AttentionAsync(DbConnection connection, CancellationToken ct)
    {
        var list = new List<AttentionItem>();
        await using var command = StationStore.Command(
            connection, null, "SELECT op_id, kind, at, staff_name, summary, code, message, rejected_at FROM local_attention ORDER BY rejected_at DESC;");
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(new AttentionItem(
                Guid.Parse(reader.GetString(0)),
                reader.GetString(1),
                ParseTime(reader.GetString(2)),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                ParseTime(reader.GetString(7))));
        }

        return list;
    }

    public static Task DismissAsync(DbConnection connection, Guid opId, CancellationToken ct) =>
        StationStore.ExecuteAsync(connection, null, "DELETE FROM local_attention WHERE op_id = $op;", ct, ("$op", opId.ToString("D")));

    // Offline logins

    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object HashUser = new();

    /// <summary>
    /// After an online login: remembers who may sign in on this PC while the server cannot be reached, with the security
    /// stamp of that login (from the token): when the server's stamp differs at a later sync (password, username, role or
    /// state changed, also between this login and the next sync) the offline login is removed. Null: taken at the next sync.
    /// </summary>
    public static Task RememberLoginAsync(
        DbConnection connection, string username, StaffDto staff, string password, DateTime now, string? stamp, CancellationToken ct) =>
        StationStore.ExecuteAsync(
            connection, null,
            "INSERT OR REPLACE INTO local_logins (username, staff_id, full_name, role, verifier, stamp, signed_in_at) VALUES ($user, $staff, $name, $role, $verifier, $stamp, $at);",
            ct,
            ("$user", Normalize(username)), ("$staff", staff.Id), ("$name", staff.FullName), ("$role", staff.Role?.ToString() ?? ""),
            ("$verifier", Hasher.HashPassword(HashUser, password)), ("$stamp", stamp), ("$at", Time(now)));

    public static async Task<bool> HasLoginAsync(DbConnection connection, string username, CancellationToken ct) =>
        await StationStore.ScalarAsync(connection, null, "SELECT 1 FROM local_logins WHERE username = $user;", ct, ("$user", Normalize(username))) is not null;

    public static Task ForgetLoginAsync(DbConnection connection, string username, CancellationToken ct) =>
        StationStore.ExecuteAsync(connection, null, "DELETE FROM local_logins WHERE username = $user;", ct, ("$user", Normalize(username)));

    /// <summary>The offline login: the staff member as of his last online login on this PC, or null (unknown or wrong password).</summary>
    public static async Task<OfflineLogin?> VerifyLoginAsync(DbConnection connection, string username, string password, CancellationToken ct)
    {
        await using var command = StationStore.Command(
            connection, null, "SELECT staff_id, full_name, role, verifier FROM local_logins WHERE username = $user;", ("$user", Normalize(username)));
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            Hasher.VerifyHashedPassword(HashUser, TimingHash, password); // the same work for an unknown user
            return null;
        }

        var verifier = reader.GetString(3);
        if (Hasher.VerifyHashedPassword(HashUser, verifier, password) == PasswordVerificationResult.Failed)
        {
            return null;
        }

        return new OfflineLogin(reader.GetInt32(0), reader.GetString(1), Enum.TryParse<StaffRole>(reader.GetString(2), out var role) ? role : null);
    }

    public sealed record OfflineLogin(int StaffId, string FullName, StaffRole? Role);

    public sealed record RememberedLogin(string Username, int StaffId, string Role, string? Stamp);

    public static async Task<IReadOnlyList<RememberedLogin>> LoginsAsync(DbConnection connection, DbTransaction? transaction, CancellationToken ct)
    {
        var list = new List<RememberedLogin>();
        await using var command = StationStore.Command(connection, transaction, "SELECT username, staff_id, role, stamp FROM local_logins;");
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(new RememberedLogin(reader.GetString(0), reader.GetInt32(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3)));
        }

        return list;
    }

    public static Task SetLoginStampAsync(DbConnection connection, DbTransaction? transaction, string username, string stamp, CancellationToken ct) =>
        StationStore.ExecuteAsync(connection, transaction, "UPDATE local_logins SET stamp = $stamp WHERE username = $user;", ct, ("$user", username), ("$stamp", stamp));

    public static Task RevokeLoginAsync(DbConnection connection, DbTransaction? transaction, string username, CancellationToken ct) =>
        StationStore.ExecuteAsync(connection, transaction, "DELETE FROM local_logins WHERE username = $user;", ct, ("$user", username));

    // Photos

    public static async Task<(string File, byte[] Bytes)?> PhotoAsync(DbConnection connection, Guid memberId, CancellationToken ct)
    {
        await using var command = StationStore.Command(connection, null, "SELECT photo_file, bytes FROM local_photos WHERE member_id = $id;", ("$id", memberId.ToString("D")));
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? (reader.GetString(0), (byte[])reader.GetValue(1)) : null;
    }

    public static Task PutPhotoAsync(DbConnection connection, DbTransaction? transaction, Guid memberId, string file, byte[] bytes, CancellationToken ct) =>
        StationStore.ExecuteAsync(
            connection, transaction, "INSERT OR REPLACE INTO local_photos (member_id, photo_file, bytes) VALUES ($id, $file, $bytes);", ct,
            ("$id", memberId.ToString("D")), ("$file", file), ("$bytes", bytes));

    /// <summary>A photo uploaded from this station got its server file name: the cached bytes keep their name (no download).</summary>
    public static Task RenamePhotoAsync(DbConnection connection, DbTransaction? transaction, Guid memberId, string file, CancellationToken ct) =>
        StationStore.ExecuteAsync(
            connection, transaction, "UPDATE local_photos SET photo_file = $file WHERE member_id = $id;", ct, ("$id", memberId.ToString("D")), ("$file", file));

    /// <summary>v0.8: the cached photo of a staff member, only while it is the one his synced row names; null otherwise.</summary>
    public static async Task<byte[]?> StaffPhotoAsync(DbConnection connection, int staffId, CancellationToken ct)
    {
        await using var command = StationStore.Command(
            connection, null,
            "SELECT p.bytes FROM local_staff_photos p JOIN staff s ON s.id = p.staff_id WHERE p.staff_id = $id AND s.photo_file = p.photo_file;",
            ("$id", staffId));
        return await command.ExecuteScalarAsync(ct) as byte[];
    }

    public static Task PutStaffPhotoAsync(DbConnection connection, DbTransaction? transaction, int staffId, string file, byte[] bytes, CancellationToken ct) =>
        StationStore.ExecuteAsync(
            connection, transaction, "INSERT OR REPLACE INTO local_staff_photos (staff_id, photo_file, bytes) VALUES ($id, $file, $bytes);", ct,
            ("$id", staffId), ("$file", file), ("$bytes", bytes));

    /// <summary>
    /// v0.8: drops the cached staff photos that no row names any more (removed or replaced) and returns the staff whose
    /// photo is missing or older than the server's (up to <paramref name="limit"/>). Deleted staff keep theirs.
    /// </summary>
    public static async Task<IReadOnlyList<(int StaffId, string File)>> MissingStaffPhotosAsync(DbConnection connection, int limit, CancellationToken ct)
    {
        await StationStore.ExecuteAsync(
            connection, null,
            "DELETE FROM local_staff_photos WHERE NOT EXISTS (SELECT 1 FROM staff s WHERE s.id = local_staff_photos.staff_id AND s.photo_file = local_staff_photos.photo_file);",
            ct);
        var list = new List<(int, string)>();
        await using var command = StationStore.Command(
            connection, null,
            "SELECT s.id, s.photo_file FROM staff s LEFT JOIN local_staff_photos p ON p.staff_id = s.id " +
            "WHERE s.photo_file IS NOT NULL AND p.staff_id IS NULL ORDER BY s.id LIMIT $limit;",
            ("$limit", limit));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add((reader.GetInt32(0), reader.GetString(1)));
        }

        return list;
    }

    /// <summary>Members whose photo on this station is missing or older than the server's (up to <paramref name="limit"/>).</summary>
    public static async Task<IReadOnlyList<(Guid MemberId, string File)>> MissingPhotosAsync(DbConnection connection, int limit, CancellationToken ct)
    {
        var list = new List<(Guid, string)>();
        await using var command = StationStore.Command(
            connection, null,
            "SELECT m.id, m.photo_file FROM members m LEFT JOIN local_photos p ON p.member_id = lower(m.id) " +
            "WHERE m.photo_file IS NOT NULL AND m.photo_file NOT LIKE 'pending-%' AND (p.photo_file IS NULL OR p.photo_file <> m.photo_file) LIMIT $limit;",
            ("$limit", limit));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add((Guid.Parse(reader.GetString(0)), reader.GetString(1)));
        }

        return list;
    }

    public static string Time(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

    public static DateTime ParseTime(string text) =>
        DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);

    private static string Normalize(string username) => StaffMember.NormalizeUsername(username) ?? "";

    private static readonly string TimingHash = Hasher.HashPassword(HashUser, "timing-dummy");
}
