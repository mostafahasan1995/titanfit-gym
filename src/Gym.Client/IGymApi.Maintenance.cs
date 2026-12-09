using Gym.Contracts;

namespace Gym.Client;

/// <summary>v0.8 (owner, 2026-12-09; docs/PLAN.md "v0.8 (owner, 2026-12-09)"): Reset data, for the test phase.</summary>
public partial interface IGymApi
{
    /// <summary>
    /// Takes a backup, then deletes all activity (members, payments, check-ins, sales, stock, attendance, leave, payroll,
    /// expenses, ...) and keeps the setup. Full administrators only (403 <c>not_allowed</c>), with the own password
    /// (400 <c>wrong_password</c>); a failed backup deletes nothing (400 <c>reset_backup_failed</c>). Needs the server.
    /// </summary>
    Task<ResetDataResultDto> ResetDataAsync(ResetDataRequest request, CancellationToken ct = default);
}
