namespace Gym.Contracts;

/// <summary>
/// v0.8 (owner, 2026-12-09; docs/PLAN.md "v0.8 (owner, 2026-12-09)"): Admin > Settings > Reset data, for the test phase.
/// A full administrator types his own password again; the server takes a backup first and then deletes all activity in
/// one transaction (members and their payments, check-ins, sales, stock, attendance, leave, payroll, expenses, ...),
/// keeping the setup (staff, positions, permissions, shifts, plans, items, settings, rates, lists, templates, contracts).
/// The stations clear their copy at their next sync (a new database epoch, as after a restore).
/// </summary>
public sealed record ResetDataRequest(string Password);

/// <summary>
/// What a reset did: when, the backup taken just before it (<c>titanfit-YYYYMMDD-HHmm.dump</c> in the backup folder),
/// and how many rows went (members, payments of memberships and private training, check-ins, cafeteria sales, and every
/// row deleted in all).
/// </summary>
public sealed record ResetDataResultDto(
    DateTime ResetAt,
    string BackupFileName,
    int Members,
    int Payments,
    int CheckIns,
    int Sales,
    int RowsDeleted);

/// <summary>The error codes of the reset (v0.8).</summary>
public static class ResetDataCodes
{
    /// <summary>400: the password typed is not the login's own. Nothing was backed up or deleted.</summary>
    public const string WrongPassword = "wrong_password";

    /// <summary>400: the backup before the reset failed (the message says why). Nothing was deleted.</summary>
    public const string BackupFailed = "reset_backup_failed";
}
