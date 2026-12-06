using System.Windows;
using System.Windows.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>
/// Admin > Permissions (H2): each position's permission set (switches; the Administrator: everything, always) and each
/// staff member's own changes (follow the position / allow / deny) with the effective result.
/// </summary>
public partial class PermissionsPage : PageView
{
    private readonly Dictionary<string, TextBlock> groupCounts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TextBlock> results = new(StringComparer.Ordinal);
    private IReadOnlyList<PermissionInfo> catalog = PermissionCatalog.All;
    private IReadOnlyList<PositionPermissionsDto> positions = [];
    private IReadOnlyList<EmployeeDto> employees = [];
    private bool staffMode;
    private int? positionId;
    private int? staffId;
    private bool updating;
    private int version;

    // A position: what is saved and what the switches show.
    private HashSet<string> savedSet = new(StringComparer.Ordinal);
    private HashSet<string> shownSet = new(StringComparer.Ordinal);

    // A staff member: his permissions as saved and the choices shown.
    private StaffPermissionsDto? person;
    private Dictionary<string, OverrideChoice> shownChoices = new(StringComparer.Ordinal);

    public PermissionsPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    private PositionPermissionsDto? SelectedPosition => positions.FirstOrDefault(p => p.PositionId == positionId);

    private bool IsDirty => staffMode
        ? person is { } p && PermissionMatrix.HasChanges(p.Overrides, shownChoices)
        : SelectedPosition is not null && PermissionMatrix.HasChanges(savedSet, shownSet);

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        catalog = await Context.Api.GetPermissionCatalogAsync(cancellationToken).ConfigureAwait(true);
        positions = await Context.Api.GetPositionPermissionsAsync(cancellationToken).ConfigureAwait(true);
        employees = await Context.Api.GetEmployeesAsync(includeInactive: false, ct: cancellationToken).ConfigureAwait(true);
        positionId ??= (positions.FirstOrDefault(p => p.Code == PositionCodes.Receptionist) ?? positions.FirstOrDefault(p => !p.IsAdministrator)
            ?? positions.FirstOrDefault())?.PositionId;
        staffId ??= employees.OrderBy(e => e.Staff.FullName, StringComparer.CurrentCulture).FirstOrDefault()?.Staff.Id;
        if (IsDirty)
        {
            ShowList(); // keep the switches the admin is changing
            return;
        }

