using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.Camera;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.Tests.Cafeteria;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Tests.Admin;

/// <summary>
/// v0.8 part 3: the printed staff card (ID-1 size, photo or initials, name, position, the QR never mirrored, both
/// languages), a staff photo chosen from a file (the member photo's limits, cut to a square), and the sample's staff photos.
/// </summary>
public sealed class StaffPhotoAndCardTests
{
    [Fact]
    public void The_card_is_an_ID_1_card_with_the_name_position_and_attendance_texts_in_both_languages()
    {
        var english = StaffCardLayout.For("  Maya   Khoury ", "Head trainer", hasPhoto: true, " TFS-ABC ", AppLanguage.English);
        var arabic = StaffCardLayout.For("خالد الأحمد", "مدير", hasPhoto: false, "TFS-ABC", AppLanguage.Arabic);

        Assert.Equal(323.5, english.Width, 1);
        Assert.Equal(204.1, english.Height, 1);
        Assert.False(english.RightToLeft);
        Assert.True(arabic.RightToLeft);
        Assert.Equal(("TITANFIT", "Staff attendance card", "Maya Khoury", "Head trainer", "TFS-ABC"), (english.Brand, english.Title, english.Name, english.Position, english.Code));
        Assert.Equal(("بطاقة دوام الموظف", "خالد الأحمد"), (arabic.Title, arabic.Name));
        Assert.Equal(StaffHrText.CardFooter.En, english.Footer);
        Assert.Equal(StaffHrText.CardFooter.Ar, arabic.Footer);
        Assert.Contains("attendance", english.Footer, StringComparison.OrdinalIgnoreCase);
        Assert.True(english.HasPhoto);
        Assert.False(arabic.HasPhoto);
        Assert.Equal("خ أ", arabic.Initials);
        Assert.InRange(StaffCardLayout.NameWidth, 100, 160);
    }

    [Theory]
    [InlineData("Maya Khoury", 16)]
    [InlineData("Mohammad Al-Hussein Ali", 14)]
    [InlineData("محمود عبد الرحمن الحسين الشامي", 12.5)]
    [InlineData("A very long name of a staff member that goes on and on", 11)]
    public void A_long_name_gets_a_smaller_font(string name, double size) => Assert.Equal(size, StaffCardLayout.NameSize(name));

    [Theory]
    [InlineData("Maya Khoury", "MK")]
    [InlineData("maya", "M")]
    [InlineData("سارة منصور", "س م")]
    [InlineData("محمود الحسين", "م ح")]
    [InlineData("   ", "?")]
    [InlineData(null, "?")]
    public void Without_a_photo_the_card_shows_the_initials(string? name, string initials) => Assert.Equal(initials, StaffCardLayout.InitialsOf(name));

    [Theory]
    [InlineData(AppLanguage.English)]
    [InlineData(AppLanguage.Arabic)]
    public void The_drawn_card_has_its_real_size_and_its_QR_reads_back_also_in_Arabic(AppLanguage language)
    {
        var code = StaffCardCode.Generate();
        string? read = null;
        Sta.Run(() =>
        {
            var layout = StaffCardLayout.For("سارة منصور", "موظفة استقبال", hasPhoto: true, code, language);
            var photo = Images.FromBytes(PlaceholderPhoto.Create(7, 240));
            var card = StaffCardVisual.Build(layout, photo, Images.FromBytes(StaffCardQr.CreatePng(code)), new FontFamily("Segoe UI"), new FontFamily("Segoe UI"));
            card.Measure(new Size(layout.Width, layout.Height));
            card.Arrange(new Rect(0, 0, layout.Width, layout.Height));
            card.UpdateLayout();
            Assert.Equal(layout.Width, card.ActualWidth, 1);
            Assert.Equal(layout.Height, card.ActualHeight, 1);

            var bitmap = new RenderTargetBitmap((int)(layout.Width * 3), (int)(layout.Height * 3), 288, 288, PixelFormats.Pbgra32);
            bitmap.Render(card);
            var gray = new FormatConvertedBitmap(bitmap, PixelFormats.Gray8, null, 0);
            var pixels = new byte[gray.PixelWidth * gray.PixelHeight];
            gray.CopyPixels(pixels, gray.PixelWidth, 0);
            read = new QrDecoder(tryHarder: true).DecodeGray(pixels, gray.PixelWidth, gray.PixelHeight);
        });

        Assert.Equal(code, read);
    }

