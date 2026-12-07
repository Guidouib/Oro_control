using System.Globalization;
using OroControl.AccesoDatos.Contratos;
using OroControl.Comun.Cotizaciones;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Excepciones;

namespace OroControl.Negocio.Servicios;

public sealed class RelojSistema : IReloj
{
    public DateTime Ahora => DateTime.Now;
    public DateTime AhoraUtc => DateTime.UtcNow;
}

public sealed class ServicioConfiguracion(IFabricaUnidadDeTrabajo fabrica) : IServicioConfiguracion
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private ConfiguracionDto? _cache;

    /// <summary>Valores por defecto. El margen de 12 % es el que usa el documento en sus ejemplos (§13.8 pendiente).</summary>
    public static ConfiguracionDto PorDefecto => new(
        MargenObjetivo: 0.12m,
        TipoCambioPorDefecto: 3.75m,
        IntervaloSondeoMinutos: 5,
        UmbralPesoPorcentaje: 1m,
        AlertaCaidaSpotPorcentaje: 2m,
        AlertaDiasLote: 10,
        AlertaEquilibrioPorcentaje: 3m,
        ToleranciaSemaforoPuntos: 2m,
        CarpetaRespaldoNube: null,
        NombreUsuario: "Admin",
        FuentePrincipalUrl: FuentesPorDefecto.Principal.Url,
        FuentePrincipalRuta: FuentesPorDefecto.Principal.RutaPrecio,
        FuenteRespaldoUrl: FuentesPorDefecto.Respaldo.Url,
        FuenteRespaldoRuta: FuentesPorDefecto.Respaldo.RutaPrecio,
        FuenteRespaldoClave: null,
        FuenteRespaldoHabilitada: false,
        TipoCambioUrl: FuentesPorDefecto.TipoCambio.Url,
        TipoCambioRuta: FuentesPorDefecto.TipoCambio.RutaUsdPen,
        DescuentoPorcentaje: 8.5m);

    public async Task<ConfiguracionDto> ObtenerAsync()
    {
        if (_cache is not null) return _cache;
        await using var uow = fabrica.Crear();
        var p = (await uow.Parametros.ListarAsync()).ToDictionary(x => x.Clave, x => x.Valor);
        var d = PorDefecto;

        decimal Dec(string k, decimal def) => p.TryGetValue(k, out var v) && decimal.TryParse(v, NumberStyles.Number, Inv, out var r) ? r : def;
        int Ent(string k, int def) => p.TryGetValue(k, out var v) && int.TryParse(v, Inv, out var r) ? r : def;
        string Txt(string k, string def) => p.TryGetValue(k, out var v) ? v : def;
        string? TxtN(string k, string? def) => p.TryGetValue(k, out var v) ? (string.IsNullOrWhiteSpace(v) ? null : v) : def;
        bool Bool(string k, bool def) => p.TryGetValue(k, out var v) ? v == "1" : def;

        _cache = new ConfiguracionDto(
            Dec(nameof(d.MargenObjetivo), d.MargenObjetivo),
            Dec(nameof(d.TipoCambioPorDefecto), d.TipoCambioPorDefecto),
            Ent(nameof(d.IntervaloSondeoMinutos), d.IntervaloSondeoMinutos),
            Dec(nameof(d.UmbralPesoPorcentaje), d.UmbralPesoPorcentaje),
            Dec(nameof(d.AlertaCaidaSpotPorcentaje), d.AlertaCaidaSpotPorcentaje),
            Ent(nameof(d.AlertaDiasLote), d.AlertaDiasLote),
            Dec(nameof(d.AlertaEquilibrioPorcentaje), d.AlertaEquilibrioPorcentaje),
            Dec(nameof(d.ToleranciaSemaforoPuntos), d.ToleranciaSemaforoPuntos),
            TxtN(nameof(d.CarpetaRespaldoNube), d.CarpetaRespaldoNube),
            Txt(nameof(d.NombreUsuario), d.NombreUsuario),
            Txt(nameof(d.FuentePrincipalUrl), d.FuentePrincipalUrl),
            Txt(nameof(d.FuentePrincipalRuta), d.FuentePrincipalRuta),
            Txt(nameof(d.FuenteRespaldoUrl), d.FuenteRespaldoUrl),
            Txt(nameof(d.FuenteRespaldoRuta), d.FuenteRespaldoRuta),
            TxtN(nameof(d.FuenteRespaldoClave), d.FuenteRespaldoClave),
            Bool(nameof(d.FuenteRespaldoHabilitada), d.FuenteRespaldoHabilitada),
            Txt(nameof(d.TipoCambioUrl), d.TipoCambioUrl),
            Txt(nameof(d.TipoCambioRuta), d.TipoCambioRuta),
            Dec(nameof(d.DescuentoPorcentaje), d.DescuentoPorcentaje));
        return _cache;
    }

    public async Task GuardarAsync(ConfiguracionDto c)
    {
        if (c.MargenObjetivo is < 0 or >= 1)
            throw new ReglaNegocioException("VAL", "El margen objetivo debe estar entre 0 % y 99 %.");
        if (c.TipoCambioPorDefecto <= 0) throw new ReglaNegocioException("VAL", "El tipo de cambio debe ser mayor que cero.");
        if (c.IntervaloSondeoMinutos is < 1 or > 1440)
            throw new ReglaNegocioException("VAL", "El intervalo de sondeo debe estar entre 1 y 1440 minutos.");
        if (c.DescuentoPorcentaje is < 0 or >= 100)
            throw new ReglaNegocioException("VAL", "El porcentaje de descuento debe estar entre 0 % y 99 %.");

        var valores = new Dictionary<string, string?>
        {
            [nameof(c.MargenObjetivo)] = c.MargenObjetivo.ToString(Inv),
            [nameof(c.TipoCambioPorDefecto)] = c.TipoCambioPorDefecto.ToString(Inv),
            [nameof(c.IntervaloSondeoMinutos)] = c.IntervaloSondeoMinutos.ToString(Inv),
            [nameof(c.UmbralPesoPorcentaje)] = c.UmbralPesoPorcentaje.ToString(Inv),
            [nameof(c.AlertaCaidaSpotPorcentaje)] = c.AlertaCaidaSpotPorcentaje.ToString(Inv),
            [nameof(c.AlertaDiasLote)] = c.AlertaDiasLote.ToString(Inv),
            [nameof(c.AlertaEquilibrioPorcentaje)] = c.AlertaEquilibrioPorcentaje.ToString(Inv),
            [nameof(c.ToleranciaSemaforoPuntos)] = c.ToleranciaSemaforoPuntos.ToString(Inv),
            [nameof(c.CarpetaRespaldoNube)] = c.CarpetaRespaldoNube,
            [nameof(c.NombreUsuario)] = c.NombreUsuario,
            [nameof(c.FuentePrincipalUrl)] = c.FuentePrincipalUrl,
            [nameof(c.FuentePrincipalRuta)] = c.FuentePrincipalRuta,
            [nameof(c.FuenteRespaldoUrl)] = c.FuenteRespaldoUrl,
            [nameof(c.FuenteRespaldoRuta)] = c.FuenteRespaldoRuta,
            [nameof(c.FuenteRespaldoClave)] = c.FuenteRespaldoClave,
            [nameof(c.FuenteRespaldoHabilitada)] = c.FuenteRespaldoHabilitada ? "1" : "0",
            [nameof(c.TipoCambioUrl)] = c.TipoCambioUrl,
            [nameof(c.TipoCambioRuta)] = c.TipoCambioRuta,
            [nameof(c.DescuentoPorcentaje)] = c.DescuentoPorcentaje.ToString(Inv),
        };

        await using var uow = fabrica.Crear();
        var existentes = (await uow.Parametros.ListarAsync()).ToDictionary(x => x.Clave);
        foreach (var (clave, valor) in valores)
        {
            if (existentes.TryGetValue(clave, out var p)) p.Valor = valor ?? "";
            else await uow.Parametros.AgregarAsync(new Parametro { Clave = clave, Valor = valor ?? "" });
        }
        await uow.GuardarCambiosAsync();
        _cache = c;
    }
}

