using System.Security.Cryptography;
using Microsoft.Extensions.Logging;

namespace Gym.Infrastructure.Storage;

/// <summary>
/// Fingerprint templates encrypted at rest on the server (H2, docs/PLAN.md "Dynamic staff, lists and network (H2)"):
/// AES-256-GCM, stored as <c>TFE1</c> + a 12-byte nonce + the 16-byte tag + the ciphertext. Encrypted on write, decrypted
/// for the templates endpoint and the stations' change feed (the stations keep them in their SQLCipher database). A value
/// without the prefix is a template from before H2 (plain): read as it is, encrypted at the next start.
/// </summary>
public sealed class FingerprintCipher
{
    public const int KeyBytes = 32;
    public const int NonceBytes = 12;
    public const int TagBytes = 16;

    /// <summary>What encryption adds to a template.</summary>
    public const int Overhead = 4 + NonceBytes + TagBytes;

    private static readonly byte[] Magic = "TFE1"u8.ToArray();
    private readonly byte[] key;

    public FingerprintCipher(byte[] key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length != KeyBytes)
        {
            throw new ArgumentException($"The key must be {KeyBytes} bytes.", nameof(key));
        }

        this.key = (byte[])key.Clone();
    }

    /// <summary>True when the bytes are an encrypted template (the <c>TFE1</c> prefix and room for the nonce and tag).</summary>
    public static bool IsEncrypted(byte[]? data) => data is { Length: >= Overhead } && data.AsSpan(0, Magic.Length).SequenceEqual(Magic);

    public byte[] Encrypt(byte[] plain)
    {
        ArgumentNullException.ThrowIfNull(plain);
        var stored = new byte[Overhead + plain.Length];
        Magic.CopyTo(stored, 0);
        var nonce = stored.AsSpan(Magic.Length, NonceBytes);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(key, TagBytes);
        aes.Encrypt(nonce, plain, stored.AsSpan(Overhead), stored.AsSpan(Magic.Length + NonceBytes, TagBytes), Magic);
        return stored;
    }

    /// <summary>The template; a plain one (from before H2) as it is. Throws <see cref="CryptographicException"/> for a wrong key or changed bytes.</summary>
    public byte[] Decrypt(byte[] stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        if (!IsEncrypted(stored))
        {
            return stored;
        }

        var plain = new byte[stored.Length - Overhead];
        using var aes = new AesGcm(key, TagBytes);
        aes.Decrypt(
            stored.AsSpan(Magic.Length, NonceBytes), stored.AsSpan(Overhead), stored.AsSpan(Magic.Length + NonceBytes, TagBytes), plain, Magic);
        return plain;
    }

    /// <summary>The template, or null when it cannot be decrypted with this key (restored on another PC, the key file lost).</summary>
    public byte[]? TryDecrypt(byte[] stored)
    {
        try
        {
            return Decrypt(stored);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>
    /// The key of this server: 32 random bytes made once in <c>{keys}/fingerprints.key</c>, protected with DPAPI for the local
    /// machine on Windows (useless on another PC); elsewhere (the Linux test runs) the raw key in the same file.
    /// </summary>
    public static FingerprintCipher Load(string keysPath, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(keysPath);
        var path = Path.Combine(keysPath, KeyFileName);
        if (File.Exists(path))
        {
            return new FingerprintCipher(Unprotect(File.ReadAllBytes(path)));
        }

        Directory.CreateDirectory(keysPath);
        var key = RandomNumberGenerator.GetBytes(KeyBytes);
        var temp = $"{path}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temp, Protect(key));
            File.Move(temp, path, overwrite: false);
            logger?.LogInformation("Created the fingerprint templates key at {Path}.", path);
            return new FingerprintCipher(key);
        }
        catch (IOException) when (File.Exists(path))
        {
            return new FingerprintCipher(Unprotect(File.ReadAllBytes(path)));
        }
        finally
        {
            File.Delete(temp);
        }
    }

    public const string KeyFileName = "fingerprints.key";

    private static readonly byte[] Entropy = "TitanFit fingerprint templates v1"u8.ToArray();

    private static byte[] Protect(byte[] key) =>
        OperatingSystem.IsWindows() ? ProtectedData.Protect(key, Entropy, DataProtectionScope.LocalMachine) : key;

    private static byte[] Unprotect(byte[] stored) =>
        OperatingSystem.IsWindows() ? ProtectedData.Unprotect(stored, Entropy, DataProtectionScope.LocalMachine) : stored;
}
