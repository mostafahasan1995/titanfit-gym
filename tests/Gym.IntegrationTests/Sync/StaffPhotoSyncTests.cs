using Gym.Client;
using Gym.IntegrationTests.Api;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// v0.8 part 3 on a real Reception station: the staff photos come with the sync (also at the first sync), stay readable
/// offline for the attendance kiosk card, follow a new photo and a removed one, and a deleted staff member keeps his.
/// </summary>
public sealed class StaffPhotoSyncTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    private static readonly byte[] FirstJpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0xFF, 0xD9];
    private static readonly byte[] SecondJpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x07, 0xFF, 0xD9];

    [Fact]
    public async Task A_reception_pc_keeps_the_staff_photos_for_the_kiosk_also_offline()
    {
        var admin = await fx.AdminAsync();
        var (_, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        var cleaner = await admin.CreateStaffAsync(new CreateStaffRequest("Cleaner Photo", StaffType.Other));
        var trainer = await admin.CreateStaffAsync(new CreateStaffRequest("Trainer Photo", StaffType.ClubTrainer));
        await admin.UploadStaffPhotoAsync(cleaner.Id, FirstJpeg, "image/jpeg");
        var trainerPhoto = await admin.UploadStaffPhotoAsync(trainer.Id, SecondJpeg, "image/jpeg");

        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception Photo");
        try
        {
            // The first sync brings every staff photo.
            await station.LoginAsync(receptionist.Username!, ApiFactory.StaffPassword);
            station.Offline = true;
            Assert.Equal(FirstJpeg, await station.Api.GetStaffPhotoAsync(cleaner.Id));
            Assert.Equal(SecondJpeg, await station.Api.GetStaffPhotoAsync(trainer.Id));
            Assert.Equal(SecondJpeg, await station.Api.GetBytesAsync(trainerPhoto.PhotoUrl!));
            Assert.Null(await station.Api.GetStaffPhotoAsync(receptionist.Id));
            station.Offline = false;

            // A new photo, a removed one and a deleted staff member: the next sync follows.
            await admin.UploadStaffPhotoAsync(cleaner.Id, SecondJpeg, "image/jpeg");
            await admin.DeleteStaffPhotoAsync(trainer.Id);
            var leaver = await admin.CreateStaffAsync(new CreateStaffRequest("Leaver Photo", StaffType.Other));
            await admin.UploadStaffPhotoAsync(leaver.Id, FirstJpeg, "image/jpeg");
            await admin.DeleteStaffAsync(leaver.Id, "left");
            Assert.True(await station.Api.Sync.SyncNowAsync());

            station.Offline = true;
            Assert.Equal(SecondJpeg, await station.Api.GetStaffPhotoAsync(cleaner.Id));
            Assert.Null(await station.Api.GetStaffPhotoAsync(trainer.Id));
            Assert.Equal(FirstJpeg, await station.Api.GetStaffPhotoAsync(leaver.Id));
            var missing = await Assert.ThrowsAsync<GymApiException>(() => station.Api.GetBytesAsync(trainerPhoto.PhotoUrl!));
            Assert.Equal("photo_not_found", missing.Code);

            // The staff rows (with their photo file names) are the server's.
            station.Offline = false;
            var serverRows = await Compare.ServerAsync(fx, ModelScope.Reception);
            var stationRows = await Compare.StationAsync(station);
            Assert.Equal(serverRows.Single(t => t.Table == "staff").Rows, stationRows.Single(t => t.Table == "staff").Rows);
        }
        finally
        {
            station.Offline = false;
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }
}
