using System.Windows;
using Gym.Admin.Logic;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>Admin > Permissions: the Reception role's switches (H1). Finance is never on the list.</summary>
public partial class PermissionsPage : PageView
{
    private IReadOnlyList<PermissionDto> saved = [];
    private List<PermissionRow> rows = [];

    public PermissionsPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        saved = await Context.Api.GetPermissionsAsync(cancellationToken).ConfigureAwait(true);
        ShowSaved();
    }

    public override void OnLanguageChanged() => Render();

    /// <summary>Smoke screenshots: two switches turned off, not saved yet.</summary>
    internal void ChangeForSmoke()
    {
        foreach (var row in rows.Where(r => r.Item.Name is PermissionNames.MembersEdit or PermissionNames.PrivateTrainers))
        {
            row.IsAllowed = false;
        }

        Render();
    }

    private void ShowSaved()
    {
        var allowed = PermissionList.Allowed(saved);
        rows = PermissionList.Reception.Select(item => new PermissionRow(item) { IsAllowed = allowed[item.Name] }).ToList();
        Render();
    }

    private void Render()
    {
        var language = Context.Language;
        foreach (var row in rows)
        {
            row.Language = language;
        }

        SwitchList.ItemsSource = null;
        SwitchList.ItemsSource = rows;
        AreaList.ItemsSource = PermissionList.AdminOnlyAreas.Select(a => a.For(language)).ToList();
        LastChangeText.Text = PermissionList.LastChange(saved) is { UpdatedAt: { } at } last
            ? PermissionsText.LastChange.Format(language, last.UpdatedBy ?? "", DateText.DateAndTime(at, language))
            : PermissionsText.NeverChanged.For(language);
        UpdateStatus();
    }

    private Dictionary<string, bool> Shown() => rows.ToDictionary(r => r.Item.Name, r => r.IsAllowed, StringComparer.Ordinal);

    private void UpdateStatus()
    {
        var language = Context.Language;
        var dirty = PermissionList.HasChanges(PermissionList.Allowed(saved), Shown());
        StatusText.Text = dirty ? PermissionsText.Unsaved.For(language) : "";
        SaveButton.IsEnabled = dirty;
        CountText.Text = PermissionsText.AllowedCount.Format(language, rows.Count(r => r.IsAllowed), rows.Count);
    }

    private async Task SaveAsync()
    {
        var request = PermissionList.Request(Shown());
        try
        {
            saved = await Context.Ui.RunBusyAsync(() => Context.Api.SetPermissionsAsync(request)).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown; the switches stay as they are.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.Toast(FinanceForms.Describe(ex, Context.Language), ToastKind.Error);
            return;
        }

        Context.Ui.Toast(PermissionsText.Saved);
        ShowSaved();
    }

    private void OnSwitchClick(object sender, RoutedEventArgs e) => UpdateStatus();

    private async void OnSaveClick(object sender, RoutedEventArgs e) => await SaveAsync().ConfigureAwait(true);

    /// <summary>A switch of the list.</summary>
    public sealed class PermissionRow(PermissionItem item)
    {
        public PermissionItem Item { get; } = item;

        public AppLanguage Language { get; set; }

        public string Title => Item.Title.For(Language);

        public string Explanation => Item.Explanation.For(Language);

        public bool IsAllowed { get; set; }
    }
}
