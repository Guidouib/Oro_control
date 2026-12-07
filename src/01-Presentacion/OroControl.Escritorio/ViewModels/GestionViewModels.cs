using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Escritorio.Infraestructura;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Servicios;

namespace OroControl.Escritorio.ViewModels;

/// <summary>§7.10: rango visible → resolución recomendada → velas, con debounce de 150 ms.</summary>
public sealed partial class GraficoViewModel : PaginaVM
{
    private readonly IServicioSerieCotizacion _serie;
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(150) };

    [ObservableProperty] private DateTime _desde = DateTime.UtcNow.AddDays(-1);
    [ObservableProperty] private DateTime _hasta = DateTime.UtcNow;
    [ObservableProperty] private Resolucion _resolucion = Resolucion.M15;
    [ObservableProperty] private IReadOnlyList<VelaDto> _velas = [];
    [ObservableProperty] private decimal? _cierreAnterior;
    [ObservableProperty] private bool _comoVelas;
    [ObservableProperty] private string _rango = "1D";

    public decimal? Ultimo => Velas.Count > 0 ? Velas[^1].Cierre : null;
    public decimal? Maximo => Velas.Count > 0 ? Velas.Max(v => v.Maximo) : null;
    public decimal? Minimo => Velas.Count > 0 ? Velas.Min(v => v.Minimo) : null;
    public string TextoResolucion => Resolucion switch
    {
        Resolucion.M1 => "1 minuto", Resolucion.M5 => "5 minutos", Resolucion.M15 => "15 minutos", Resolucion.H1 => "1 hora",
        Resolucion.H4 => "4 horas", Resolucion.D1 => "1 día", Resolucion.S1 => "1 semana", _ => "1 mes",
    };

    public GraficoViewModel(IServicioSerieCotizacion serie, Notificaciones n) : base(n)
    {
        _serie = serie;
        _debounce.Tick += async (_, _) => { _debounce.Stop(); await Cargar(); };
    }

    public override Task AlCargarAsync(object? parametro) => ElegirRango("1D");

    partial void OnDesdeChanged(DateTime value) => Reprogramar();
    partial void OnHastaChanged(DateTime value) => Reprogramar();
    partial void OnVelasChanged(IReadOnlyList<VelaDto> value)
    {
        OnPropertyChanged(nameof(Ultimo)); OnPropertyChanged(nameof(Maximo)); OnPropertyChanged(nameof(Minimo));
    }
    partial void OnResolucionChanged(Resolucion value) => OnPropertyChanged(nameof(TextoResolucion));

    /// <summary>Evita una consulta por cada paso de la rueda.</summary>
    private void Reprogramar()
    {
        if (_fijandoRango) return;   // los botones de rango cargan de inmediato
        _debounce.Stop(); _debounce.Start();
    }

    private bool _fijandoRango;

    [RelayCommand]
    private Task ElegirRango(string rango)
    {
        Rango = rango;
        var ahora = DateTime.UtcNow;
        var dur = rango switch
        {
            "1S" => TimeSpan.FromDays(7), "1M" => TimeSpan.FromDays(30), "3M" => TimeSpan.FromDays(91),
            "6M" => TimeSpan.FromDays(182), "1A" => TimeSpan.FromDays(365), "5A" => TimeSpan.FromDays(5 * 365),
            _ => TimeSpan.FromDays(1),
        };
        _fijandoRango = true;
        Hasta = ahora.AddMinutes(dur.TotalDays > 2 ? 0 : 10);
        Desde = ahora - dur;
        _fijandoRango = false;
        return Cargar();
    }

    private async Task Cargar()
    {
        var res = _serie.ResolucionRecomendada(Hasta - Desde);
        await Ejecutar(async () =>
        {
            Resolucion = res;
            Velas = await _serie.ObtenerAsync(Desde, Hasta, res);
            CierreAnterior = res <= Resolucion.H4 ? await _serie.CierreAnteriorAsync(Hasta) : null;
        });
    }

    public override void AlSalir() => _debounce.Stop();
}

public sealed partial class ProveedoresViewModel(IServicioProveedor proveedores, Notificaciones n) : PaginaVM(n)
{
    public ObservableCollection<ProveedorDto> Proveedores { get; } = [];
    public ObservableCollection<CompraDto> Historial { get; } = [];

    [ObservableProperty] private ProveedorDto? _seleccionado;
    [ObservableProperty] private bool _editando;
    [ObservableProperty] private string _filtro = "";

