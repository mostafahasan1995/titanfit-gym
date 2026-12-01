using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

namespace Gym.Station;

/// <summary>Where the station database's encryption key comes from.</summary>
public interface IStationKeySource
{
    /// <summary>The 32-byte key of this PC's database (created on first use).</summary>
    byte[] GetOrCreateKey();

    /// <summary>A short description for the self-test ("DPAPI LocalMachine, ...").</summary>
    string Describe();
}

/// <summary>
/// The key is 32 random bytes made once per PC, kept in <c>%ProgramData%\TitanFit\local\station.key</c> protected with
/// Windows DPAPI for the local machine: the file is useless on another PC, and the database cannot be read there.
/// Reception and Cafeteria may start at the same moment (the setup starts both): each writes its new key to its own
/// temporary file and moves it in place only if there is no key yet; the one that comes second uses the stored key.
/// </summary>
public sealed class DpapiStationKey(string folder) : IStationKeySource
{
    public const string FileName = "station.key";
    private static readonly byte[] Entropy = "TitanFit station database v1"u8.ToArray();

    public string KeyPath => Path.Combine(folder, FileName);

    public byte[] GetOrCreateKey()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("DPAPI is only on Windows.");
        }

        StationFolder.Ensure(folder);
        if (File.Exists(KeyPath))
        {
            return ReadStored();
        }

        var key = RandomNumberGenerator.GetBytes(32);
        var temp = $"{KeyPath}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temp, ProtectedData.Protect(key, Entropy, DataProtectionScope.LocalMachine));
            File.Move(temp, KeyPath, overwrite: false);
            return key;
        }
        catch (IOException) when (File.Exists(KeyPath))
        {
            // The other app made the key first: use that one (the same key for both databases' folder).
            return ReadStored();
        }
        finally
        {
            File.Delete(temp);
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private byte[] ReadStored()
    {
        // The file is moved in place whole; a moment of sharing (the other app reading it too) is tried again.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return ProtectedData.Unprotect(File.ReadAllBytes(KeyPath), Entropy, DataProtectionScope.LocalMachine);
            }
            catch (IOException) when (attempt < 5)
            {
                Thread.Sleep(50 * attempt);
            }
        }
    }

    public string Describe() => $"DPAPI LocalMachine key in {KeyPath}";
}

/// <summary>A key given by the caller (tests, Linux).</summary>
public sealed class FixedStationKey(byte[] key) : IStationKeySource
{
    public byte[] GetOrCreateKey() => (byte[])key.Clone();

    public string Describe() => "fixed key";
}

/// <summary>
/// The station's data folder <c>%ProgramData%\TitanFit\local</c>, locked like the server's data folders: it does not
/// inherit the ProgramData permissions; only SYSTEM, Administrators and the users signed in at this PC (Interactive, who
/// run the apps) may use it; not Everyone, not network logons. The Station setup creates it the same way.
/// </summary>
public static class StationFolder
{
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "TitanFit", "local");

    /// <summary>The SIDs allowed on the folder: SYSTEM, Administrators, Interactive.</summary>
    public static IReadOnlyList<string> AllowedSids { get; } = ["S-1-5-18", "S-1-5-32-544", "S-1-5-4"];

    /// <summary>Creates the folder with the locked permissions when it does not exist yet.</summary>
    public static void Ensure(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (Directory.Exists(path))
        {
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        security.AddAccessRule(new FileSystemAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(
            new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), FileSystemRights.Modify, inherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(path).Create(security);
    }

    /// <summary>The folder's permissions for the self-test: protected (no inheritance) and only the allowed SIDs.</summary>
    public static string Check(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return "permissions not checked (not Windows)";
        }

        var security = new DirectoryInfo(path).GetAccessControl();
        var sids = security.GetAccessRules(true, true, typeof(SecurityIdentifier))
            .Cast<FileSystemAccessRule>()
            .Where(r => r.AccessControlType == AccessControlType.Allow)
            .Select(r => r.IdentityReference.Value)
            .Distinct()
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();
        var extra = sids.Except(AllowedSids).ToList();
        if (!security.AreAccessRulesProtected || extra.Count > 0)
        {
            throw new InvalidOperationException(
                $"The folder {path} is not locked: inherits permissions {!security.AreAccessRulesProtected}, other accounts {string.Join(", ", extra)}.");
        }

        return $"locked ({string.Join(", ", sids)})";
    }
}
