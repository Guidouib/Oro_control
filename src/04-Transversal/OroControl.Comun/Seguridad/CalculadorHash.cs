using System.Security.Cryptography;
using System.Text;

namespace OroControl.Comun.Seguridad;

/// <summary>
/// SHA-256 truncado (§6.5). Se usan 16 caracteres hex (64 bits): el ejemplo del documento muestra 8,
/// pero 32 bits es poco para la idempotencia por hash de la tabla PaqueteImportado.
/// </summary>
public static class CalculadorHash
{
    public const int Longitud = 16;

    public static string Calcular(string texto)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(texto));
        return Convert.ToHexString(hash)[..Longitud].ToLowerInvariant();
    }
}
