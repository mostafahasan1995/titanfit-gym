using Gym.Infrastructure.Storage;
using Microsoft.Extensions.Options;

namespace Gym.Api.Discovery;

/// <summary>
/// The server's stable id (H2, LAN discovery): <c>ServerId</c> in server.json, a GUID the Server setup makes once at install
/// (kept by upgrades). Without it (a development run) a GUID kept in <c>{DataPath}/server-id</c>; if that cannot be
/// written either, a new one for this run. The stations find their server again by it after its address changed.
/// </summary>
internal sealed class ServerIdentity
{
    public const string ConfigKey = "ServerId";
    public const string FileName = "server-id";

    public ServerIdentity(IConfiguration configuration, IOptions<StorageOptions> storage, ILogger<ServerIdentity> logger)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(logger);
        ServerId = Resolve(configuration[ConfigKey], Path.Combine(storage.Value.ResolvedDataPath, FileName), logger);
    }

    public Guid ServerId { get; }

    internal static Guid Resolve(string? configured, string file, ILogger logger)
    {
        if (Guid.TryParse(configured, out var id) && id != Guid.Empty)
        {
            return id;
        }

        try
        {
            if (File.Exists(file) && Guid.TryParse(File.ReadAllText(file).Trim(), out var stored) && stored != Guid.Empty)
            {
                return stored;
            }

            var created = Guid.NewGuid();
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, created.ToString("D"));
            logger.LogWarning("server.json has no ServerId: using {ServerId} from {File}.", created, file);
            return created;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            var temporary = Guid.NewGuid();
            logger.LogWarning(e, "No ServerId in server.json and {File} cannot be written: {ServerId} for this run only.", file, temporary);
            return temporary;
        }
    }
}
