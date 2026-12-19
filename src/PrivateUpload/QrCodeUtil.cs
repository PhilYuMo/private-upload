using System.Drawing;
using QRCoder;

namespace PrivateUpload;

internal static class QrCodeUtil
{
    public static Bitmap Create(string text, int maxPixels = 210)
    {
        using var generator = new QRCodeGenerator();
        using QRCodeData data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        using var qr = new QRCode(data);
        int pixelsPerModule = 5;
        Bitmap bitmap = qr.GetGraphic(pixelsPerModule, Color.Black, Color.White, drawQuietZones: true);
        while (bitmap.Width > maxPixels && pixelsPerModule > 1)
        {
            bitmap.Dispose();
            pixelsPerModule--;
            bitmap = qr.GetGraphic(pixelsPerModule, Color.Black, Color.White, drawQuietZones: true);
        }
        return bitmap;
    }
}