        ShowList();
        await LoadSelectionAsync(cancellationToken).ConfigureAwait(true);
    }

    public override void OnLanguageChanged()
    {
        ShowList();
        Render();
    }

    /// <summary>Smoke screenshots: the Administrator position (everything, always).</summary>
    internal async Task ShowAdministratorForSmokeAsync()
    {
        await SetModeAsync(staffMode: false).ConfigureAwait(true);
        positionId = positions.FirstOrDefault(p => p.IsAdministrator)?.PositionId ?? positionId;
        ShowList();
        await LoadSelectionAsync(CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>Smoke screenshots: the Receptionist's set with two switches changed, not saved yet.</summary>
    internal async Task ChangeForSmokeAsync()
    {
        await SetModeAsync(staffMode: false).ConfigureAwait(true);
        positionId = positions.FirstOrDefault(p => p.Code == PositionCodes.Receptionist)?.PositionId ?? positionId;
        ShowList();
        await LoadSelectionAsync(CancellationToken.None).ConfigureAwait(true);
        shownSet.Add(PermissionNames.MembersDelete);
        shownSet.Remove(PermissionNames.MembersQr);
        Render();
    }

    /// <summary>Smoke screenshots: a cashier with his own changes (the stock count given to him) and one more denied, not saved.</summary>
    internal async Task ShowStaffForSmokeAsync()
    {
        await SetModeAsync(staffMode: true).ConfigureAwait(true);
        var withOverrides = new List<int>();
        foreach (var employee in employees.Where(e => e.Staff.Role != StaffRole.Admin))
        {
            var permissions = await Context.Api.GetStaffPermissionsAsync(employee.Staff.Id).ConfigureAwait(true);
            if (permissions.Overrides.Count > 0)
            {
                withOverrides.Add(employee.Staff.Id);
            }
        }

        staffId = withOverrides.Count > 0 ? withOverrides[0] : staffId;
        ShowList();
        await LoadSelectionAsync(CancellationToken.None).ConfigureAwait(true);
        if (person is not null)
        {
            shownChoices[PermissionNames.CafeteriaAllSales] = OverrideChoice.Grant;
            shownChoices[PermissionNames.CafeteriaShiftClose] = OverrideChoice.Deny;
            Render();
        }
    }

    private async Task SetModeAsync(bool staffMode)
    {
        this.staffMode = staffMode;
        updating = true;
        PositionsTab.IsChecked = !staffMode;
        StaffTab.IsChecked = staffMode;
        updating = false;
        ShowList();
        await LoadSelectionAsync(CancellationToken.None).ConfigureAwait(true);
    }

    private void ShowList()
    {
        var language = Context.Language;
        ModeHint.Text = (staffMode ? PermissionsText.StaffHint : PermissionsText.PositionsHint).For(language);
        List<ChoiceRow> rows;
        if (staffMode)
        {
            rows = employees
                .OrderBy(e => e.Staff.FullName, StringComparer.CurrentCulture)
                .Select(e => new ChoiceRow(
                    e.Staff.Id,
                    e.Staff.FullName,
                    e.Staff.Role == StaffRole.Admin
                        ? PermissionsText.StaffCaption.Format(language, PositionOf(e, language), PermissionsText.Everything.For(language))
                        : PositionOf(e, language)))
                .ToList();
        }
        else
        {
            rows = positions
                .Select(p => new ChoiceRow(
                    p.PositionId,
                    HrFormat.Name(p.NameEn, p.NameAr, language),
                    p.IsAdministrator
                        ? PermissionsText.Everything.For(language)
                        : BidiText.FixNumbers(
                            PermissionsText.PositionCaption.Format(
                                language, NumberText.Format(p.StaffCount), PermissionMatrix.CountText(p.Permissions.Count, language)),
                            language)))
                .ToList();
        }

        var selected = staffMode ? staffId : positionId;
        updating = true;
        ChoiceList.ItemsSource = rows;
        ChoiceList.SelectedItem = rows.FirstOrDefault(r => r.Id == selected);
        updating = false;
        if (ChoiceList.SelectedItem is { } item)
        {
            ChoiceList.ScrollIntoView(item);
        }

        ListEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string PositionOf(EmployeeDto employee, AppLanguage language) =>
        employee.PositionId is null ? PermissionsText.NoPosition.For(language) : HrFormat.Name(employee.PositionNameEn, employee.PositionNameAr, language);

    private async Task LoadSelectionAsync(CancellationToken cancellationToken)
    {
        var mine = ++version;
        if (staffMode)
        {
            StaffPermissionsDto? loaded = staffId is { } id
                ? await Context.Api.GetStaffPermissionsAsync(id, cancellationToken).ConfigureAwait(true)
                : null;
            if (mine != version)
            {
                return;
            }

            person = loaded;
            shownChoices = loaded is null ? new Dictionary<string, OverrideChoice>(StringComparer.Ordinal) : PermissionMatrix.Choices(loaded.Overrides);
        }
        else if (SelectedPosition is { } position)
        {
            savedSet = PermissionMatrix.SetOf(position);
            shownSet = new HashSet<string>(savedSet, StringComparer.Ordinal);
        }

        MatrixScroll.ScrollToHome();
        Render();
    }

    /// <summary>The header, the note and the catalog's groups for the chosen position or person.</summary>
    private void Render()
    {
        var language = Context.Language;
        MatrixPanel.Children.Clear();
        groupCounts.Clear();
        results.Clear();
        NoteBox.Visibility = Visibility.Collapsed;
        if (staffMode ? person is null : SelectedPosition is null)
        {
            DetailTitle.Text = "";
            DetailCaption.Text = "";
            UpdateStatus();
            return;
        }

        foreach (var group in PermissionMatrix.Groups(catalog))
        {
            MatrixPanel.Children.Add(GroupHeader(group, language));
            foreach (var info in group.Items)
            {
                MatrixPanel.Children.Add(staffMode ? StaffRow(info, language) : PositionRow(info, language));
            }
        }

        UpdateStatus();
    }

    private FrameworkElement GroupHeader(PermissionGroup group, AppLanguage language)
    {
        var count = new TextBlock { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(10, 0, 0, 0) };
        count.SetResourceReference(StyleProperty, "Text.Caption");
        groupCounts[group.Key] = count;
        DockPanel.SetDock(count, Dock.Right);
        var title = new TextBlock { Text = group.Title.For(language), TextWrapping = TextWrapping.Wrap };
        title.SetResourceReference(StyleProperty, "Text.Overline");
        var header = new DockPanel { Margin = new Thickness(2, MatrixPanel.Children.Count == 0 ? 0 : 14, 2, 8) };
        header.Children.Add(count);
        header.Children.Add(title);
        return header;
    }

    private static StackPanel Texts(PermissionInfo info, AppLanguage language)
    {
        var title = new TextBlock { Text = PermissionMatrix.Title(info, language), FontSize = 15, TextWrapping = TextWrapping.Wrap };
        title.SetResourceReference(StyleProperty, "Text.Strong");
        var explanation = new TextBlock
        {
            Text = PermissionMatrix.Explanation(info.Name).For(language),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 0),
        };
        explanation.SetResourceReference(StyleProperty, "Text.Caption");
        var texts = new StackPanel();
        texts.Children.Add(title);
        texts.Children.Add(explanation);
        return texts;
    }

    /// <summary>A position's switch for one permission (the Administrator's: on and locked).</summary>
    private CheckBox PositionRow(PermissionInfo info, AppLanguage language)
    {
        var administrator = SelectedPosition?.IsAdministrator == true;
        var box = new CheckBox
        {
            Style = (Style)FindResource("PermissionSwitch"),
            IsChecked = administrator || shownSet.Contains(info.Name),
            IsEnabled = !administrator,
            Margin = new Thickness(0, 0, 0, 8),
            Content = Texts(info, language),
        };
        box.Click += (_, _) =>
        {
            if (box.IsChecked == true)
            {
                shownSet.Add(info.Name);
            }
            else
            {
                shownSet.Remove(info.Name);
            }

            UpdateStatus();
        };
        return box;
    }

    /// <summary>A person's choice for one permission (his position / allow / deny) and the effective result under the text.</summary>
    private Border StaffRow(PermissionInfo info, AppLanguage language)
    {
        var fullAdmin = person?.Role == StaffRole.Admin;
        var texts = Texts(info, language);
        var result = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
        result.SetResourceReference(TextBlock.FontFamilyProperty, "Font.Body");
        results[info.Name] = result;
        texts.Children.Add(result);

        var choice = shownChoices.TryGetValue(info.Name, out var c) ? c : OverrideChoice.Inherit;
        var segment = new WrapPanel();
        var group = "permission-" + info.Name;
        foreach (var (option, text) in new[]
                 {
                     (OverrideChoice.Inherit, PermissionsText.ChoicePosition),
                     (OverrideChoice.Grant, PermissionsText.ChoiceAllow),
                     (OverrideChoice.Deny, PermissionsText.ChoiceDeny),
                 })
        {
            var button = new RadioButton
            {
                GroupName = group,
                Content = text.For(language),
                IsChecked = option == choice,
                IsEnabled = !fullAdmin,
                Height = 36,
                Margin = new Thickness(segment.Children.Count == 0 ? 0 : 3, 0, 0, 0),
            };
            button.SetResourceReference(StyleProperty, "Lang.Toggle");
            button.Checked += (_, _) =>
            {
                if (updating)
                {
                    return;
                }

                shownChoices[info.Name] = option;
                UpdateStatus();
            };
            segment.Children.Add(button);
        }

        var frame = new Border
        {
            Child = segment,
            Padding = new Thickness(3),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.Panel2");
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Line");

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 120 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(frame, 1);
        frame.Margin = new Thickness(12, 0, 0, 0);
        grid.Children.Add(texts);
        grid.Children.Add(frame);

        var row = new Border
        {
            Child = grid,
            Padding = new Thickness(14, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 8),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
        };
        row.SetResourceReference(Border.BorderBrushProperty, "Brush.Line");
        return row;
    }

    /// <summary>The header line, the group counts, the effective results, Save and Undo after every change.</summary>
    private void UpdateStatus()
    {
        var language = Context.Language;
        var dirty = IsDirty;
        SaveButton.IsEnabled = dirty;
        UndoButton.IsEnabled = dirty;
        StatusText.Text = dirty ? PermissionsText.Unsaved.For(language) : "";
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Warning");

        IReadOnlySet<string> allowed;
        if (staffMode && person is { } p)
        {
            var effective = PermissionMatrix.Effective(p, shownChoices);
            allowed = new HashSet<string>(effective.Permissions, StringComparer.Ordinal);
            DetailIcon.Data = UiIcons.User;
            BidiText.SetText(DetailTitle, p.StaffName);
            var position = p.PositionId is null ? PermissionsText.NoPosition.For(language) : HrFormat.Name(p.PositionNameEn, p.PositionNameAr, language);
            DetailCaption.Text = BidiText.FixNumbers(
                PermissionsText.PositionLine.Format(language, position) + " · " + PermissionsText.EffectiveTitle.For(language) + ": "
                + PermissionMatrix.CountText(effective.Permissions.Count, language),
                language);
            if (p.Role == StaffRole.Admin)
            {
                NoteText.Text = PermissionsText.FullAdminNote.For(language);
                NoteBox.Visibility = Visibility.Visible;
            }

            foreach (var (name, text) in results)
            {
                var choice = shownChoices.TryGetValue(name, out var c) ? c : OverrideChoice.Inherit;
                var on = effective.Allows(name);
                var source = p.Role == StaffRole.Admin ? PermissionsText.Everything
                    : choice == OverrideChoice.Grant ? PermissionsText.GivenToHim
                    : choice == OverrideChoice.Deny ? PermissionsText.TakenFromHim
                    : PermissionsText.FromPosition;
                text.Text = PermissionsText.ResultLine.Format(language, (on ? PermissionsText.Allowed : PermissionsText.NotAllowed).For(language), source.For(language));
                text.SetResourceReference(
                    TextBlock.ForegroundProperty,
                    choice == OverrideChoice.Deny && p.Role != StaffRole.Admin ? "Brush.Bad" : on ? "Brush.Good" : "Brush.TextSecondary");
            }
        }
        else if (!staffMode && SelectedPosition is { } position)
        {
            allowed = position.IsAdministrator ? new HashSet<string>(PermissionCatalog.Names, StringComparer.Ordinal) : shownSet;
            DetailIcon.Data = HrIcons.Briefcase;
            DetailTitle.Text = HrFormat.Name(position.NameEn, position.NameAr, language);
            DetailCaption.Text = BidiText.FixNumbers(
                (position.IsAdministrator ? PermissionsText.Everything.For(language) : PermissionMatrix.CountText(shownSet.Count, language))
                + " · " + PermissionMatrix.LastChange(position.UpdatedBy, position.UpdatedAt, language),
                language);
            if (position.IsAdministrator)
            {
                NoteText.Text = PermissionsText.AdministratorNote.For(language);
                NoteBox.Visibility = Visibility.Visible;
            }
        }
        else
        {
            allowed = new HashSet<string>(StringComparer.Ordinal);
        }

        foreach (var group in PermissionMatrix.Groups(catalog))
        {
            if (groupCounts.TryGetValue(group.Key, out var count))
            {
                count.Text = PermissionsText.GroupCount.Format(
                    language, NumberText.Format(group.Items.Count(i => allowed.Contains(i.Name))), NumberText.Format(group.Items.Count));
            }
        }
    }

    private async Task SaveAsync()
    {
        var language = Context.Language;
        try
        {
            if (staffMode && person is { } p)
            {
                person = await Context.Ui.RunBusyAsync(() => Context.Api.SetStaffPermissionsAsync(
                    p.StaffId, new SetStaffPermissionsRequest(PermissionMatrix.Overrides(shownChoices)))).ConfigureAwait(true);
                shownChoices = PermissionMatrix.Choices(person.Overrides);
                Context.Ui.Toast(PermissionsText.SavedStaff);
            }
            else if (SelectedPosition is { IsAdministrator: false } position)
            {
                await Context.Ui.RunBusyAsync(() => Context.Api.SetPositionPermissionsAsync(position.PositionId, PermissionMatrix.PositionRequest(shownSet)))
                    .ConfigureAwait(true);
                positions = await Context.Api.GetPositionPermissionsAsync().ConfigureAwait(true);
                if (SelectedPosition is { } saved)
                {
                    savedSet = PermissionMatrix.SetOf(saved);
                    shownSet = new HashSet<string>(savedSet, StringComparer.Ordinal);
                }

                Context.Ui.Toast(PermissionsText.SavedPosition);
            }
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(H2Errors.Describe(ex, language), ToastKind.Error);
            return;
        }

        ShowList();
        Render();
    }

    /// <summary>True when nothing is unsaved, or the admin agrees to drop the changes.</summary>
    private async Task<bool> CanLeaveAsync()
    {
        if (!IsDirty)
        {
            return true;
        }

        return await Context.Ui.ConfirmAsync(PermissionsText.DiscardTitle, PermissionsText.DiscardText, PermissionsText.Discard, danger: true)
            .ConfigureAwait(true);
    }

    private async Task RunAsync(Func<Task> work)
    {
        try
        {
            await work().ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private async void OnModeChecked(object sender, RoutedEventArgs e)
    {
        if (updating || !IsLoaded)
        {
            return;
        }

        var wantStaff = ReferenceEquals(sender, StaffTab);
        if (wantStaff == staffMode)
        {
            return;
        }

        if (!await CanLeaveAsync().ConfigureAwait(true))
        {
            updating = true;
            PositionsTab.IsChecked = !staffMode;
            StaffTab.IsChecked = staffMode;
            updating = false;
            return;
        }

        await RunAsync(() => SetModeAsync(wantStaff)).ConfigureAwait(true);
    }

    private async void OnChoiceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (updating || ChoiceList.SelectedItem is not ChoiceRow row)
        {
            return;
        }

        var current = staffMode ? staffId : positionId;
        if (row.Id == current)
        {
            return;
        }

        if (!await CanLeaveAsync().ConfigureAwait(true))
        {
            updating = true;
            ChoiceList.SelectedItem = (ChoiceList.ItemsSource as IEnumerable<ChoiceRow>)?.FirstOrDefault(r => r.Id == current);
            updating = false;
            return;
        }

        if (staffMode)
        {
            staffId = row.Id;
        }
        else
        {
            positionId = row.Id;
        }

        await RunAsync(() => LoadSelectionAsync(CancellationToken.None)).ConfigureAwait(true);
    }

    private void OnUndoClick(object sender, RoutedEventArgs e)
    {
        if (staffMode && person is { } p)
        {
            shownChoices = PermissionMatrix.Choices(p.Overrides);
        }
        else
        {
            shownSet = new HashSet<string>(savedSet, StringComparer.Ordinal);
        }

        Render();
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e) => await RunAsync(SaveAsync).ConfigureAwait(true);

    /// <summary>A position or a staff member in the list.</summary>
    public sealed record ChoiceRow(int Id, string Name, string Caption);
}
