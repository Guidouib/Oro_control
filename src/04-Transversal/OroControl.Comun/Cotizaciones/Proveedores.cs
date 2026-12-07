using System.Globalization;
using System.Text.Json;
using OroControl.Entidades.Dtos;

namespace OroControl.Comun.Cotizaciones;

// Las interfaces de fuente viven en Comun y no en Negocio/Contratos (como sugiere §3): Comun es
// referenciado por Negocio, así que una implementación en Comun no podría implementar una interfaz de
// Negocio sin crear un ciclo de referencias.

public interface IProveedorCotizacion
{
    string Nombre { get; }
    /// <summary>1 = primera opción.</summary>
    int Prioridad { get; }
    Task<CotizacionDto?> ObtenerActualAsync(CancellationToken ct = default);
}

public interface IProveedorTipoCambio
{
    string Nombre { get; }
    /// <summary>Soles por dólar.</summary>
    Task<decimal?> ObtenerUsdPenAsync(CancellationToken ct = default);
}

/// <summary>
/// Configuración de una fuente HTTP que devuelve JSON. Las rutas usan puntos ("rates.PEN").
/// Permite cambiar de proveedor desde Configuración sin recompilar.
/// </summary>
public sealed record ConfigFuenteHttp(
    string Nombre, int Prioridad, string Url, string RutaPrecio,
    string? RutaBid = null, string? RutaAsk = null, string? RutaCierreAnterior = null,
    string? CabeceraClave = null, string? Clave = null, bool Habilitada = true);

internal static class LectorJson
{
    public static decimal? Decimal(JsonElement raiz, string? ruta)
    {
        if (string.IsNullOrWhiteSpace(ruta)) return null;
        var actual = raiz;
        foreach (var parte in ruta.Split('.'))
        {
            if (actual.ValueKind == JsonValueKind.Array && int.TryParse(parte, out var i))
            {
                if (i >= actual.GetArrayLength()) return null;
                actual = actual[i];
            }
            else if (actual.ValueKind != JsonValueKind.Object || !actual.TryGetProperty(parte, out actual))
                return null;
        }
        return actual.ValueKind switch
        {
            JsonValueKind.Number when actual.TryGetDecimal(out var d) => d,
            JsonValueKind.String when decimal.TryParse(actual.GetString(), NumberStyles.Number,
                CultureInfo.InvariantCulture, out var s) => s,
            _ => null,
        };
    }

    public static async Task<JsonDocument> ObtenerAsync(HttpClient http, string url, string? cabecera,
        string? clave, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrWhiteSpace(cabecera) && !string.IsNullOrWhiteSpace(clave))
            req.Headers.TryAddWithoutValidation(cabecera, clave);
        req.Headers.TryAddWithoutValidation("User-Agent", "OroControl/1.0");
        using var resp = await http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        await using var flujo = await resp.Content.ReadAsStreamAsync(ct);
        return await JsonDocument.ParseAsync(flujo, cancellationToken: ct);
    }
}

/// <summary>Fuente genérica de precio de la onza. Cubre gold-api.com, MetalCharts, Metals-API, etc.</summary>
public sealed class ProveedorHttpJson(HttpClient http, ConfigFuenteHttp config) : IProveedorCotizacion
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public string Nombre => config.Nombre;
    public int Prioridad => config.Prioridad;

    public async Task<CotizacionDto?> ObtenerActualAsync(CancellationToken ct = default)
    {
        if (!config.Habilitada || string.IsNullOrWhiteSpace(config.Url)) return null;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(Timeout);
        try
        {
            using var doc = await LectorJson.ObtenerAsync(http, config.Url, config.CabeceraClave, config.Clave, cts.Token);
            var raiz = doc.RootElement;
            var precio = LectorJson.Decimal(raiz, config.RutaPrecio);
            if (precio is null or <= 0) return null;
            return new CotizacionDto(precio.Value,
                LectorJson.Decimal(raiz, config.RutaBid),
                LectorJson.Decimal(raiz, config.RutaAsk),
                LectorJson.Decimal(raiz, config.RutaCierreAnterior),
                null, DateTime.UtcNow, config.Nombre);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException
                                     or OperationCanceledException)
        {
            return null; // La cadena de respaldo sigue con la siguiente fuente (§7.6).
        }
    }
}

public sealed record ConfigTipoCambioHttp(string Nombre, string Url, string RutaUsdPen);

/// <summary>
/// Tipo de cambio por HTTP. Por defecto open.er-api.com (diario). El documento pide SUNAT/SBS, que no
/// publican un JSON abierto estable: se deja la URL configurable para apuntar a la fuente oficial.
/// </summary>
public sealed class ProveedorTipoCambio(HttpClient http, ConfigTipoCambioHttp config) : IProveedorTipoCambio
{
    public string Nombre => config.Nombre;

    public async Task<decimal?> ObtenerUsdPenAsync(CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(config.Url)) return null;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(ProveedorHttpJson.Timeout);
        try
        {
            using var doc = await LectorJson.ObtenerAsync(http, config.Url, null, null, cts.Token);
            var tc = LectorJson.Decimal(doc.RootElement, config.RutaUsdPen);
            return tc is > 0 ? Math.Round(tc.Value, 4) : null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException
                                     or OperationCanceledException)
        {
            return null;
        }
    }
}

public static class FuentesPorDefecto
{
    public static ConfigFuenteHttp Principal => new(
        "gold-api.com", 1, "https://api.gold-api.com/price/XAU", "price");

    /// <summary>
    /// MetalCharts requiere API key (verificado: responde "API access requires an API key").
    /// La ruta del precio y la cabecera son provisionales: confirmarlas con su documentación al obtener la clave.
    /// </summary>
    public static ConfigFuenteHttp Respaldo => new(
        "MetalCharts", 2, "https://api.metalcharts.org/v1/prices", "data.gold.price",
        CabeceraClave: "X-API-Key", Habilitada: false);

    public static ConfigTipoCambioHttp TipoCambio => new(
        "open.er-api.com", "https://open.er-api.com/v6/latest/USD", "rates.PEN");
}
