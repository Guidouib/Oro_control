using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;
using OroControl.AccesoDatos.Contexto;
using OroControl.AccesoDatos.Contratos;
using OroControl.AccesoDatos.Respaldo;

namespace OroControl.AccesoDatos;

public enum MotorBaseDatos { SqlServer, Sqlite }

public sealed class OpcionesBaseDatos
{
    /// <summary>§5.2: %LOCALAPPDATA%\OroControl\orocontrol.db (solo SQLite: modo demo, pruebas, sin servidor).</summary>
    public static string RutaPorDefecto => Path.Combine(CarpetaApp, "orocontrol.db");

    /// <summary>%LOCALAPPDATA%\OroControl: respaldos y archivos locales de la app.</summary>
    public static string CarpetaApp => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OroControl");

    public MotorBaseDatos Motor { get; init; } = MotorBaseDatos.Sqlite;

    /// <summary>SQL Server: cadena de conexión completa.</summary>
    public string? CadenaConexion { get; init; }

    /// <summary>SQLite: ruta del archivo.</summary>
    public string RutaArchivo { get; init; } = RutaPorDefecto;

    public static OpcionesBaseDatos SqlServer(string cadena) => new() { Motor = MotorBaseDatos.SqlServer, CadenaConexion = cadena };
    public static OpcionesBaseDatos Sqlite(string? ruta = null) => new() { Motor = MotorBaseDatos.Sqlite, RutaArchivo = ruta ?? RutaPorDefecto };

    /// <summary>Lo que se muestra en Configuración: "SQL Server · GUIDO\GUIDO · BD_…" o la ruta del archivo.</summary>
    public string Descripcion
    {
        get
        {
            if (Motor == MotorBaseDatos.Sqlite) return $"SQLite · {RutaArchivo}";
            var b = new SqlConnectionStringBuilder(CadenaConexion);
            return $"SQL Server · {b.DataSource} · {b.InitialCatalog}";
        }
    }
}

public static class RegistroAccesoDatos
{
    public static IServiceCollection AgregarAccesoDatos(this IServiceCollection servicios, OpcionesBaseDatos? opciones = null)
    {
        opciones ??= OpcionesBaseDatos.Sqlite();
        servicios.AddSingleton(opciones);
        servicios.AddSingleton<SesionUsuario>();
        servicios.AddSingleton<IUsuarioActual>(sp => sp.GetRequiredService<SesionUsuario>());
        servicios.AddSingleton<InterceptorAuditoria>();

        if (opciones.Motor == MotorBaseDatos.SqlServer)
        {
            if (string.IsNullOrWhiteSpace(opciones.CadenaConexion))
                throw new InvalidOperationException("Falta la cadena de conexión de SQL Server.");
            // Sin EnableRetryOnFailure: es incompatible con las transacciones explícitas de la unidad de trabajo (R8).
            servicios.AddDbContextFactory<ContextoOro>((sp, o) => o.UseSqlServer(opciones.CadenaConexion, s => s.CommandTimeout(30))
                .AddInterceptors(sp.GetRequiredService<InterceptorAuditoria>()));
            servicios.AddSingleton<IRespaldoBaseDatos, RespaldoSqlServer>();
            servicios.AddSingleton<IInicializadorBaseDatos, InicializadorSqlServer>();
        }
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(opciones.RutaArchivo)!);
            servicios.AddDbContextFactory<ContextoOro>((sp, o) => o.UseSqlite($"Data Source={opciones.RutaArchivo}")
                .AddInterceptors(sp.GetRequiredService<InterceptorAuditoria>()));
            servicios.AddSingleton<IRespaldoBaseDatos, ServicioRespaldo>();
            servicios.AddSingleton<IInicializadorBaseDatos, InicializadorBaseDatos>();
        }

        servicios.AddSingleton<IFabricaUnidadDeTrabajo, FabricaUnidadDeTrabajo>();
        return servicios;
    }
}

/// <summary>SQLite (§5.2): migraciones aplicadas al iniciar la app.</summary>
public sealed class InicializadorBaseDatos(IDbContextFactory<ContextoOro> fabrica) : IInicializadorBaseDatos
{
    public async Task InicializarAsync()
    {
        await using var ctx = await fabrica.CreateDbContextAsync();
        await ctx.Database.MigrateAsync();
        // WAL: lecturas concurrentes con escritura y menor riesgo de bloqueo.
        await ctx.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
    }
}

/// <summary>
/// SQL Server: el esquema lo crea el script <c>database/OroControl_SqlServer2022.sql</c>, nunca la app.
/// Al iniciar solo se comprueba que el servidor responde y que están todas las tablas, con un mensaje claro si no.
/// </summary>
public sealed class InicializadorSqlServer(IDbContextFactory<ContextoOro> fabrica, OpcionesBaseDatos opciones) : IInicializadorBaseDatos
{
    public static readonly string[] TablasRequeridas =
    [
        "Proveedor", "Comprador", "Lote", "Compra", "Venta", "Gasto", "CajaMovimiento", "PaqueteImportado",
        "CotizacionTick", "CotizacionAgregada", "CotizacionDiaria", "Parametro", "Usuario", "CajaDia",
        "CatMoneda", "CatEstadoLote", "CatMetodoLey", "CatCategoriaGasto", "CatOrigenRegistro",
        "CatTipoMovimientoCaja", "CatResolucion", "CatOrigenCotizacion", "CatRolUsuario", "CatEstadoCajaDia",
    ];

    public async Task InicializarAsync()
    {
        var b = new SqlConnectionStringBuilder(opciones.CadenaConexion);
        await using var ctx = await fabrica.CreateDbContextAsync();
        List<string> existentes;
        try
        {
            existentes = await ctx.Database
                .SqlQueryRaw<string>("SELECT name AS Value FROM sys.tables WHERE schema_id = SCHEMA_ID('dbo')")
                .ToListAsync();
        }
        catch (SqlException ex)
        {
            throw new InvalidOperationException(
                $"No se pudo conectar a SQL Server.\n\nServidor: {b.DataSource}\nBase de datos: {b.InitialCatalog}\n\n" +
                $"Revisa que el servicio de SQL Server esté iniciado y que la cadena de conexión de appsettings.json sea correcta.\n\nDetalle: {ex.Message}", ex);
        }

        var faltan = TablasRequeridas.Except(existentes, StringComparer.OrdinalIgnoreCase).ToList();
        if (faltan.Count > 0)
            throw new InvalidOperationException(
                $"La base {b.InitialCatalog} en {b.DataSource} no tiene el esquema de OroControl " +
                $"(faltan {faltan.Count} tablas: {string.Join(", ", faltan.Take(5))}{(faltan.Count > 5 ? "…" : "")}).\n\n" +
                (faltan.Count <= 4 && faltan.All(t => t is "Usuario" or "CajaDia" or "CatRolUsuario" or "CatEstadoCajaDia")
                    ? "Falta aplicar database\\cambios\\2026-12-01_Usuarios_CajaDiaria.sql en esa base."
                    : "Ejecuta database\\OroControl_SqlServer2022.sql en esa base."));
    }
}

/// <summary>Usado solo por "dotnet ef migrations add" (las migraciones son de SQLite).</summary>
public sealed class FabricaDisenio : IDesignTimeDbContextFactory<ContextoOro>
{
    public ContextoOro CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ContextoOro>().UseSqlite("Data Source=disenio.db").Options);
}
