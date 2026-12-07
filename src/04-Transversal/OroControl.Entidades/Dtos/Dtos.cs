using OroControl.Entidades.Enums;

namespace OroControl.Entidades.Dtos;

// ───── Compras ─────
public record NuevaCompraDto(
    int ProveedorId, DateTime Fecha, decimal PesoBruto, decimal Ley, bool LeyEnQuilates,
    MetodoLey MetodoLey, decimal PrecioPorGramo, string Moneda, decimal TipoCambio,
    decimal? CotizacionOnzaUsd, decimal? MontoPagado, string? Observacion);

public record ResultadoCompraDto(int CompraId, string CodigoLote, decimal GramosFinos,
    decimal CostoPorGramoFino, decimal MontoPagadoBase, decimal? PorcentajeDelSpot,
    bool LoteCreado, string? AdvertenciaCaja);

public record CompraDto(int Id, DateTime Fecha, int ProveedorId, string Proveedor, decimal PesoBruto,
    decimal Ley, MetodoLey MetodoLey, decimal GramosFinos, string Moneda, decimal MontoPagado,
    decimal MontoPagadoBase, decimal CostoPorGramoFino, decimal? CotizacionOnzaUsd,
    decimal? PorcentajeDelSpot, bool Anulada, string? MotivoAnulacion, string CodigoLote,
    decimal DescuentoPorcentaje = 0m, decimal TipoCambio = 0m, string? Usuario = null, string? UsuarioAnulacion = null);

/// <summary>Vista previa en vivo de la columna "Inteligencia de compra".</summary>
public record PreviaCompraDto(decimal GramosFinos, decimal MontoPagado, decimal MontoPagadoBase,
    decimal CostoPorGramoFino, decimal? PrecioGramoFinoSpotLocal, decimal? PorcentajeDelSpot,
    decimal? ValorSpot, decimal? PrecioMaximoPorGramoBruto, decimal? PromedioPorcentajeSpot30d,
    SemaforoCompra Semaforo, string MensajeSemaforo);

public record EvaluacionPrecioDto(decimal? PorcentajeDelSpot, decimal? Promedio30d,
    SemaforoCompra Semaforo, string Mensaje);

// ───── Lotes ─────
public record ResumenLoteDto(int Id, string Codigo, EstadoLote Estado, DateTime FechaApertura,
    DateTime? FechaCierre, int NumeroCompras, decimal PesoBruto, decimal GramosFinos,
    decimal CapitalInvertido, decimal CostoPromedioGf, decimal? SpotPromedioUsd, int DiasAbierto);

// ───── Liquidación ─────
public record LiquidacionDto(int LoteId, string CodigoLote, EstadoLote Estado,
    decimal CostoLote, decimal IngresoBruto, decimal Gastos, decimal Utilidad,
    decimal MargenPorcentaje, decimal RoiAnualizado, int DiasCiclo,
    decimal GramosFinosEstimados, decimal GramosFinosReales, decimal DiferenciaLey,
    decimal GastoPorGramoFino, decimal PesoBruto, decimal PesoEntregado,
    IReadOnlyList<GastoDto> DetalleGastos, VentaDto? Venta, IReadOnlyList<string> Advertencias,
    IReadOnlyList<VentaDto> Ventas, decimal GastosTienda = 0m)
{
    /// <summary>Gastos del viaje de venta (sin los de tienda).</summary>
    public decimal GastosViaje => Gastos - GastosTienda;
}

public record VentaDto(int Id, DateTime Fecha, string Comprador, decimal PesoEntregado, decimal LeyReal,
    decimal GramosFinosReales, decimal PrecioPorGramoFino, string Moneda, decimal TipoCambio,
    decimal IngresoBruto, decimal IngresoBrutoBase, string? Comprobante, OrigenRegistro Origen,
    decimal? OnzaUsd = null, decimal? DescuentoPorcentaje = null);

