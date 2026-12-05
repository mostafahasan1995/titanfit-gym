using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Gym.Contracts;

/// <summary>
/// The fingerprint templates key as a portable file (H2, owner 2026-12-05: the key is kept in more than one place). Every
/// backup writes one next to its dump (<c>titanfit-YYYYMMDD-HHmm.key</c>); the restore picks it up on any PC; the Admin
/// app exports it for extra copies (e.g. a USB stick) and imports it back. The file is not protected: whoever has it can
/// read the templates in the backups, like whoever has the backup drive. JSON:
/// <c>{ "format": "titanfit-fingerprint-key", "version": 1, "keyId", "createdAt", "key" (base64, 32 bytes) }</c>.
/// </summary>
public static class FingerprintKeyFile
{
    public const string Format = "titanfit-fingerprint-key";
    public const int Version = 1;
    public const int KeyBytes = 32;
    public const string Extension = ".key";

    /// <summary>A key file is a few hundred bytes; anything bigger is not one.</summary>
    public const int MaxFileBytes = 4096;

    /// <summary>The key's id: the first 16 hex digits of its SHA-256 (shown in the Admin app to compare copies).</summary>
    public static string KeyIdOf(byte[] key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Convert.ToHexString(SHA256.HashData(key), 0, 8);
    }

    /// <summary>The name of an exported key file: <c>titanfit-fingerprints-&lt;keyId&gt;.key</c>.</summary>
    public static string ExportName(string keyId) => $"titanfit-fingerprints-{keyId}{Extension}";

    public static byte[] Write(byte[] key, DateTime createdAt)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length != KeyBytes)
        {
            throw new ArgumentException($"The key must be {KeyBytes} bytes.", nameof(key));
        }

        var json = JsonSerializer.Serialize(new KeyFile(Format, Version, KeyIdOf(key), createdAt, Convert.ToBase64String(key)), GymJson.Options);
        return Encoding.UTF8.GetBytes(json);
    }

    /// <summary>The key in a key file; false for anything else (another file, a changed byte: the id must match the key).</summary>
    public static bool TryRead(byte[]? file, [NotNullWhen(true)] out byte[]? key)
    {
        key = null;
        if (file is not { Length: > 0 and <= MaxFileBytes })
        {
            return false;
        }

        try
        {
            var json = Encoding.UTF8.GetString(file).TrimStart('﻿');
            var read = JsonSerializer.Deserialize<KeyFile>(json, GymJson.Options);
            if (read is not { Format: Format, Version: Version, Key: { } base64, KeyId: { } keyId })
            {
                return false;
            }

            var bytes = Convert.FromBase64String(base64);
            if (bytes.Length != KeyBytes || !string.Equals(KeyIdOf(bytes), keyId, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            key = bytes;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or FormatException or NotSupportedException)
        {
            return false;
        }
    }

    private sealed record KeyFile(string? Format, int Version, string? KeyId, DateTime CreatedAt, string? Key);
}
