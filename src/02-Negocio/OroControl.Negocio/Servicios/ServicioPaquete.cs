using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using OroControl.AccesoDatos.Contratos;
using OroControl.Comun.Qr;
using OroControl.Comun.Seguridad;
using OroControl.Comun.Serializacion;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Entidades.Paquetes;
using OroControl.Negocio.Calculo;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Excepciones;

namespace OroControl.Negocio.Servicios;

/// <summary>
/// Firma, verificación y codificación de paquetes. Estático y sin estado: lo comparten la PC y el móvil,
/// así ambos producen exactamente el mismo hash.
/// </summary>
public static class CodecPaquetes
{
    /// <summary>
    /// Hash sobre el JSON sin el campo "h" (§6.5). Se normaliza con JsonNode para que el resultado no
    /// dependa de quién escribió el JSON, siempre que el orden de las claves se mantenga.
    /// </summary>
    public static string HashDe(string json)
    {
        var nodo = JsonNode.Parse(json)!.AsObject();
        nodo.Remove("h");
        return CalculadorHash.Calcular(nodo.ToJsonString());
    }

    public static string Firmar(PaqueteLoteSalida p) { p.Hash = null; p.Hash = HashDe(CompresorPaquete.AJson(p)); return CompresorPaquete.AJson(p); }
    public static string Firmar(PaqueteLiquidacion p) { p.Hash = null; p.Hash = HashDe(CompresorPaquete.AJson(p)); return CompresorPaquete.AJson(p); }

    public static IReadOnlyList<string> AFragmentos(string tipo, string codigoLote, string jsonFirmado)
        => FragmentadorQr.Fragmentar(tipo, codigoLote, CompresorPaquete.Comprimir(jsonFirmado));

    /// <summary>Descomprime, valida tipo, versión e integridad. Lanza ReglaNegocioException con un mensaje claro.</summary>
    public static T Leer<T>(string base64, string tipoEsperado)
    {
        string json;
        try { json = CompresorPaquete.Descomprimir(base64); }
        catch (FormatException e) { throw new ReglaNegocioException("QR", e.Message); }

        var (tipo, version) = CompresorPaquete.LeerCabecera(json);
        if (tipo != tipoEsperado)
            throw new ReglaNegocioException("QR", $"Se esperaba un paquete {tipoEsperado} y llegó {(tipo == "" ? "otro contenido" : tipo)}.");
        if (version > TiposPaquete.VersionActual)
            throw new ReglaNegocioException("QR",
                $"El paquete usa la versión de formato {version} y esta aplicación entiende hasta la {TiposPaquete.VersionActual}. Actualiza la aplicación.");

        var hashRecibido = JsonNode.Parse(json)?["h"]?.GetValue<string>();
        if (string.IsNullOrEmpty(hashRecibido) || !string.Equals(hashRecibido, HashDe(json), StringComparison.OrdinalIgnoreCase))
            throw new ReglaNegocioException("QR", "El paquete no pasó la verificación de integridad (hash). Vuelve a generarlo.");

        return CompresorPaquete.DesdeJson<T>(json);
    }

    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-PE");

    public static string TextoLegible(PaqueteLoteSalida p) => new StringBuilder()
        .AppendLine($"Código de lote:        {p.CodigoLote}")
        .AppendLine($"Costo total:           S/ {p.CostoTotal.ToString("N2", Es)}")
        .AppendLine($"Gramos finos estim.:   {p.GramosFinosEstimados.ToString("N4", Es)} g")
        .AppendLine($"Peso bruto:            {p.PesoBruto.ToString("N4", Es)} g")
        .AppendLine($"Costo / g fino:        S/ {p.CostoPorGramoFino.ToString("N4", Es)}")
        .AppendLine($"Spot de salida:        {(p.SpotOnzaUsd is { } s ? s.ToString("N2", Es) + " USD/oz" : "—")}")
        .AppendLine($"Tipo de cambio:        {p.TipoCambio.ToString("N4", Es)}")
        .Append($"Verificación:          {p.Hash}")
        .ToString();

