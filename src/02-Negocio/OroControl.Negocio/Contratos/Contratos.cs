using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Paquetes;

namespace OroControl.Negocio.Contratos;

public interface IReloj
{
    DateTime Ahora { get; }
    DateTime AhoraUtc { get; }
}

public interface IServicioCompra
{
    /// <summary>Cálculo en vivo para la columna "Inteligencia de compra". No persiste nada.</summary>
    PreviaCompraDto Previsualizar(decimal pesoBruto, decimal ley, bool leyEnQuilates, decimal precioPorGramo,
        string moneda, decimal tipoCambio, decimal? montoPagado, decimal? onzaUsd, decimal margenObjetivo,
        decimal? promedio30d, decimal tolerancia);
    /// <summary>
    /// Precio por gramo bruto en la moneda de la compra: onza / 31,1035 × ley × (1 − descuento %) × dólar.
    /// Null si falta la onza, la ley o el tipo de cambio.
    /// </summary>
    decimal? PrecioSugeridoPorGramo(decimal ley, bool leyEnQuilates, decimal? onzaUsd, decimal descuentoPorcentaje,
        string moneda, decimal tipoCambio);
    Task<ResultadoCompraDto> RegistrarAsync(NuevaCompraDto dto);
    Task AnularAsync(int compraId, string motivo);
    Task<EvaluacionPrecioDto> EvaluarPrecioAsync(decimal costoGf, decimal tc, decimal spot);
    Task<decimal?> PromedioPorcentajeSpotAsync(int dias = 30);
    Task<IReadOnlyList<CompraDto>> ListarPorLoteAsync(int loteId);
}

public interface IServicioLote
{
    Task<ResumenLoteDto?> ObtenerAbiertoAsync();
    Task<ResumenLoteDto> AbrirAsync();
    Task CerrarAsync(int loteId);          // Abierto → Cerrado
    Task MarcarEnViajeAsync(int loteId);   // Cerrado → EnViaje
    Task<ResumenLoteDto> ResumenAsync(int loteId);
    Task<IReadOnlyList<ResumenLoteDto>> ListarAsync(params EstadoLote[] estados);
}

public interface IServicioVenta
{
    Task<VentaDto> RegistrarAsync(NuevaVentaDto dto);
    Task<IReadOnlyList<string>> ListarCompradoresAsync();
}

public interface IServicioGasto
{
    /// <summary>Gasto del viaje de un lote (categorías 1–9).</summary>
    Task<GastoDto> RegistrarAsync(NuevoGastoDto dto);
    /// <summary>Gasto de la tienda: exige la caja del día abierta y se carga al lote abierto.</summary>
    Task<(GastoDto Gasto, string CodigoLote)> RegistrarTiendaAsync(NuevoGastoTiendaDto dto);
    Task<IReadOnlyList<GastoDto>> ListarPorLoteAsync(int loteId);
}

public interface IServicioLiquidacion
{
    Task<LiquidacionDto> CalcularAsync(int loteId);
    Task<LiquidacionDto> ConfirmarAsync(int loteId);  // EnViaje → Liquidado
}

public interface IServicioCaja
{
    Task<decimal> SaldoAsync();
    Task<IReadOnlyList<CajaMovimientoDto>> ListarAsync(DateTime? desde = null, DateTime? hasta = null);
    /// <summary>Entradas y salidas del mes en curso.</summary>
    Task<(decimal Entradas, decimal Salidas)> ResumenMesAsync();
    Task<CajaMovimientoDto> RegistrarAporteAsync(decimal monto, string? glosa);
    Task<CajaMovimientoDto> RegistrarRetiroAsync(decimal monto, string? glosa);
}

public interface IServicioCajaDiaria
{
    Task<CajaDiaDto?> ObtenerAbiertaAsync();
    Task<ResumenCajaDiaDto?> ResumenAbiertaAsync();
    Task<ResumenCajaDiaDto> ResumenAsync(int cajaDiaId);
    Task<CajaDiaDto> AbrirAsync(decimal montoContado, string? observacion);
    /// <summary>Arqueo: si lo contado difiere del saldo esperado, la nota es obligatoria.</summary>
    Task<CajaDiaDto> CerrarAsync(decimal montoContado, string? observacion);
    Task<CajaDiaDto> ReabrirAsync(int cajaDiaId, string motivo);
    Task<IReadOnlyList<CajaDiaDto>> HistorialAsync(int cantidad = 60);
}

public interface IServicioUsuario
{
    /// <summary>Usuario con la sesión iniciada; null antes de ingresar.</summary>
    UsuarioDto? Actual { get; }
    event EventHandler? SesionCambiada;
    Task<bool> ExistenUsuariosAsync();
    /// <summary>Primer arranque: crea el administrador e inicia su sesión. Falla si ya hay usuarios.</summary>
    Task<UsuarioDto> CrearPrimerAdministradorAsync(string nombreUsuario, string nombreCompleto, string clave);
    Task<UsuarioDto> IniciarSesionAsync(string nombreUsuario, string clave);
    Task<UsuarioDto?> IniciarSesionDemoAsync();
    void CerrarSesion();
    Task<IReadOnlyList<UsuarioDto>> ListarAsync();
    Task<UsuarioDto> GuardarAsync(GuardarUsuarioDto dto);
    Task CambiarMiClaveAsync(string actual, string nueva);
    /// <summary>Lanza ReglaNegocioException si el usuario actual no es administrador.</summary>
    void ExigirAdministrador();
}