public record GastoDto(int Id, DateTime Fecha, CategoriaGasto Categoria, string? Descripcion,
    decimal Monto, string Moneda, decimal MontoBase, OrigenRegistro Origen, string? Usuario = null)
{
    public bool EsDeTienda => CategoriasGasto.EsDeTienda(Categoria);
}

/// <summary>Gasto de la tienda (almuerzo, limpieza…): sale de la caja del día y se carga al lote abierto.</summary>
public record NuevoGastoTiendaDto(CategoriaGasto Categoria, decimal Monto, string? Descripcion);

public record NuevaVentaDto(int LoteId, string CodigoComprador, string? NombreComprador, DateTime Fecha,
    decimal PesoEntregado, decimal LeyReal, decimal PrecioPorGramoFino, string Moneda,
    decimal TipoCambio, string? Comprobante, OrigenRegistro Origen,
    decimal? OnzaUsd = null, decimal? DescuentoPorcentaje = null);

public record NuevoGastoDto(int LoteId, DateTime Fecha, CategoriaGasto Categoria, string? Descripcion,
    decimal Monto, string Moneda, decimal TipoCambio, OrigenRegistro Origen);

/// <summary>Formulario manual de la PC (§6.6): mismos campos que el paquete LIQ_IN.</summary>
public record LiquidacionManualDto(string CodigoLote, DateTime FechaVenta, string CodigoComprador,
    decimal PesoEntregado, decimal LeyReal, decimal PrecioPorGramoFino, string Moneda,
    decimal TipoCambio, string? Comprobante, IReadOnlyList<GastoManualDto> Gastos,
    decimal? OnzaUsd = null, decimal? DescuentoPorcentaje = null);

public record GastoManualDto(CategoriaGasto Categoria, decimal Monto, string? Descripcion,
    string Moneda = "PEN", decimal TipoCambio = 1m);

public record ResultadoImportacion(bool Exito, bool YaImportado, string Mensaje,
    IReadOnlyList<string> Advertencias, LiquidacionDto? Liquidacion);

/// <summary>Lo que muestra la pantalla Exportar viaje junto al QR.</summary>
public record SalidaViajeDto(string CodigoLote, IReadOnlyList<string> FragmentosQr,
    IReadOnlyList<byte[]> ImagenesQrPng, decimal PesoBruto, decimal GramosFinosEstimados,
    decimal CostoTotal, decimal TipoCambio, decimal CostoPorGramoFino, decimal? SpotOnzaUsd,
    string Hash, string TextoLegible);

// ───── Caja ─────
public record CajaMovimientoDto(int Id, DateTime Fecha, TipoMovimientoCaja Tipo, int? ReferenciaId,
    decimal Monto, decimal Saldo, string? Glosa, string? Usuario = null, int? CajaDiaId = null);

public record CajaDiaDto(int Id, DateOnly Fecha, EstadoCajaDia Estado, DateTime FechaApertura,
    decimal SaldoAnterior, decimal MontoApertura, DateTime? FechaCierre, decimal? SaldoEsperado,
    decimal? MontoContado, decimal? Diferencia, string? Observacion, string? UsuarioApertura, string? UsuarioCierre)
{
    public bool Abierta => Estado == EstadoCajaDia.Abierta;
}

/// <summary>Lo que muestra la caja del día y el arqueo al cerrar. Montos en moneda base, salidas en positivo.</summary>
public record ResumenCajaDiaDto(CajaDiaDto Caja, decimal Apertura, int NumeroCompras, decimal Compras,
    decimal PesoComprado, decimal GramosFinosComprados, decimal GastosTienda, decimal GastosViaje,
    decimal Ventas, decimal Aportes, decimal Retiros, decimal Anulaciones, decimal Ajustes, decimal SaldoEsperado,
    IReadOnlyList<CajaMovimientoDto> Movimientos);

