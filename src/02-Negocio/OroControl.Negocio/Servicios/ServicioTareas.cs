using OroControl.AccesoDatos.Contratos;
using OroControl.Negocio.Contratos;

namespace OroControl.Negocio.Servicios;

public sealed class ServicioMantenimiento(IInicializadorBaseDatos inicializador, IRespaldoBaseDatos respaldo,
    IServicioConfiguracion config) : IServicioMantenimiento
{
    public Task InicializarAsync() => inicializador.InicializarAsync();

    public async Task<string> RespaldarAhoraAsync()
        => await respaldo.RespaldarAsync((await config.ObtenerAsync()).CarpetaRespaldoNube);

    public DateTime? UltimoRespaldo() => respaldo.UltimoRespaldo();
    public string RutaBaseDatos => respaldo.RutaBaseDatos;
}

/// <summary>
/// Tareas de fondo mientras la app está abierta: sondeo de cotización (§7.8), agregación horaria (§7.9),
/// retención de ticks y respaldo diario (§5.3). El respaldo al cerrar lo dispara la presentación.
/// </summary>
public sealed class ServicioTareas(IServicioCotizacion cotizacion, IServicioAgregacion agregacion,
    IServicioMantenimiento mantenimiento, IServicioConfiguracion config, IReloj reloj) : IServicioTareas
{
    public async Task EjecutarAsync(CancellationToken ct)
    {
        await Intentar(agregacion.AgregarAsync);
        await Intentar(cotizacion.RefrescarAsync);

        var ultimoSondeo = reloj.AhoraUtc;
        var ultimaAgregacion = reloj.AhoraUtc;
        var ultimoMantenimiento = DateTime.MinValue;

        using var temporizador = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            var ahora = reloj.AhoraUtc;
            var intervalo = TimeSpan.FromMinutes((await config.ObtenerAsync()).IntervaloSondeoMinutos);

            if (ahora - ultimoSondeo >= intervalo)
            {
                ultimoSondeo = ahora;
                await Intentar(cotizacion.RefrescarAsync);
            }
            if (ahora - ultimaAgregacion >= TimeSpan.FromHours(1))
            {
                ultimaAgregacion = ahora;
                await Intentar(agregacion.AgregarAsync);
            }
            if (ahora - ultimoMantenimiento >= TimeSpan.FromHours(24))
            {
                ultimoMantenimiento = ahora;
                await Intentar(agregacion.AplicarRetencionAsync);
                var ultimo = mantenimiento.UltimoRespaldo();
                if (ultimo is null || reloj.Ahora - ultimo.Value >= TimeSpan.FromHours(24))
                    await Intentar(mantenimiento.RespaldarAhoraAsync);
            }
        }
        while (await temporizador.WaitForNextTickAsync(ct));
    }

    /// <summary>Una tarea de fondo que falla no debe tumbar la aplicación.</summary>
    private static async Task Intentar<T>(Func<Task<T>> tarea)
    {
        try { await tarea(); }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"[OroControl] Tarea de fondo falló: {e}");
        }
    }
}