public interface IServicioProveedor
{
    Task<IReadOnlyList<ProveedorDto>> ListarAsync();
    Task<ProveedorDto> GuardarAsync(GuardarProveedorDto dto);
    Task<IReadOnlyList<CompraDto>> HistorialAsync(int proveedorId);
}

public interface IServicioPaquete
{
    Task<SalidaViajeDto> GenerarSalidaAsync(int loteId);
    /// <summary>Lee el contenido unido de los QR (base64) y valida hash/versión sin importar.</summary>
    PaqueteLiquidacion LeerRetorno(string base64);
    /// <summary>Advertencias de coherencia antes de confirmar (§6.5).</summary>
    Task<IReadOnlyList<string>> RevisarRetornoAsync(PaqueteLiquidacion paquete);
    Task<ResultadoImportacion> ImportarRetornoAsync(PaqueteLiquidacion paquete);
    Task<ResultadoImportacion> ImportarRetornoManualAsync(LiquidacionManualDto dto);
}

public interface IServicioQr
{
    byte[] GenerarPng(string texto, int pixelesPorModulo = 10);
    string? Leer(byte[] pixeles, int ancho, int alto, bool bgra32);
}

public interface IServicioCotizacion
{
    /// <summary>Precio vigente con su origen y antigüedad. Nunca lanza por falta de red.</summary>
    Task<CotizacionVigenteDto> ObtenerVigenteAsync();
    /// <summary>Fuerza consulta a la fuente, ignorando caché.</summary>
    Task<CotizacionVigenteDto> RefrescarAsync();
    /// <summary>Registra un precio ingresado a mano (C4, C5).</summary>
    Task<CotizacionVigenteDto> RegistrarManualAsync(decimal onzaUsd, decimal tipoCambio);
    Task<Entidades.Modelos.CotizacionDiaria?> ObtenerDeFechaAsync(DateTime fecha);
    event EventHandler<CotizacionVigenteDto>? CotizacionActualizada;
}

public interface IServicioSerieCotizacion
{
    Task<IReadOnlyList<VelaDto>> ObtenerAsync(DateTime desdeUtc, DateTime hastaUtc, Resolucion resolucion);
    Resolucion ResolucionRecomendada(TimeSpan rangoVisible);
    Task<decimal?> CierreAnteriorAsync(DateTime fechaUtc);
}

public interface IServicioAgregacion
{
    Task<int> AgregarAsync();
    Task<int> AplicarRetencionAsync();
}

public interface IServicioExposicion
{
    Task<ExposicionDto?> EvaluarLoteAbiertoAsync(CotizacionVigenteDto? cotizacion = null);
}

public interface IServicioReportes
{
    Task<PanelInicioDto> PanelInicioAsync();
    Task<ReporteDto> GenerarAsync(DateTime? desde = null, DateTime? hasta = null);
    Task<byte[]> ExportarExcelAsync(DateTime? desde = null, DateTime? hasta = null);
}

public interface IServicioConfiguracion
{
    Task<ConfiguracionDto> ObtenerAsync();
    Task GuardarAsync(ConfiguracionDto config);
}

public interface IServicioMantenimiento
{
    Task InicializarAsync();
    Task<string> RespaldarAhoraAsync();
    DateTime? UltimoRespaldo();
    string RutaBaseDatos { get; }
}

/// <summary>Sondeo de ticks, agregación horaria, retención y respaldo diario (§5.3, §7.8, §7.9).</summary>
public interface IServicioTareas
{
    Task EjecutarAsync(CancellationToken ct);
}

public record ConfiguracionDto(
    decimal MargenObjetivo,
    decimal TipoCambioPorDefecto,
    int IntervaloSondeoMinutos,
    decimal UmbralPesoPorcentaje,
    decimal AlertaCaidaSpotPorcentaje,
    int AlertaDiasLote,
    decimal AlertaEquilibrioPorcentaje,
    decimal ToleranciaSemaforoPuntos,
    string? CarpetaRespaldoNube,
    string NombreUsuario,
    string FuentePrincipalUrl, string FuentePrincipalRuta,
    string FuenteRespaldoUrl, string FuenteRespaldoRuta, string? FuenteRespaldoClave, bool FuenteRespaldoHabilitada,
    string TipoCambioUrl, string TipoCambioRuta,
    /// <summary>Descuento sobre la ley en el precio por gramo (8,5 = 8,5 %).</summary>
    decimal DescuentoPorcentaje = 0m);
