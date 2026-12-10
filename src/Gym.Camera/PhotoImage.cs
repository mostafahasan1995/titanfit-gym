using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gym.Camera;

/// <summary>Why a chosen photo file cannot be used.</summary>
public enum PhotoFileProblem
{
    None,

    /// <summary>Larger than <see cref="PhotoImage.MaxFileBytes"/> (the server's limit, like a member photo).</summary>
    TooLarge,

    /// <summary>Not a JPEG or PNG picture.</summary>
    NotPhoto,
}

/// <summary>
/// A photo chosen from a file (v0.8, the staff photo in the Admin app): JPEG or PNG up to 5 MB, the server's limits for a
/// member photo. It is made like a webcam photo: the centred square (<see cref="PhotoCrop"/>), 480 × 480, JPEG.
/// </summary>
public static class PhotoImage
{
    /// <summary>The largest file taken (the server refuses a bigger photo: <c>photo_too_large</c>).</summary>
    public const int MaxFileBytes = 5 * 1024 * 1024;

    /// <summary>The side of the saved photo, as from the webcam (<see cref="CameraFeed.CaptureSquareJpeg"/>).</summary>
    public const int Side = 480;

    /// <summary>JPEG (FF D8 FF) or PNG (89 50 4E 47 0D 0A 1A 0A) by its first bytes, like the server's check.</summary>
    public static bool LooksLikePhoto(ReadOnlySpan<byte> bytes) =>
        bytes is [0xFF, 0xD8, 0xFF, ..] || bytes is [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..];

    /// <summary>Checks a chosen file's bytes before they are decoded.</summary>
    public static PhotoFileProblem Check(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return file.Length > MaxFileBytes ? PhotoFileProblem.TooLarge
            : !LooksLikePhoto(file) ? PhotoFileProblem.NotPhoto
            : PhotoFileProblem.None;
    }

    /// <summary>
    /// The chosen file as the saved photo: its centred square scaled to <paramref name="side"/> pixels, JPEG (quality 90).
    /// Null when the file is too large, not a JPEG or PNG, or cannot be decoded.
    /// </summary>
    public static byte[]? ToSquareJpeg(byte[] file, int side = Side)
    {
        if (Check(file) != PhotoFileProblem.None)
        {
            return null;
        }

        try
        {
            BitmapSource source;
            using (var stream = new MemoryStream(file))
            {
                var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
                source = decoder.Frames[0];
            }

            // The JPEG has no transparency: the picture is taken as 24-bit colour.
            source = new FormatConvertedBitmap(source, PixelFormats.Bgr24, null, 0);
            var square = PhotoCrop.CenterSquare(source.PixelWidth, source.PixelHeight);
            var cropped = new CroppedBitmap(source, new Int32Rect(square.X, square.Y, square.Side, square.Side));
            var scale = (double)side / square.Side;
            var scaled = new TransformedBitmap(cropped, new ScaleTransform(scale, scale));
            var encoder = new JpegBitmapEncoder { QualityLevel = 90 };
            encoder.Frames.Add(BitmapFrame.Create(scaled));
            using var output = new MemoryStream();
            encoder.Save(output);
            return output.ToArray();
        }
        catch (Exception ex) when (ex is NotSupportedException or IOException or ArgumentException or InvalidOperationException or FileFormatException
            or System.Runtime.InteropServices.ExternalException or OverflowException)
        {
            return null;
        }
    }
}
