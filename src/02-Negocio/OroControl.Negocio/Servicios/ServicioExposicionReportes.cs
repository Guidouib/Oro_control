using System.Globalization;
using OroControl.AccesoDatos.Contratos;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Calculo;
using OroControl.Negocio.Contratos;

namespace OroControl.Negocio.Servicios;

/// <summary>
/// §7.11: dónde estás parado HOY con el lote abierto. Ninguna alerta pronostica (C7).
/// </summary>
public sealed class ServicioExposicion(IFabricaUnidadDeTrabajo fabrica, IReloj reloj, IServicioCotizacion cotizacion,
    IServicioConfiguracion config) : IServicioExposicion
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-PE");

    public async Task<ExposicionDto?> EvaluarLoteAbiertoAsync(CotizacionVigenteDto? cot = null)
    {
        var cfg = await config.ObtenerAsync();
        Lote? lote;
        await using (var uow = fabrica.Crear())
        {
            var abierto = await uow.Lotes.ObtenerAbiertoAsync();
            if (abierto is null) return null;
            lote = await uow.Lotes.ObtenerCompletoAsync(abierto.Id);
        }
        cot ??= await cotizacion.ObtenerVigenteAsync();
        return Evaluar(lote!, cot, cfg, reloj.Ahora);
    }

    internal static ExposicionDto Evaluar(Lote lote, CotizacionVigenteDto cot, ConfiguracionDto cfg, DateTime ahora)
    {
        var r = Mapeo.Resumen(lote, ahora);
        var compras = lote.Vigentes().ToList();
        var alertas = new List<AlertaDto>();

        decimal? spotActual = cot.Disponible ? cot.OnzaUsd : null;
        decimal? variacion = r.SpotPromedioUsd is { } sp && spotActual is { } sa ? CalculadoraOro.VariacionSpot(sp, sa) : null;

        decimal? margenCompra = null, margenActual = null;
        if (r.CapitalInvertido > 0 && r.GramosFinos > 0)
        {
            var gfTc = compras.Sum(c => c.GramosFinos);
            var tcProm = gfTc > 0 ? compras.Sum(c => c.TipoCambio * c.GramosFinos) / gfTc : cot.TipoCambio;
            if (r.SpotPromedioUsd is { } spp)
                margenCompra = MargenTeorico(r.GramosFinos, spp, tcProm, r.CapitalInvertido);
            if (spotActual is { } spa)
                margenActual = MargenTeorico(r.GramosFinos, spa, cot.TipoCambio, r.CapitalInvertido);
        }

        if (!cot.Disponible)
            alertas.Add(new AlertaDto(NivelAlerta.Info, "Sin cotización",
                "No hay precio spot disponible. Ingrésalo a mano para evaluar la exposición."));
        if (variacion is { } v && v <= -cfg.AlertaCaidaSpotPorcentaje)
            alertas.Add(new AlertaDto(NivelAlerta.Riesgo, "Caída de exposición",
                $"El spot está {v.ToString("N2", Es)} % por debajo del promedio de compra del lote."));
        if (r.DiasAbierto > cfg.AlertaDiasLote)
            alertas.Add(new AlertaDto(NivelAlerta.Advertencia, "Lote añejo",
                $"El lote {lote.Codigo} lleva {r.DiasAbierto} días abierto (umbral: {cfg.AlertaDiasLote})."));
        if (margenActual is { } ma && ma < cfg.AlertaEquilibrioPorcentaje)
            alertas.Add(new AlertaDto(ma < 0 ? NivelAlerta.Riesgo : NivelAlerta.Advertencia, "Cerca del equilibrio",
                $"A precio spot de hoy, el margen teórico es {ma.ToString("N2", Es)} % (umbral: {cfg.AlertaEquilibrioPorcentaje.ToString("N1", Es)} %)."));

        return new ExposicionDto(lote.Codigo, r.DiasAbierto, r.SpotPromedioUsd, spotActual, variacion, margenCompra,
            margenActual, CalculadoraOro.PuntoEquilibrioPorGramoFino(r.CapitalInvertido, 0, r.GramosFinos), alertas);
    }

    /// <summary>(valor a spot − costo) / costo. Es teórico: el comprador real paga por debajo del spot.</summary>
    internal static decimal MargenTeorico(decimal gramosFinos, decimal onzaUsd, decimal tc, decimal costo)
    {
        var valor = Math.Round(gramosFinos * CalculadoraOro.PrecioGramoFinoLocal(onzaUsd, tc), 2);
        return CalculadoraOro.MargenPorcentaje(valor - costo, costo);
    }
}

