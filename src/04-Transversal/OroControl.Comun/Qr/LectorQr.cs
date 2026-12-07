using ZXing;
using ZXing.Common;

namespace OroControl.Comun.Qr;

/// <summary>Decodifica un QR desde un búfer de píxeles (lo provee la webcam o una imagen).</summary>
public static class LectorQr
{
    public enum FormatoPixeles { Bgra32, Rgb24, Gris8 }

    public static string? Leer(byte[] pixeles, int ancho, int alto, FormatoPixeles formato)
    {
        LuminanceSource fuente = formato switch
        {
            FormatoPixeles.Bgra32 => new RGBLuminanceSource(pixeles, ancho, alto, RGBLuminanceSource.BitmapFormat.BGRA32),
            FormatoPixeles.Rgb24 => new RGBLuminanceSource(pixeles, ancho, alto, RGBLuminanceSource.BitmapFormat.RGB24),
            _ => new RGBLuminanceSource(pixeles, ancho, alto, RGBLuminanceSource.BitmapFormat.Gray8),
        };
        var lector = new BarcodeReaderGeneric
        {
            AutoRotate = true,
            Options = new DecodingOptions
            {
                TryHarder = true,
                PossibleFormats = [BarcodeFormat.QR_CODE],
                CharacterSet = "UTF-8",
            },
        };
        return lector.Decode(fuente)?.Text;
    }
}