    public static string TextoLegible(PaqueteLiquidacion p)
    {
        var sb = new StringBuilder().AppendLine($"Código de lote:   {p.CodigoLote}");
        if (p.Venta is { } v)
        {
            sb.AppendLine("— VENTA —")
              .AppendLine($"Fecha:            {v.Fecha:dd/MM/yyyy}")
              .AppendLine($"Comprador:        {v.CodigoComprador}")
              .AppendLine($"Peso entregado:   {v.PesoEntregado.ToString("N4", Es)} g")
              .AppendLine($"Ley real:         {v.LeyReal.ToString("0.0000", Es)}")
              .AppendLine($"Precio / g:       {v.PrecioPorGramoFino.ToString("N4", Es)} {v.Moneda}")
              .AppendLine($"Tipo de cambio:   {v.TipoCambio.ToString("N4", Es)}")
              .AppendLine($"Onza (US$):       {v.OnzaUsd?.ToString("N2", Es) ?? "—"}")
              .AppendLine($"Descuento:        {(v.DescuentoPorcentaje is { } d ? d.ToString("0.##", Es) + " %" : "—")}")
              .AppendLine($"Comprobante:      {v.Comprobante ?? "—"}");
        }
        sb.AppendLine($"— GASTOS ({p.Gastos.Count}) —");
        foreach (var g in p.Gastos)
            sb.AppendLine($"{Etiquetas.Categoria((CategoriaGasto)g.Categoria),-24} {g.Moneda ?? "PEN"} {g.Monto.ToString("N2", Es),10}  {g.Descripcion}");
        return sb.Append($"Verificación:     {p.Hash}").ToString();
    }
}

public sealed class ServicioPaquete(IFabricaUnidadDeTrabajo fabrica, IReloj reloj, IServicioConfiguracion config,
    IServicioCotizacion cotizacion, IServicioQr qr) : IServicioPaquete
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-PE");

    public async Task<SalidaViajeDto> GenerarSalidaAsync(int loteId)
    {
        var cfg = await config.ObtenerAsync();
        // La consulta de cotización va fuera de la transacción: puede tardar por red.
        var vigente = await cotizacion.ObtenerVigenteAsync();

        await using var uow = fabrica.Crear();
        var paquete = await uow.EjecutarEnTransaccionAsync(async () =>
        {
            var lote = await ServicioLote.ObtenerCompletoOFallarAsync(uow, loteId);
            if (lote.Estado is not (EstadoLote.Cerrado or EstadoLote.EnViaje))
                throw new ReglaNegocioException("ESTADO",
                    $"Solo se exporta un lote cerrado. {lote.Codigo} está {Etiquetas.Estado(lote.Estado)}.");

            // El spot y el TC se congelan en la primera exportación: regenerar el QR da el mismo paquete.
            if (lote.SpotSalidaUsd is null)
            {
                var diaria = lote.FechaCierre is { } fc ? await uow.Cotizaciones.DiariaAsync(DateOnly.FromDateTime(fc)) : null;
                var resumen = Mapeo.Resumen(lote, reloj.Ahora);
                lote.SpotSalidaUsd = diaria?.OnzaUsd ?? (vigente.Disponible ? vigente.OnzaUsd : resumen.SpotPromedioUsd);
                lote.TipoCambioSalida = diaria?.TipoCambio ?? (vigente.Disponible ? vigente.TipoCambio : cfg.TipoCambioPorDefecto);
            }
            if (lote.Estado == EstadoLote.Cerrado) ServicioLote.Transicionar(lote, EstadoLote.EnViaje, reloj.Ahora);

            var compras = lote.Vigentes().ToList();
            var costo = compras.Sum(c => c.MontoPagadoBase);
            var gfe = compras.Sum(c => c.GramosFinos);
            return new PaqueteLoteSalida
            {
                CodigoLote = lote.Codigo,
                Fecha = DateOnly.FromDateTime(lote.FechaCierre ?? reloj.Ahora),
                PesoBruto = compras.Sum(c => c.PesoBruto),
                GramosFinosEstimados = gfe,
                CostoTotal = costo,
                Moneda = Monedas.Base,
                TipoCambio = lote.TipoCambioSalida ?? cfg.TipoCambioPorDefecto,
                CostoPorGramoFino = CalculadoraOro.CostoPorGramoFino(costo, gfe),
                SpotOnzaUsd = lote.SpotSalidaUsd,
            };
        });

        var json = CodecPaquetes.Firmar(paquete);
        var fragmentos = CodecPaquetes.AFragmentos(TiposPaquete.LoteSalida, paquete.CodigoLote, json);
        return new SalidaViajeDto(paquete.CodigoLote, fragmentos, fragmentos.Select(f => qr.GenerarPng(f)).ToList(),
            paquete.PesoBruto, paquete.GramosFinosEstimados, paquete.CostoTotal, paquete.TipoCambio,
            paquete.CostoPorGramoFino, paquete.SpotOnzaUsd, paquete.Hash!, CodecPaquetes.TextoLegible(paquete));
    }

