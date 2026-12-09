using Gym.Admin.Pages;
using Gym.Client;
using Gym.Contracts;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>
/// The Reset data page's logic (v0.8, owner 2026-12-09; docs/PLAN.md "v0.8 (owner, 2026-12-09)"), without WPF: what is
/// deleted and what is kept (the same lists as the server's <c>DataResetPlan</c>), when the red button works, the result
/// lines and the messages for the server's answers.
/// </summary>
public static class ResetDataView
{
    /// <summary>What the reset deletes, in the order the page lists it.</summary>
    public static IReadOnlyList<LocalText> Deleted { get; } =
    [
        ResetDataText.DeletedMembers,
        ResetDataText.DeletedPayments,
        ResetDataText.DeletedCheckIns,
        ResetDataText.DeletedCafeteria,
        ResetDataText.DeletedAttendance,
        ResetDataText.DeletedMoney,
        ResetDataText.DeletedStations,
        ResetDataText.DeletedNumbers,
    ];

    /// <summary>What stays.</summary>
    public static IReadOnlyList<LocalText> Kept { get; } =
    [
        ResetDataText.KeptStaff,
        ResetDataText.KeptShifts,
        ResetDataText.KeptPlans,
        ResetDataText.KeptSettings,
        ResetDataText.KeptLists,
        ResetDataText.KeptDocuments,
        ResetDataText.KeptBackups,
    ];

    /// <summary>The red button works once a password is typed (the server checks it).</summary>
    public static bool CanReset(string? password) => !string.IsNullOrEmpty(password);

    /// <summary>The result card's summary: when, and how much went (the backup file is shown on its own line).</summary>
    public static string Summary(ResetDataResultDto result, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(result);
        return BidiText.FixNumbers(
            ResetDataText.DoneSummary.Format(
                language,
                DateText.DateAndTime(result.ResetAt, language),
                NumberText.Format(result.Members),
                NumberText.Format(result.Payments),
                NumberText.Format(result.CheckIns),
                NumberText.Format(result.Sales),
                NumberText.Format(result.RowsDeleted)),
            language);
    }

    /// <summary>Where a refusal goes on the page: under the password (a wrong password) or in the action bar.</summary>
    public enum ErrorPlace
    {
        Password,
        Bar,
    }

    /// <summary>The message for a failed reset and where it shows. Nothing was deleted in any of these cases.</summary>
    public static (LocalText Message, ErrorPlace Place, string? Detail) Error(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error switch
        {
            GymApiException { Code: ResetDataCodes.WrongPassword } => (ResetDataText.WrongPassword, ErrorPlace.Password, null),
            GymApiException { Code: ResetDataCodes.BackupFailed } api => (ResetDataText.BackupFailed, ErrorPlace.Bar, api.Message),
            GymApiException { Code: "not_allowed" } => (ResetDataText.AdministratorOnly, ErrorPlace.Bar, null),
            GymApiException { Code: "backup_running" } => (AdminErrors.BackupRunning, ErrorPlace.Bar, null),
            _ => (ResetDataText.Failed, ErrorPlace.Bar, null),
        };
    }
}
