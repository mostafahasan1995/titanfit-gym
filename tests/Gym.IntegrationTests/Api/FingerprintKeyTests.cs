using System.Diagnostics;
using System.Globalization;
using System.Net;
using Gym.Client;
using Gym.Infrastructure.Storage;
using Npgsql;

namespace Gym.IntegrationTests.Api;

/// <summary>
/// The fingerprint key kept in more than one place (owner, 2026-12-05), with the real pg_dump and pg_restore: every backup
/// writes the key next to its dump; a backup restored on another PC (a new server with its own key) reads the fingerprints
/// with that copy (put where restore-backup.ps1 puts it); without it, the key file the owner saved is imported and every
/// template is encrypted with it.
/// </summary>
public sealed class FingerprintKeyTests(ApiFactory fx) : IClassFixture<ApiFactory>, IDisposable
{
    private readonly List<string> folders = [];

    [Fact]
    public async Task A_backup_restored_on_another_PC_keeps_the_fingers_usable()
    {
        Assert.False(string.IsNullOrEmpty(ApiFactory.PgDump), $"Set {ApiFactory.PgDumpVariable} to a pg_dump of PostgreSQL 17.");
        var admin = await fx.AdminAsync();
        var member = await admin.NewMemberAsync(planMonths: 1, firstName: "Finger", lastName: "Backup");
        byte[] template = [0x46, 0x50, 0x10, 0x20, 0x30, 0x40, 0x50, 0x60, 0x70];
        var enrolled = await admin.EnrollMemberFingerprintAsync(member.Id, new EnrollFingerprintRequest(FingerPosition.RightIndex, "zkfinger10", template));
        var key = await admin.GetFingerprintKeyAsync();
        Assert.Equal(0, key.OlderKeys);

        // Back up: the key copy is next to the dump, the same key as the export.
        var drive = NewFolder();
        await admin.UpdateBackupSettingsAsync(new SaveBackupSettingsRequest(drive, new TimeOnly(2, 0), 30));
        var run = await admin.RunBackupAsync();
        Assert.True(run.Succeeded, run.Error);
        var dump = Path.Combine(drive, run.FileName!);
        var keyCopy = Path.ChangeExtension(dump, ".key");
        var copied = KeyIn(await File.ReadAllBytesAsync(keyCopy));
        Assert.Equal(key.KeyId, FingerprintKeyFile.KeyIdOf(copied));
        Assert.True((await admin.GetBackupsAsync()).Single(b => b.Name == run.FileName).HasFingerprintKey);
        var exported = await admin.ExportFingerprintKeyAsync();
        var exportedKey = KeyIn(exported);
        Assert.Equal(copied, exportedKey);

        var reception = await fx.ReceptionAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await Assert.ThrowsAsync<GymApiException>(() => reception.ExportFingerprintKeyAsync())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Assert.ThrowsAsync<GymApiException>(() =>
            reception.ImportFingerprintKeyAsync(new ImportFingerprintKeyRequest(exported)))).StatusCode);

        // Another PC (its own new key): the backup restored, the key copy where restore-backup.ps1 puts it.
        var withCopy = ApiFactory.NewDataPath();
        Directory.CreateDirectory(Path.Combine(withCopy, "keys"));
        File.Copy(keyCopy, Path.Combine(withCopy, "keys", FingerprintCipher.ImportFileName));
        var other = new ApiFactory(await RestoreAsync(dump), withCopy);
        try
        {
            await ((IAsyncLifetime)other).InitializeAsync();
            var client = await LoginAsync(other);
            Assert.Equal(template, (await client.GetFingerprintTemplatesAsync(FingerprintOwner.Member)).Single(t => t.Id == enrolled.Id).Template);
            Assert.Equal(key.KeyId, (await client.GetFingerprintKeyAsync()).KeyId);
            Assert.False(File.Exists(Path.Combine(withCopy, "keys", FingerprintCipher.ImportFileName)));
        }
        finally
        {
            await ((IAsyncLifetime)other).DisposeAsync();
        }

        // Another PC without the copy: the fingers cannot be read until the owner imports the key file he saved; a finger
        // enrolled there before the import (with that PC's key) is encrypted again with the imported key.
        var bare = new ApiFactory(await RestoreAsync(dump), ApiFactory.NewDataPath());
        try
        {
            await ((IAsyncLifetime)bare).InitializeAsync();
            var client = await LoginAsync(bare);
            Assert.DoesNotContain(await client.GetFingerprintTemplatesAsync(FingerprintOwner.Member), t => t.Id == enrolled.Id);
            Assert.NotEqual(key.KeyId, (await client.GetFingerprintKeyAsync()).KeyId);
            byte[] second = [0x46, 0x50, 0x01, 0x01, 0x02, 0x03, 0x05, 0x08];
            var enrolledThere = await client.EnrollMemberFingerprintAsync(member.Id, new EnrollFingerprintRequest(FingerPosition.LeftIndex, "zkfinger10", second));

            var invalid = await Assert.ThrowsAsync<GymApiException>(() => client.ImportFingerprintKeyAsync(new ImportFingerprintKeyRequest([1, 2, 3])));
            Assert.Equal((HttpStatusCode.BadRequest, "fingerprint_key_invalid"), (invalid.StatusCode, invalid.Code));

            var imported = await client.ImportFingerprintKeyAsync(new ImportFingerprintKeyRequest(exported));
            Assert.Equal((key.KeyId, true, 1, 0), (imported.KeyId, imported.Changed, imported.Reencrypted, imported.Unreadable));
            var templates = await client.GetFingerprintTemplatesAsync(FingerprintOwner.Member);
            Assert.Equal(template, templates.Single(t => t.Id == enrolled.Id).Template);
            Assert.Equal(second, templates.Single(t => t.Id == enrolledThere.Id).Template);
            var now = await client.GetFingerprintKeyAsync();
            Assert.Equal((key.KeyId, 1), (now.KeyId, now.OlderKeys));

            // Every stored template opens with the imported key alone: what the next backup's key copy holds.
            var importedOnly = new FingerprintCipher(exportedKey);
            await using var db = bare.CreateDbContext();
            Assert.All(await db.Fingerprints.Select(f => f.Template).ToListAsync(), stored => Assert.NotNull(importedOnly.TryDecrypt(stored)));
            Assert.False((await client.ImportFingerprintKeyAsync(new ImportFingerprintKeyRequest(exported))).Changed);
        }
        finally
        {
            await ((IAsyncLifetime)bare).DisposeAsync();
        }

        await admin.UpdateBackupSettingsAsync(new SaveBackupSettingsRequest(null, new TimeOnly(2, 0), 30));
    }

    public void Dispose()
    {
        foreach (var folder in folders.Where(Directory.Exists))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static byte[] KeyIn(byte[] file)
    {
        Assert.True(FingerprintKeyFile.TryRead(file, out var key), "not a fingerprint key file");
        return key!;
    }

    private static async Task<GymApiClient> LoginAsync(ApiFactory server)
    {
        var client = server.Anonymous();
        await client.LoginAsync(ApiFactory.AdminUsername, ApiFactory.AdminPassword);
        return client;
    }

    /// <summary>A new database with the backup restored into it (pg_restore, like restore-backup.ps1).</summary>
    private static async Task<TestDatabase> RestoreAsync(string dump)
    {
        var target = TestDatabase.Create();
        await target.CreateEmptyAsync();
        var connection = new NpgsqlConnectionStringBuilder(target.ConnectionString);
        var start = new ProcessStartInfo(Path.Combine(Path.GetDirectoryName(ApiFactory.PgDump!)!, "pg_restore"))
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        start.Environment["PGPASSWORD"] = connection.Password ?? "";
        start.ArgumentList.Add("--no-owner");
        start.ArgumentList.Add("--exit-on-error");
        start.ArgumentList.Add("--host=" + connection.Host);
        start.ArgumentList.Add("--port=" + connection.Port.ToString(CultureInfo.InvariantCulture));
        start.ArgumentList.Add("--username=" + connection.Username);
        start.ArgumentList.Add("--dbname=" + target.Name);
        start.ArgumentList.Add(dump);
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        await output;
        Assert.True(process.ExitCode == 0, $"pg_restore exit code {process.ExitCode}: {await errors}");
        return target;
    }

    private string NewFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "titanfit-key-it-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        folders.Add(folder);
        return folder;
    }
}
