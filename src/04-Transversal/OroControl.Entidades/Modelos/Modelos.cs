using OroControl.Entidades.Enums;

namespace OroControl.Entidades.Modelos;

// Entidades sin lógica y sin atributos de UI (§2.2). Los montos son decimal y se
// persisten como TEXT en SQLite (§8): nunca REAL.

/// <summary>
/// Registro con autor: al insertarlo, el acceso a datos le pone el usuario con sesión iniciada
/// (InterceptorAuditoria). NULL en datos anteriores a los usuarios o creados sin sesión (pruebas, sembrador).
/// </summary>
public interface IConUsuario
{
    int? UsuarioId { get; set; }
}

public class Usuario
{
    public int Id { get; set; }
    /// <summary>Con el que se inicia sesión. Único, sin distinguir mayúsculas.</summary>
    public string NombreUsuario { get; set; } = "";
    public string NombreCompleto { get; set; } = "";
    /// <summary>PBKDF2-SHA256 con sal: "PBKDF2-SHA256$iteraciones$sal$hash" (Base64). Nunca la clave.</summary>
    public string HashClave { get; set; } = "";
    public RolUsuario Rol { get; set; } = RolUsuario.Operador;
    public bool Activo { get; set; } = true;
    public DateTime FechaCreacion { get; set; }
    public DateTime? UltimoIngreso { get; set; }
}

/// <summary>
/// Un día de caja: se abre en la mañana con el efectivo contado y se cierra en la noche con el arqueo.
/// Solo una abierta a la vez y una por fecha. Las compras y los gastos de tienda exigen una abierta.
/// </summary>
public class CajaDia : IConUsuario
{
    public int Id { get; set; }
    public DateOnly Fecha { get; set; }
    public EstadoCajaDia Estado { get; set; } = EstadoCajaDia.Abierta;
    public DateTime FechaApertura { get; set; }
    /// <summary>Saldo del libro de caja justo antes de abrir (lo que debería haber).</summary>
    public decimal SaldoAnterior { get; set; }
    /// <summary>Efectivo contado al abrir. La diferencia con SaldoAnterior se registra como aporte o retiro.</summary>
    public decimal MontoApertura { get; set; }
    public DateTime? FechaCierre { get; set; }
    /// <summary>Saldo del libro al cerrar, antes del ajuste de arqueo.</summary>
    public decimal? SaldoEsperado { get; set; }
    public decimal? MontoContado { get; set; }
    /// <summary>Contado − esperado: positivo = sobrante, negativo = faltante.</summary>
    public decimal? Diferencia { get; set; }
    public string? Observacion { get; set; }
    /// <summary>Quién abrió la caja.</summary>
    public int? UsuarioId { get; set; }
    public int? UsuarioCierreId { get; set; }
}

public class Proveedor : IConUsuario
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    public string Nombre { get; set; } = "";
    public string? Documento { get; set; }
    public string? Telefono { get; set; }
    public string? Zona { get; set; }
    public string? CodigoReinfo { get; set; }
    public bool Confiable { get; set; } = true;
    public string? Observacion { get; set; }
    public List<Compra> Compras { get; set; } = [];
}

/// <summary>Planta o persona que compra el oro. El DDL de §8 lo referencia pero no lo define.</summary>
public class Comprador : IConUsuario
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    /// <summary>Código corto que viaja en el paquete LIQ_IN (campo "cp").</summary>
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string? Observacion { get; set; }
}

public class Lote : IConUsuario
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    public string Codigo { get; set; } = "";
    public DateTime FechaApertura { get; set; }
    public DateTime? FechaCierre { get; set; }
    public DateTime? FechaEnViaje { get; set; }
    public DateTime? FechaLiquidacion { get; set; }
    public EstadoLote Estado { get; set; }
    /// <summary>Spot (USD/oz) y TC congelados al exportar: viajan en el paquete como "sp" y "tc".</summary>
    public decimal? SpotSalidaUsd { get; set; }
    public decimal? TipoCambioSalida { get; set; }
    public string? Observacion { get; set; }
    public List<Compra> Compras { get; set; } = [];
    public List<Gasto> Gastos { get; set; } = [];
    public List<Venta> Ventas { get; set; } = [];
}

