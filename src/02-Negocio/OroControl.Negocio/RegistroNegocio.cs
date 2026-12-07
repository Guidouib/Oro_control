using Microsoft.Extensions.DependencyInjection;
using OroControl.AccesoDatos;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Servicios;

namespace OroControl.Negocio;

/// <summary>
/// Único punto de registro que usa la presentación. Registra también el acceso a datos, de modo que la
/// presentación nunca necesita referenciar OroControl.AccesoDatos (§2.2).
/// </summary>
public static class RegistroNegocio
{
    /// <param name="cadenaSqlServer">Si viene, la app usa SQL Server (producción).</param>
    /// <param name="rutaSqlite">Si no hay cadena de SQL Server: archivo SQLite (modo demo, pruebas). Null = ruta por defecto.</param>
    public static IServiceCollection AgregarOroControl(this IServiceCollection s, string? cadenaSqlServer = null, string? rutaSqlite = null)
    {
        s.AgregarAccesoDatos(string.IsNullOrWhiteSpace(cadenaSqlServer)
            ? OpcionesBaseDatos.Sqlite(rutaSqlite)
            : OpcionesBaseDatos.SqlServer(cadenaSqlServer));
        s.AddHttpClient("cotizacion");

        s.AddSingleton<IReloj, RelojSistema>();
        s.AddSingleton<IServicioConfiguracion, ServicioConfiguracion>();
        s.AddSingleton<IFuentesCotizacion, FuentesCotizacionConfiguradas>();
        s.AddSingleton<IServicioCotizacion, ServicioCotizacion>();   // singleton: mantiene la caché de 5 min
        s.AddSingleton<IServicioSerieCotizacion, ServicioSerieCotizacion>();
        s.AddSingleton<IServicioAgregacion, ServicioAgregacion>();
        s.AddSingleton<IServicioExposicion, ServicioExposicion>();
        s.AddSingleton<IServicioQr, ServicioQr>();
        s.AddSingleton<IServicioCompra, ServicioCompra>();
        s.AddSingleton<IServicioLote, ServicioLote>();
        s.AddSingleton<IServicioVenta, ServicioVenta>();
        s.AddSingleton<IServicioGasto, ServicioGasto>();
        s.AddSingleton<IServicioLiquidacion, ServicioLiquidacion>();
        s.AddSingleton<IServicioCaja, ServicioCaja>();
        s.AddSingleton<IServicioCajaDiaria, ServicioCajaDiaria>();
        s.AddSingleton<IServicioUsuario, ServicioUsuario>();
        s.AddSingleton<IServicioProveedor, ServicioProveedor>();
        s.AddSingleton<IServicioPaquete, ServicioPaquete>();
        s.AddSingleton<IServicioReportes, ServicioReportes>();
        s.AddSingleton<IServicioMantenimiento, ServicioMantenimiento>();
        s.AddSingleton<IServicioTareas, ServicioTareas>();
        s.AddSingleton<SembradorDemo>();
        return s;
    }
}
