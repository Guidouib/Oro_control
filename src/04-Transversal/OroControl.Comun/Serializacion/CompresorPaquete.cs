using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OroControl.Comun.Serializacion;

/// <summary>Tubería §6.4: objeto → JSON compacto → GZip → Base64 (y vuelta).</summary>
public static class CompresorPaquete
{
    public static readonly JsonSerializerOptions Opciones = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    public static string AJson<T>(T objeto) => JsonSerializer.Serialize(objeto, Opciones);

    public static T DesdeJson<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Opciones)
        ?? throw new FormatException("El paquete está vacío.");

    public static string Comprimir(string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        using var salida = new MemoryStream();
        using (var gzip = new GZipStream(salida, CompressionLevel.SmallestSize, leaveOpen: true))
            gzip.Write(bytes);
        return Convert.ToBase64String(salida.ToArray());
    }

    public static string Descomprimir(string base64)
    {
        byte[] bytes;
        try { bytes = Convert.FromBase64String(base64.Trim()); }
        catch (FormatException) { throw new FormatException("El contenido del QR no es Base64 válido."); }

        using var entrada = new MemoryStream(bytes);
        using var gzip = new GZipStream(entrada, CompressionMode.Decompress);
        using var lector = new StreamReader(gzip, Encoding.UTF8);
        try { return lector.ReadToEnd(); }
        catch (InvalidDataException) { throw new FormatException("El contenido del QR está dañado (GZip inválido)."); }
    }

    /// <summary>Lee solo los campos "t" y "v" para decidir cómo deserializar.</summary>
    public static (string Tipo, int Version) LeerCabecera(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;
        var tipo = raiz.TryGetProperty("t", out var t) ? t.GetString() ?? "" : "";
        var version = raiz.TryGetProperty("v", out var v) && v.TryGetInt32(out var n) ? n : 0;
        return (tipo, version);
    }
}
