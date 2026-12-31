using System.Security.AccessControl;
using System.Security.Principal;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Shell;
using Gym.UI.Station;

namespace Gym.Tests.Foundation;

public sealed class StationSettingsTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "titanfit-station-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(folder, "TitanFit", "station.json");

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Missing_file_means_first_run_with_the_defaults()
    {
        var store = new StationSettingsStore(FilePath);

        var settings = store.Load();

        Assert.False(store.Exists);
        Assert.Equal("http://localhost:5080", settings.ServerUrl);
        Assert.Equal(new Uri("http://localhost:5080/"), settings.ServerUri);
        Assert.Equal(AppLanguage.English, settings.Language);
        Assert.Equal(AppTheme.Dark, settings.Theme);
        Assert.Null(settings.StationName);
        Assert.Null(settings.LastUsername);
    }

    [Fact]
    public void Save_creates_the_folder_and_load_reads_the_same_settings()
    {
        var store = new StationSettingsStore(FilePath);
        var settings = new StationSettings
        {
            ServerUrl = "http://192.168.1.10:5080",
            StationName = "Reception 2",
            Language = AppLanguage.Arabic,
            Theme = AppTheme.Light,
            CameraName = "USB Camera",
            PrinterName = "XP-80C",
            LastUsername = "sara",
            SectionId = 2,
        };

        store.Save(settings);

        Assert.True(store.Exists);
        Assert.Equal(settings, store.Load());
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Save_works_when_the_user_may_change_station_json_but_not_delete_or_replace_it()
    {
        // As on a gym PC: the elevated setup wrote station.json; the signed-in user may write it but not delete it, and
        // the folder (%ProgramData%\TitanFit) does not let him delete its files either.
        var store = new StationSettingsStore(FilePath);
        store.Save(new StationSettings { ServerUrl = "http://localhost:5080", CameraName = "USB Camera", Language = AppLanguage.Arabic });
        var me = WindowsIdentity.GetCurrent().User!;
        var file = new FileInfo(FilePath);
        var folder = file.Directory!;
        var denyDelete = new FileSystemAccessRule(me, FileSystemRights.Delete, AccessControlType.Deny);
        var denyDeleteFiles = new FileSystemAccessRule(me, FileSystemRights.DeleteSubdirectoriesAndFiles, AccessControlType.Deny);
        ChangeAcl(file, s => s.AddAccessRule(denyDelete));
        ChangeAcl(folder, s => s.AddAccessRule(denyDeleteFiles));
        try
        {
            // This PC refuses what the apps did up to v0.5.0: a temporary file moved over station.json.
            File.WriteAllText(FilePath + ".tmp", "{}");
            Assert.Throws<UnauthorizedAccessException>(() => File.Move(FilePath + ".tmp", FilePath, overwrite: true));
            File.Delete(FilePath + ".tmp");

            var saved = store.Load() with { ServerUrl = "http://192.168.2.101:5080", StationName = "Reception 2" };
            store.Save(saved);

            Assert.Equal(saved, store.Load());
            Assert.False(File.Exists(FilePath + ".tmp"));
            var rules = new FileInfo(FilePath).GetAccessControl().GetAccessRules(true, false, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>();
            Assert.Contains(rules, r => r.AccessControlType == AccessControlType.Deny && r.IdentityReference.Equals(me)
                && r.FileSystemRights.HasFlag(FileSystemRights.Delete));   // the same file: it keeps its permissions
        }
        finally
        {
            ChangeAcl(folder, s => s.RemoveAccessRule(denyDeleteFiles));
            ChangeAcl(new FileInfo(FilePath), s => s.RemoveAccessRule(denyDelete));
        }
    }

    [Fact]
    public void A_station_json_without_a_section_keeps_the_apps_own_one()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """{ "serverUrl": "http://localhost:5080", "stationName": "Bar 1" }""");
        var store = new StationSettingsStore(FilePath);
        Assert.Null(store.Load().SectionId);

        store.Save(store.Load() with { SectionId = 2 });

        Assert.Contains("\"sectionId\": 2", File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.Equal(2, store.Load().SectionId);
    }

    [Fact]
    public void The_bars_section_from_0_9_0_is_the_cafeteria_apps_and_never_the_receptions()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """{ "serverUrl": "http://localhost:5080", "sectionId": 2 }""");

        var settings = new StationSettingsStore(FilePath).Load();

        Assert.Equal(2, settings.SectionOf(GymApp.Cafeteria));
        Assert.Null(settings.SectionOf(GymApp.Reception));
        Assert.Null(settings.SectionOf(GymApp.Admin));
    }

    [Fact]
    public void Two_open_apps_do_not_overwrite_each_others_section()
    {
        new StationSettingsStore(FilePath).Save(new StationSettings { ServerUrl = "http://localhost:5080" });
        var reception = new StationSettingsStore(FilePath) { App = GymApp.Reception };
        var cafeteria = new StationSettingsStore(FilePath) { App = GymApp.Cafeteria };
        var admin = new StationSettingsStore(FilePath) { App = GymApp.Admin };
        var (atReception, atCafeteria, atAdmin) = (reception.Load(), cafeteria.Load(), admin.Load());

        cafeteria.Save(atCafeteria.WithSection(GymApp.Cafeteria, 2));
        reception.Save(atReception with { Language = AppLanguage.Arabic });
        Assert.Equal((2, null), Sections());

        reception.Save(atReception.WithSection(GymApp.Reception, 7));
        cafeteria.Save(atCafeteria.WithSection(GymApp.Cafeteria, 3));
        admin.Save(atAdmin);
        Assert.Equal((3, 7), Sections());

        cafeteria.Save(atCafeteria.WithSection(GymApp.Cafeteria, null));
        Assert.Equal((null, 7), Sections());

        (int?, int?) Sections() => (admin.Load().SectionId, admin.Load().ReceptionSectionId);
    }

    [Fact]
    public void Saving_over_a_longer_file_from_the_setup_keeps_the_other_settings_and_no_old_text()
    {
        // station.json as Windows PowerShell writes it (station-config.ps1, wide indentation), longer than the new one.
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """
            {
                "serverUrl":  "http://the-old-reception-server-name-at-the-front-desk-on-the-first-floor.local:5080",
                "stationName":  "Reception 2",
                "language":  "ar",
                "theme":  "light",
                "cameraName":  "USB Camera",
                "printerName":  "XP-80C",
                "lastUsername":  "sara"
            }
            """);
        var before = new FileInfo(FilePath).Length;
        var store = new StationSettingsStore(FilePath);

        store.Save(store.Load() with { ServerUrl = "http://192.168.2.101:5080" });

        Assert.Equal(
            new StationSettings
            {
                ServerUrl = "http://192.168.2.101:5080",
                StationName = "Reception 2",
                Language = AppLanguage.Arabic,
                Theme = AppTheme.Light,
                CameraName = "USB Camera",
                PrinterName = "XP-80C",
                LastUsername = "sara",
            },
            store.Load());
        var json = File.ReadAllText(FilePath);
        Assert.True(new FileInfo(FilePath).Length < before, "the new file is shorter");
        using var document = System.Text.Json.JsonDocument.Parse(json);   // nothing of the old file after the new JSON
        Assert.EndsWith("}", json, StringComparison.Ordinal);
        Assert.DoesNotContain("the-old-reception-server-name", json, StringComparison.Ordinal);
    }

    [Fact]
    public void The_file_is_plain_json_with_the_language_as_en_or_ar()
    {
        var store = new StationSettingsStore(FilePath);

        store.Save(new StationSettings { Language = AppLanguage.Arabic, StationName = "الاستقبال 1" });

        var json = File.ReadAllText(FilePath);
        Assert.Contains("\"serverUrl\": \"http://localhost:5080\"", json, StringComparison.Ordinal);
        Assert.Contains("\"language\": \"ar\"", json, StringComparison.Ordinal);
        Assert.Equal("الاستقبال 1", store.Load().StationName);
    }

    [Fact]
    public void A_file_written_by_the_installer_with_only_the_server_works()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """{ "serverUrl": "http://10.0.0.5:5080", "language": "fr" }""");

        var settings = new StationSettingsStore(FilePath).Load();

        Assert.Equal("http://10.0.0.5:5080", settings.ServerUrl);
        Assert.Equal(AppLanguage.English, settings.Language);
        Assert.Equal(AppTheme.Dark, settings.Theme);
        Assert.Null(settings.PrinterName);
    }

    [Fact]
    public void The_theme_is_saved_as_dark_or_light_and_read_back()
    {
        var store = new StationSettingsStore(FilePath);

        store.Save(new StationSettings { Theme = AppTheme.Light });
        var light = File.ReadAllText(FilePath);
        var loaded = store.Load();
        store.Save(loaded with { Theme = AppTheme.Dark });

        Assert.Contains("\"theme\": \"light\"", light, StringComparison.Ordinal);
        Assert.Equal(AppTheme.Light, loaded.Theme);
        Assert.Contains("\"theme\": \"dark\"", File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.Equal(AppTheme.Dark, store.Load().Theme);
    }

    [Theory]
    [InlineData("\"blue\"")]
    [InlineData("\"\"")]
    [InlineData("1")]
    [InlineData("null")]
    [InlineData("true")]
    public void An_unknown_theme_is_dark_and_keeps_the_other_settings(string value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{ \"serverUrl\": \"http://10.0.0.5:5080\", \"theme\": " + value + ", \"language\": \"ar\" }");

        var settings = new StationSettingsStore(FilePath).Load();

        Assert.Equal(AppTheme.Dark, settings.Theme);
        Assert.Equal("http://10.0.0.5:5080", settings.ServerUrl);
        Assert.Equal(AppLanguage.Arabic, settings.Language);
    }

    [Theory]
    [InlineData("\"light\"", AppTheme.Light)]
    [InlineData("\"LIGHT\"", AppTheme.Light)]
    [InlineData("\"dark\"", AppTheme.Dark)]
    [InlineData("\"deep-teal\"", AppTheme.Dark)]
    public void The_theme_is_read_in_any_case(string value, AppTheme expected)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{ \"theme\": " + value + " }");

        Assert.Equal(expected, new StationSettingsStore(FilePath).Load().Theme);
    }

    [Fact]
    public void A_broken_file_gives_the_defaults()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{ not json");

        var settings = new StationSettingsStore(FilePath).Load();

        Assert.Equal(new StationSettings(), settings);
    }

    [Theory]
    [InlineData("192.168.1.10", "http://192.168.1.10:5080")]
    [InlineData("admin-pc", "http://admin-pc:5080")]
    [InlineData("admin-pc:6000", "http://admin-pc:6000")]
    [InlineData("http://admin-pc:5080/", "http://admin-pc:5080")]
    [InlineData("  https://gym.local  ", "https://gym.local")]
    [InlineData("HTTP://Admin-PC:5080", "http://admin-pc:5080")]
    public void Server_addresses_are_cleaned_up(string input, string expected)
    {
        Assert.True(StationSettings.TryNormalizeServerUrl(input, out var url));
        Assert.Equal(expected, url);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ftp://admin-pc")]
    [InlineData("http://")]
    public void Bad_server_addresses_are_refused(string input)
    {
        Assert.False(StationSettings.TryNormalizeServerUrl(input, out _));
    }

    [Fact]
    public void The_server_uri_ends_with_a_slash_for_the_http_client()
    {
        var settings = new StationSettings { ServerUrl = "http://192.168.1.10:5080" };

        Assert.Equal("http://192.168.1.10:5080/", settings.ServerUri.ToString());
    }

    [Fact]
    public void A_page_saves_a_station_setting_through_the_window()
    {
        var context = NewContext(new StationSettings { StationName = "Cafeteria 2" });
        StationSettings? saved = null;
        context.StationSaver = change =>
        {
            saved = change(context.Station);
            return true;
        };

        Assert.True(context.SaveStation(s => s with { PrinterName = "EPSON TM-T20III" }));

        Assert.Equal("EPSON TM-T20III", saved?.PrinterName);
        Assert.Equal("Cafeteria 2", saved?.StationName);
    }

    [Fact]
    public void Without_a_window_a_station_change_stays_in_memory()
    {
        var context = NewContext(new StationSettings());

        Assert.True(context.SaveStation(s => s with { CameraName = "USB Camera" }));

        Assert.Equal("USB Camera", context.Station.CameraName);
    }

    private static void ChangeAcl(FileInfo file, Action<FileSecurity> change)
    {
        var security = file.GetAccessControl();
        change(security);
        file.SetAccessControl(security);
    }

    private static void ChangeAcl(DirectoryInfo folder, Action<DirectorySecurity> change)
    {
        var security = folder.GetAccessControl();
        change(security);
        folder.SetAccessControl(security);
    }

    private static PageContext NewContext(StationSettings station)
    {
        var api = new SampleGymApi();
        var app = new AppDefinition
        {
            App = GymApp.Cafeteria,
            AppName = new LocalText("Cafeteria", "الكافتيريا"),
            NavLabel = new LocalText("Menu", "القائمة"),
            DefaultStationName = "Cafeteria 1",
            Pages = [],
        };
        var staff = new StaffDto(4, "Ahmad", null, StaffType.Cashier, true, "ahmad", StaffRole.Cashier, true, DateTime.UtcNow, null);
        return new PageContext(app, api, api.Live, new UserSession(new LoginResponse("token", DateTime.UtcNow.AddHours(1), staff)), station, null!, isSample: true);
    }
}