    [Fact]
    public void A_photo_file_is_cut_to_a_480_pixel_square_JPEG()
    {
        var png = PlaceholderPhoto.Create(3, 600);
        byte[]? jpeg = null;
        (int Width, int Height) size = default;
        Sta.Run(() =>
        {
            jpeg = PhotoImage.ToSquareJpeg(png);
            using var stream = new MemoryStream(jpeg!);
            var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            size = (frame.PixelWidth, frame.PixelHeight);
        });

        Assert.NotNull(jpeg);
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF }, jpeg![..3]);
        Assert.Equal((PhotoImage.Side, PhotoImage.Side), size);
        Assert.Equal(PhotoFileProblem.None, PhotoImage.Check(png));
    }

    [Fact]
    public void A_photo_file_over_5_MB_or_not_a_JPEG_or_PNG_is_refused()
    {
        var tooLarge = new byte[PhotoImage.MaxFileBytes + 1];
        new byte[] { 0xFF, 0xD8, 0xFF }.CopyTo(tooLarge, 0);
        var bmp = new byte[2000];
        "BM"u8.ToArray().CopyTo(bmp, 0);

        Assert.Equal(PhotoFileProblem.TooLarge, PhotoImage.Check(tooLarge));
        Assert.Equal(PhotoFileProblem.NotPhoto, PhotoImage.Check(bmp));
        Assert.Equal(PhotoFileProblem.NotPhoto, PhotoImage.Check([]));
        Assert.Null(PhotoImage.ToSquareJpeg(tooLarge));
        Assert.Null(PhotoImage.ToSquareJpeg(bmp));

        // Looks like a JPEG but is not one: refused when decoded.
        byte[]? broken = [0xFF];
        Sta.Run(() => broken = PhotoImage.ToSquareJpeg([0xFF, 0xD8, 0xFF, 0x00, 0x01, 0x02]));
        Assert.Null(broken);
    }

    [Fact]
    public async Task The_sample_staff_have_photos_except_two_and_a_photo_can_be_changed_and_removed()
    {
        var sample = new SampleGymApi(new DateOnly(2026, 12, 10));
        var staff = await sample.GetStaffAsync();
        var deleted = await sample.GetDeletedStaffAsync();

        Assert.All(staff.Where(s => !SampleGymApi.StaffWithoutPhoto.Contains(s.Id)), s => Assert.True(s.HasPhoto, s.FullName));
        Assert.All(staff.Where(s => SampleGymApi.StaffWithoutPhoto.Contains(s.Id)), s => Assert.False(s.HasPhoto, s.FullName));
        Assert.All(deleted, s => Assert.True(s.HasPhoto, "a deleted staff member keeps his photo"));
        var employees = await sample.GetEmployeesAsync(includeInactive: false);
        Assert.All(employees.Where(e => e.HasAttendanceCard), e => Assert.True(e.Staff.HasPhoto, "the kiosk card shows every carded person's photo"));

        var person = staff.First(s => s.HasPhoto);
        var photo = await sample.GetStaffPhotoAsync(person.Id);
        Assert.NotNull(photo);
        Assert.Equal(photo, await sample.GetBytesAsync(person.PhotoUrl!));
        Assert.Equal(photo, await sample.GetKioskStaffPhotoAsync(person.Id));

        var jpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3 };
        var changed = await sample.UploadStaffPhotoAsync(person.Id, jpeg, "image/jpeg");
        Assert.NotEqual(person.PhotoUrl, changed.PhotoUrl);
        Assert.Equal(jpeg, await sample.GetStaffPhotoAsync(person.Id));
        var refused = await Assert.ThrowsAsync<Gym.Client.GymApiException>(() => sample.UploadStaffPhotoAsync(person.Id, [1, 2, 3], "image/png"));
        Assert.Equal("invalid_photo", refused.Code);

        var removed = await sample.DeleteStaffPhotoAsync(person.Id);
        Assert.False(removed.HasPhoto);
        Assert.Null(await sample.GetStaffPhotoAsync(person.Id));
        Assert.False((await sample.GetStaffMemberAsync(person.Id)).HasPhoto);
    }

    [Fact]
    public void The_photo_and_card_texts_are_in_both_languages()
    {
        foreach (var text in new[]
        {
            StaffHrText.AddPhoto, StaffHrText.ChangePhoto, StaffHrText.RemovePhoto, StaffHrText.SavePhoto, StaffHrText.PhotoSaved, StaffHrText.CardFooter,
            CameraText.ChooseFile, CameraText.TakeOrChooseFirst, CameraText.FileTooLarge, CameraText.FileNotPhoto,
        })
        {
            Assert.False(string.IsNullOrWhiteSpace(text.En));
            Assert.True(BidiText.HasRtl(text.Ar), text.En);
        }

        Assert.Empty(LocalTextAudit.FindProblems(typeof(CameraText).Assembly));
        Assert.Equal("This file is not a JPEG or PNG photo.", AdminErrors.Describe(new Gym.Client.GymApiException(System.Net.HttpStatusCode.BadRequest, "invalid_photo", "x"), AppLanguage.English));
    }
}
