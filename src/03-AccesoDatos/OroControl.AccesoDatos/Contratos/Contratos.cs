using System.Linq.Expressions;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;

namespace OroControl.AccesoDatos.Contratos;

public interface IRepositorio<T> where T : class
{
    Task<T?> ObtenerPorIdAsync(int id);
    Task<IReadOnlyList<T>> ListarAsync(Expression<Func<T, bool>>? filtro = null);
    Task<bool> ExisteAsync(Expression<Func<T, bool>> filtro);
    Task AgregarAsync(T entidad);
    void Actualizar(T entidad);
    void Eliminar(T entidad);
}

public interface IRepositorioCompra : IRepositorio<Compra>
{
    /// <summary>Incluye Proveedor y Lote.</summary>
    Task<IReadOnlyList<Compra>> ListarPorLoteAsync(int loteId, bool incluirAnuladas = true);
    Task<IReadOnlyList<Compra>> ListarDesdeAsync(DateTime desde);
    Task<IReadOnlyList<Compra>> ListarPorProveedorAsync(int proveedorId);
    Task<IReadOnlyList<Compra>> ListarTodasAsync();
}

public interface IRepositorioLote : IRepositorio<Lote>
{
    Task<Lote?> ObtenerAbiertoAsync();
    Task<Lote?> ObtenerPorCodigoAsync(string codigo);
    /// <summary>Con compras (y sus proveedores), gastos y ventas (con comprador).</summary>
    Task<Lote?> ObtenerCompletoAsync(int id);
    Task<IReadOnlyList<Lote>> ListarCompletosAsync(Expression<Func<Lote, bool>>? filtro = null);
    Task<int> ContarDelAnioAsync(int anio);
    Task<IReadOnlyList<Lote>> ListarPorEstadoAsync(params EstadoLote[] estados);
}

public interface IRepositorioCaja : IRepositorio<CajaMovimiento>
{
    /// <summary>Considera movimientos agregados y aún no guardados (misma transacción, R8).</summary>
    Task<decimal> UltimoSaldoAsync();
    Task<IReadOnlyList<CajaMovimiento>> ListarRangoAsync(DateTime? desde, DateTime? hasta);
    Task<IReadOnlyList<CajaMovimiento>> ListarPorCajaDiaAsync(int cajaDiaId);
}

public interface IRepositorioCajaDia : IRepositorio<CajaDia>
{
    Task<CajaDia?> ObtenerAbiertaAsync();
    Task<CajaDia?> ObtenerPorFechaAsync(DateOnly fecha);
    Task<CajaDia?> UltimaAsync();
    Task<IReadOnlyList<CajaDia>> ListarRecientesAsync(int cantidad);
}

public interface IRepositorioCotizacion
{
    Task AgregarTickAsync(CotizacionTick tick);
    Task<CotizacionTick?> UltimoTickAsync(bool soloApi = false);
    Task<IReadOnlyList<CotizacionTick>> TicksAsync(DateTime desdeUtc, DateTime hastaUtc);
    Task<int> EliminarTicksAnterioresAsync(DateTime limiteUtc);
    Task<IReadOnlyList<CotizacionAgregada>> VelasAsync(Resolucion r, DateTime desdeUtc, DateTime hastaUtc);
    Task<CotizacionAgregada?> VelaAsync(Resolucion r, DateTime inicioUtc);
    Task<CotizacionAgregada?> UltimaVelaAsync(Resolucion r);
    Task<CotizacionTick?> PrimerTickAsync();
    Task AgregarVelaAsync(CotizacionAgregada vela);
    Task<CotizacionDiaria?> DiariaAsync(DateOnly fecha);
    Task<CotizacionDiaria?> DiariaAnteriorAsync(DateOnly fecha);
    Task GuardarDiariaAsync(CotizacionDiaria diaria);
}

public interface IUnidadDeTrabajo : IAsyncDisposable, IDisposable
{
    IRepositorioCompra Compras { get; }
    IRepositorioLote Lotes { get; }
    IRepositorio<Venta> Ventas { get; }
    IRepositorio<Gasto> Gastos { get; }
    IRepositorio<Proveedor> Proveedores { get; }
    IRepositorio<Comprador> Compradores { get; }
    IRepositorioCaja Caja { get; }
    IRepositorio<PaqueteImportado> Paquetes { get; }
    IRepositorioCotizacion Cotizaciones { get; }
    IRepositorio<Parametro> Parametros { get; }
    IRepositorio<Usuario> Usuarios { get; }
    IRepositorioCajaDia CajasDia { get; }

    Task<int> GuardarCambiosAsync();
    /// <summary>Todo o nada (R8). Llama a GuardarCambiosAsync al final de la operación.</summary>
    Task EjecutarEnTransaccionAsync(Func<Task> operacion);
    Task<T> EjecutarEnTransaccionAsync<T>(Func<Task<T>> operacion);
}

/// <summary>
/// La app de escritorio vive mucho tiempo: cada operación de negocio abre su propia unidad de trabajo
/// para no arrastrar entidades rastreadas entre pantallas.
/// </summary>
public interface IFabricaUnidadDeTrabajo
{
    IUnidadDeTrabajo Crear();
}

public interface IRespaldoBaseDatos
{
    /// <returns>Ruta del respaldo creado.</returns>
    Task<string> RespaldarAsync(string? carpetaNube = null, int conservar = 30);
    string RutaBaseDatos { get; }
    string CarpetaRespaldos { get; }
    DateTime? UltimoRespaldo();
}

public interface IInicializadorBaseDatos
{
    Task InicializarAsync();
}
