using System.Security.Cryptography;
using Gym.Contracts;
using Gym.Domain;
using Gym.Infrastructure.Services;
using Gym.Infrastructure.Storage;

namespace Gym.Tests.H2;

/// <summary>H2 rules without a database: the permission catalog, the effective permissions, the role that follows the Administrator position, the fingerprint cipher.</summary>
public sealed class AccessRulesTests
{
    [Fact]
    public void The_catalog_has_every_name_once_with_both_labels_and_covers_the_three_apps()
    {
        var names = PermissionCatalog.All.Select(p => p.Name).ToList();

        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
        Assert.All(PermissionCatalog.All, p => Assert.False(string.IsNullOrWhiteSpace(p.LabelEn) || string.IsNullOrWhiteSpace(p.LabelAr), p.Name));
        Assert.All(PermissionCatalog.All, p => Assert.True(p.Name.Length <= PositionPermission.NameMaxLength, p.Name));
        Assert.Equal(new[] { PermissionNames.AppReception, PermissionNames.AppCafeteria, PermissionNames.AppAdmin }, names.Take(3));
        Assert.Equal(Enum.GetValues<PermissionApp>().OrderBy(a => a), PermissionCatalog.All.Select(p => p.App).Distinct().OrderBy(a => a));
        Assert.All(PermissionNames.Reception.Concat(PermissionNames.ReceptionistDefaults).Concat(PermissionNames.CashierDefaults),
            n => Assert.True(PermissionNames.IsKnown(n), n));
        Assert.Contains(PermissionNames.FinancePayroll, names);
        Assert.False(PermissionNames.IsKnown("payroll"));
        Assert.False(PermissionNames.IsKnown(null));
    }

    [Fact]
    public void Effective_is_the_position_set_plus_the_grants_minus_the_denies_and_an_admin_has_everything()
    {
        var position = new[] { PermissionNames.AppReception, PermissionNames.CheckIn, PermissionNames.MembersRenew };
        var access = PermissionRules.Effective(StaffRole.Reception, position,
            [new(PermissionNames.MembersRenew, false), new(PermissionNames.FinanceProfit, true), new("not-a-permission", true)]);

        Assert.Equal(new[] { PermissionNames.AppReception, PermissionNames.CheckIn, PermissionNames.FinanceProfit }, access.Permissions);
        Assert.False(access.IsAdministrator);
        Assert.True(access.AllowsAny(PermissionNames.Backups, PermissionNames.CheckIn));
        Assert.False(access.AllowsAny(PermissionNames.Backups, PermissionNames.MembersRenew));
        Assert.True(access.CanOpen(PermissionApp.Reception));
        Assert.False(access.CanOpen(PermissionApp.Admin));

        var admin = PermissionRules.Effective(StaffRole.Admin, [], [new(PermissionNames.Backups, false)]);
        Assert.True(admin.IsAdministrator);
        Assert.Equal(PermissionCatalog.Names, admin.Permissions);
        Assert.True(admin.Allows("anything"));
        Assert.Empty(PermissionRules.Effective(null, [], []).Permissions);
    }

    [Fact]
    public void Every_station_operation_needs_a_permission_of_its_own_app()
    {
        string[] reception =
        [
            SyncOpKinds.CheckIn, SyncOpKinds.MemberCreate, SyncOpKinds.MemberUpdate, SyncOpKinds.MemberRenew, SyncOpKinds.MemberQr,
            SyncOpKinds.MemberPhoto, SyncOpKinds.TrainerLink, SyncOpKinds.TrainerUnlink, SyncOpKinds.TrainerService,
            SyncOpKinds.AttendancePunch, SyncOpKinds.MemberDelete, SyncOpKinds.MemberRestore,
        ];
        string[] cafeteria = [SyncOpKinds.SaleCreate, SyncOpKinds.StockIn, SyncOpKinds.StockAdjust, SyncOpKinds.ShiftOpen, SyncOpKinds.ShiftClose];

        Assert.All(reception, kind => Assert.Equal(PermissionApp.Reception, PermissionCatalog.ByName[PermissionService.ForOperation(kind)!].App));
        Assert.All(cafeteria, kind => Assert.Equal(PermissionApp.Cafeteria, PermissionCatalog.ByName[PermissionService.ForOperation(kind)!].App));
        Assert.Equal(PermissionNames.MembersDelete, PermissionService.ForOperation(SyncOpKinds.MemberRestore));
        Assert.Equal(PermissionNames.AppReception, PermissionService.ForScope(SyncScopeNames.Reception));
        Assert.Equal(PermissionNames.AppCafeteria, PermissionService.ForScope(SyncScopeNames.Cafeteria));
        Assert.Equal(PermissionNames.ReceptionistDefaults, PermissionService.DefaultsFor(PositionCodes.Receptionist));
        Assert.Empty(PermissionService.DefaultsFor(PositionCodes.Administrator));
    }

