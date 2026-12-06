using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Gym.Client;
using Gym.Client.Discovery;
using Gym.Contracts;
using Gym.UI.Controls;
using Gym.UI.Station;

namespace Gym.UI.Shell;

/// <summary>
/// One server in the picker: its stable id, the PC's name, the gym's name, its version and every address it answered from
/// (the first one is used; the address this PC uses now comes first when it is one of them).
/// </summary>
public sealed record ServerChoice(Guid ServerId, string Machine, string GymName, string Version, IReadOnlyList<Uri> Urls, bool IsCurrent)
{
    /// <summary>The address to save in station.json.</summary>
    public Uri Url => Urls[0];

    /// <summary>"192.168.1.10:5080 · 10.0.0.4:5080" (always left to right).</summary>
    public string AddressText => string.Join(" · ", Urls.Select(u => u.Authority));
}

/// <summary>
/// The server picker's logic (H2 stage 2): the LAN answers grouped by server id, the one this PC uses first (by its id, or
/// by its address while the id is not known yet), then by gym and PC name.
/// </summary>
public static class ServerChoices
{
    public static IReadOnlyList<ServerChoice> From(IEnumerable<DiscoveredServer> found, Guid? currentId, Uri? currentUrl)
    {
        ArgumentNullException.ThrowIfNull(found);
        return found
            .GroupBy(s => s.ServerId)
            .Select(group =>
            {
                var first = group.First();
                var urls = group.Select(s => s.Url)
                    .Distinct()
                    .OrderBy(u => currentUrl is not null && ServerLocator.SameServerAddress(u, currentUrl) ? 0 : 1)
                    .ThenBy(u => u.HostNameType == UriHostNameType.IPv4 ? 0 : 1)
                    .ThenBy(u => u.Host, StringComparer.Ordinal)
                    .ToList();
                var current = currentId is { } id
                    ? id == group.Key
                    : currentUrl is not null && urls.Any(u => ServerLocator.SameServerAddress(u, currentUrl));
                return new ServerChoice(group.Key, Clean(first.Reply.Machine), Clean(first.Reply.GymName), Clean(first.Reply.Version), urls, current);
            })
            .OrderBy(c => c.IsCurrent ? 0 : 1)
            .ThenBy(c => c.GymName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(c => c.Machine, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>This PC's settings after choosing a server: its address (scheme, host and port) and its id.</summary>
    public static StationSettings Apply(StationSettings current, ServerChoice choice)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(choice);
        return current with { ServerUrl = choice.Url.GetLeftPart(UriPartial.Authority), ServerId = choice.ServerId };
    }

    /// <summary>The status line over the list: "1 server found", "Servers found: 3", "No server found".</summary>
    public static string Status(int count, AppLanguage language) => count switch
    {
        0 => NetworkText.NoneTitle.For(language),
        1 => NetworkText.FoundOne.For(language),
        _ => BidiText.FixNumbers(NetworkText.FoundMany.Format(language, count), language),
    };

    private static string Clean(string? text) => text?.Trim() ?? "";
}

/// <summary>
/// What the LAN answers in the smoke screenshots (no network in CI): the gym's server and a test laptop. The smoke run
/// sets <see cref="Servers"/> to an empty list for the "nothing found" screenshot.
/// </summary>
public static class SampleNetwork
{
    public static IReadOnlyList<DiscoveredServer> Default { get; } =
    [
        new(new DiscoveryReply(new Guid("6f1c2a9e-4b7d-4e21-9a35-0c8d5b7e1f42"), "TITANFIT-SERVER", "Titan Fit", 5080, ["192.168.1.10"], "0.7.0"),
            IPAddress.Parse("192.168.1.10")),
        new(new DiscoveryReply(new Guid("0b9d3e71-2c5a-4f8e-8d14-7a6e2c9f3b05"), "OFFICE-LAPTOP", "Titan Fit · test", 5080, ["192.168.1.23"], "0.6.0"),
            IPAddress.Parse("192.168.1.23")),
    ];

    public static IReadOnlyList<DiscoveredServer> Servers { get; set; } = Default;
}

/// <summary>
/// The server picker (H2 stage 2): searches the LAN (<see cref="StationServices.DiscoverAsync"/>), lists every server that
/// answered with its PC name, gym name, addresses and version, "Search again", and typing the address by hand as a fallback
/// (with "Test connection"). <see cref="TrySaveAsync"/> is the dialog's primary button: the chosen server's address and id go
/// into station.json.
/// </summary>
public sealed class ServerPickerView : UserControl
{
    private readonly StationServices services;
    private readonly StationSettings current;
    private readonly Controls.Icon statusIcon;
    private readonly TextBlock statusText;
    private readonly Button searchButton;
    private readonly ListBox list;
    private readonly EmptyState empty;
    private readonly Button manualToggle;
    private readonly StackPanel manualPanel;
    private readonly FormField addressField;
    private readonly TextBox addressBox;
    private readonly Button testButton;
    private readonly TextBlock testText;
    private readonly TextBlock errorText;
    private int version;
    private bool searching;

    internal ServerPickerView(StationServices services, StationSettings current)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(current);
        this.services = services;
        this.current = current;
        var language = UiLanguage.Current;
        var root = new StackPanel();

        // Status line with "Search again".
        var statusRow = new DockPanel { LastChildFill = true };
        searchButton = new Button { Content = NetworkText.SearchAgain.For(language), Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        searchButton.SetResourceReference(StyleProperty, "Button.Secondary");
        ThemeAssist.SetIcon(searchButton, UiIcons.Search);
        searchButton.Click += async (_, _) => await SearchAsync().ConfigureAwait(true);
        DockPanel.SetDock(searchButton, Dock.Right);
        statusRow.Children.Add(searchButton);
        statusIcon = new Controls.Icon { Size = 20, StrokeThickness = 2.2, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(statusIcon, Dock.Left);
        statusRow.Children.Add(statusIcon);
        statusText = new TextBlock { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        statusText.SetResourceReference(StyleProperty, "Text.Strong");
        statusRow.Children.Add(statusText);
        root.Children.Add(statusRow);

        // The servers, or the empty state.
        var listHost = new Grid { Margin = new Thickness(0, 14, 0, 0) };
        list = new ListBox { MinHeight = 76 };
        AutomationProperties.SetName(list, NetworkText.PickerTitle.For(language));
        list.SelectionChanged += (_, _) => errorText!.Visibility = Visibility.Collapsed;
        listHost.Children.Add(list);
        empty = new EmptyState
        {
            Icon = UiIcons.Server,
            Title = NetworkText.NoneTitle.For(language),
            Text = NetworkText.NoneText.For(language),
            Visibility = Visibility.Collapsed,
        };
        listHost.Children.Add(empty);
        root.Children.Add(listHost);

        var divider = new Border { Margin = new Thickness(0, 16, 0, 10) };
        divider.SetResourceReference(StyleProperty, "Divider.Hair");
        root.Children.Add(divider);

        // Typing the address by hand (fallback).
        manualToggle = new Button { HorizontalAlignment = HorizontalAlignment.Left };
        manualToggle.SetResourceReference(StyleProperty, "Button.Ghost");
        ThemeAssist.SetIcon(manualToggle, UiIcons.Server);
        manualToggle.Click += (_, _) => ShowManual(manualPanel!.Visibility != Visibility.Visible, null);
        root.Children.Add(manualToggle);

        manualPanel = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0) };
        addressBox = new TextBox { FlowDirection = FlowDirection.LeftToRight, Text = current.ServerUrl };
        ThemeAssist.SetPlaceholder(addressBox, "192.168.1.10");
        AutomationProperties.SetName(addressBox, CommonText.ServerAddress.For(language));
        addressField = new FormField
        {
            Label = CommonText.ServerAddress.For(language),
            Hint = NetworkText.ManualHint.For(language),
            Content = addressBox,
        };
        manualPanel.Children.Add(addressField);
        var testRow = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        testButton = new Button { Content = CommonText.TestConnection.For(language) };
        testButton.SetResourceReference(StyleProperty, "Button.Secondary");
        ThemeAssist.SetIcon(testButton, UiIcons.Server);
        testButton.Click += async (_, _) => await TestAsync().ConfigureAwait(true);
        DockPanel.SetDock(testButton, Dock.Left);
        testRow.Children.Add(testButton);
        testText = new TextBlock { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        testText.SetResourceReference(StyleProperty, "Text.Caption");
        testRow.Children.Add(testText);
        manualPanel.Children.Add(testRow);
        root.Children.Add(manualPanel);

        errorText = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap };
        errorText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Bad");
        root.Children.Add(errorText);

        Content = root;
        ShowManual(false, null);
        ShowSearching();
    }

    /// <summary>The saved settings after a successful <see cref="TrySaveAsync"/>.</summary>
    internal StationSettings? Result { get; private set; }

    /// <summary>The servers found by the last search.</summary>
    public IReadOnlyList<ServerChoice> Choices { get; private set; } = [];

    /// <summary>True while the address is typed by hand.</summary>
    public bool IsManual => manualPanel.Visibility == Visibility.Visible;

    /// <summary>Asks the LAN (about 1.5 s) and lists the servers that answered.</summary>
    public async Task SearchAsync()
    {
        var mine = ++version;
        searching = true;
        ShowSearching();
        IReadOnlyList<DiscoveredServer> found;
        try
        {
            found = await services.DiscoverAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException or InvalidOperationException or ObjectDisposedException)
        {
            found = [];
        }

        if (mine != version)
        {
            return;
        }

        searching = false;
        searchButton.IsEnabled = true;
        Choices = ServerChoices.From(found, current.ServerId, services.Store.Exists || services.IsSample ? current.ServerUri : null);
        Fill();
    }

    /// <summary>Shows (or hides) the address typed by hand; <paramref name="address"/> fills it in (smoke screenshots).</summary>
    public void ShowManual(bool show, string? address)
    {
        var language = UiLanguage.Current;
        manualPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        manualToggle.Content = (show ? NetworkText.BackToList : NetworkText.TypeAddress).For(language);

        // Typing the address: the list makes room for it (it comes back with "Back to the list").
        list.Visibility = !show && Choices.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        empty.Visibility = !show && Choices.Count == 0 && !searching ? Visibility.Visible : Visibility.Collapsed;
        if (address is not null)
        {
            addressBox.Text = address;
        }

        errorText.Visibility = Visibility.Collapsed;
        if (show && IsLoaded)
        {
            addressBox.Focus();
            addressBox.SelectAll();
        }
    }

    /// <summary>The dialog's primary button: saves the chosen (or typed) server in station.json.</summary>
    internal async Task<bool> TrySaveAsync()
    {
        var language = UiLanguage.Current;
        errorText.Visibility = Visibility.Collapsed;
        StationSettings updated;
        if (IsManual)
        {
            if (!StationSettings.TryNormalizeServerUrl(addressBox.Text, out var url))
            {
                addressField.Error = CommonText.InvalidServerAddress.For(language);
                return false;
            }

            addressField.Error = null;

            // The id of the server at that address when it answers now (else it is learned at the first sync). A server
            // that does not answer now is saved all the same: the PC keeps working offline.
            Guid? id = null;
            try
            {
                id = (await services.TestServerAsync(new Uri(url + "/"), CancellationToken.None).ConfigureAwait(true)).ServerId;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or GymApiException or InvalidOperationException
                                           or System.Text.Json.JsonException)
            {
            }

            updated = current with { ServerUrl = url, ServerId = id };
        }
        else if (list.SelectedItem is ListBoxItem { Tag: ServerChoice choice })
        {
            updated = ServerChoices.Apply(current, choice);
        }
        else
        {
            errorText.Text = NetworkText.ChooseOne.For(language);
            errorText.Visibility = Visibility.Visible;
            return false;
        }

        updated = updated with { Language = UiLanguage.Current, Theme = UiTheme.Current, SoundMuted = SoundService.IsMuted };
        if (!services.IsSample)
        {
            try
            {
                services.Store.Save(updated);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errorText.Text = CommonText.SettingsSaveFailed.Format(language, ex.Message);
                errorText.Visibility = Visibility.Visible;
                return false;
            }
        }

        Result = updated;
        return true;
    }

    private void ShowSearching()
    {
        var language = UiLanguage.Current;
        searchButton.IsEnabled = false;
        empty.Visibility = Visibility.Collapsed;
        statusText.Text = NetworkText.Searching.For(language);
        statusIcon.Data = UiIcons.Sync;
        statusIcon.SetResourceReference(Controls.Icon.ForegroundProperty, "Brush.Accent");
        statusText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
    }

    private void Fill()
    {
        var language = UiLanguage.Current;
        statusText.Text = ServerChoices.Status(Choices.Count, language);
        statusIcon.Data = Choices.Count == 0 ? UiIcons.Alert : UiIcons.Check;
        statusIcon.SetResourceReference(Controls.Icon.ForegroundProperty, Choices.Count == 0 ? "Brush.Warning" : "Brush.Good");
        list.Items.Clear();
        foreach (var choice in Choices)
        {
            list.Items.Add(new ListBoxItem { Content = Row(choice, language), Tag = choice, Padding = new Thickness(12, 10, 12, 10) });
        }

        list.Visibility = Choices.Count == 0 || IsManual ? Visibility.Collapsed : Visibility.Visible;
        empty.Visibility = Choices.Count == 0 && !IsManual ? Visibility.Visible : Visibility.Collapsed;
        list.SelectedIndex = Choices.Count == 0 ? -1 : 0;
    }

    /// <summary>A server: the server icon, the PC name, the gym, the addresses, the version, "In use on this PC".</summary>
    private static Grid Row(ServerChoice choice, AppLanguage language)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var tile = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center };
        tile.SetResourceReference(Border.BackgroundProperty, "Brush.AccentSoft");
        tile.SetResourceReference(Border.BorderBrushProperty, "Brush.AccentLine");
        var icon = new Controls.Icon { Data = UiIcons.Server, Size = 22, StrokeThickness = 2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        icon.SetResourceReference(Controls.Icon.ForegroundProperty, "Brush.Accent");
        tile.Child = icon;
        row.Children.Add(tile);

        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(lines, 2);
        var machine = new TextBlock { Text = choice.Machine.Length > 0 ? choice.Machine : choice.Url.Host, FontSize = 16, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Left };
        machine.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        BidiText.SetText(machine, machine.Text);
        lines.Children.Add(machine);
        if (choice.GymName.Length > 0 && choice.GymName != choice.Machine)
        {
            var gym = new TextBlock { Margin = new Thickness(0, 1, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            gym.SetResourceReference(StyleProperty, "Text.Body");
            BidiText.SetText(gym, choice.GymName);
            lines.Children.Add(gym);
        }

        var address = new TextBlock { Text = choice.AddressText, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 0) };
        address.SetResourceReference(StyleProperty, "Text.Caption");
        lines.Children.Add(address);
        row.Children.Add(lines);

        var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        Grid.SetColumn(side, 3);
        if (choice.Version.Length > 0)
        {
            var versionText = new TextBlock
            {
                Text = BidiText.FixNumbers(NetworkText.Version.Format(language, choice.Version), language),
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            versionText.SetResourceReference(StyleProperty, "Text.Caption");
            side.Children.Add(versionText);
        }

        if (choice.IsCurrent)
        {
            side.Children.Add(new StatusPill { Tone = PillTone.Good, Text = NetworkText.InUse.For(language), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Right });
        }

        row.Children.Add(side);
        return row;
    }

    private async Task TestAsync()
    {
        var language = UiLanguage.Current;
        if (!StationSettings.TryNormalizeServerUrl(addressBox.Text, out var url))
        {
            addressField.Error = CommonText.InvalidServerAddress.For(language);
            return;
        }

        addressField.Error = null;
        addressBox.Text = url;
        testButton.IsEnabled = false;
        ShowTest(null, CommonText.Testing.For(language));
        try
        {
            var health = await services.TestServerAsync(new Uri(url + "/"), CancellationToken.None).ConfigureAwait(true);
            ShowTest(true, CommonText.ConnectionOk.Format(UiLanguage.Current, health.Version));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or GymApiException or InvalidOperationException
                                       or System.Text.Json.JsonException)
        {
            ShowTest(false, CommonText.ConnectionFailed.Format(UiLanguage.Current, ErrorText.Describe(ex, UiLanguage.Current)));
        }
        finally
        {
            testButton.IsEnabled = true;
        }
    }

    private void ShowTest(bool? ok, string text)
    {
        testText.Text = text;
        testText.SetResourceReference(TextBlock.ForegroundProperty, ok switch
        {
            true => "Brush.Good",
            false => "Brush.Bad",
            null => "Brush.TextSecondary",
        });
    }
}
