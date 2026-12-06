using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.Domain;
using Gym.UI.Shell;

namespace Gym.Admin;

/// <summary>
/// Documents &amp; contracts (H3, docs/PLAN.md "Documents and contracts (H3)"): the sidebar group (templates, staff
/// contracts, acceptances; permissions <c>documents</c> and <c>documents.contracts</c>) and its smoke screenshot states.
/// Spread into <see cref="AdminApp"/>.
/// </summary>
internal static class AdminDocuments
{
    public const string TemplatesId = "documents";
    public const string ContractsId = "contracts";
    public const string AcceptancesId = "acceptances";

    public static IReadOnlyList<ShellPage> Pages { get; } =
    [
        new(TemplatesId, DocumentIcons.Document, DocumentsText.Templates, context => new TemplatesPage(context))
        {
            Title = DocumentsText.TemplatesTitle,
            Group = DocumentsText.Group,
        },
        new(ContractsId, DocumentIcons.Contract, DocumentsText.Contracts, context => new ContractsPage(context)) { Group = DocumentsText.Group },
        new(AcceptancesId, DocumentIcons.Accepted, DocumentsText.Acceptances, context => new AcceptancesPage(context)) { Group = DocumentsText.Group },
    ];

    /// <summary>The page each sidebar entry needs (for the H2 sidebar that hides what a login may not open).</summary>
    public static IReadOnlyDictionary<string, string> Permissions { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [TemplatesId] = Gym.Contracts.PermissionNames.Documents,
        [ContractsId] = Gym.Contracts.PermissionNames.DocumentsContracts,
        [AcceptancesId] = Gym.Contracts.PermissionNames.Documents,
    };

    /// <summary>
    /// The documents pages' states, dialogs and print previews (prices play no part). Ordered so that the states that
    /// change the sample (signing the draft) come after those that show it.
    /// </summary>
    public static IReadOnlyList<SmokeState> SmokeStates { get; } =
    [
        // Templates: the editor in both languages, the value chips, an edit not saved yet, saving, the history, an older
        // version, "Restore default", the settings and the A4 print preview.
        new("documents-contract", TemplatesId, view => ((TemplatesPage)view).ShowForSmokeAsync(DocumentCodes.EmploymentContract, DocumentLanguage.Ar, chips: true)),
        new("documents-english", TemplatesId, view => ((TemplatesPage)view).ShowForSmokeAsync(DocumentCodes.MemberTerms, DocumentLanguage.En)),
        new("documents-edited", TemplatesId, view => ((TemplatesPage)view).EditForSmokeAsync()),
        new("documents-save", TemplatesId, view => ((TemplatesPage)view).SaveForSmokeAsync()),
        new("documents-history", TemplatesId, view => ((TemplatesPage)view).ShowForSmokeAsync(DocumentCodes.MemberTerms, DocumentLanguage.Ar, history: true)),
        new("documents-version", TemplatesId, view => ((TemplatesPage)view).VersionForSmokeAsync()),
        new("documents-restore-default", TemplatesId, view => ((TemplatesPage)view).RestoreDefaultForSmokeAsync()),
        new("documents-settings", TemplatesId, view => ((TemplatesPage)view).SettingsForSmokeAsync()),
        new("documents-print", TemplatesId, view => ((TemplatesPage)view).PrintForSmokeAsync(DocumentCodes.PrivacyPolicy, DocumentLanguage.Ar, forStaff: false)),
        new("documents-print-en", TemplatesId, view => ((TemplatesPage)view).PrintForSmokeAsync(DocumentCodes.CompanyPolicy, DocumentLanguage.En, forStaff: true)),

        // Staff contracts: every state, the dialogs, the signature pads, the print preview, then the draft signed.
        new("contracts-expiring", ContractsId, view => ((ContractsPage)view).ShowForSmokeAsync(ContractStatus.Expiring)),
        new("contracts-expired", ContractsId, view => ((ContractsPage)view).ShowForSmokeAsync(ContractStatus.Expired)),
        new("contracts-active", ContractsId, view => ((ContractsPage)view).ShowForSmokeAsync(ContractStatus.Active)),
        new("contracts-signed-later", ContractsId, view => ((ContractsPage)view).ShowForSmokeAsync(ContractStatus.Signed)),
        new("contracts-renewed", ContractsId, view => ((ContractsPage)view).ShowForSmokeAsync(ContractStatus.Renewed)),
        new("contracts-terminated", ContractsId, view => ((ContractsPage)view).ShowForSmokeAsync(ContractStatus.Terminated)),
        new("contracts-draft", ContractsId, view => ((ContractsPage)view).ShowForSmokeAsync(ContractStatus.Draft)),
        new("contracts-staff", ContractsId, view => ((ContractsPage)view).ShowStaffHistoryForSmokeAsync()),
        new("contracts-new", ContractsId, view => ((ContractsPage)view).NewForSmokeAsync()),
        new("contracts-edit", ContractsId, view => ((ContractsPage)view).EditForSmokeAsync(0)),
        new("contracts-edit-text", ContractsId, view => ((ContractsPage)view).EditForSmokeAsync(1)),
        new("contracts-edit-extra", ContractsId, view => ((ContractsPage)view).EditForSmokeAsync(2)),
        new("contracts-sign", ContractsId, view => ((ContractsPage)view).SignForSmokeAsync(onPaper: false)),
        new("contracts-sign-paper", ContractsId, view => ((ContractsPage)view).SignForSmokeAsync(onPaper: true)),
        new("contracts-delete", ContractsId, view => ((ContractsPage)view).DeleteForSmokeAsync()),
        new("contracts-renew", ContractsId, view => ((ContractsPage)view).RenewForSmokeAsync()),
        new("contracts-terminate", ContractsId, view => ((ContractsPage)view).TerminateForSmokeAsync()),
        new("contracts-print-draft", ContractsId, view => ((ContractsPage)view).PrintForSmokeAsync(ContractStatus.Draft)),
        new("contracts-print", ContractsId, view => ((ContractsPage)view).PrintForSmokeAsync(ContractStatus.Active)),
        new("contracts-signed", ContractsId, view => ((ContractsPage)view).SignedForSmokeAsync()),

        // Acceptances: members, staff, older versions, recording an acknowledgement, a printed acceptance.
        new("acceptances-staff", AcceptancesId, view => ((AcceptancesPage)view).ShowForSmokeAsync(AcceptanceAudience.Staff, olderOnly: false)),
        new("acceptances-older", AcceptancesId, view => ((AcceptancesPage)view).ShowForSmokeAsync(AcceptanceAudience.All, olderOnly: true)),
        new("acceptances-record", AcceptancesId, view => ((AcceptancesPage)view).RecordForSmokeAsync()),
        new("acceptances-print", AcceptancesId, view => ((AcceptancesPage)view).PrintForSmokeAsync()),

        // The Staff page's link to a person's contracts and acknowledgements.
        new("staff-documents", "staff", view => ((StaffPage)view).DocumentsForSmokeAsync()),
    ];
}