    public PaqueteLiquidacion LeerRetorno(string base64)
        => CodecPaquetes.Leer<PaqueteLiquidacion>(base64, TiposPaquete.Liquidacion);

    public async Task<IReadOnlyList<string>> RevisarRetornoAsync(PaqueteLiquidacion p)
    {
        var cfg = await config.ObtenerAsync();
        var adv = new List<string>();
        await using var uow = fabrica.Crear();
        var lote = await uow.Lotes.ObtenerPorCodigoAsync(p.CodigoLote);
        if (lote is null) { adv.Add($"No existe el lote {p.CodigoLote} en esta PC."); return adv; }
        if (p.Hash is not null && await uow.Paquetes.ExisteAsync(x => x.Hash == p.Hash))
            adv.Add("Este paquete ya fue importado: no se duplicará nada (R9).");
        if (lote.Estado == EstadoLote.Cerrado)
            adv.Add($"El lote {lote.Codigo} no figura como exportado; se marcará En viaje y luego Liquidado.");
        if (lote.Estado == EstadoLote.Abierto)
            adv.Add($"El lote {lote.Codigo} sigue abierto en la PC: ciérralo antes de importar.");
        if (lote.Estado == EstadoLote.Liquidado)
            adv.Add($"El lote {lote.Codigo} ya está liquidado.");
        if (p.Venta is null) adv.Add("El paquete no trae venta: se importarán solo los gastos y el lote no se liquidará.");

        if (p.Venta is { } v)
        {
            var completo = await uow.Lotes.ObtenerCompletoAsync(lote.Id);
            var pb = completo!.Vigentes().Sum(c => c.PesoBruto);
            if (pb > 0)
            {
                var dif = Math.Round((v.PesoEntregado - pb) / pb * 100m, 2);
                if (Math.Abs(dif) > cfg.UmbralPesoPorcentaje)
                    adv.Add($"Peso entregado {v.PesoEntregado.ToString("N2", Es)} g vs. comprado {pb.ToString("N2", Es)} g ({dif.ToString("+0.00;-0.00", Es)} %): supera el umbral de {cfg.UmbralPesoPorcentaje.ToString("N1", Es)} %.");
            }
        }
        foreach (var g in p.Gastos.Where(g => !Enum.IsDefined(typeof(CategoriaGasto), g.Categoria)))
            adv.Add($"Gasto con categoría desconocida ({g.Categoria}); se registrará como Otro.");
        return adv;
    }

    public Task<ResultadoImportacion> ImportarRetornoAsync(PaqueteLiquidacion paquete)
        => ImportarAsync(paquete, OrigenRegistro.Qr);

    public Task<ResultadoImportacion> ImportarRetornoManualAsync(LiquidacionManualDto dto)
    {
        var p = new PaqueteLiquidacion
        {
            CodigoLote = dto.CodigoLote.Trim().ToUpperInvariant(),
            Venta = new VentaPaquete
            {
                Fecha = DateOnly.FromDateTime(dto.FechaVenta), CodigoComprador = dto.CodigoComprador,
                PesoEntregado = dto.PesoEntregado, LeyReal = dto.LeyReal, PrecioPorGramoFino = dto.PrecioPorGramoFino,
                Moneda = dto.Moneda, TipoCambio = dto.TipoCambio, Comprobante = dto.Comprobante,
                OnzaUsd = dto.OnzaUsd, DescuentoPorcentaje = dto.DescuentoPorcentaje,
            },
            Gastos = dto.Gastos.Select(g => new GastoPaquete
            {
                Categoria = (int)g.Categoria, Monto = g.Monto, Descripcion = g.Descripcion,
                Moneda = g.Moneda, TipoCambio = g.TipoCambio,
            }).ToList(),
        };
        // El hash de lo tipeado también sirve para la idempotencia: tipear dos veces lo mismo no duplica.
        CodecPaquetes.Firmar(p);
        return ImportarAsync(p, OrigenRegistro.Manual);
    }