    [Fact]
    public void A_login_in_the_administrator_position_is_a_full_administrator_and_loses_it_when_he_leaves()
    {
        var staff = new StaffMember { Type = StaffType.Reception, Username = "rana", Role = StaffRole.Reception };
        var stamp = staff.SecurityStamp;

        staff.SyncRoleWithPosition(inAdministrator: true, wasInAdministrator: false);
        Assert.Equal(StaffRole.Admin, staff.Role);
        Assert.NotEqual(stamp, staff.SecurityStamp);

        staff.Type = StaffType.ClubTrainer;
        staff.SyncRoleWithPosition(inAdministrator: false, wasInAdministrator: true);
        Assert.Null(staff.Role);

        var noLogin = new StaffMember { Type = StaffType.Admin };
        noLogin.SyncRoleWithPosition(inAdministrator: true, wasInAdministrator: false);
        Assert.Null(noLogin.Role);
        Assert.True(new StaffMember { Username = "x", PasswordHash = "h" }.CanLogIn);
        Assert.False(new StaffMember { Username = "x", PasswordHash = "h", DeletedAt = DateTime.UtcNow }.CanLogIn);
    }

    [Fact]
    public void Fingerprint_templates_round_trip_and_a_changed_byte_or_another_key_is_refused()
    {
        var cipher = new FingerprintCipher(RandomNumberGenerator.GetBytes(FingerprintCipher.KeyBytes));
        byte[] template = [1, 2, 3, 4, 5];

        var stored = cipher.Encrypt(template);
        Assert.True(FingerprintCipher.IsEncrypted(stored));
        Assert.Equal("TFE1"u8.ToArray(), stored[..4]);
        Assert.Equal(template.Length + FingerprintCipher.Overhead, stored.Length);
        Assert.NotEqual(stored, cipher.Encrypt(template)); // a new nonce each time
        Assert.Equal(template, cipher.Decrypt(stored));

        var changed = (byte[])stored.Clone();
        changed[^1] ^= 0xFF;
        Assert.ThrowsAny<CryptographicException>(() => cipher.Decrypt(changed));
        Assert.Null(new FingerprintCipher(RandomNumberGenerator.GetBytes(32)).TryDecrypt(stored));

        // A plain template from before H2 is read as it is.
        Assert.False(FingerprintCipher.IsEncrypted(template));
        Assert.Equal(template, cipher.Decrypt(template));
    }

    [Fact]
    public void The_key_file_is_made_once_and_read_back()
    {
        var folder = Path.Combine(Path.GetTempPath(), "titanfit-keys-" + Guid.NewGuid().ToString("N"));
        try
        {
            var first = FingerprintCipher.Load(folder);
            var second = FingerprintCipher.Load(folder);
            Assert.Equal(new byte[] { 7, 7 }, second.Decrypt(first.Encrypt([7, 7])));
            var file = File.ReadAllBytes(Path.Combine(folder, FingerprintCipher.KeyFileName));
            Assert.NotEqual(FingerprintCipher.KeyBytes, OperatingSystem.IsWindows() ? file.Length : -1); // DPAPI-protected on Windows
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A }, true)]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00 }, true)]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }, true)]
    [InlineData(new byte[] { 0x49, 0x49, 0x2A, 0x00, 0x08 }, true)]
    [InlineData(new byte[] { 0x46, 0x50, 0x01, 0x02 }, false)]
    [InlineData(new byte[] { 0x42, 0x4D, 0x01, 0x02 }, false)]
    public void Finger_images_are_recognised(byte[] data, bool image) => Assert.Equal(image, FingerprintService.LooksLikeImage(data));
}
