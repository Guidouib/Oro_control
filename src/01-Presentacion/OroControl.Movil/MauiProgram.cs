using Microsoft.Extensions.Logging;
using OroControl.Movil.Nucleo;
using OroControl.Movil.Vistas;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Servicios;
using ZXing.Net.Maui.Controls;

namespace OroControl.Movil;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>()
               .UseBarcodeReader();

        // Sin internet ni base de datos de la PC: solo el almacén local del viaje (§1).
        var ruta = Path.Combine(FileSystem.AppDataDirectory, "viaje.json");
        builder.Services.AddSingleton<IAlmacenViaje>(new AlmacenArchivoJson(ruta));
        builder.Services.AddSingleton(sp => new ServicioViaje(sp.GetRequiredService<IAlmacenViaje>()));
        builder.Services.AddSingleton<IServicioQr, ServicioQr>();
        builder.Services.AddSingleton<ViajeViewModel>();

        builder.Services.AddTransient<ResumenPage>();
        builder.Services.AddTransient<RecibirLotePage>();
        builder.Services.AddTransient<GastosPage>();
        builder.Services.AddTransient<VentaPage>();
        builder.Services.AddTransient<RetornoPage>();
#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
