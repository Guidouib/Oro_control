using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Escritorio.Infraestructura;
using OroControl.Negocio.Contratos;

namespace OroControl.Escritorio.ViewModels;

public sealed partial class ShellViewModel : ObservableObject, INavegador
{
    private readonly IServiceProvider _sp;
    private readonly IServicioCotizacion _cotizacion;
    private readonly IServicioConfiguracion _config;
    private readonly IServicioUsuario _usuarios;
    private readonly DispatcherTimer _reloj = new() { Interval = TimeSpan.FromSeconds(1) };

    public Notificaciones Notificaciones { get; }

    [ObservableProperty] private PaginaVM? _actual;
    [ObservableProperty] private string _seccion = nameof(InicioViewModel);
    [ObservableProperty] private DateTime _ahora = DateTime.Now;
    [ObservableProperty] private EstadoFrescura _frescura = EstadoFrescura.SinConexion;
    [ObservableProperty] private string _detalleConexion = "Consultando cotización…";
    [ObservableProperty] private string _usuario = "";
    [ObservableProperty] private string _rol = "";
    [ObservableProperty] private bool _esAdministrador;

    /// <summary>Pie del menú: en qué motor están los datos.</summary>
    public string PieBaseDatos { get; }

    public ShellViewModel(IServiceProvider sp, IServicioCotizacion cotizacion, IServicioConfiguracion config,
        IServicioUsuario usuarios, Notificaciones notificaciones)
    {
        _sp = sp; _cotizacion = cotizacion; _config = config; _usuarios = usuarios; Notificaciones = notificaciones;
        _usuarios.SesionCambiada += (_, _) => Application.Current?.Dispatcher.BeginInvoke(ActualizarUsuario);
        // "SQL Server · GUIDO\GUIDO · BD_…" → "SQL Server"; "SQLite · ruta" → "SQLite (archivo local)".
        var motor = (sp.GetService(typeof(IServicioMantenimiento)) as IServicioMantenimiento)?.RutaBaseDatos.Split(" · ")[0];
        PieBaseDatos = (motor == "SQLite" ? "SQLite (archivo local)" : motor ?? "Base de datos") + " · respaldo automático diario";
        _reloj.Tick += (_, _) => Ahora = DateTime.Now;
        _cotizacion.CotizacionActualizada += (_, c) => Application.Current?.Dispatcher.BeginInvoke(() => ActualizarConexion(c));
    }

    public async Task IniciarAsync()
    {
        _reloj.Start();
        ActualizarUsuario();
        Ir<InicioViewModel>();
        ActualizarConexion(await _cotizacion.ObtenerVigenteAsync());
    }

    private void ActualizarUsuario()
    {
        var u = _usuarios.Actual;
        Usuario = u?.NombreCompleto ?? "";
        Rol = u is null ? "" : Negocio.Servicios.Etiquetas.Rol(u.Rol);
        EsAdministrador = u?.EsAdministrador == true;
    }

    [RelayCommand]
    private async Task CerrarSesion()
    {
        Actual?.AlSalir();
        Actual = null;
        await ((App)Application.Current).CambiarUsuarioAsync();
    }

    private void ActualizarConexion(CotizacionVigenteDto c)
    {
        Frescura = c.Frescura;
        DetalleConexion = c.Disponible
            ? $"{c.Fuente} · {Formato.Antiguedad(c.FechaHora)}"
            : "Sin cotización disponible";
    }

    [RelayCommand]
    private void Navegar(string destino)
    {
        switch (destino)
        {
            case nameof(InicioViewModel): Ir<InicioViewModel>(); break;
            case nameof(CompraViewModel): Ir<CompraViewModel>(); break;
            case nameof(LotesViewModel): Ir<LotesViewModel>(); break;
            case nameof(CotizacionViewModel): Ir<CotizacionViewModel>(); break;
            case nameof(GraficoViewModel): Ir<GraficoViewModel>(); break;
            case nameof(ProveedoresViewModel): Ir<ProveedoresViewModel>(); break;
            case nameof(CajaViewModel): Ir<CajaViewModel>(); break;
            case nameof(LiquidacionViewModel): Ir<LiquidacionViewModel>(); break;
            case nameof(TransferenciaViewModel): Ir<TransferenciaViewModel>(); break;
            case nameof(ReportesViewModel): Ir<ReportesViewModel>(); break;
            case nameof(ConfiguracionViewModel): Ir<ConfiguracionViewModel>(); break;
            case nameof(UsuariosViewModel): Ir<UsuariosViewModel>(); break;
        }
    }

    public async void Ir<T>(object? parametro = null) where T : PaginaVM
    {
        Actual?.AlSalir();
        var vm = _sp.GetRequiredService<T>();
        Seccion = typeof(T).Name;
        Actual = vm;
        try { await vm.AlCargarAsync(parametro); }
        catch (Exception e) { Notificaciones.Error("No se pudo cargar la pantalla", e.Message); }
    }
}
