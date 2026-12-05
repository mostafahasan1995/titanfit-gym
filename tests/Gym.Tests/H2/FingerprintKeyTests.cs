using System.Security.Cryptography;
using System.Text;
using Gym.Contracts;
using Gym.Infrastructure.Storage;

namespace Gym.Tests.H2;

/// <summary>
/// The fingerprint key kept in more than one place (owner, 2026-12-05): the portable key file (next to every backup, the
/// export and import), the restore's key file taken at the next start, and the older keys that stay readable.
/// </summary>
public sealed class FingerprintKeyTests
{
    [Fact]
    public void The_key_file_round_trips_and_other_files_are_refused()
    {
        var key = RandomNumberGenerator.GetBytes(FingerprintKeyFile.KeyBytes);
        var file = FingerprintKeyFile.Write(key, new DateTime(2026, 12, 5, 2, 0, 0, DateTimeKind.Utc));

        Assert.True(FingerprintKeyFile.TryRead(file, out var read));
        Assert.Equal(key, read);
        Assert.Equal(16, FingerprintKeyFile.KeyIdOf(key).Length);
        Assert.Contains(FingerprintKeyFile.KeyIdOf(key), Encoding.UTF8.GetString(file), StringComparison.Ordinal);
        Assert.Contains("\"format\":\"titanfit-fingerprint-key\"", Encoding.UTF8.GetString(file), StringComparison.Ordinal);
        Assert.Equal($"titanfit-fingerprints-{FingerprintKeyFile.KeyIdOf(key)}.key", FingerprintKeyFile.ExportName(FingerprintKeyFile.KeyIdOf(key)));

        // A copy saved by an editor with a byte order mark still reads.
        Assert.True(FingerprintKeyFile.TryRead([0xEF, 0xBB, 0xBF, .. file], out var withBom));
        Assert.Equal(key, withBom);

        // A changed key no longer matches its id; other files are not key files.
        var other = Convert.ToBase64String(RandomNumberGenerator.GetBytes(FingerprintKeyFile.KeyBytes));
        // The JSON writer escapes '+' in the base64 as \u002B: replace the key in the form the file has (else the test
        // fails for about half of the random keys).
        var keyText = Convert.ToBase64String(key);
        var changed = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(file)
            .Replace(keyText, other, StringComparison.Ordinal)
            .Replace(keyText.Replace("+", "\\u002B", StringComparison.Ordinal), other.Replace("+", "\\u002B", StringComparison.Ordinal), StringComparison.Ordinal));
        Assert.False(FingerprintKeyFile.TryRead(changed, out _));
        Assert.False(FingerprintKeyFile.TryRead(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(file).Replace("titanfit-fingerprint-key", "other", StringComparison.Ordinal)), out _));
        Assert.False(FingerprintKeyFile.TryRead(Encoding.UTF8.GetBytes("not a key"), out _));
        Assert.False(FingerprintKeyFile.TryRead(Encoding.UTF8.GetBytes("{\"format\":\"titanfit-fingerprint-key\",\"version\":1,\"keyId\":\"00\",\"key\":\"AAAA\"}"), out _));
        Assert.False(FingerprintKeyFile.TryRead(new byte[FingerprintKeyFile.MaxFileBytes + 1], out _));
        Assert.False(FingerprintKeyFile.TryRead(null, out _));
        Assert.False(FingerprintKeyFile.TryRead([], out _));
    }

    [Fact]
    public void An_imported_key_becomes_the_key_and_the_one_it_replaces_stays_readable()
    {
        var first = RandomNumberGenerator.GetBytes(FingerprintCipher.KeyBytes);
        var second = RandomNumberGenerator.GetBytes(FingerprintCipher.KeyBytes);
        var cipher = new FingerprintCipher(first);
        var old = cipher.Encrypt([1, 2, 3]);
        Assert.Equal(FingerprintKeyFile.KeyIdOf(first), cipher.KeyId);

        Assert.True(cipher.Import(second));
        Assert.Equal((FingerprintKeyFile.KeyIdOf(second), 1), (cipher.KeyId, cipher.OlderKeyCount));
        Assert.Equal(new byte[] { 1, 2, 3 }, cipher.TryDecrypt(old, out var withCurrent));
        Assert.False(withCurrent);
        var fresh = cipher.Encrypt([4, 5]);
        Assert.Equal(new byte[] { 4, 5 }, cipher.TryDecrypt(fresh, out withCurrent));
        Assert.True(withCurrent);
        Assert.Null(new FingerprintCipher(first).TryDecrypt(fresh)); // new templates use the new key

        // The same key again changes nothing; the first key back makes the second an older one.
        Assert.False(cipher.Import(second));
        Assert.True(cipher.Import(first));
        Assert.Equal((FingerprintKeyFile.KeyIdOf(first), 1), (cipher.KeyId, cipher.OlderKeyCount));
        Assert.Equal(new byte[] { 4, 5 }, cipher.Decrypt(fresh));

        // The export is the current key.
        Assert.True(FingerprintKeyFile.TryRead(cipher.ExportKeyFile(DateTime.UtcNow), out var exported));
        Assert.Equal(first, exported);
        Assert.ThrowsAny<CryptographicException>(() => new FingerprintCipher(RandomNumberGenerator.GetBytes(32)).Decrypt(fresh));
    }

    [Fact]
    public void A_key_file_left_by_the_restore_becomes_the_key_at_the_next_start_and_the_old_key_is_kept()
    {
        var folder = Path.Combine(Path.GetTempPath(), "titanfit-keys-" + Guid.NewGuid().ToString("N"));
        try
        {
            var before = FingerprintCipher.Load(folder);
            var oldTemplate = before.Encrypt([7, 7, 7]);

            // The restore copies the backup's key file (another PC's key) into the keys folder.
            var backupKey = RandomNumberGenerator.GetBytes(FingerprintCipher.KeyBytes);
            var fromBackup = new FingerprintCipher(backupKey).Encrypt([9, 9]);
            File.WriteAllBytes(Path.Combine(folder, FingerprintCipher.ImportFileName), FingerprintKeyFile.Write(backupKey, DateTime.UtcNow));

            var after = FingerprintCipher.Load(folder);
            Assert.Equal((FingerprintKeyFile.KeyIdOf(backupKey), 1), (after.KeyId, after.OlderKeyCount));
            Assert.Equal(new byte[] { 9, 9 }, after.Decrypt(fromBackup));
            Assert.Equal(new byte[] { 7, 7, 7 }, after.Decrypt(oldTemplate));
            Assert.False(File.Exists(Path.Combine(folder, FingerprintCipher.ImportFileName)));
            var oldFile = Assert.Single(Directory.GetFiles(folder, FingerprintCipher.OldKeyPattern));
            Assert.Contains(before.KeyId, Path.GetFileName(oldFile), StringComparison.Ordinal);
            Assert.NotEqual(FingerprintCipher.KeyBytes, OperatingSystem.IsWindows() ? File.ReadAllBytes(oldFile).Length : -1); // DPAPI on Windows

            // The next start reads the same keys from the folder.
            var again = FingerprintCipher.Load(folder);
            Assert.Equal((after.KeyId, 1), (again.KeyId, again.OlderKeyCount));
            Assert.Equal(new byte[] { 7, 7, 7 }, again.Decrypt(oldTemplate));

            // A file that is not a key file is set aside, and the key stays.
            File.WriteAllText(Path.Combine(folder, FingerprintCipher.ImportFileName), "not a key");
            var kept = FingerprintCipher.Load(folder);
            Assert.Equal(after.KeyId, kept.KeyId);
            Assert.True(File.Exists(Path.Combine(folder, FingerprintCipher.ImportFileName + ".invalid")));
            Assert.False(File.Exists(Path.Combine(folder, FingerprintCipher.ImportFileName)));

            // Importing at run time saves the keys too.
            Assert.True(kept.Import(RandomNumberGenerator.GetBytes(FingerprintCipher.KeyBytes)));
            var reloaded = FingerprintCipher.Load(folder);
            Assert.Equal((kept.KeyId, 2), (reloaded.KeyId, reloaded.OlderKeyCount));
            Assert.Equal(new byte[] { 9, 9 }, reloaded.Decrypt(fromBackup));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
