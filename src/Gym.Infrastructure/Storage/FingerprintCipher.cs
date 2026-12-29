using System.Security.Cryptography;
using Microsoft.Extensions.Logging;

namespace Gym.Infrastructure.Storage;

/// <summary>
/// Fingerprint templates encrypted at rest on the server (H2, docs/PLAN.md "Dynamic staff, lists and network (H2)"):
/// AES-256-GCM, stored as <c>TFE1</c> + a 12-byte nonce + the 16-byte tag + the ciphertext. Encrypted on write, decrypted
/// for the templates endpoint and the stations' change feed (the stations keep them in their SQLCipher database). A value
/// without the prefix is a template from before H2 (plain): read as it is, encrypted at the next start.
/// <para>
/// The key is kept in more than one place (owner, 2026-12-05): a portable copy next to every backup
/// (<see cref="FingerprintKeyFile"/>), the export / import in the Admin app, and the restore picks the backup's copy up
/// (<see cref="ImportFileName"/>). A key replaced by an import stays readable as an older key, so nothing encrypted
/// with it is lost; <see cref="Encrypt"/> always uses the current key.
/// </para>
/// </summary>
public sealed class FingerprintCipher
{
    public const int KeyBytes = FingerprintKeyFile.KeyBytes;
    public const int NonceBytes = 12;
    public const int TagBytes = 16;

    /// <summary>What encryption adds to a template.</summary>
    public const int Overhead = 4 + NonceBytes + TagBytes;

    /// <summary>The current key in the keys folder (DPAPI LocalMachine on Windows).</summary>
    public const string KeyFileName = "fingerprints.key";

    /// <summary>A portable key file put into the keys folder (by the restore): imported at the next start, then removed.</summary>
    public const string ImportFileName = "fingerprints-import.key";

    /// <summary>The older keys (<c>fingerprints-old-&lt;keyId&gt;.key</c>, protected like the current one).</summary>
    public const string OldKeyPattern = "fingerprints-old-*.key";

    private static readonly byte[] Magic = "TFE1"u8.ToArray();
    private static readonly byte[] SecretMagic = "TFS1"u8.ToArray();
    private static readonly byte[] Entropy = "TitanFit fingerprint templates v1"u8.ToArray();

    private readonly string? keysPath;
    private readonly ILogger? logger;
    private readonly Lock gate = new();
    private volatile KeyRing ring;

    /// <summary>A cipher with one key, kept in memory only (tests).</summary>
    public FingerprintCipher(byte[] key)
        : this(Checked(key), [], null, null)
    {
    }

    private FingerprintCipher(byte[] current, IReadOnlyList<byte[]> older, string? keysPath, ILogger? logger)
    {
        ring = new KeyRing(current, older);
        this.keysPath = keysPath;
        this.logger = logger;
    }

    /// <summary>The id of the current key (<see cref="FingerprintKeyFile.KeyIdOf"/>).</summary>
    public string KeyId => FingerprintKeyFile.KeyIdOf(ring.Current);

    /// <summary>How many older keys this server still reads.</summary>
    public int OlderKeyCount => ring.Older.Count;

    /// <summary>True when the bytes are an encrypted template (the <c>TFE1</c> prefix and room for the nonce and tag).</summary>
    public static bool IsEncrypted(byte[]? data) => data is { Length: >= Overhead } && data.AsSpan(0, Magic.Length).SequenceEqual(Magic);

    public byte[] Encrypt(byte[] plain)
    {
        ArgumentNullException.ThrowIfNull(plain);
        var stored = new byte[Overhead + plain.Length];
        Magic.CopyTo(stored, 0);
        var nonce = stored.AsSpan(Magic.Length, NonceBytes);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(ring.Current, TagBytes);
        aes.Encrypt(nonce, plain, stored.AsSpan(Overhead), stored.AsSpan(Magic.Length + NonceBytes, TagBytes), Magic);
        return stored;
    }

    /// <summary>
    /// The template; a plain one (from before H2) as it is. Throws <see cref="CryptographicException"/> when no key of
    /// this server reads it (a wrong key or changed bytes).
    /// </summary>
    public byte[] Decrypt(byte[] stored) =>
        TryDecrypt(stored, out _) ?? throw new CryptographicException("No fingerprint key of this server reads the template.");

    /// <summary>The template, or null when no key of this server can decrypt it (restored on another PC without its key).</summary>
    public byte[]? TryDecrypt(byte[] stored) => TryDecrypt(stored, out _);

