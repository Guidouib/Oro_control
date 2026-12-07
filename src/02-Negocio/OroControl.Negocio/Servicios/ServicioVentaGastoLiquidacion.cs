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

public sealed class ServicioVenta(IFabricaUnidadDeTrabajo fabrica, IReloj reloj) : IServicioVenta
{
    internal static async Task<Venta> RegistrarEnAsync(IUnidadDeTrabajo uow, NuevaVentaDto dto, DateTime ahora)
    {
        Validar.Requerido(dto.CodigoComprador, "El comprador");
        Validar.Positivo(dto.PesoEntregado, "El peso entregado");
        Validar.Ley(dto.LeyReal);
        Validar.Positivo(dto.PrecioPorGramoFino, "El precio por gramo");
        Validar.Moneda(dto.Moneda, dto.TipoCambio);
        if (dto.OnzaUsd is <= 0) throw new ReglaNegocioException("VAL", "La onza debe ser mayor que cero.");
        if (dto.DescuentoPorcentaje is < 0 or >= 100) throw new ReglaNegocioException("VAL", "El descuento % debe estar entre 0 y 100.");

        var lote = await uow.Lotes.ObtenerPorIdAsync(dto.LoteId)
                   ?? throw new ReglaNegocioException("VAL", "El lote no existe.");
        if (lote.Estado is not (EstadoLote.Cerrado or EstadoLote.EnViaje))
            throw new ReglaNegocioException("ESTADO",
                $"Solo se registra la venta de un lote cerrado o en viaje. {lote.Codigo} está {Etiquetas.Estado(lote.Estado)}.");

        var comprador = await ObtenerOCrearCompradorAsync(uow, dto.CodigoComprador, dto.NombreComprador);
        var gfr = CalculadoraOro.GramosFinos(dto.PesoEntregado, dto.LeyReal);
        var ingreso = CalculadoraOro.IngresoVenta(dto.PesoEntregado, dto.PrecioPorGramoFino);
        var venta = new Venta
        {
            LoteId = lote.Id, Comprador = comprador, Fecha = dto.Fecha,
            PesoEntregado = dto.PesoEntregado, LeyReal = dto.LeyReal, GramosFinosReales = gfr,
            PrecioPorGramoFino = dto.PrecioPorGramoFino, Moneda = dto.Moneda, TipoCambio = dto.TipoCambio,
            IngresoBruto = ingreso, IngresoBrutoBase = CalculadoraOro.AMonedaBase(ingreso, dto.Moneda, dto.TipoCambio),
            NumeroComprobante = dto.Comprobante, OrigenRegistro = dto.Origen,
            CotizacionOnzaUsd = dto.OnzaUsd, DescuentoPorcentaje = dto.DescuentoPorcentaje,
        };
        await uow.Ventas.AgregarAsync(venta);
        await uow.GuardarCambiosAsync();
        await ServicioCaja.RegistrarEnAsync(uow, ahora, TipoMovimientoCaja.Venta, venta.IngresoBrutoBase, venta.Id,
            $"Venta {lote.Codigo} · {comprador.Nombre}{(dto.Comprobante is null ? "" : " · " + dto.Comprobante)}");
        return venta;
    }

    /// <summary>El paquete solo trae el código ("cp"): si el comprador no existe, se crea con ese código.</summary>
    internal static async Task<Comprador> ObtenerOCrearCompradorAsync(IUnidadDeTrabajo uow, string codigo, string? nombre)
    {
        var cod = codigo.Trim().ToUpperInvariant();
        var existente = (await uow.Compradores.ListarAsync(c => c.Codigo == cod)).FirstOrDefault();
        if (existente is not null) return existente;
        var nuevo = new Comprador { Codigo = cod, Nombre = string.IsNullOrWhiteSpace(nombre) ? cod : nombre.Trim() };
        await uow.Compradores.AgregarAsync(nuevo);
        return nuevo;
    }

    public async Task<VentaDto> RegistrarAsync(NuevaVentaDto dto)
    {
        await using var uow = fabrica.Crear();
        var venta = await uow.EjecutarEnTransaccionAsync(() => RegistrarEnAsync(uow, dto, reloj.Ahora));
        return Mapeo.ADto(venta);
    }

    public async Task<IReadOnlyList<string>> ListarCompradoresAsync()
    {
        await using var uow = fabrica.Crear();
        return (await uow.Compradores.ListarAsync()).Select(c => c.Codigo).OrderBy(c => c).ToList();
    }
}

