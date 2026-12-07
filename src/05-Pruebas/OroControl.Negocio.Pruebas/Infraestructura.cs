using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OroControl.AccesoDatos;
using OroControl.AccesoDatos.Contexto;
using OroControl.AccesoDatos.Contratos;
using OroControl.Comun.Cotizaciones;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Servicios;

namespace OroControl.Negocio.Pruebas;

public sealed class RelojFijo(DateTime ahora) : IReloj
{
    public DateTime Ahora { get; set; } = ahora;
    public DateTime AhoraUtc => DateTime.SpecifyKind(Ahora.AddHours(5), DateTimeKind.Utc); // Lima = UTC-5
    public void Avanzar(TimeSpan t) => Ahora += t;
}

/// <summary>
/// Base de cada prueba. Por defecto, SQLite en memoria (rápido, sin servidor).
/// Con <c>OROCONTROL_PRUEBAS_SQLSERVER=&lt;cadena&gt;</c> todas las pruebas corren contra SQL Server, sobre una
/// base creada con database/OroControl_SqlServer2022.sql: se vacía antes de cada prueba. ¡Nunca apuntar a la base real!
/// </summary>
public sealed class BaseEnMemoria : IDbContextFactory<ContextoOro>, IAsyncDisposable
{
    public static readonly string? CadenaSqlServer = Environment.GetEnvironmentVariable("OROCONTROL_PRUEBAS_SQLSERVER");

    private readonly SqliteConnection? _conexion;
    private readonly DbContextOptions<ContextoOro> _opciones;

    public BaseEnMemoria(InterceptorAuditoria? auditoria = null)
    {
        if (CadenaSqlServer is { Length: > 0 } cadena)
        {
            var b = new DbContextOptionsBuilder<ContextoOro>().UseSqlServer(cadena);
            if (auditoria is not null) b.AddInterceptors(auditoria);
            _opciones = b.Options;
            using var ctx = CreateDbContext();
            ctx.Database.ExecuteSqlRaw(VaciarSqlServer);
            return;
        }

        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        var bs = new DbContextOptionsBuilder<ContextoOro>().UseSqlite(_conexion);
        if (auditoria is not null) bs.AddInterceptors(auditoria);
        _opciones = bs.Options;
        using var c = CreateDbContext();
        c.Database.Migrate();
    }

    public ContextoOro CreateDbContext() => new(_opciones);
    public ValueTask DisposeAsync() => _conexion?.DisposeAsync() ?? ValueTask.CompletedTask;

    /// <summary>Deja la base como recién creada (catálogos intactos) y reinicia los Id en 1.</summary>
    private const string VaciarSqlServer = """
        DELETE FROM dbo.CajaMovimiento; DELETE FROM dbo.Venta; DELETE FROM dbo.Gasto; DELETE FROM dbo.Compra; DELETE FROM dbo.CajaDia;
        DELETE FROM dbo.Lote; DELETE FROM dbo.Proveedor; DELETE FROM dbo.Comprador; DELETE FROM dbo.PaqueteImportado;
        DELETE FROM dbo.CotizacionTick; DELETE FROM dbo.CotizacionAgregada; DELETE FROM dbo.CotizacionDiaria; DELETE FROM dbo.Parametro;
        DELETE FROM dbo.Usuario;
        DECLARE @t sysname, @sql nvarchar(400);
        DECLARE c CURSOR LOCAL FAST_FORWARD FOR
            SELECT OBJECT_NAME(object_id) FROM sys.identity_columns WHERE last_value IS NOT NULL AND OBJECTPROPERTY(object_id, 'IsUserTable') = 1;
        OPEN c; FETCH NEXT FROM c INTO @t;
        WHILE @@FETCH_STATUS = 0
        BEGIN
            SET @sql = N'DBCC CHECKIDENT (''dbo.' + @t + N''', RESEED, 0) WITH NO_INFOMSGS;'; EXEC (@sql);
            FETCH NEXT FROM c INTO @t;
        END
        CLOSE c; DEALLOCATE c;
        """;
}

public sealed class ProveedorFalso(decimal? precio, string nombre = "Falso", int prioridad = 1) : IProveedorCotizacion
{
    public decimal? Precio { get; set; } = precio;
    public int Llamadas { get; private set; }
    public string Nombre => nombre;
    public int Prioridad => prioridad;
    public Task<CotizacionDto?> ObtenerActualAsync(CancellationToken ct = default)
    {
        Llamadas++;
        return Task.FromResult(Precio is { } p ? new CotizacionDto(p, p - 2, p, null, null, DateTime.UtcNow, Nombre) : null);
    }
}

public sealed class TipoCambioFalso(decimal? tc) : IProveedorTipoCambio
{
    public string Nombre => "TC falso";
    public Task<decimal?> ObtenerUsdPenAsync(CancellationToken ct = default) => Task.FromResult(tc);
}

