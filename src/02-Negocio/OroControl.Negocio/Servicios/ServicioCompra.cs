using System.Globalization;
using OroControl.AccesoDatos.Contratos;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Calculo;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Excepciones;
using OroControl.Negocio.Validadores;

namespace OroControl.Negocio.Servicios;

public sealed class ServicioCompra(IFabricaUnidadDeTrabajo fabrica, IReloj reloj, IServicioConfiguracion config)
    : IServicioCompra
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-PE");

    public PreviaCompraDto Previsualizar(decimal pesoBruto, decimal ley, bool leyEnQuilates, decimal precioPorGramo,
        string moneda, decimal tipoCambio, decimal? montoPagado, decimal? onzaUsd, decimal margenObjetivo,
        decimal? promedio30d, decimal tolerancia)
    {
        var leyNorm = LeyNormalizada(ley, leyEnQuilates);
        var tc = tipoCambio > 0 ? tipoCambio : 1;
        var gf = CalculadoraOro.GramosFinos(Math.Max(0, pesoBruto), leyNorm);
        var monto = montoPagado ?? Math.Round(Math.Max(0, pesoBruto) * Math.Max(0, precioPorGramo), 2);
        var montoBase = CalculadoraOro.AMonedaBase(monto, moneda, tc);
        var cgf = CalculadoraOro.CostoPorGramoFino(montoBase, gf);

        decimal? spotLocal = null, pct = null, valor = null, maximo = null;
        if (onzaUsd is > 0)
        {
            spotLocal = CalculadoraOro.PrecioGramoFinoLocal(onzaUsd.Value, tc);
            if (gf > 0) pct = CalculadoraOro.PorcentajeDelSpot(cgf, tc, onzaUsd.Value);
            if (leyNorm > 0)
            {
                valor = CalculadoraOro.ValorSpotMaterial(pesoBruto, leyNorm, onzaUsd.Value, tc);
                maximo = CalculadoraOro.PrecioMaximoPorGramoBruto(leyNorm, onzaUsd.Value, tc, margenObjetivo);
            }
        }

        var (semaforo, mensaje) = onzaUsd is > 0 && pct is null
            ? (SemaforoCompra.SinDatos, "Completa peso, ley y precio para evaluar la compra contra el spot.")
            : Semaforo(pct, promedio30d, margenObjetivo, tolerancia);
        return new PreviaCompraDto(gf, monto, montoBase, cgf, spotLocal, pct, valor, maximo, promedio30d, semaforo, mensaje);
    }

    /// <summary>Ley escrita (fracción, porcentaje o quilates) como fracción; 0 si no es válida. Solo para la vista previa.</summary>
    private static decimal LeyNormalizada(decimal ley, bool leyEnQuilates)
    {
        if (leyEnQuilates) return ley is > 0 and <= 24 ? CalculadoraOro.LeyDesdeQuilates(ley) : 0;
        var l = CalculadoraOro.LeyDesdeEntrada(ley);
        return CalculadoraOro.LeyValida(l) ? l : 0;
    }

    public decimal? PrecioSugeridoPorGramo(decimal ley, bool leyEnQuilates, decimal? onzaUsd, decimal descuentoPorcentaje,
        string moneda, decimal tipoCambio)
    {
        var l = LeyNormalizada(ley, leyEnQuilates);
        if (l == 0 || onzaUsd is not > 0 || tipoCambio <= 0 || descuentoPorcentaje is < 0 or >= 100) return null;
        var dolar = moneda == Monedas.USD ? 1m : tipoCambio;
        return CalculadoraOro.PrecioGramoConDescuento(onzaUsd.Value, l, descuentoPorcentaje, dolar);
    }

    /// <summary>
    /// Semáforo (§7.3 + §11 del brief). Compara contra dos referencias verificables:
    /// el % límite que respeta el margen objetivo y tu propio promedio de los últimos 30 días.
    /// No dice nada sobre el precio futuro del oro (C7).
    /// </summary>
    public static (SemaforoCompra, string) Semaforo(decimal? pct, decimal? promedio, decimal margenObjetivo, decimal tolerancia)
    {
        if (pct is null) return (SemaforoCompra.SinDatos, "Sin cotización: el % del spot no se calcula (C2).");

        var limite = CalculadoraOro.PorcentajeLimite(margenObjetivo);
        var p = pct.Value;
        var refProm = promedio is { } pr ? $" · tu promedio 30 días: {pr.ToString("N1", Es)} %" : "";

        if (p > limite + tolerancia)
            return (SemaforoCompra.Rojo, $"Pagas {p.ToString("N1", Es)} % del spot: supera el límite de {limite.ToString("N1", Es)} % para tu margen{refProm}.");
        if (p > limite || (promedio is not null && p > promedio.Value + tolerancia))
            return (SemaforoCompra.Ambar, $"Pagas {p.ToString("N1", Es)} % del spot: cerca del límite o por encima de tu costumbre{refProm}.");
        return (SemaforoCompra.Verde, $"Pagas {p.ToString("N1", Es)} % del spot: dentro del límite de {limite.ToString("N1", Es)} %{refProm}.");
    }

    public async Task<ResultadoCompraDto> RegistrarAsync(NuevaCompraDto dto)
    {
        var ley = ValidadorCompra.Validar(dto);
        var ahora = reloj.Ahora;
        // El descuento no lo envía la pantalla: se toma de Configuración y se congela con la compra.
        var descuento = (await config.ObtenerAsync()).DescuentoPorcentaje;

        await using var uow = fabrica.Crear();
        return await uow.EjecutarEnTransaccionAsync(async () =>
        {
            if (await uow.Proveedores.ObtenerPorIdAsync(dto.ProveedorId) is null)
                throw new ReglaNegocioException("VAL", "El proveedor seleccionado no existe.");
            await ServicioCajaDiaria.ExigirAbiertaEnAsync(uow, "registrar compras");

            var (lote, creado) = await ServicioLote.ObtenerOAbrirEnAsync(uow, ahora);

            // R5: todo se calcula y congela ahora; jamás se recalcula con valores de hoy.
            var gf = CalculadoraOro.GramosFinos(dto.PesoBruto, ley);
            var monto = dto.MontoPagado ?? Math.Round(dto.PesoBruto * dto.PrecioPorGramo, 2);
            var montoBase = CalculadoraOro.AMonedaBase(monto, dto.Moneda, dto.TipoCambio);
            var compra = new Compra
            {
                Lote = lote, ProveedorId = dto.ProveedorId, Fecha = dto.Fecha,
                PesoBruto = dto.PesoBruto, Ley = ley, MetodoLey = dto.MetodoLey,
                PrecioPorGramo = dto.PrecioPorGramo, Moneda = dto.Moneda, TipoCambio = dto.TipoCambio,
                CotizacionOnzaUsd = dto.CotizacionOnzaUsd,   // C1/C2: congelada o nula
                DescuentoPorcentaje = descuento,
                MontoPagado = monto, MontoPagadoBase = montoBase, GramosFinos = gf,
                CostoPorGramoFino = CalculadoraOro.CostoPorGramoFino(montoBase, gf),
                Observacion = dto.Observacion,
            };
            await uow.Compras.AgregarAsync(compra);

            // R10: se advierte, no se bloquea.
            var saldo = await uow.Caja.UltimoSaldoAsync();
            string? advertencia = saldo < montoBase
                ? $"El saldo de caja (S/ {saldo.ToString("N2", Es)}) no alcanza para esta compra. Se registró igual."
                : null;

            await uow.GuardarCambiosAsync(); // para obtener el Id de la compra
            await ServicioCaja.RegistrarEnAsync(uow, ahora, TipoMovimientoCaja.Compra, -montoBase, compra.Id,
                $"Compra #{compra.Id} · {lote.Codigo}");

            decimal? pct = dto.CotizacionOnzaUsd is { } sp
                ? CalculadoraOro.PorcentajeDelSpot(compra.CostoPorGramoFino, dto.TipoCambio, sp) : null;
            return new ResultadoCompraDto(compra.Id, lote.Codigo, gf, compra.CostoPorGramoFino, montoBase, pct, creado, advertencia);
        });
    }

    /// <summary>R6: una compra no se edita; se anula (y se registra de nuevo si hace falta).</summary>
    public async Task AnularAsync(int compraId, string motivo)
    {
        Validar.Requerido(motivo, "El motivo de anulación");
        await using var uow = fabrica.Crear();
        await uow.EjecutarEnTransaccionAsync(async () =>
        {
            var compra = (await uow.Compras.ListarAsync(c => c.Id == compraId)).FirstOrDefault()
                         ?? throw new ReglaNegocioException("VAL", "La compra no existe.");
            if (compra.Anulada) throw new ReglaNegocioException("R6", "La compra ya está anulada.");
            var lote = await uow.Lotes.ObtenerPorIdAsync(compra.LoteId);
            if (lote!.Estado != EstadoLote.Abierto)
                throw new ReglaNegocioException("R6",
                    $"Solo se anulan compras de un lote abierto. El lote {lote.Codigo} está {Etiquetas.Estado(lote.Estado)}.");

            compra.Anulada = true;
            compra.FechaAnulacion = reloj.Ahora;
            compra.MotivoAnulacion = motivo.Trim();
            await ServicioCaja.RegistrarEnAsync(uow, reloj.Ahora, TipoMovimientoCaja.AnulacionCompra,
                compra.MontoPagadoBase, compra.Id, $"Anulación compra #{compra.Id}: {compra.MotivoAnulacion}");
        });
    }

    public async Task<EvaluacionPrecioDto> EvaluarPrecioAsync(decimal costoGf, decimal tc, decimal spot)
    {
        var c = await config.ObtenerAsync();
        var prom = await PromedioPorcentajeSpotAsync();
        decimal? pct = spot > 0 && tc > 0 ? CalculadoraOro.PorcentajeDelSpot(costoGf, tc, spot) : null;
        var (s, m) = Semaforo(pct, prom, c.MargenObjetivo, c.ToleranciaSemaforoPuntos);
        return new EvaluacionPrecioDto(pct, prom, s, m);
    }

    /// <summary>Promedio ponderado por gramos finos del % del spot pagado (compras vigentes con cotización).</summary>
    public async Task<decimal?> PromedioPorcentajeSpotAsync(int dias = 30)
    {
        await using var uow = fabrica.Crear();
        var compras = (await uow.Compras.ListarDesdeAsync(reloj.Ahora.AddDays(-dias)))
            .Where(c => !c.Anulada && c.CotizacionOnzaUsd is > 0 && c.GramosFinos > 0).ToList();
        var gf = compras.Sum(c => c.GramosFinos);
        if (gf == 0) return null;
        return Math.Round(compras.Sum(c =>
            CalculadoraOro.PorcentajeDelSpot(c.CostoPorGramoFino, c.TipoCambio, c.CotizacionOnzaUsd!.Value) * c.GramosFinos) / gf, 2);
    }

    public async Task<IReadOnlyList<CompraDto>> ListarPorLoteAsync(int loteId)
    {
        await using var uow = fabrica.Crear();
        var nombres = await ServicioUsuario.NombresAsync(uow);
        return (await uow.Compras.ListarPorLoteAsync(loteId)).Select(c => Mapeo.ADto(c, nombres)).ToList();
    }
}
