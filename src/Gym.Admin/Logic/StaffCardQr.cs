using Gym.Domain;
using QRCoder;

namespace Gym.Admin.Logic;

/// <summary>
/// The staff attendance QR card (H1): it holds only the card code from the server (<see cref="StaffCardCode"/>,
/// "TFS-" + 24 characters), which the attendance kiosk reads back. Made with QRCoder like the member QR (error
/// correction Q: still readable from a worn print).
/// </summary>
public static class StaffCardQr
{
    private const QRCodeGenerator.ECCLevel Level = QRCodeGenerator.ECCLevel.Q;

    /// <summary>A black-on-white PNG with the quiet zone, <paramref name="pixelsPerModule"/> pixels per module.</summary>
    public static byte[] CreatePng(string code, int pixelsPerModule = 16)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        using var data = QRCodeGenerator.GenerateQrCode(code, Level);
        using var png = new PngByteQRCode(data);
        return png.GetGraphic(pixelsPerModule);
    }

    /// <summary>"TITANFIT-staff-12.png": the file name offered when saving the card image.</summary>
    public static string FileName(int staffId) => "TITANFIT-staff-" + staffId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".png";
}
