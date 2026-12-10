using System.Globalization;
using System.Net;
using Gym.Contracts;

namespace Gym.Client.Sample;

/// <summary>
/// v0.8 in the sample: staff photos (placeholder pictures, no real faces), so the Admin staff list, the staff card and the
/// attendance kiosk card show them in the screenshots. Two staff members without an attendance card have none (the
/// initials show instead); the deleted staff member keeps his. Uploads and removals behave like the server's (JPEG or PNG up to 5 MB).
/// </summary>
public sealed partial class SampleGymApi
{
    /// <summary>The sample staff without a photo (Wael, inactive, and Rahaf; neither has an attendance card).</summary>
    public static readonly IReadOnlySet<int> StaffWithoutPhoto = new HashSet<int> { 9, 15 };

    private readonly Dictionary<int, (byte[] Bytes, int Version)> staffPhotos = [];

    public Task<StaffDto> UploadStaffPhotoAsync(int id, byte[] image, string contentType, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        var type = contentType?.Split(';')[0].Trim().ToLowerInvariant();
        if (type is not ("image/jpeg" or "image/jpg" or "image/png"))
        {
            throw new GymApiException(HttpStatusCode.BadRequest, "unsupported_photo_type", "Send the photo as image/jpeg or image/png.");
        }

        if (image.Length > 5 * 1024 * 1024)
        {
            throw new GymApiException(HttpStatusCode.BadRequest, "photo_too_large", "The photo can be at most 5 MB.");
        }

        var looksRight = type == "image/png" ? image is [0x89, 0x50, 0x4E, 0x47, ..] : image is [0xFF, 0xD8, 0xFF, ..];
        if (!looksRight)
        {
            throw new GymApiException(HttpStatusCode.BadRequest, "invalid_photo", "The file is not a JPEG or PNG image.");
        }

        return Task.FromResult(SetStaffPhoto(Staff(id), image));
    }

    public Task<StaffDto> DeleteStaffPhotoAsync(int id, CancellationToken ct = default)
    {
        var person = Staff(id);
        staffPhotos.Remove(id);
        return Task.FromResult(Replace(person, person with { PhotoUrl = null }));
    }

    public Task<byte[]?> GetStaffPhotoAsync(int id, CancellationToken ct = default)
    {
        Staff(id);
        return Task.FromResult(staffPhotos.TryGetValue(id, out var photo) ? photo.Bytes : null);
    }

    public Task<byte[]?> GetKioskStaffPhotoAsync(int id, CancellationToken ct = default) => GetStaffPhotoAsync(id, ct);

    /// <summary>Every sample staff member gets a placeholder photo, except <see cref="StaffWithoutPhoto"/>.</summary>
    private void SeedStaffPhotos()
    {
        foreach (var person in staff.Where(s => !StaffWithoutPhoto.Contains(s.Id)).ToList())
        {
            SetStaffPhoto(person, PlaceholderPhoto.Create(person.Id + 3, 240));
        }
    }

    private StaffDto SetStaffPhoto(StaffDto person, byte[] image)
    {
        var version = (staffPhotos.TryGetValue(person.Id, out var old) ? old.Version : 0) + 1;
        staffPhotos[person.Id] = (image, version);
        return Replace(person, person with { PhotoUrl = string.Create(CultureInfo.InvariantCulture, $"api/staff/{person.Id}/photo?v={version}") });
    }

    private StaffDto Replace(StaffDto old, StaffDto updated)
    {
        staff[staff.FindIndex(s => s.Id == old.Id)] = updated;
        if (current?.Id == old.Id)
        {
            current = updated;
        }

        return updated;
    }

    /// <summary>A staff photo URL of the sample (<c>api/staff/12/photo?v=1</c>), or null.</summary>
    private byte[]? StaffPhotoAt(string[] parts) =>
        parts is ["api", "staff", var idText, "photo"]
        && int.TryParse(idText, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
        && staffPhotos.TryGetValue(id, out var photo)
            ? photo.Bytes
            : null;
}