public class Compra : IConUsuario
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    public int LoteId { get; set; }
    public Lote? Lote { get; set; }
    public int ProveedorId { get; set; }
    public Proveedor? Proveedor { get; set; }
    public DateTime Fecha { get; set; }
    public decimal PesoBruto { get; set; }
    public decimal Ley { get; set; }
    public MetodoLey MetodoLey { get; set; }
    public decimal PrecioPorGramo { get; set; }
    public string Moneda { get; set; } = Monedas.PEN;
    public decimal TipoCambio { get; set; }
    public decimal? CotizacionOnzaUsd { get; set; }
    /// <summary>Descuento % de Configuración vigente al registrar; congelado (R5). 9 = 9 %.</summary>
    public decimal DescuentoPorcentaje { get; set; }
    /// <summary>En la moneda de la compra.</summary>
    public decimal MontoPagado { get; set; }
    /// <summary>MontoPagado convertido a moneda base y congelado (R5).</summary>
    public decimal MontoPagadoBase { get; set; }
    public decimal GramosFinos { get; set; }
    /// <summary>En moneda base.</summary>
    public decimal CostoPorGramoFino { get; set; }
    public bool Anulada { get; set; }
    public DateTime? FechaAnulacion { get; set; }
    public string? MotivoAnulacion { get; set; }
    public int? UsuarioAnulacionId { get; set; }
    public string? FotoRuta { get; set; }
    public string? Observacion { get; set; }
}

public class Venta : IConUsuario
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    public int LoteId { get; set; }
    public Lote? Lote { get; set; }
    public int CompradorId { get; set; }
    public Comprador? Comprador { get; set; }
    public DateTime Fecha { get; set; }
    public decimal PesoEntregado { get; set; }
    public decimal LeyReal { get; set; }
    public decimal GramosFinosReales { get; set; }
    /// <summary>Precio por gramo ENTREGADO (el comprador ya descontó la ley). Nombre histórico: no es por gramo fino.</summary>
    public decimal PrecioPorGramoFino { get; set; }
    public string Moneda { get; set; } = Monedas.PEN;
    public decimal TipoCambio { get; set; }
    /// <summary>Onza troy (USD) con la que liquidó el comprador. Solo referencia: el monto sale del precio. NULL en ventas antiguas.</summary>
    public decimal? CotizacionOnzaUsd { get; set; }
    /// <summary>Descuento % que aplicó el comprador sobre la ley (6 = 6 %). NULL en ventas antiguas.</summary>
    public decimal? DescuentoPorcentaje { get; set; }
    public decimal IngresoBruto { get; set; }
    public decimal IngresoBrutoBase { get; set; }
    public string? NumeroComprobante { get; set; }
    public OrigenRegistro OrigenRegistro { get; set; }
}

public class Gasto : IConUsuario
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    public int LoteId { get; set; }
    public Lote? Lote { get; set; }
    public DateTime Fecha { get; set; }
    public CategoriaGasto Categoria { get; set; }
    public string? Descripcion { get; set; }
    public decimal Monto { get; set; }
    public string Moneda { get; set; } = Monedas.PEN;
    public decimal TipoCambio { get; set; }
    public decimal MontoBase { get; set; }
    public OrigenRegistro OrigenRegistro { get; set; }
}

public class CajaMovimiento : IConUsuario
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    public DateTime Fecha { get; set; }
    public TipoMovimientoCaja Tipo { get; set; }
    public int? ReferenciaId { get; set; }
    /// <summary>Con signo, en moneda base: positivo entra, negativo sale.</summary>
    public decimal Monto { get; set; }
    public decimal Saldo { get; set; }
    public string? Glosa { get; set; }
    /// <summary>Día de caja abierto cuando se registró. NULL si no había ninguno (ventas o gastos de viaje fuera de horario).</summary>
    public int? CajaDiaId { get; set; }
}

public class PaqueteImportado : IConUsuario
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    public string Hash { get; set; } = "";
    public string Tipo { get; set; } = "";
    public string CodigoLote { get; set; } = "";
    public DateTime FechaImportacion { get; set; }
}

public class CotizacionTick
{
    public int Id { get; set; }
    /// <summary>UTC.</summary>
    public DateTime FechaHora { get; set; }
    public decimal OnzaUsd { get; set; }
    public decimal? Bid { get; set; }
    public decimal? Ask { get; set; }
    public decimal? TipoCambio { get; set; }
    public string Fuente { get; set; } = "";
    public OrigenCotizacion Origen { get; set; }
}

public class CotizacionAgregada
{
    public int Id { get; set; }
    public Resolucion Resolucion { get; set; }
    /// <summary>Inicio del período, UTC.</summary>
    public DateTime FechaHora { get; set; }
    public decimal Apertura { get; set; }
    public decimal Maximo { get; set; }
    public decimal Minimo { get; set; }
    public decimal Cierre { get; set; }
    public int Muestras { get; set; }
}

public class CotizacionDiaria
{
    public DateOnly Fecha { get; set; }
    public decimal OnzaUsd { get; set; }
    public decimal TipoCambio { get; set; }
    public OrigenCotizacion Origen { get; set; }
}

/// <summary>Parámetros editables (margen objetivo, umbrales, URLs de fuentes...).</summary>
public class Parametro
{
    public string Clave { get; set; } = "";
    public string Valor { get; set; } = "";
}
