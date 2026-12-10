using ZXing;
using ZXing.Common;

namespace Gym.Camera;

/// <summary>Finds a QR code in a camera frame or an image (ZXing.Net). Not thread-safe: one per camera thread.</summary>
public sealed class QrDecoder
{
    private readonly BarcodeReaderGeneric reader;

    /// <param name="tryHarder">Slower and more thorough; for still images. Camera frames come many per second, so off there.</param>
    public QrDecoder(bool tryHarder = false)
    {
        reader = new BarcodeReaderGeneric
        {
            AutoRotate = false,
            Options = new DecodingOptions
            {
                PossibleFormats = [BarcodeFormat.QR_CODE],
                TryHarder = tryHarder,
            },
        };
    }

    /// <summary>The text of the QR code in 8-bit grey pixels (one byte per pixel, rows without padding), or null.</summary>
    public string? DecodeGray(byte[] pixels, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        return reader.Decode(pixels, width, height, RGBLuminanceSource.BitmapFormat.Gray8)?.Text;
    }
}