// ───── Usuarios ─────
public record UsuarioDto(int Id, string NombreUsuario, string NombreCompleto, RolUsuario Rol, bool Activo,
    DateTime FechaCreacion, DateTime? UltimoIngreso)
{
    public bool EsAdministrador => Rol == RolUsuario.Administrador;
}

/// <summary>Id = 0 crea. Clave obligatoria al crear; al editar, null o vacía la deja como está.</summary>
public record GuardarUsuarioDto(int Id, string NombreUsuario, string NombreCompleto, RolUsuario Rol, bool Activo, string? Clave);

// ───── Proveedores ─────
public record ProveedorDto(int Id, string Nombre, string? Documento, string? Telefono, string? Zona,
    string? CodigoReinfo, bool Confiable, string? Observacion, int Compras, decimal VolumenGramos,
    decimal GramosFinos, decimal MontoTotal, decimal DiferenciaLeyAcumuladaGf, decimal? DiferenciaLeyPorcentaje);

public record GuardarProveedorDto(int Id, string Nombre, string? Documento, string? Telefono, string? Zona,
    string? CodigoReinfo, bool Confiable, string? Observacion);

// ───── Cotización ─────
public record CotizacionDto(decimal OnzaUsd, decimal? Bid, decimal? Ask, decimal? CierreAnterior,
    decimal? TipoCambio, DateTime FechaHoraUtc, string Fuente);

public record CotizacionVigenteDto(
    decimal OnzaUsd, decimal? Bid, decimal? Ask, decimal VariacionDia, decimal VariacionDiaPorcentaje,
    decimal TipoCambio, DateTime FechaHora, string Fuente, EstadoFrescura Frescura, OrigenCotizacion Origen,
    bool Disponible)
{
    public static CotizacionVigenteDto NoDisponible(decimal tipoCambio) =>
        new(0, null, null, 0, 0, tipoCambio, DateTime.MinValue, "Sin datos", EstadoFrescura.SinConexion,
            OrigenCotizacion.Manual, false);
}

public record VelaDto(DateTime FechaHora, decimal Apertura, decimal Maximo, decimal Minimo, decimal Cierre);

public record ExposicionDto(string CodigoLote, int DiasAbierto, decimal? SpotPromedioCompraUsd,
    decimal? SpotActualUsd, decimal? VariacionPorcentaje, decimal? MargenTeoricoCompra,
    decimal? MargenTeoricoActual, decimal PuntoEquilibrioGf, IReadOnlyList<AlertaDto> Alertas);

public record AlertaDto(NivelAlerta Nivel, string Titulo, string Detalle);

// ───── Inicio / Reportes ─────
public record PanelInicioDto(decimal SaldoCaja, ResumenLoteDto? LoteAbierto, decimal? UtilidadEstimada,
    decimal? MargenEstimado, ExposicionDto? Exposicion, IReadOnlyList<PuntoSerieDto> EvolucionUtilidad,
    IReadOnlyList<ResumenLoteDto> LotesEnCurso);

public record PuntoSerieDto(string Etiqueta, DateTime Fecha, decimal Valor);

public record LoteCerradoDto(int LoteId, string Codigo, DateTime FechaApertura, DateTime? FechaLiquidacion,
    decimal Costo, decimal Ingreso, decimal Gastos, decimal Utilidad, decimal Margen, decimal Roi,
    int Dias, decimal DiferenciaLey);

public record RankingProveedorDto(string Proveedor, int Compras, decimal GramosFinos, decimal MontoTotal,
    decimal CostoPromedioGf, decimal DiferenciaLeyGf);

public record ReporteDto(IReadOnlyList<LoteCerradoDto> Lotes, IReadOnlyList<PuntoSerieDto> EvolucionMargen,
    IReadOnlyList<PuntoSerieDto> UtilidadPorMes, IReadOnlyList<RankingProveedorDto> Ranking,
    decimal UtilidadTotal, decimal MargenPromedio, decimal DiferenciaLeyTotal);