public sealed class ServicioReportes(IFabricaUnidadDeTrabajo fabrica, IReloj reloj, IServicioCotizacion cotizacion,
    IServicioConfiguracion config) : IServicioReportes
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-PE");

    public async Task<PanelInicioDto> PanelInicioAsync()
    {
        var cfg = await config.ObtenerAsync();
        var cot = await cotizacion.ObtenerVigenteAsync();
        await using var uow = fabrica.Crear();
        var saldo = await uow.Caja.UltimoSaldoAsync();
        var lotes = await uow.Lotes.ListarCompletosAsync();
        var ahora = reloj.Ahora;

        var abierto = lotes.FirstOrDefault(l => l.Estado == EstadoLote.Abierto);
        ResumenLoteDto? resumen = abierto is null ? null : Mapeo.Resumen(abierto, ahora);
        decimal? utilidad = null, margen = null;
        ExposicionDto? exposicion = null;
        if (abierto is not null)
        {
            exposicion = ServicioExposicion.Evaluar(abierto, cot, cfg, ahora);
            if (cot.Disponible && resumen!.GramosFinos > 0)
            {
                // Utilidad estimada = valor a spot de hoy − capital. Es un techo teórico, no una predicción.
                var valor = Math.Round(resumen.GramosFinos * CalculadoraOro.PrecioGramoFinoLocal(cot.OnzaUsd, cot.TipoCambio), 2);
                utilidad = Math.Round(valor - resumen.CapitalInvertido, 2);
                margen = CalculadoraOro.MargenPorcentaje(utilidad.Value, resumen.CapitalInvertido);
            }
        }

        var evolucion = UtilidadPorMes(lotes.Where(l => l.Estado == EstadoLote.Liquidado), ahora, cfg)
            .TakeLast(12).ToList();
        var enCurso = lotes.Where(l => l.Estado is EstadoLote.Cerrado or EstadoLote.EnViaje)
            .Select(l => Mapeo.Resumen(l, ahora)).ToList();
        return new PanelInicioDto(saldo, resumen, utilidad, margen, exposicion, evolucion, enCurso);
    }

    public async Task<ReporteDto> GenerarAsync(DateTime? desde = null, DateTime? hasta = null)
    {
        var cfg = await config.ObtenerAsync();
        await using var uow = fabrica.Crear();
        var ahora = reloj.Ahora;
        var liquidados = (await uow.Lotes.ListarCompletosAsync(l => l.Estado == EstadoLote.Liquidado))
            .Where(l => (desde is null || l.FechaLiquidacion >= desde) && (hasta is null || l.FechaLiquidacion <= hasta))
            .OrderBy(l => l.FechaLiquidacion).ToList();

        var filas = liquidados.Select(l =>
        {
            var q = ServicioLiquidacion.Calcular(l, ahora, cfg.UmbralPesoPorcentaje);
            return new LoteCerradoDto(l.Id, l.Codigo, l.FechaApertura, l.FechaLiquidacion, q.CostoLote, q.IngresoBruto,
                q.Gastos, q.Utilidad, q.MargenPorcentaje, q.RoiAnualizado, q.DiasCiclo, q.DiferenciaLey);
        }).ToList();

        var margenEvol = filas.Select(f => new PuntoSerieDto(f.Codigo, f.FechaLiquidacion ?? f.FechaApertura, f.Margen)).ToList();
        var porMes = UtilidadPorMes(liquidados, ahora, cfg);

        var difPorCompra = DiferenciaLeyProrrateada(liquidados);
        var ranking = liquidados.SelectMany(l => l.Vigentes())
            .GroupBy(c => c.Proveedor?.Nombre ?? $"#{c.ProveedorId}")
            .Select(g => new RankingProveedorDto(g.Key, g.Count(), g.Sum(c => c.GramosFinos), g.Sum(c => c.MontoPagadoBase),
                CalculadoraOro.CostoPorGramoFino(g.Sum(c => c.MontoPagadoBase), g.Sum(c => c.GramosFinos)),
                Math.Round(g.Sum(c => difPorCompra.GetValueOrDefault(c.Id)), 4)))
            .OrderByDescending(x => x.GramosFinos).ToList();

        var costoTotal = filas.Sum(f => f.Costo);
        var utilidadTotal = filas.Sum(f => f.Utilidad);
        return new ReporteDto(filas, margenEvol, porMes, ranking, utilidadTotal,
            CalculadoraOro.MargenPorcentaje(utilidadTotal, costoTotal), filas.Sum(f => f.DiferenciaLey));
    }

    public async Task<byte[]> ExportarExcelAsync(DateTime? desde = null, DateTime? hasta = null)
        => ExportadorExcel.Generar(await GenerarAsync(desde, hasta), reloj.Ahora);

    private static IReadOnlyList<PuntoSerieDto> UtilidadPorMes(IEnumerable<Lote> liquidados, DateTime ahora, ConfiguracionDto cfg)
        => liquidados.Where(l => l.FechaLiquidacion is not null)
            .GroupBy(l => new DateTime(l.FechaLiquidacion!.Value.Year, l.FechaLiquidacion.Value.Month, 1))
            .OrderBy(g => g.Key)
            .Select(g => new PuntoSerieDto(g.Key.ToString("MMM yy", Es), g.Key,
                g.Sum(l => ServicioLiquidacion.Calcular(l, ahora, cfg.UmbralPesoPorcentaje).Utilidad)))
            .ToList();

    /// <summary>
    /// La ley real llega por lote (una venta), no por compra. Para atribuirla a cada proveedor se reparte la
    /// diferencia del lote en proporción a los gramos finos estimados de cada compra. Es una aproximación:
    /// solo es exacta si se ensaya cada compra por separado.
    /// </summary>
    internal static Dictionary<int, decimal> DiferenciaLeyProrrateada(IEnumerable<Lote> liquidados)
    {
        var resultado = new Dictionary<int, decimal>();
        foreach (var l in liquidados)
        {
            var compras = l.Vigentes().ToList();
            var gfe = compras.Sum(c => c.GramosFinos);
            if (gfe == 0 || l.Ventas.Count == 0) continue;
            var dif = l.Ventas.Sum(v => v.GramosFinosReales) - gfe;
            foreach (var c in compras) resultado[c.Id] = dif * c.GramosFinos / gfe;
        }
        return resultado;
    }
}