/// <summary>Construye las fuentes de cotización a partir de la configuración vigente.</summary>
public interface IFuentesCotizacion
{
    Task<IReadOnlyList<IProveedorCotizacion>> ProveedoresAsync();
    Task<IProveedorTipoCambio?> TipoCambioAsync();
}

public sealed class FuentesCotizacionConfiguradas(IHttpClientFactory http, IServicioConfiguracion config) : IFuentesCotizacion
{
    public async Task<IReadOnlyList<IProveedorCotizacion>> ProveedoresAsync()
    {
        var c = await config.ObtenerAsync();
        var lista = new List<IProveedorCotizacion>
        {
            new ProveedorHttpJson(http.CreateClient("cotizacion"),
                FuentesPorDefecto.Principal with { Url = c.FuentePrincipalUrl, RutaPrecio = c.FuentePrincipalRuta }),
        };
        if (c.FuenteRespaldoHabilitada)
            lista.Add(new ProveedorHttpJson(http.CreateClient("cotizacion"),
                FuentesPorDefecto.Respaldo with
                {
                    Url = c.FuenteRespaldoUrl, RutaPrecio = c.FuenteRespaldoRuta,
                    Clave = c.FuenteRespaldoClave, Habilitada = true,
                }));
        return lista.OrderBy(p => p.Prioridad).ToList();
    }

    public async Task<IProveedorTipoCambio?> TipoCambioAsync()
    {
        var c = await config.ObtenerAsync();
        return string.IsNullOrWhiteSpace(c.TipoCambioUrl) ? null
            : new ProveedorTipoCambio(http.CreateClient("cotizacion"),
                FuentesPorDefecto.TipoCambio with { Url = c.TipoCambioUrl, RutaUsdPen = c.TipoCambioRuta });
    }
}