    /// <summary>As <see cref="TryDecrypt(byte[])"/>; <paramref name="withCurrentKey"/>: false for a plain template or one of an older key.</summary>
    public byte[]? TryDecrypt(byte[] stored, out bool withCurrentKey)
    {
        ArgumentNullException.ThrowIfNull(stored);
        withCurrentKey = false;
        if (!IsEncrypted(stored))
        {
            return stored;
        }

        var keys = ring;
        if (TryDecryptWith(keys.Current, stored) is { } plain)
        {
            withCurrentKey = true;
            return plain;
        }

        foreach (var older in keys.Older)
        {
            if (TryDecryptWith(older, stored) is { } old)
            {
                return old;
            }
        }

        return null;
    }

    /// <summary>
    /// A short secret (v0.9: Syriatel's password), stored as <c>TFS1</c> + nonce + tag + ciphertext. Its key is derived from
    /// the current key for this <paramref name="purpose"/> only (HKDF), so it lives and moves with the same key ring: the copy
    /// next to every backup, the export and the import.
    /// </summary>
    public byte[] ProtectText(string text, string purpose)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrEmpty(purpose);
        var plain = System.Text.Encoding.UTF8.GetBytes(text);
        var stored = new byte[Overhead + plain.Length];
        SecretMagic.CopyTo(stored, 0);
        var nonce = stored.AsSpan(SecretMagic.Length, NonceBytes);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(SecretKey(ring.Current, purpose), TagBytes);
        aes.Encrypt(nonce, plain, stored.AsSpan(Overhead), stored.AsSpan(SecretMagic.Length + NonceBytes, TagBytes), SecretMagic);
        return stored;
    }

    /// <summary>The secret of <see cref="ProtectText"/>, or null when no key of this server reads it (another PC's backup).</summary>
    public string? TryUnprotectText(byte[]? stored, string purpose)
    {
        ArgumentException.ThrowIfNullOrEmpty(purpose);
        if (stored is not { Length: >= Overhead } || !stored.AsSpan(0, SecretMagic.Length).SequenceEqual(SecretMagic))
        {
            return null;
        }

        var keys = ring;
        foreach (var key in keys.Older.Prepend(keys.Current))
        {
            var plain = new byte[stored.Length - Overhead];
            try
            {
                using var aes = new AesGcm(SecretKey(key, purpose), TagBytes);
                aes.Decrypt(
                    stored.AsSpan(SecretMagic.Length, NonceBytes), stored.AsSpan(Overhead),
                    stored.AsSpan(SecretMagic.Length + NonceBytes, TagBytes), plain, SecretMagic);
                return System.Text.Encoding.UTF8.GetString(plain);
            }
            catch (CryptographicException)
            {
                // Not with this key: the next one.
            }
        }

        return null;
    }

    private static byte[] SecretKey(byte[] key, string purpose) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, key, KeyBytes, info: System.Text.Encoding.UTF8.GetBytes("TitanFit secret: " + purpose));

    /// <summary>The current key as a portable file (<see cref="FingerprintKeyFile"/>).</summary>
    public byte[] ExportKeyFile(DateTime createdAt) => FingerprintKeyFile.Write(ring.Current, createdAt);

    /// <summary>
    /// Makes <paramref name="key"/> the current key; the one it replaces becomes an older key (still read). Saved in the
    /// keys folder when this cipher was loaded from one. False (nothing changes) when it is the current key already.
    /// </summary>
    public bool Import(byte[] key)
    {
        _ = Checked(key);
        lock (gate)
        {
            var keys = ring;
            if (CryptographicOperations.FixedTimeEquals(keys.Current, key))
            {
                return false;
            }

            if (keysPath is not null)
            {
                Directory.CreateDirectory(keysPath);
                WriteAtomically(Path.Combine(keysPath, OldKeyName(keys.Current)), Protect(keys.Current), overwrite: true);
                WriteAtomically(Path.Combine(keysPath, KeyFileName), Protect(key), overwrite: true);
                TryDelete(Path.Combine(keysPath, OldKeyName(key)));
            }

            var older = new[] { keys.Current }.Concat(keys.Older).Where(k => !CryptographicOperations.FixedTimeEquals(k, key)).ToList();
            ring = new KeyRing((byte[])key.Clone(), older);
            logger?.LogInformation(
                "Fingerprint key {KeyId} imported; the previous key {OldKeyId} is kept as an older key.", FingerprintKeyFile.KeyIdOf(key), FingerprintKeyFile.KeyIdOf(keys.Current));
            return true;
        }
    }

    /// <summary>
    /// The key of this server: 32 random bytes made once in <c>{keys}/fingerprints.key</c>, protected with DPAPI for the local
    /// machine on Windows (useless on another PC: the portable copies are next to the backups); elsewhere (the Linux test
    /// runs) the raw key in the same file. The older keys come along; a key file left in <see cref="ImportFileName"/> by the
    /// restore becomes the current key (a file that is not a key file is renamed <c>.invalid</c> and logged).
    /// </summary>
    public static FingerprintCipher Load(string keysPath, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(keysPath);
        var cipher = new FingerprintCipher(LoadOrCreateCurrent(keysPath, logger), LoadOlder(keysPath, logger), keysPath, logger);

        var import = Path.Combine(keysPath, ImportFileName);
        if (File.Exists(import))
        {
            if (FingerprintKeyFile.TryRead(File.ReadAllBytes(import), out var key))
            {
                if (!cipher.Import(key))
                {
                    logger?.LogInformation("Fingerprint key {KeyId} from {File} is the current key already.", cipher.KeyId, import);
                }

                File.Delete(import);
            }
            else
            {
                File.Move(import, import + ".invalid", overwrite: true);
                logger?.LogWarning("{File} is not a TitanFit fingerprint key file: renamed to .invalid, the key stays {KeyId}.", import, cipher.KeyId);
            }
        }

        return cipher;
    }

    private static byte[] LoadOrCreateCurrent(string keysPath, ILogger? logger)
    {
        var path = Path.Combine(keysPath, KeyFileName);
        if (File.Exists(path))
        {
            return Checked(Unprotect(File.ReadAllBytes(path)));
        }

        Directory.CreateDirectory(keysPath);
        var key = RandomNumberGenerator.GetBytes(KeyBytes);
        var temp = $"{path}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temp, Protect(key));
            File.Move(temp, path, overwrite: false);
            logger?.LogInformation("Created the fingerprint templates key at {Path}.", path);
            return key;
        }
        catch (IOException) when (File.Exists(path))
        {
            return Checked(Unprotect(File.ReadAllBytes(path)));
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private static List<byte[]> LoadOlder(string keysPath, ILogger? logger)
    {
        var older = new List<byte[]>();
        if (!Directory.Exists(keysPath))
        {
            return older;
        }

        foreach (var file in Directory.EnumerateFiles(keysPath, OldKeyPattern).Order(StringComparer.Ordinal))
        {
            try
            {
                older.Add(Checked(Unprotect(File.ReadAllBytes(file))));
            }
            catch (Exception ex) when (ex is CryptographicException or ArgumentException or IOException)
            {
                logger?.LogWarning(ex, "The older fingerprint key {File} cannot be read; it is skipped.", file);
            }
        }

        return older;
    }

    private static string OldKeyName(byte[] key) => $"fingerprints-old-{FingerprintKeyFile.KeyIdOf(key)}.key";

    private static byte[]? TryDecryptWith(byte[] key, byte[] stored)
    {
        var plain = new byte[stored.Length - Overhead];
        try
        {
            using var aes = new AesGcm(key, TagBytes);
            aes.Decrypt(
                stored.AsSpan(Magic.Length, NonceBytes), stored.AsSpan(Overhead), stored.AsSpan(Magic.Length + NonceBytes, TagBytes), plain, Magic);
            return plain;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static byte[] Checked(byte[] key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length != KeyBytes)
        {
            throw new ArgumentException($"The key must be {KeyBytes} bytes.", nameof(key));
        }

        return (byte[])key.Clone();
    }

    private static void WriteAtomically(string path, byte[] bytes, bool overwrite)
    {
        var temp = $"{path}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, path, overwrite);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private static void TryDelete(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static byte[] Protect(byte[] key) =>
        OperatingSystem.IsWindows() ? ProtectedData.Protect(key, Entropy, DataProtectionScope.LocalMachine) : key;

    private static byte[] Unprotect(byte[] stored) =>
        OperatingSystem.IsWindows() ? ProtectedData.Unprotect(stored, Entropy, DataProtectionScope.LocalMachine) : stored;

    private sealed record KeyRing(byte[] Current, IReadOnlyList<byte[]> Older);
}
