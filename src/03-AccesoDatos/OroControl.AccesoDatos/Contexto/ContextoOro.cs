using Microsoft.EntityFrameworkCore;
using OroControl.AccesoDatos.Contexto.Configuraciones;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;

namespace OroControl.AccesoDatos.Contexto;

/// <summary>
/// Un solo modelo para dos motores:
/// <list type="bullet">
/// <item><b>SQL Server</b> (producción): el esquema lo crea <c>database/OroControl_SqlServer2022.sql</c>, no las
/// migraciones. Aquí solo se describen sus tipos exactos (DECIMAL, TINYINT, DATETIME2(3), largos de texto).</item>
/// <item><b>SQLite</b> (modo demo y pruebas): esquema por migraciones de EF, decimales como TEXT (§8).</item>
/// </list>
/// </summary>
public class ContextoOro(DbContextOptions<ContextoOro> opciones) : DbContext(opciones)
{
    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<Comprador> Compradores => Set<Comprador>();
    public DbSet<Lote> Lotes => Set<Lote>();
    public DbSet<Compra> Compras => Set<Compra>();
    public DbSet<Venta> Ventas => Set<Venta>();
    public DbSet<Gasto> Gastos => Set<Gasto>();
    public DbSet<CajaMovimiento> CajaMovimientos => Set<CajaMovimiento>();
    public DbSet<PaqueteImportado> PaquetesImportados => Set<PaqueteImportado>();
    public DbSet<CotizacionTick> CotizacionTicks => Set<CotizacionTick>();
    public DbSet<CotizacionAgregada> CotizacionesAgregadas => Set<CotizacionAgregada>();
    public DbSet<CotizacionDiaria> CotizacionesDiarias => Set<CotizacionDiaria>();
    public DbSet<Parametro> Parametros => Set<Parametro>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<CajaDia> CajasDia => Set<CajaDia>();

    public bool EsSqlServer => Database.ProviderName == "Microsoft.EntityFrameworkCore.SqlServer";

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.ApplyConfigurationsFromAssembly(typeof(ContextoOro).Assembly);
        if (EsSqlServer) MapeoSqlServer.Aplicar(mb);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder cb)
    {
        if (EsSqlServer)
        {
            // Los enums son TINYINT con FK a su catálogo (CatEstadoLote, CatMetodoLey…).
            cb.Properties<EstadoLote>().HaveConversion<byte>();
            cb.Properties<MetodoLey>().HaveConversion<byte>();
            cb.Properties<CategoriaGasto>().HaveConversion<byte>();
            cb.Properties<OrigenRegistro>().HaveConversion<byte>();
            cb.Properties<TipoMovimientoCaja>().HaveConversion<byte>();
            cb.Properties<Resolucion>().HaveConversion<byte>();
            cb.Properties<OrigenCotizacion>().HaveConversion<byte>();
            cb.Properties<RolUsuario>().HaveConversion<byte>();
            cb.Properties<EstadoCajaDia>().HaveConversion<byte>();
            // DATETIME2(3) en todas las fechas; los decimales llevan su precisión exacta en MapeoSqlServer.
            cb.Properties<DateTime>().HavePrecision(3);
            cb.Properties<DateTime?>().HavePrecision(3);
            cb.Properties<decimal>().HavePrecision(19, 4);
            cb.Properties<decimal?>().HavePrecision(19, 4);
            return;
        }

        // §8: SQLite no tiene decimal exacto: se guardan como TEXT, nunca REAL.
        cb.Properties<decimal>().HaveConversion<string>();
        cb.Properties<decimal?>().HaveConversion<string>();
    }
}