public sealed class FuentesFalsas(params IProveedorCotizacion[] proveedores) : IFuentesCotizacion
{
    public decimal? TipoCambio { get; set; } = 3.75m;
    public Task<IReadOnlyList<IProveedorCotizacion>> ProveedoresAsync() => Task.FromResult<IReadOnlyList<IProveedorCotizacion>>(proveedores);
    public Task<IProveedorTipoCambio?> TipoCambioAsync() => Task.FromResult<IProveedorTipoCambio?>(new TipoCambioFalso(TipoCambio));
}

/// <summary>Arma todos los servicios reales sobre una base en memoria.</summary>
public sealed class Entorno : IAsyncDisposable
{
    /// <summary>Sesión compartida con el interceptor: lo que ServicioUsuario fija aquí queda como autor de cada fila.</summary>
    public SesionUsuario Sesion { get; } = new();
    public BaseEnMemoria Base { get; }
    public RelojFijo Reloj { get; } = new(new DateTime(2026, 11, 15, 10, 0, 0));
    public IFabricaUnidadDeTrabajo Fabrica { get; }
    public ServicioConfiguracion Config { get; }
    public FuentesFalsas Fuentes { get; }
    public ProveedorFalso Principal { get; } = new(3885.40m, "Principal", 1);
    public ProveedorFalso Respaldo { get; } = new(null, "Respaldo", 2);
    public ServicioCotizacion Cotizacion { get; }
    public ServicioCompra Compras { get; }
    public ServicioLote Lotes { get; }
    public ServicioVenta Ventas { get; }
    public ServicioGasto Gastos { get; }
    public ServicioLiquidacion Liquidacion { get; }
    public ServicioCaja Caja { get; }
    public ServicioPaquete Paquetes { get; }
    public ServicioProveedor Proveedores { get; }
    public ServicioReportes Reportes { get; }
    public ServicioExposicion Exposicion { get; }
    public ServicioAgregacion Agregacion { get; }
    public ServicioSerieCotizacion Serie { get; }
    public ServicioCajaDiaria CajaDiaria { get; }
    public ServicioUsuario Usuarios { get; }

    public Entorno()
    {
        Base = new BaseEnMemoria(new InterceptorAuditoria(Sesion));
        Fabrica = new FabricaUnidadDeTrabajo(Base);
        Config = new ServicioConfiguracion(Fabrica);
        Fuentes = new FuentesFalsas(Principal, Respaldo);
        Cotizacion = new ServicioCotizacion(Fabrica, Reloj, Fuentes, Config);
        Compras = new ServicioCompra(Fabrica, Reloj, Config);
        Lotes = new ServicioLote(Fabrica, Reloj);
        Ventas = new ServicioVenta(Fabrica, Reloj);
        Gastos = new ServicioGasto(Fabrica, Reloj);
        Liquidacion = new ServicioLiquidacion(Fabrica, Reloj, Config);
        Caja = new ServicioCaja(Fabrica, Reloj);
        Paquetes = new ServicioPaquete(Fabrica, Reloj, Config, Cotizacion, new ServicioQr());
        Proveedores = new ServicioProveedor(Fabrica);
        Reportes = new ServicioReportes(Fabrica, Reloj, Cotizacion, Config);
        Exposicion = new ServicioExposicion(Fabrica, Reloj, Cotizacion, Config);
        Agregacion = new ServicioAgregacion(Fabrica, Reloj);
        Serie = new ServicioSerieCotizacion(Fabrica);
        CajaDiaria = new ServicioCajaDiaria(Fabrica, Reloj);
        Usuarios = new ServicioUsuario(Fabrica, Reloj, Sesion);
    }

    /// <summary>Las compras exigen la caja del día abierta (R11): la abre con el saldo actual si hace falta.</summary>
    public async Task AsegurarCajaAbiertaAsync()
    {
        if (await CajaDiaria.ObtenerAbiertaAsync() is not null) return;
        await CajaDiaria.AbrirAsync(await Caja.SaldoAsync(), null);
    }

    public async Task<int> CrearProveedorAsync(string nombre = "Juan Mamani")
        => (await Proveedores.GuardarAsync(new GuardarProveedorDto(0, nombre, "12345678", null, "Puno", null, true, null))).Id;

    public async Task<ResultadoCompraDto> ComprarAsync(int proveedorId, decimal peso = 152.43m, decimal ley = 0.9m,
        decimal precio = 320m, decimal? spot = 3885.40m, string moneda = Monedas.PEN, decimal tc = 3.75m)
    {
        await AsegurarCajaAbiertaAsync();
        return await Compras.RegistrarAsync(new NuevaCompraDto(proveedorId, Reloj.Ahora, peso, ley, false, MetodoLey.Toque,
            precio, moneda, tc, spot, null, null));
    }

    public ValueTask DisposeAsync() => Base.DisposeAsync();
}