    [ObservableProperty] private int _id;
    [ObservableProperty] private string _nombre = "";
    [ObservableProperty] private string? _documento;
    [ObservableProperty] private string? _telefono;
    [ObservableProperty] private string? _zona;
    [ObservableProperty] private string? _codigoReinfo;
    [ObservableProperty] private bool _confiable = true;
    [ObservableProperty] private string? _observacion;

    private List<ProveedorDto> _todos = [];

    public override Task AlCargarAsync(object? parametro) => Cargar();

    private Task Cargar(int? id = null) => Ejecutar(async () =>
    {
        _todos = (await proveedores.ListarAsync()).ToList();
        Filtrar();
        Seleccionado = Proveedores.FirstOrDefault(p => p.Id == id) ?? Proveedores.FirstOrDefault();
    });

    partial void OnFiltroChanged(string value) => Filtrar();

    private void Filtrar()
    {
        Proveedores.Clear();
        foreach (var p in _todos.Where(p => string.IsNullOrWhiteSpace(Filtro)
                     || p.Nombre.Contains(Filtro, StringComparison.CurrentCultureIgnoreCase)
                     || (p.Documento ?? "").Contains(Filtro) || (p.Zona ?? "").Contains(Filtro, StringComparison.CurrentCultureIgnoreCase)))
            Proveedores.Add(p);
    }

    async partial void OnSeleccionadoChanged(ProveedorDto? value)
    {
        Editando = false;
        Historial.Clear();
        if (value is null) return;
        foreach (var c in await proveedores.HistorialAsync(value.Id)) Historial.Add(c);
    }

    [RelayCommand]
    private void Nuevo()
    {
        Seleccionado = null;
        Id = 0; Nombre = ""; Documento = Telefono = Zona = CodigoReinfo = Observacion = null; Confiable = true;
        Editando = true;
    }

    [RelayCommand]
    private void Editar()
    {
        if (Seleccionado is not { } p) return;
        Id = p.Id; Nombre = p.Nombre; Documento = p.Documento; Telefono = p.Telefono; Zona = p.Zona;
        CodigoReinfo = p.CodigoReinfo; Confiable = p.Confiable; Observacion = p.Observacion;
        Editando = true;
    }

    [RelayCommand] private void Cancelar() => Editando = false;

    [RelayCommand]
    private async Task Guardar()
    {
        ProveedorDto? guardado = null;
        if (await Ejecutar(async () => guardado = await proveedores.GuardarAsync(
                new GuardarProveedorDto(Id, Nombre, Documento, Telefono, Zona, CodigoReinfo, Confiable, Observacion)), "Proveedor guardado"))
            await Cargar(guardado?.Id);
    }
}

public sealed partial class ReportesViewModel(IServicioReportes reportes, IDialogos dialogos, Notificaciones n) : PaginaVM(n)
{
    [ObservableProperty] private ReporteDto? _reporte;
    [ObservableProperty] private DateTime? _desde;
    [ObservableProperty] private DateTime? _hasta;

    public override Task AlCargarAsync(object? parametro) => Generar();

    [RelayCommand]
    private Task Generar() => Ejecutar(async () => Reporte = await reportes.GenerarAsync(Desde, Hasta?.Date.AddDays(1).AddTicks(-1)));

    [RelayCommand]
    private async Task ExportarExcel()
    {
        var ruta = dialogos.GuardarArchivo($"OroControl_reporte_{DateTime.Now:yyyyMMdd}.xlsx", "Libro de Excel|*.xlsx");
        if (ruta is null) return;
        await Ejecutar(async () => await File.WriteAllBytesAsync(ruta, await reportes.ExportarExcelAsync(Desde, Hasta?.Date.AddDays(1).AddTicks(-1))),
            "Reporte exportado a Excel");
    }
}