    private async Task<ResultadoImportacion> ImportarAsync(PaqueteLiquidacion p, OrigenRegistro origen)
    {
        var cfg = await config.ObtenerAsync();
        var ahora = reloj.Ahora;
        var hash = p.Hash ?? CodecPaquetes.HashDe(CompresorPaquete.AJson(p));

        await using var uow = fabrica.Crear();
        if (await uow.Paquetes.ExisteAsync(x => x.Hash == hash))                                   // R9
            return new ResultadoImportacion(false, true, "Este paquete ya fue importado. No se duplicó nada.", [], null);

        var advertencias = new List<string>();
        var liquidacion = await uow.EjecutarEnTransaccionAsync(async () =>
        {
            var lote = await uow.Lotes.ObtenerPorCodigoAsync(p.CodigoLote)
                       ?? throw new ReglaNegocioException("VAL", $"No existe el lote {p.CodigoLote}.");
            switch (lote.Estado)
            {
                case EstadoLote.Abierto:
                    throw new ReglaNegocioException("ESTADO", $"El lote {lote.Codigo} sigue abierto. Ciérralo antes de importar la liquidación.");
                case EstadoLote.Liquidado:
                    throw new ReglaNegocioException("ESTADO", $"El lote {lote.Codigo} ya está liquidado.");
                case EstadoLote.Cerrado:
                    // Degradación (§6.6): se salió de viaje sin exportar. No se bloquea.
                    ServicioLote.Transicionar(lote, EstadoLote.EnViaje, ahora);
                    advertencias.Add("El lote no se había exportado; se marcó En viaje automáticamente.");
                    break;
            }

            var fechaPorDefecto = p.Venta?.Fecha.ToDateTime(TimeOnly.MinValue) ?? ahora;
            foreach (var g in p.Gastos)
            {
                var cat = Enum.IsDefined(typeof(CategoriaGasto), g.Categoria) ? (CategoriaGasto)g.Categoria : CategoriaGasto.Otro;
                var moneda = g.Moneda ?? Monedas.PEN;
                var tc = g.TipoCambio ?? (moneda == Monedas.PEN ? 1m : p.Venta?.TipoCambio ?? cfg.TipoCambioPorDefecto);
                await ServicioGasto.RegistrarEnAsync(uow, new NuevoGastoDto(lote.Id,
                    g.Fecha?.ToDateTime(TimeOnly.MinValue) ?? fechaPorDefecto, cat, g.Descripcion, g.Monto, moneda, tc, origen),
                    ahora, lote.Codigo);
            }

            if (p.Venta is { } v)
            {
                await ServicioVenta.RegistrarEnAsync(uow, new NuevaVentaDto(lote.Id, v.CodigoComprador, null,
                    v.Fecha.ToDateTime(TimeOnly.MinValue), v.PesoEntregado, v.LeyReal, v.PrecioPorGramoFino,
                    v.Moneda, v.TipoCambio, v.Comprobante, origen, v.OnzaUsd, v.DescuentoPorcentaje), ahora);
            }

            await uow.Paquetes.AgregarAsync(new PaqueteImportado
            {
                Hash = hash, Tipo = TiposPaquete.Liquidacion, CodigoLote = lote.Codigo, FechaImportacion = ahora,
            });
            await uow.GuardarCambiosAsync();

            var completo = await uow.Lotes.ObtenerCompletoAsync(lote.Id);
            if (p.Venta is not null) ServicioLiquidacion.ConfirmarEn(completo!, ahora);
            return ServicioLiquidacion.Calcular(completo!, ahora, cfg.UmbralPesoPorcentaje);
        });

        advertencias.AddRange(liquidacion.Advertencias);
        var mensaje = p.Venta is null
            ? $"Se importaron {p.Gastos.Count} gastos del lote {p.CodigoLote}. Falta la venta para liquidar."
            : $"Lote {p.CodigoLote} liquidado. Utilidad: S/ {liquidacion.Utilidad.ToString("N2", Es)} ({liquidacion.MargenPorcentaje.ToString("N2", Es)} %).";
        return new ResultadoImportacion(true, false, mensaje, advertencias, liquidacion);
    }
}

public sealed class ServicioQr : IServicioQr
{
    public byte[] GenerarPng(string texto, int pixelesPorModulo = 10) => GeneradorQr.GenerarPng(texto, pixelesPorModulo);

    public string? Leer(byte[] pixeles, int ancho, int alto, bool bgra32)
        => LectorQr.Leer(pixeles, ancho, alto, bgra32 ? LectorQr.FormatoPixeles.Bgra32 : LectorQr.FormatoPixeles.Rgb24);
}
