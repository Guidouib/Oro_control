using System.IO;
using System.Text.Json;

namespace OroControl.Escritorio.Infraestructura;

/// <summary>
/// Decide a qué base se conecta la app al iniciar, en este orden:
/// <list type="number">
/// <item><c>--demo</c>: SQLite aparte en %TEMP%\OroControl-demo, con datos simulados. Nunca toca la base real.</item>
/// <item><c>OROCONTROL_DB=&lt;ruta&gt;</c>: un archivo SQLite (pruebas).</item>
/// <item><c>OROCONTROL_CONEXION=&lt;cadena&gt;</c>: SQL Server con esa cadena.</item>
/// <item><c>appsettings.json</c> junto al ejecutable → <c>ConnectionStrings:OroControl</c>: SQL Server (lo normal).</item>
/// <item>Nada de lo anterior: SQLite en %LOCALAPPDATA%\OroControl\orocontrol.db (comportamiento anterior).</item>
/// </list>
/// </summary>
public sealed record ConfiguracionArranque(string? CadenaSqlServer, string? RutaSqlite, bool Demo)
{
    public const string Archivo = "appsettings.json";

    public static ConfiguracionArranque Resolver(string[] args)
    {
        if (args.Contains("--demo"))
            return new(null, Path.Combine(Path.GetTempPath(), "OroControl-demo", "orocontrol-demo.db"), true);

        if (Environment.GetEnvironmentVariable("OROCONTROL_DB") is { Length: > 0 } ruta)
            return new(null, ruta, false);

        if (Environment.GetEnvironmentVariable("OROCONTROL_CONEXION") is { Length: > 0 } cadena)
            return new(cadena, null, false);

        return new(LeerCadena(Path.Combine(AppContext.BaseDirectory, Archivo)), null, false);
    }

    private static string? LeerCadena(string ruta)
    {
        if (!File.Exists(ruta)) return null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(ruta),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return doc.RootElement.TryGetProperty("ConnectionStrings", out var cs)
                   && cs.TryGetProperty("OroControl", out var v) && v.GetString() is { Length: > 0 } s ? s : null;
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"El archivo {ruta} no es un JSON válido: {ex.Message}", ex);
        }
    }
}
