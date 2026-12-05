using System.Net;
using Gym.Client;
using Gym.Infrastructure.Storage;
using Gym.IntegrationTests.Api;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// H2 on real station databases (docs/PLAN.md "Dynamic staff, lists and network (H2)"): the permissions follow to the PCs
/// and are checked there offline, the server checks each pushed operation for the staff member who made it, an offline
/// login that lost its app is revoked, a member deleted and restored offline reaches the server (audited with the PC),
/// and the fingerprint templates are encrypted at rest on the server but plain on the station's encrypted copy.
/// </summary>
public sealed class H2AccessSyncTests(ApiFactory fx, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Permissions_follow_to_the_reception_pc_and_a_member_is_deleted_and_restored_offline()
    {
        var admin = await fx.AdminAsync();
        var (_, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        var member = await admin.NewMemberAsync(firstName: "Offline", lastName: "Delete" + Guid.NewGuid().ToString("N")[..4]);
        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception D");
        try
        {
            await station.LoginAsync(receptionist.Username!, ApiFactory.StaffPassword);
            Assert.False((await station.Api.GetMyAccessAsync()).Allows(PermissionNames.MembersDelete));
            var refused = await Assert.ThrowsAsync<GymApiException>(() => station.Api.DeleteMemberAsync(member.Id));
            Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (refused.StatusCode, refused.Code));

            // The manager allows him: the PC gets it with the sync and allows it offline.
            await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest([new(PermissionNames.MembersDelete, true)]));
            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.True((await station.Api.GetMyAccessAsync()).Allows(PermissionNames.MembersDelete));
            station.Offline = true;

            var deleted = await station.Api.DeleteMemberAsync(member.Id, "moved away");
            Assert.True(deleted.IsDeleted);
            Assert.DoesNotContain((await station.Api.SearchMembersAsync(member.LastName)).Items, m => m.Id == member.Id);
            Assert.Contains((await station.Api.SearchDeletedMembersAsync(member.LastName)).Items, m => m.Id == member.Id);
            var door = await station.Api.CheckInAsync(new CheckInRequest("Reception D", MemberNo: member.MemberNo));
            Assert.Equal((CheckInResult.MemberDeleted, false), (door.Result, door.Admitted));
            Assert.Equal(2, station.Api.Sync.PendingCount);

            station.Offline = false;
            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.Equal(0, station.Api.Sync.PendingCount);
            var server = await admin.GetMemberAsync(member.Id);
            Assert.Equal(("moved away", receptionist.Id), (server.Deleted!.Note, server.Deleted.ById));
            Assert.Contains(await admin.GetCheckInsAsync(fx.Today, fx.Today, member.Id), c => c.Result == CheckInResult.MemberDeleted);
            var audit = await admin.GetAuditLogAsync(entity: "member", entityId: member.Id.ToString());
            Assert.Equal(("member.delete", "Reception D", receptionist.FullName), (audit[0].Action, audit[0].Station, audit[0].StaffName));

            // Restored on the PC offline too.
            station.Offline = true;
            Assert.False((await station.Api.RestoreMemberAsync(member.Id)).IsDeleted);
            station.Offline = false;
            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.False((await admin.GetMemberAsync(member.Id)).IsDeleted);

            var rows = await Compare.AssertSameAsync(fx, station);
            output.WriteLine($"Reception PC equal to the server after the offline delete and restore: {rows} rows.");
        }
        finally
        {
            station.Offline = false;
            await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest([]));
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    [Fact]
    public async Task The_server_refuses_an_offline_operation_of_a_login_that_lost_the_permission_and_revokes_the_offline_login()
    {
        var admin = await fx.AdminAsync();
        var (_, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        var member = await admin.NewMemberAsync();
        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception E");
        try
        {
            await station.LoginAsync(receptionist.Username!, ApiFactory.StaffPassword);
            station.Offline = true;
            var local = await station.Api.CheckInAsync(new CheckInRequest("Reception E", MemberNo: member.MemberNo));
            Assert.True(local.Admitted);

            // Meanwhile the manager takes check-in away from him: the server refuses the scan the PC sends later.
            await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest([new(PermissionNames.CheckIn, false)]));
            station.Offline = false;
            await station.Api.Sync.SyncNowAsync();
            var attention = Assert.Single(station.Api.Sync.Attention);
            Assert.Equal((SyncOpKinds.CheckIn, "not_allowed"), (attention.Kind, attention.Code));

            // From now on the PC refuses it itself, also offline.
            station.Offline = true;
            var refused = await Assert.ThrowsAsync<GymApiException>(() => station.Api.CheckInAsync(new CheckInRequest("Reception E", MemberNo: member.MemberNo)));
            Assert.Equal("not_allowed", refused.Code);

            // He loses the Reception app: the server refuses this PC's sync with his login, so the session ends and his
            // offline login on this PC goes.
            station.Offline = false;
            await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest([new(PermissionNames.AppReception, false)]));
            var revoked = false;
            station.Api.SessionExpired += (_, _) => revoked = true;
            await station.Api.Sync.SyncNowAsync();
            Assert.True(revoked);
            station.Api.Logout();
            station.Offline = true;
            var offline = await Assert.ThrowsAsync<GymApiException>(() => station.Api.LoginAsync(receptionist.Username!, ApiFactory.StaffPassword));
            Assert.Equal("offline_login_unavailable", offline.Code);
        }
        finally
        {
            station.Offline = false;
            await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest([]));
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    [Fact]
    public async Task Fingerprint_templates_are_encrypted_on_the_server_and_plain_on_the_station()
    {
        var admin = await fx.AdminAsync();
        var (_, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        var trainer = await admin.CreateStaffAsync(new CreateStaffRequest("Finger " + Guid.NewGuid().ToString("N")[..6], StaffType.ClubTrainer));
        byte[] template = [0x46, 0x50, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06];
        var enrolled = await admin.EnrollStaffFingerprintAsync(trainer.Id, new EnrollFingerprintRequest(FingerPosition.RightThumb, "zkfinger10", template));

        byte[] stored;
        await using (var db = fx.CreateDbContext())
        {
            stored = (await db.Fingerprints.SingleAsync(f => f.Id == enrolled.Id)).Template;
        }

        Assert.True(FingerprintCipher.IsEncrypted(stored));
        Assert.Equal(template.Length + FingerprintCipher.Overhead, stored.Length);
        Assert.DoesNotContain(Convert.ToHexString(template), Convert.ToHexString(stored), StringComparison.Ordinal);
        Assert.Equal(template, (await admin.GetFingerprintTemplatesAsync(FingerprintOwner.Staff)).Single(t => t.Id == enrolled.Id).Template);
        Assert.Equal(template, (await fx.Anonymous().GetKioskFingerprintsAsync()).Single(t => t.Id == enrolled.Id).Template);

        // A finger image is never stored.
        var image = await Assert.ThrowsAsync<GymApiException>(() => admin.EnrollStaffFingerprintAsync(
            trainer.Id, new EnrollFingerprintRequest(FingerPosition.LeftThumb, "zkfinger10", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0])));
        Assert.Equal("fingerprint_image_refused", image.Code);

        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception F");
        try
        {
            await station.LoginAsync(receptionist.Username!, ApiFactory.StaffPassword);
            await using (var local = station.Api.Store.CreateContext())
            {
                Assert.Equal(template, (await local.Fingerprints.SingleAsync(f => f.Id == enrolled.Id)).Template);
            }

            Assert.Equal(template, (await station.Api.GetFingerprintTemplatesAsync(FingerprintOwner.Staff)).Single(t => t.Id == enrolled.Id).Template);
            await Compare.AssertSameAsync(fx, station);
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }

        // A template stored plain (enrolled before H2) is encrypted at the next start; one this key cannot read is left out.
        var cipher = fx.Services.GetRequiredService<FingerprintCipher>();
        var other = new FingerprintCipher(System.Security.Cryptography.RandomNumberGenerator.GetBytes(FingerprintCipher.KeyBytes));
        var meId = (await admin.GetMeAsync()).Id;
        long plainId;
        long foreignId;
        await using (var db = fx.CreateDbContext())
        {
            var plain = new Fingerprint
            {
                Owner = FingerprintOwner.Staff, StaffId = trainer.Id, Finger = FingerPosition.RightIndex, Format = "zkfinger10",
                Template = [9, 8, 7], EnrolledById = meId, EnrolledAt = DateTime.UtcNow,
            };
            var foreign = new Fingerprint
            {
                Owner = FingerprintOwner.Staff, StaffId = trainer.Id, Finger = FingerPosition.RightMiddle, Format = "zkfinger10",
                Template = other.Encrypt([1, 1, 1]), EnrolledById = plain.EnrolledById, EnrolledAt = DateTime.UtcNow,
            };
            db.Fingerprints.AddRange(plain, foreign);
            await db.SaveChangesAsync();
            (plainId, foreignId) = (plain.Id, foreign.Id);
        }

        await using (var db = fx.CreateDbContext())
        {
            await new DatabaseInitializer(db, cipher).InitializeAsync();
            var row = await db.Fingerprints.AsNoTracking().SingleAsync(f => f.Id == plainId);
            Assert.True(FingerprintCipher.IsEncrypted(row.Template));
            Assert.Equal(new byte[] { 9, 8, 7 }, cipher.Decrypt(row.Template));
        }

        var templates = await admin.GetFingerprintTemplatesAsync(FingerprintOwner.Staff);
        Assert.Equal(new byte[] { 9, 8, 7 }, templates.Single(t => t.Id == plainId).Template);
        Assert.DoesNotContain(templates, t => t.Id == foreignId);
    }
}
