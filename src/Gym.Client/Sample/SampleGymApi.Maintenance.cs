using System.Net;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client.Sample;

/// <summary>
/// v0.8 Reset data on the sample: the password is checked like the server (the login's own) and the backup is taken
/// (<see cref="RunBackupAsync"/>; <see cref="FailNextBackup"/> makes the reset fail with nothing deleted). The sample data
/// itself is kept, so the screenshots after it still show it; the answer counts what a reset would delete now.
/// </summary>
public sealed partial class SampleGymApi
{
    public async Task<ResetDataResultDto> ResetDataAsync(ResetDataRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var me = current ?? throw new GymApiException(HttpStatusCode.Unauthorized, null, "Not logged in.");
        if (me.Role != StaffRole.Admin)
        {
            throw new GymApiException(HttpStatusCode.Forbidden, "not_allowed", "Only a full administrator can do this.");
        }

        if (request.Password != passwords.GetValueOrDefault(me.Id, SamplePassword))
        {
            throw Bad(ResetDataCodes.WrongPassword, "The password is not right. Nothing was deleted.");
        }

        var backup = await RunBackupAsync(ct).ConfigureAwait(false);
        if (!backup.Succeeded || backup.FileName is not { } file)
        {
            throw Bad(ResetDataCodes.BackupFailed, $"The backup before the reset failed, so nothing was deleted. {backup.Error}".Trim());
        }

        var payments = subscriptions.Count;
        var rows = members.Count + payments + checkIns.Count + sales.Count + sales.Sum(s => s.Lines.Count) + movements.Count + shifts.Count;
        return new ResetDataResultDto(DateTime.UtcNow, file, members.Count, payments, checkIns.Count, sales.Count, rows);
    }
}