public sealed class ServicioProveedor(IFabricaUnidadDeTrabajo fabrica) : IServicioProveedor
{
    public async Task<IReadOnlyList<ProveedorDto>> ListarAsync()
    {
        await using var uow = fabrica.Crear();
        var proveedores = await uow.Proveedores.ListarAsync();
        var compras = (await uow.Compras.ListarTodasAsync()).Where(c => !c.Anulada).ToList();
        var liquidados = await uow.Lotes.ListarCompletosAsync(l => l.Estado == EstadoLote.Liquidado);
        var dif = ServicioReportes.DiferenciaLeyProrrateada(liquidados);
        var comprasLiquidadas = liquidados.SelectMany(l => l.Vigentes()).ToLookup(c => c.ProveedorId);

        return proveedores.OrderBy(p => p.Nombre).Select(p =>
        {
            var propias = compras.Where(c => c.ProveedorId == p.Id).ToList();
            var liq = comprasLiquidadas[p.Id].ToList();
            var difGf = Math.Round(liq.Sum(c => dif.GetValueOrDefault(c.Id)), 4);
            var gfLiq = liq.Sum(c => c.GramosFinos);
            return new ProveedorDto(p.Id, p.Nombre, p.Documento, p.Telefono, p.Zona, p.CodigoReinfo, p.Confiable,
                p.Observacion, propias.Count, propias.Sum(c => c.PesoBruto), propias.Sum(c => c.GramosFinos),
                propias.Sum(c => c.MontoPagadoBase), difGf, gfLiq > 0 ? Math.Round(difGf / gfLiq * 100m, 2) : null);
        }).ToList();
    }

    public async Task<ProveedorDto> GuardarAsync(GuardarProveedorDto dto)
    {
        Validadores.Validar.Requerido(dto.Nombre, "El nombre del proveedor");
        await using var uow = fabrica.Crear();
        Proveedor p;
        if (dto.Id == 0)
        {
            p = new Proveedor();
            await uow.Proveedores.AgregarAsync(p);
        }
        else p = await uow.Proveedores.ObtenerPorIdAsync(dto.Id)
                 ?? throw new Excepciones.ReglaNegocioException("VAL", "El proveedor no existe.");

        p.Nombre = dto.Nombre.Trim(); p.Documento = Limpio(dto.Documento); p.Telefono = Limpio(dto.Telefono);
        p.Zona = Limpio(dto.Zona); p.CodigoReinfo = Limpio(dto.CodigoReinfo); p.Confiable = dto.Confiable;
        p.Observacion = Limpio(dto.Observacion);
        await uow.GuardarCambiosAsync();
        return (await ListarAsync()).First(x => x.Id == p.Id);
    }

    public async Task<IReadOnlyList<CompraDto>> HistorialAsync(int proveedorId)
    {
        await using var uow = fabrica.Crear();
        return (await uow.Compras.ListarPorProveedorAsync(proveedorId)).Select(Mapeo.ADto).ToList();
    }

    private static string? Limpio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
