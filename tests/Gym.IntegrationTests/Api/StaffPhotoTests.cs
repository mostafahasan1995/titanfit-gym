using System.Net;
using Gym.Client;

namespace Gym.IntegrationTests.Api;

/// <summary>
/// v0.8 part 3 (owner decision 2) on the real API and PostgreSQL: a staff photo uploaded, read, changed and removed (the
/// old file goes), the member photo's limits, who may change and who may read it, a deleted staff member keeping his photo,
/// and the server PC kiosk's photo answering the server PC only.
/// </summary>
public sealed class StaffPhotoTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    private static readonly byte[] OtherJpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x02, 0xFF, 0xD9];

    private string PhotosFolder => Path.Combine(fx.DataPath, "photos");

    [Fact]
    public async Task A_staff_photo_is_uploaded_read_changed_and_removed()
    {
        var admin = await fx.AdminAsync();
        var person = await admin.CreateStaffAsync(new CreateStaffRequest("Photo Person", StaffType.Other));
        Assert.Null(person.PhotoUrl);
        Assert.Null(await admin.GetStaffPhotoAsync(person.Id));

        var withPhoto = await admin.UploadStaffPhotoAsync(person.Id, TestData.TinyJpeg, "image/jpeg");

        Assert.StartsWith($"api/staff/{person.Id}/photo?v=", withPhoto.PhotoUrl, StringComparison.Ordinal);
        Assert.Equal(TestData.TinyJpeg, await admin.GetStaffPhotoAsync(person.Id));
        Assert.Equal(TestData.TinyJpeg, await admin.GetBytesAsync(withPhoto.PhotoUrl!));
        Assert.Equal(withPhoto.PhotoUrl, (await admin.GetStaffMemberAsync(person.Id)).PhotoUrl);
        Assert.Equal(withPhoto.PhotoUrl, (await admin.GetStaffAsync()).Single(s => s.Id == person.Id).PhotoUrl);
        Assert.Equal(withPhoto.PhotoUrl, (await admin.GetEmployeesAsync()).Single(e => e.Staff.Id == person.Id).Staff.PhotoUrl);
        var file = Assert.Single(StaffFiles(person.Id));
        Assert.EndsWith(".jpg", file, StringComparison.Ordinal);

        // A new photo: a new URL, the old file deleted.
        var changed = await admin.UploadStaffPhotoAsync(person.Id, OtherJpeg, "image/jpeg");
        Assert.NotEqual(withPhoto.PhotoUrl, changed.PhotoUrl);
        Assert.Equal(OtherJpeg, await admin.GetStaffPhotoAsync(person.Id));
        Assert.False(File.Exists(file));
        Assert.Single(StaffFiles(person.Id));

        // Removed: no URL, no file, nothing to read; removing again changes nothing.
        var removed = await admin.DeleteStaffPhotoAsync(person.Id);
        Assert.Null(removed.PhotoUrl);
        Assert.Null(await admin.GetStaffPhotoAsync(person.Id));
        Assert.Empty(StaffFiles(person.Id));
        Assert.Null((await admin.DeleteStaffPhotoAsync(person.Id)).PhotoUrl);
    }

    [Fact]
    public async Task A_staff_photo_has_the_member_photo_limits()
    {
        var admin = await fx.AdminAsync();
        var person = await admin.CreateStaffAsync(new CreateStaffRequest("Limits Person", StaffType.Other));

        var notJpeg = await Assert.ThrowsAsync<GymApiException>(() => admin.UploadStaffPhotoAsync(person.Id, [1, 2, 3, 4], "image/jpeg"));
        var bmp = await Assert.ThrowsAsync<GymApiException>(() => admin.UploadStaffPhotoAsync(person.Id, [0x42, 0x4D, 0, 0], "image/bmp"));
        var big = new byte[(5 * 1024 * 1024) + 1];
        TestData.TinyJpeg.CopyTo(big, 0);
        var tooLarge = await Assert.ThrowsAsync<GymApiException>(() => admin.UploadStaffPhotoAsync(person.Id, big, "image/jpeg"));
        var unknown = await Assert.ThrowsAsync<GymApiException>(() => admin.UploadStaffPhotoAsync(999_999, TestData.TinyJpeg, "image/jpeg"));

        Assert.Equal("invalid_photo", notJpeg.Code);
        Assert.Equal("unsupported_photo_type", bmp.Code);
        Assert.Equal("photo_too_large", tooLarge.Code);
        Assert.Equal((HttpStatusCode.NotFound, "staff_not_found"), (unknown.StatusCode, unknown.Code));
        Assert.Null(await admin.GetStaffPhotoAsync(999_999));
        Assert.Empty(StaffFiles(person.Id));
    }

    [Fact]
    public async Task Only_the_staff_permission_changes_a_photo_and_the_reception_may_read_it()
    {
        var admin = await fx.AdminAsync();
        var person = await admin.CreateStaffAsync(new CreateStaffRequest("Permission Person", StaffType.Other));
        await admin.UploadStaffPhotoAsync(person.Id, TestData.TinyJpeg, "image/jpeg");
        var reception = await fx.ReceptionAsync();
        var cashier = await fx.CashierAsync();

        var upload = await Assert.ThrowsAsync<GymApiException>(() => reception.UploadStaffPhotoAsync(person.Id, OtherJpeg, "image/jpeg"));
        var remove = await Assert.ThrowsAsync<GymApiException>(() => reception.DeleteStaffPhotoAsync(person.Id));
        var cashierRead = await Assert.ThrowsAsync<GymApiException>(() => cashier.GetStaffPhotoAsync(person.Id));

        Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (upload.StatusCode, upload.Code));
        Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (remove.StatusCode, remove.Code));
        Assert.Equal(HttpStatusCode.Forbidden, cashierRead.StatusCode);
        Assert.Equal(TestData.TinyJpeg, await reception.GetStaffPhotoAsync(person.Id)); // the Reception PC's sync and kiosk card
        Assert.Equal(TestData.TinyJpeg, await admin.GetStaffPhotoAsync(person.Id));

        // The server PC kiosk's photo: without a login from the server PC itself, refused from another PC.
        Assert.Equal(TestData.TinyJpeg, await fx.Anonymous().GetKioskStaffPhotoAsync(person.Id));
        var http = fx.CreateClient();
        http.DefaultRequestHeaders.Add(TestClientAddress.Header, "192.168.1.20");
        var kiosk = await Assert.ThrowsAsync<GymApiException>(() => new GymApiClient(http).GetKioskStaffPhotoAsync(person.Id));
        Assert.Equal((HttpStatusCode.Forbidden, "local_only"), (kiosk.StatusCode, kiosk.Code));
    }

    [Fact]
    public async Task A_deleted_staff_member_keeps_his_photo()
    {
        var admin = await fx.AdminAsync();
        var person = await admin.CreateStaffAsync(new CreateStaffRequest("Deleted Person", StaffType.Other));
        var withPhoto = await admin.UploadStaffPhotoAsync(person.Id, TestData.TinyJpeg, "image/jpeg");

        var deleted = await admin.DeleteStaffAsync(person.Id, "left");

        Assert.True(deleted.IsDeleted);
        Assert.Equal(withPhoto.PhotoUrl, deleted.PhotoUrl);
        Assert.Equal(withPhoto.PhotoUrl, (await admin.GetDeletedStaffAsync()).Single(s => s.Id == person.Id).PhotoUrl);
        Assert.Equal(TestData.TinyJpeg, await admin.GetStaffPhotoAsync(person.Id));
        Assert.Single(StaffFiles(person.Id));

        var restored = await admin.RestoreStaffAsync(person.Id);
        Assert.Equal(withPhoto.PhotoUrl, restored.PhotoUrl);
    }

    private string[] StaffFiles(int staffId) =>
        Directory.Exists(PhotosFolder) ? Directory.GetFiles(PhotosFolder, $"staff-{staffId}-*") : [];
}