public sealed class ServicioGasto(IFabricaUnidadDeTrabajo fabrica, IReloj reloj) : IServicioGasto
{
    internal static async Task<Gasto> RegistrarEnAsync(IUnidadDeTrabajo uow, NuevoGastoDto dto, DateTime ahora, string codigoLote)
    {
        Validar.Positivo(dto.Monto, "El monto del gasto");
        Validar.Moneda(dto.Moneda, dto.TipoCambio);
        if (!Enum.IsDefined(dto.Categoria)) throw new ReglaNegocioException("VAL", $"Categoría de gasto inválida: {(int)dto.Categoria}.");

        var gasto = new Gasto
        {
            LoteId = dto.LoteId, Fecha = dto.Fecha, Categoria = dto.Categoria, Descripcion = dto.Descripcion,
            Monto = dto.Monto, Moneda = dto.Moneda, TipoCambio = dto.TipoCambio,
            MontoBase = CalculadoraOro.AMonedaBase(dto.Monto, dto.Moneda, dto.TipoCambio),
            OrigenRegistro = dto.Origen,
        };
        await uow.Gastos.AgregarAsync(gasto);
        await uow.GuardarCambiosAsync();
        var tipo = CategoriasGasto.EsDeTienda(gasto.Categoria) ? "Gasto tienda" : "Gasto";
        await ServicioCaja.RegistrarEnAsync(uow, ahora, TipoMovimientoCaja.Gasto, -gasto.MontoBase, gasto.Id,
            $"{tipo} {codigoLote} · {Etiquetas.Categoria(gasto.Categoria)}{(gasto.Descripcion is null ? "" : ": " + gasto.Descripcion)}");
        return gasto;
    }

    /// <summary>
    /// Gasto de la tienda (R12): sale de la caja del día, que debe estar abierta, y se carga al lote abierto
    /// (el que recibe las compras de hoy), así que baja su margen. Si no hay lote abierto, se abre uno.
    /// </summary>
    public async Task<(GastoDto Gasto, string CodigoLote)> RegistrarTiendaAsync(NuevoGastoTiendaDto dto)
    {
        if (!CategoriasGasto.EsDeTienda(dto.Categoria) || !Enum.IsDefined(dto.Categoria))
            throw new ReglaNegocioException("VAL", "Elige una categoría de gasto de tienda.");
        var ahora = reloj.Ahora;
        await using var uow = fabrica.Crear();
        var (gasto, codigo) = await uow.EjecutarEnTransaccionAsync(async () =>
        {
            await ServicioCajaDiaria.ExigirAbiertaEnAsync(uow, "registrar gastos de tienda");
            var (lote, _) = await ServicioLote.ObtenerOAbrirEnAsync(uow, ahora);
            if (lote.Id == 0) await uow.GuardarCambiosAsync();
            var g = await RegistrarEnAsync(uow, new NuevoGastoDto(lote.Id, ahora, dto.Categoria,
                string.IsNullOrWhiteSpace(dto.Descripcion) ? null : dto.Descripcion.Trim(), dto.Monto, Monedas.PEN, 1m,
                OrigenRegistro.Escritorio), ahora, lote.Codigo);
            return (g, lote.Codigo);
        });
        return (Mapeo.ADto(gasto), codigo);
    }

    public async Task<GastoDto> RegistrarAsync(NuevoGastoDto dto)
    {
        if (CategoriasGasto.EsDeTienda(dto.Categoria))
            throw new ReglaNegocioException("VAL", "Los gastos de tienda se registran en Caja, con la caja del día abierta.");
        await using var uow = fabrica.Crear();
        var gasto = await uow.EjecutarEnTransaccionAsync(async () =>
        {
            var lote = await uow.Lotes.ObtenerPorIdAsync(dto.LoteId) ?? throw new ReglaNegocioException("VAL", "El lote no existe.");
            if (lote.Estado == EstadoLote.Liquidado)
                throw new ReglaNegocioException("ESTADO", $"El lote {lote.Codigo} ya está liquidado: no admite más gastos.");
            return await RegistrarEnAsync(uow, dto, reloj.Ahora, lote.Codigo);
        });
        return Mapeo.ADto(gasto);
    }

    public async Task<IReadOnlyList<GastoDto>> ListarPorLoteAsync(int loteId)
    {
        await using var uow = fabrica.Crear();
        var nombres = await ServicioUsuario.NombresAsync(uow);
        return (await uow.Gastos.ListarAsync(g => g.LoteId == loteId)).OrderBy(g => g.Fecha).Select(g => Mapeo.ADto(g, nombres)).ToList();
    }
}

