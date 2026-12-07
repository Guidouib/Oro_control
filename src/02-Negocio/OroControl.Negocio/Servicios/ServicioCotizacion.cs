using OroControl.AccesoDatos.Contratos;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Calculo;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Excepciones;
using OroControl.Negocio.Validadores;

namespace OroControl.Negocio.Servicios;

/// <summary>
/// Cadena de respaldo §7.6: caché (5 min) → fuente principal → respaldo → último tick guardado → manual.
/// Nunca lanza por falta de red (D10).
/// </summary>
public sealed class ServicioCotizacion(IFabricaUnidadDeTrabajo fabrica, IReloj reloj, IFuentesCotizacion fuentes,
    IServicioConfiguracion config) : IServicioCotizacion
{
    public static readonly TimeSpan VigenciaCache = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan VigenciaTipoCambio = TimeSpan.FromHours(1);
    public static readonly TimeSpan UmbralEnLinea = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan UmbralDesactualizado = TimeSpan.FromHours(6);

    private readonly SemaphoreSlim _candado = new(1, 1);
    private CotizacionVigenteDto? _cache;
    private DateTime _cacheUtc;
    private decimal? _tc;
    private DateTime _tcUtc;

    public event EventHandler<CotizacionVigenteDto>? CotizacionActualizada;

    /// <summary>Tabla de §7.2. Un dato manual siempre es rojo: nunca se presenta como dato de mercado (C3, C5).</summary>
    public static EstadoFrescura Frescura(TimeSpan antiguedad, OrigenCotizacion origen)
    {
        if (origen == OrigenCotizacion.Manual) return EstadoFrescura.SinConexion;
        if (antiguedad < UmbralEnLinea) return EstadoFrescura.EnLinea;
        return antiguedad < UmbralDesactualizado ? EstadoFrescura.Desactualizado : EstadoFrescura.SinConexion;
    }

    public async Task<CotizacionVigenteDto> ObtenerVigenteAsync()
    {
        if (_cache is { Disponible: true } c && reloj.AhoraUtc - _cacheUtc < VigenciaCache)
            return ConFrescuraActual(c);
        return await RefrescarAsync();
    }

    public async Task<CotizacionVigenteDto> RefrescarAsync()
    {
        await _candado.WaitAsync();
        try
        {
            CotizacionVigenteDto resultado;
            foreach (var proveedor in await fuentes.ProveedoresAsync())
            {
                CotizacionDto? dato;
                try { dato = await proveedor.ObtenerActualAsync(); }
                catch { dato = null; }  // una fuente defectuosa no tumba la cadena
                if (dato is null) continue;

                var tc = await TipoCambioAsync();
                resultado = await GuardarTickAsync(dato.OnzaUsd, dato.Bid, dato.Ask, tc, dato.Fuente,
                    OrigenCotizacion.Api, dato.CierreAnterior);
                return Publicar(resultado);
            }

            resultado = await DesdeUltimoTickAsync();
            return Publicar(resultado, cachear: false);
        }
        finally { _candado.Release(); }
    }

    public async Task<CotizacionVigenteDto> RegistrarManualAsync(decimal onzaUsd, decimal tipoCambio)
    {
        Validar.Positivo(onzaUsd, "El precio de la onza");
        Validar.Positivo(tipoCambio, "El tipo de cambio");
        if (onzaUsd is < 100 or > 100_000)
            throw new ReglaNegocioException("VAL", "El precio de la onza parece fuera de rango (USD por onza troy).");
        await _candado.WaitAsync();
        try
        {
            _tc = tipoCambio; _tcUtc = reloj.AhoraUtc;
            var r = await GuardarTickAsync(onzaUsd, null, null, tipoCambio, "Manual", OrigenCotizacion.Manual, null);
            return Publicar(r);
        }
        finally { _candado.Release(); }
    }

    public async Task<CotizacionDiaria?> ObtenerDeFechaAsync(DateTime fecha)
    {
        await using var uow = fabrica.Crear();
        return await uow.Cotizaciones.DiariaAsync(DateOnly.FromDateTime(fecha));
    }

    // ───── internos ─────

    private CotizacionVigenteDto Publicar(CotizacionVigenteDto r, bool cachear = true)
    {
        if (cachear) { _cache = r; _cacheUtc = reloj.AhoraUtc; }
        CotizacionActualizada?.Invoke(this, r);
        return r;
    }

    private CotizacionVigenteDto ConFrescuraActual(CotizacionVigenteDto c)
        => c with { Frescura = Frescura(reloj.AhoraUtc - c.FechaHora.ToUniversalTime(), c.Origen) };

    private async Task<decimal> TipoCambioAsync()
    {
        if (_tc is { } tc && reloj.AhoraUtc - _tcUtc < VigenciaTipoCambio) return tc;
        var proveedor = await fuentes.TipoCambioAsync();
        decimal? nuevo = null;
        if (proveedor is not null)
        {
            try { nuevo = await proveedor.ObtenerUsdPenAsync(); } catch { nuevo = null; }
        }
        if (nuevo is not null) { _tc = nuevo; _tcUtc = reloj.AhoraUtc; return nuevo.Value; }

        await using var uow = fabrica.Crear();
        var ultimo = await uow.Cotizaciones.UltimoTickAsync();
        return ultimo?.TipoCambio ?? _tc ?? (await config.ObtenerAsync()).TipoCambioPorDefecto;
    }

    /// <summary>C8: el TC se guarda junto con la cotización, en la misma operación.</summary>
    private async Task<CotizacionVigenteDto> GuardarTickAsync(decimal onza, decimal? bid, decimal? ask, decimal tc,
        string fuente, OrigenCotizacion origen, decimal? cierreAnteriorFuente)
    {
        var ahoraUtc = reloj.AhoraUtc;
        var hoy = DateOnly.FromDateTime(reloj.Ahora);
        await using var uow = fabrica.Crear();
        await uow.Cotizaciones.AgregarTickAsync(new CotizacionTick
        {
            FechaHora = ahoraUtc, OnzaUsd = onza, Bid = bid, Ask = ask, TipoCambio = tc, Fuente = fuente, Origen = origen,
        });

        // CotizacionDiaria = cierre del día para cálculos contables (§7.8). Un dato manual no pisa uno de API.
        var diaria = await uow.Cotizaciones.DiariaAsync(hoy);
        if (diaria is null || origen == OrigenCotizacion.Api || diaria.Origen == OrigenCotizacion.Manual)
            await uow.Cotizaciones.GuardarDiariaAsync(new CotizacionDiaria { Fecha = hoy, OnzaUsd = onza, TipoCambio = tc, Origen = origen });
        await uow.GuardarCambiosAsync();

        var cierreAnterior = cierreAnteriorFuente ?? CierreReciente(await uow.Cotizaciones.DiariaAnteriorAsync(hoy), hoy);
        var variacion = cierreAnterior is > 0 ? Math.Round(onza - cierreAnterior.Value, 2) : 0;
        var variacionPct = cierreAnterior is > 0 ? CalculadoraOro.VariacionSpot(cierreAnterior.Value, onza) : 0;
        return new CotizacionVigenteDto(onza, bid, ask, variacion, variacionPct, tc, ahoraUtc, fuente,
            Frescura(TimeSpan.Zero, origen), origen, true);
    }

    /// <summary>
    /// "Variación del día" solo tiene sentido contra un cierre reciente. Si la app no se abrió en días,
    /// el último cierre guardado es viejo y la cifra engañaría: se omite (máx. 4 días, cubre fines de semana).
    /// </summary>
    internal static decimal? CierreReciente(CotizacionDiaria? anterior, DateOnly hoy)
        => anterior is { OnzaUsd: > 0 } && hoy.DayNumber - anterior.Fecha.DayNumber <= 4 ? anterior.OnzaUsd : null;

    private async Task<CotizacionVigenteDto> DesdeUltimoTickAsync()
    {
        await using var uow = fabrica.Crear();
        var tick = await uow.Cotizaciones.UltimoTickAsync();
        var cfg = await config.ObtenerAsync();
        if (tick is null) return CotizacionVigenteDto.NoDisponible(_tc ?? cfg.TipoCambioPorDefecto);

        var fecha = DateTime.SpecifyKind(tick.FechaHora, DateTimeKind.Utc);
        var dia = DateOnly.FromDateTime(fecha.ToLocalTime());
        var anterior = CierreReciente(await uow.Cotizaciones.DiariaAnteriorAsync(dia), dia);
        var variacion = anterior is > 0 ? Math.Round(tick.OnzaUsd - anterior.Value, 2) : 0;
        var variacionPct = anterior is > 0 ? CalculadoraOro.VariacionSpot(anterior.Value, tick.OnzaUsd) : 0;

        // §7.6 nivel 4: el último tick nunca se presenta como "en línea".
        var frescura = Frescura(reloj.AhoraUtc - fecha, tick.Origen);
        if (frescura == EstadoFrescura.EnLinea) frescura = EstadoFrescura.Desactualizado;
        return new CotizacionVigenteDto(tick.OnzaUsd, tick.Bid, tick.Ask, variacion, variacionPct,
            tick.TipoCambio ?? cfg.TipoCambioPorDefecto, fecha, $"{tick.Fuente} (guardado)", frescura,
            tick.Origen == OrigenCotizacion.Manual ? OrigenCotizacion.Manual : OrigenCotizacion.Cache, true);
    }
}
