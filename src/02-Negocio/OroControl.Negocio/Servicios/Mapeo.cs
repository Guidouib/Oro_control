using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Calculo;

namespace OroControl.Negocio.Servicios;

/// <summary>Entidad → DTO, y los agregados de lote que comparten varios servicios.</summary>
internal static class Mapeo
{
    public static string? Nombre(IReadOnlyDictionary<int, string> nombres, int? id)
        => id is { } i && nombres.TryGetValue(i, out var n) ? n : null;

    public static CajaMovimientoDto ADto(CajaMovimiento m) => ADto(m, Sin);

    public static CajaMovimientoDto ADto(CajaMovimiento m, IReadOnlyDictionary<int, string> nombres) =>
        new(m.Id, m.Fecha, m.Tipo, m.ReferenciaId, m.Monto, m.Saldo, m.Glosa, Nombre(nombres, m.UsuarioId), m.CajaDiaId);

    private static readonly IReadOnlyDictionary<int, string> Sin = new Dictionary<int, string>();

    public static CompraDto ADto(Compra c) => ADto(c, Sin);

    public static CompraDto ADto(Compra c, IReadOnlyDictionary<int, string> nombres) => new(
        c.Id, c.Fecha, c.ProveedorId, c.Proveedor?.Nombre ?? "", c.PesoBruto, c.Ley, c.MetodoLey,
        c.GramosFinos, c.Moneda, c.MontoPagado, c.MontoPagadoBase, c.CostoPorGramoFino, c.CotizacionOnzaUsd,
        c.CotizacionOnzaUsd is { } sp ? CalculadoraOro.PorcentajeDelSpot(c.CostoPorGramoFino, c.TipoCambio, sp) : null,
        c.Anulada, c.MotivoAnulacion, c.Lote?.Codigo ?? "", c.DescuentoPorcentaje, c.TipoCambio,
        Nombre(nombres, c.UsuarioId), Nombre(nombres, c.UsuarioAnulacionId));

    public static GastoDto ADto(Gasto g) => ADto(g, Sin);

    public static GastoDto ADto(Gasto g, IReadOnlyDictionary<int, string> nombres) =>
        new(g.Id, g.Fecha, g.Categoria, g.Descripcion, g.Monto, g.Moneda, g.MontoBase, g.OrigenRegistro, Nombre(nombres, g.UsuarioId));

    public static VentaDto ADto(Venta v) => new(
        v.Id, v.Fecha, v.Comprador?.Nombre ?? v.Comprador?.Codigo ?? "", v.PesoEntregado, v.LeyReal,
        v.GramosFinosReales, v.PrecioPorGramoFino, v.Moneda, v.TipoCambio, v.IngresoBruto, v.IngresoBrutoBase,
        v.NumeroComprobante, v.OrigenRegistro, v.CotizacionOnzaUsd, v.DescuentoPorcentaje);

    public static IEnumerable<Compra> Vigentes(this Lote l) => l.Compras.Where(c => !c.Anulada);

    /// <summary>Requiere el lote con sus compras cargadas.</summary>
    public static ResumenLoteDto Resumen(Lote l, DateTime ahora)
    {
        var compras = l.Vigentes().ToList();
        var gf = compras.Sum(c => c.GramosFinos);
        var capital = compras.Sum(c => c.MontoPagadoBase);
        var conSpot = compras.Where(c => c.CotizacionOnzaUsd is not null).ToList();
        var gfSpot = conSpot.Sum(c => c.GramosFinos);
        decimal? spotProm = gfSpot > 0
            ? Math.Round(conSpot.Sum(c => c.CotizacionOnzaUsd!.Value * c.GramosFinos) / gfSpot, 2) : null;
        var fin = l.Estado == EstadoLote.Liquidado ? l.FechaLiquidacion ?? ahora : ahora;
        return new ResumenLoteDto(l.Id, l.Codigo, l.Estado, l.FechaApertura, l.FechaCierre, compras.Count,
            compras.Sum(c => c.PesoBruto), gf, capital, CalculadoraOro.CostoPorGramoFino(capital, gf), spotProm,
            Math.Max(0, (fin.Date - l.FechaApertura.Date).Days));
    }

    public static string NombreCategoria(CategoriaGasto c) => c switch
    {
        CategoriaGasto.Pasaje => "Pasaje / transporte",
        CategoriaGasto.Viatico => "Viáticos / alimentación",
        CategoriaGasto.Hospedaje => "Hospedaje",
        CategoriaGasto.Ensaye => "Ensaye",
        CategoriaGasto.Fundicion => "Fundición",
        CategoriaGasto.Comision => "Comisión",
        CategoriaGasto.Transferencia => "Transferencia",
        CategoriaGasto.Seguridad => "Seguridad",
        CategoriaGasto.Alimentacion => "Alimentación (tienda)",
        CategoriaGasto.Limpieza => "Limpieza / aseo",
        CategoriaGasto.Utiles => "Útiles e insumos",
        CategoriaGasto.Servicios => "Luz, agua, internet",
        CategoriaGasto.Alquiler => "Alquiler",
        CategoriaGasto.OtroTienda => "Otro de tienda",
        _ => "Otro",
    };
}