public sealed class ServicioLiquidacion(IFabricaUnidadDeTrabajo fabrica, IReloj reloj, IServicioConfiguracion config)
    : IServicioLiquidacion
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-PE");

    /// <summary>Cálculo puro sobre un lote completo (compras, gastos y ventas cargados).</summary>
    internal static LiquidacionDto Calcular(Lote lote, DateTime ahora, decimal umbralPesoPct,
        IReadOnlyDictionary<int, string>? nombres = null)
    {
        nombres ??= new Dictionary<int, string>();
        var compras = lote.Vigentes().ToList();
        var costo = compras.Sum(c => c.MontoPagadoBase);
        var gfe = compras.Sum(c => c.GramosFinos);
        var pb = compras.Sum(c => c.PesoBruto);
        var ingreso = lote.Ventas.Sum(v => v.IngresoBrutoBase);
        var gfr = lote.Ventas.Sum(v => v.GramosFinosReales);
        var pe = lote.Ventas.Sum(v => v.PesoEntregado);
        var gastos = lote.Gastos.Sum(g => g.MontoBase);
        var gastosTienda = lote.Gastos.Where(g => CategoriasGasto.EsDeTienda(g.Categoria)).Sum(g => g.MontoBase);

        var utilidad = CalculadoraOro.Utilidad(ingreso, gastos, costo);
        var margen = CalculadoraOro.MargenPorcentaje(utilidad, costo);
        var fechaFin = lote.Ventas.Count > 0 ? lote.Ventas.Max(v => v.Fecha) : ahora;
        var dias = CalculadoraOro.DiasCiclo(lote.FechaApertura, fechaFin);

        var adv = new List<string>();
        if (lote.Ventas.Count == 0) adv.Add("El lote no tiene venta registrada: no se puede liquidar (R7).");
        if (lote.Ventas.Count > 0 && pb > 0 && umbralPesoPct > 0)
        {
            var dif = Math.Round((pe - pb) / pb * 100m, 2);
            if (Math.Abs(dif) > umbralPesoPct)
                adv.Add($"El peso entregado ({pe.ToString("N2", Es)} g) difiere {dif.ToString("+0.00;-0.00", Es)} % del peso bruto comprado ({pb.ToString("N2", Es)} g).");
        }
        if (lote.Ventas.Count > 0 && utilidad < 0) adv.Add("La liquidación arroja pérdida.");

        return new LiquidacionDto(lote.Id, lote.Codigo, lote.Estado, costo, ingreso, gastos, utilidad, margen,
            lote.Ventas.Count > 0 ? CalculadoraOro.RoiAnualizado(margen, dias) : 0, dias, gfe, gfr,
            lote.Ventas.Count > 0 ? CalculadoraOro.DiferenciaLey(gfe, gfr) : 0,
            CalculadoraOro.GastoPorGramoFino(gastos, gfr), pb, pe,
            lote.Gastos.OrderBy(g => g.Fecha).Select(g => Mapeo.ADto(g, nombres)).ToList(),
            lote.Ventas.OrderBy(v => v.Fecha).Select(Mapeo.ADto).LastOrDefault(), adv,
            lote.Ventas.OrderBy(v => v.Fecha).ThenBy(v => v.Id).Select(Mapeo.ADto).ToList(), gastosTienda);
    }

    internal static void ConfirmarEn(Lote lote, DateTime ahora)
    {
        if (lote.Ventas.Count == 0)
            throw new ReglaNegocioException("R7", $"No se liquida el lote {lote.Codigo} sin venta registrada.");
        ServicioLote.Transicionar(lote, EstadoLote.Liquidado, ahora);
    }

    public async Task<LiquidacionDto> CalcularAsync(int loteId)
    {
        var c = await config.ObtenerAsync();
        await using var uow = fabrica.Crear();
        return Calcular(await ServicioLote.ObtenerCompletoOFallarAsync(uow, loteId), reloj.Ahora, c.UmbralPesoPorcentaje,
            await ServicioUsuario.NombresAsync(uow));
    }

    public async Task<LiquidacionDto> ConfirmarAsync(int loteId)
    {
        var c = await config.ObtenerAsync();
        await using var uow = fabrica.Crear();
        return await uow.EjecutarEnTransaccionAsync(async () =>
        {
            var lote = await ServicioLote.ObtenerCompletoOFallarAsync(uow, loteId);
            ConfirmarEn(lote, reloj.Ahora);
            return Calcular(lote, reloj.Ahora, c.UmbralPesoPorcentaje);
        });
    }
}
