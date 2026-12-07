using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using OroControl.Escritorio.Infraestructura;
using OroControl.Escritorio.ViewModels;
using OroControl.Negocio;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Servicios;
using OroControl.Escritorio.Vistas;

namespace OroControl.Escritorio;

public partial class App : Application
{
    private ServiceProvider? _servicios;
    private readonly CancellationTokenSource _cancelacion = new();
    private Task? _tareas;

    public static IServiceProvider Servicios => ((App)Current)._servicios!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var cultura = CultureInfo.GetCultureInfo("es-PE");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = cultura;
        Thread.CurrentThread.CurrentCulture = Thread.CurrentThread.CurrentUICulture = cultura;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(cultura.IetfLanguageTag)));
        DispatcherUnhandledException += AlFallar;

        // SQL Server según appsettings.json; --demo y OROCONTROL_DB usan SQLite sin tocar la base real.
        ConfiguracionArranque arranque;
        try
        {
            arranque = ConfiguracionArranque.Resolver(e.Args);
            _servicios = Registrar(new ServiceCollection(), arranque).BuildServiceProvider();
            await _servicios.GetRequiredService<IServicioMantenimiento>().InicializarAsync();
            if (arranque.Demo) await _servicios.GetRequiredService<SembradorDemo>().SembrarAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"No se pudo abrir la base de datos.\n\n{ex.Message}", "OroControl", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        // Inicio de sesión: todo lo que se registre queda a nombre de este usuario. En demo ingresa solo.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;   // que cerrar el login no cierre la app antes de tiempo
        var usuarios = _servicios.GetRequiredService<IServicioUsuario>();
        var usuario = arranque.Demo ? await usuarios.IniciarSesionDemoAsync() : null;
        try { usuario ??= await LoginWindow.MostrarAsync(usuarios); }
        catch (Exception ex)
        {
            MessageBox.Show($"No se pudo iniciar sesión.\n\n{ex.Message}", "OroControl", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        if (usuario is null) { Shutdown(); return; }

        var ventana = new MainWindow { DataContext = _servicios.GetRequiredService<ShellViewModel>() };
        MainWindow = ventana;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        ventana.Show();
        await _servicios.GetRequiredService<ShellViewModel>().IniciarAsync();

        _tareas = Task.Run(() => _servicios.GetRequiredService<IServicioTareas>().EjecutarAsync(_cancelacion.Token));

        // Verificación visual: OROCONTROL_CAPTURAS=<carpeta> recorre las pantallas, las guarda como PNG y cierra.
        if (Environment.GetEnvironmentVariable("OROCONTROL_CAPTURAS") is { Length: > 0 } carpeta)
            await CapturarPantallasAsync(ventana, carpeta);
    }

    /// <summary>Cerrar sesión: oculta la ventana, pide otro usuario y vuelve a Inicio. Si se cancela, cierra la app.</summary>
    public async Task CambiarUsuarioAsync()
    {
        var usuarios = _servicios!.GetRequiredService<IServicioUsuario>();
        var anterior = usuarios.Actual?.NombreUsuario;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        MainWindow?.Hide();
        usuarios.CerrarSesion();
        var usuario = await LoginWindow.MostrarAsync(usuarios, anterior);
        if (usuario is null) { Shutdown(); return; }
        MainWindow?.Show();
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        await _servicios!.GetRequiredService<ShellViewModel>().IniciarAsync();
    }

    private async Task CapturarPantallasAsync(MainWindow ventana, string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var shell = _servicios!.GetRequiredService<ShellViewModel>();
        string[] pantallas = [nameof(InicioViewModel), nameof(CompraViewModel), nameof(LotesViewModel), nameof(CotizacionViewModel),
            nameof(GraficoViewModel), nameof(ProveedoresViewModel), nameof(CajaViewModel), nameof(LiquidacionViewModel),
            nameof(TransferenciaViewModel), nameof(ReportesViewModel), nameof(ConfiguracionViewModel), nameof(UsuariosViewModel)];
        foreach (var p in pantallas)
        {
            shell.NavegarCommand.Execute(p);
            await Task.Delay(2500);
            ventana.UpdateLayout();
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)ventana.ActualWidth, (int)ventana.ActualHeight, 96, 96,
                System.Windows.Media.PixelFormats.Pbgra32);
            rtb.Render(ventana);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            await using var f = File.Create(Path.Combine(carpeta, $"{p.Replace("ViewModel", "")}.png"));
            png.Save(f);
        }
        Shutdown();
    }

    private static ServiceCollection Registrar(ServiceCollection s, ConfiguracionArranque arranque)
    {
        // negocio + acceso a datos, sin que la presentación conozca AccesoDatos
        s.AgregarOroControl(arranque.CadenaSqlServer, arranque.RutaSqlite);
        s.AddSingleton<IDialogos, Dialogos>();
        s.AddSingleton<Notificaciones>();
        s.AddSingleton<ShellViewModel>();
        s.AddSingleton<INavegador>(sp => sp.GetRequiredService<ShellViewModel>());
        s.AddTransient<InicioViewModel>();
        s.AddTransient<CompraViewModel>();
        s.AddTransient<LotesViewModel>();
        s.AddTransient<CotizacionViewModel>();
        s.AddTransient<GraficoViewModel>();
        s.AddTransient<ProveedoresViewModel>();
        s.AddTransient<CajaViewModel>();
        s.AddTransient<LiquidacionViewModel>();
        s.AddTransient<TransferenciaViewModel>();
        s.AddTransient<ReportesViewModel>();
        s.AddTransient<ConfiguracionViewModel>();
        s.AddTransient<UsuariosViewModel>();
        return s;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _cancelacion.Cancel();
        // §5.3: respaldo al cerrar la aplicación. Task.Run evita el interbloqueo de esperar en el hilo de UI
        // una tarea cuyas continuaciones quieren volver a ese mismo hilo.
        try
        {
            var mantenimiento = _servicios?.GetRequiredService<IServicioMantenimiento>();
            if (mantenimiento is not null) Task.Run(mantenimiento.RespaldarAhoraAsync).Wait(TimeSpan.FromSeconds(10));
        }
        catch { /* el respaldo diario lo cubrirá */ }
        _servicios?.Dispose();
        base.OnExit(e);
    }

    private void AlFallar(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _servicios?.GetService<Notificaciones>()?.Error("Error inesperado", e.Exception.Message);
        e.Handled = true;
    }
}
