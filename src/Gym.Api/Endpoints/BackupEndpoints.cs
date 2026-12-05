using Gym.Api.Auth;
using Gym.Infrastructure.Backups;
using Gym.Infrastructure.Storage;

namespace Gym.Api.Endpoints;

internal static class BackupEndpoints
{
    /// <summary>
    /// Database backups (permission backups): status, list, back up now, settings, and (H2) the fingerprint key file for
    /// extra copies and its import. No restore over the API (see docs/PLAN.md).
    /// </summary>
    public static void MapBackupEndpoints(this RouteGroupBuilder api)
    {
        var backups = api.MapGroup("/backups").WithTags("Backups").RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.Backups);

        backups.MapGet("/", (BackupService service) => service.ListBackups());

        backups.MapGet("/status", (BackupService service) => service.GetStatus());

        // Runs pg_dump now. A failed backup is a normal answer (succeeded = false, errorCode); 409 backup_running while one runs.
        // Not tied to the request: closing the Admin app does not stop a backup half way.
        backups.MapPost("/", (BackupService service) => service.RunAsync(BackupTrigger.Manual, CancellationToken.None));

        backups.MapGet("/settings", (BackupService service) => service.GetSettings());

        // The folder must exist and be writable (backup_folder_missing, backup_folder_not_writable).
        backups.MapPut("/settings", (SaveBackupSettingsRequest request, BackupService service) => service.SaveSettings(request));

        // H2 (owner, 2026-12-05): the fingerprint key is kept in more than one place. Its id; the key file to save
        // elsewhere (e.g. a USB stick); a key file imported back (400 fingerprint_key_invalid for another file).
        backups.MapGet("/fingerprint-key", (FingerprintCipher cipher) => new FingerprintKeyDto(cipher.KeyId, cipher.OlderKeyCount));
        backups.MapGet("/fingerprint-key/file", (FingerprintCipher cipher, GymClock clock, ILogger<FingerprintCipher> logger) =>
        {
            logger.LogInformation("Fingerprint key {KeyId} exported.", cipher.KeyId);
            return Results.File(cipher.ExportKeyFile(clock.UtcNow), "application/json", FingerprintKeyFile.ExportName(cipher.KeyId));
        });
        backups.MapPut("/fingerprint-key", (ImportFingerprintKeyRequest request, FingerprintService service, CancellationToken ct) =>
            service.ImportKeyAsync(request, ct));
    }
}