public sealed partial class ConfiguracionViewModel(IServicioConfiguracion config, IServicioMantenimiento mantenimiento,
    Notificaciones n) : PaginaVM(n)
{
    [ObservableProperty] private string _margen = "";
    [ObservableProperty] private string _tipoCambio = "";
    [ObservableProperty] private string _descuento = "";
    [ObservableProperty] private string _intervalo = "";
    [ObservableProperty] private string _umbralPeso = "";
    [ObservableProperty] private string _alertaCaida = "";
    [ObservableProperty] private string _alertaDias = "";
    [ObservableProperty] private string _alertaEquilibrio = "";
    [ObservableProperty] private string _tolerancia = "";
    [ObservableProperty] private string? _carpetaNube;
    [ObservableProperty] private string _usuario = "";
    [ObservableProperty] private string _principalUrl = "";
    [ObservableProperty] private string _principalRuta = "";
    [ObservableProperty] private string _respaldoUrl = "";
    [ObservableProperty] private string _respaldoRuta = "";
    [ObservableProperty] private string? _respaldoClave;
    [ObservableProperty] private bool _respaldoHabilitado;
    [ObservableProperty] private string _tcUrl = "";
    [ObservableProperty] private string _tcRuta = "";
    [ObservableProperty] private string _rutaBase = "";
    [ObservableProperty] private string _ultimoRespaldo = "";

    public override async Task AlCargarAsync(object? parametro)
    {
        var c = await config.ObtenerAsync();
        Margen = Formato.Numero(c.MargenObjetivo * 100, 1); TipoCambio = Formato.Numero(c.TipoCambioPorDefecto, 4);
        Descuento = Formato.Numero(c.DescuentoPorcentaje, 2);
        Intervalo = c.IntervaloSondeoMinutos.ToString(); UmbralPeso = Formato.Numero(c.UmbralPesoPorcentaje, 1);
        AlertaCaida = Formato.Numero(c.AlertaCaidaSpotPorcentaje, 1); AlertaDias = c.AlertaDiasLote.ToString();
        AlertaEquilibrio = Formato.Numero(c.AlertaEquilibrioPorcentaje, 1); Tolerancia = Formato.Numero(c.ToleranciaSemaforoPuntos, 1);
        CarpetaNube = c.CarpetaRespaldoNube; Usuario = c.NombreUsuario;
        PrincipalUrl = c.FuentePrincipalUrl; PrincipalRuta = c.FuentePrincipalRuta;
        RespaldoUrl = c.FuenteRespaldoUrl; RespaldoRuta = c.FuenteRespaldoRuta; RespaldoClave = c.FuenteRespaldoClave;
        RespaldoHabilitado = c.FuenteRespaldoHabilitada; TcUrl = c.TipoCambioUrl; TcRuta = c.TipoCambioRuta;
        ActualizarRespaldo();
    }

    private void ActualizarRespaldo()
    {
        RutaBase = mantenimiento.RutaBaseDatos;
        UltimoRespaldo = mantenimiento.UltimoRespaldo() is { } f ? f.ToString("dd/MM/yyyy HH:mm") : "Nunca";
    }

    [RelayCommand]
    private async Task Guardar()
    {
        decimal D(string s, string campo) => Formato.Decimal(s) ?? throw new Negocio.Excepciones.ReglaNegocioException("VAL", $"{campo}: número inválido.");
        int E(string s, string campo) => int.TryParse(s, out var v) ? v : throw new Negocio.Excepciones.ReglaNegocioException("VAL", $"{campo}: número entero inválido.");
        await Ejecutar(() => config.GuardarAsync(new ConfiguracionDto(
            D(Margen, "Margen") / 100m, D(TipoCambio, "Tipo de cambio"), E(Intervalo, "Intervalo"), D(UmbralPeso, "Umbral de peso"),
            D(AlertaCaida, "Alerta de caída"), E(AlertaDias, "Días de lote"), D(AlertaEquilibrio, "Alerta de equilibrio"),
            D(Tolerancia, "Tolerancia"), CarpetaNube, string.IsNullOrWhiteSpace(Usuario) ? "Admin" : Usuario.Trim(),
            PrincipalUrl, PrincipalRuta, RespaldoUrl, RespaldoRuta, RespaldoClave, RespaldoHabilitado, TcUrl, TcRuta,
            string.IsNullOrWhiteSpace(Descuento) ? 0m : D(Descuento, "Porcentaje de descuento"))),
            "Configuración guardada");
    }

    [RelayCommand]
    private async Task RespaldarAhora()
    {
        string? ruta = null;
        if (await Ejecutar(async () => ruta = await mantenimiento.RespaldarAhoraAsync()))
            Notificaciones.Exito("Respaldo creado", ruta ?? "");
        ActualizarRespaldo();
    }

    [RelayCommand]
    private void Restablecer()
    {
        var d = ServicioConfiguracion.PorDefecto;
        PrincipalUrl = d.FuentePrincipalUrl; PrincipalRuta = d.FuentePrincipalRuta;
        RespaldoUrl = d.FuenteRespaldoUrl; RespaldoRuta = d.FuenteRespaldoRuta;
        TcUrl = d.TipoCambioUrl; TcRuta = d.TipoCambioRuta;
    }
}
