using QRCoder;

namespace OroControl.Comun.Qr;

public static class GeneradorQr
{
    /// <summary>PNG en blanco y negro puro: el contraste máximo es lo que enfoca mejor una cámara.</summary>
    public static byte[] GenerarPng(string texto, int pixelesPorModulo = 10)
    {
        using var generador = new QRCodeGenerator();
        using var datos = generador.CreateQrCode(texto, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(datos).GetGraphic(pixelesPorModulo);
    }
}
