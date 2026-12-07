using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OroControl.Entidades.Dtos;
using OroControl.Escritorio.Infraestructura;
using OroControl.Negocio.Calculo;
using OroControl.Negocio.Contratos;

namespace OroControl.Escritorio.ViewModels;

/// <summary>§7.2: panel de la onza + calculadora rápida + ingreso manual (C4: siempre disponible).</summary>
public sealed partial class CotizacionViewModel(IServicioCotizacion cotizacion, IServicioCompra compras, IServicioConfiguracion config,
    INavegador nav, Notificaciones n) : PaginaVM(n)
{
    [ObservableProperty] private CotizacionVigenteDto? _vigente;
    [ObservableProperty] private bool _mostrarManual;
    [ObservableProperty] private string _onzaManual = "";
    [ObservableProperty] private string _tcManual = "";

    [ObservableProperty] private string _pesoBruto = "";
    [ObservableProperty] private string _ley = "";
    [ObservableProperty] private bool _leyEnQuilates;
    [ObservableProperty] private string _margen = "12";
    [ObservableProperty] private PreviaCompraDto? _calculo;

    // Precio por gramo: onza / 31,1035 × ley × (1 − descuento %) × dólar
    [ObservableProperty] private string _onzaPrecio = "";
    [ObservableProperty] private string _dolarPrecio = "";
    [ObservableProperty] private string _leyPrecio = "";
    /// <summary>Descuento % fijado en Configuración; aquí no se edita.</summary>
    [ObservableProperty] private decimal _descuentoPrecio;

    [ObservableProperty] private decimal? _precioGramoDescuento;

    /// <summary>Ley como fracción (0.900) o como porcentaje (90): por encima de 1 se toma como %.</summary>
    private decimal? LeyFraccion => Formato.Decimal(LeyPrecio) is { } l ? (l > 1 && l <= 100 ? l / 100m : l) : null;

    public string? LeyNeta => LeyFraccion is { } ley && CalculadoraOro.LeyValida(ley)
        ? $"Ley: {Formato.Numero(ley, 4)}" : null;

    // Al cambiar un dato, el resultado anterior deja de valer hasta volver a calcular.
    partial void OnOnzaPrecioChanged(string value) => PrecioGramoDescuento = null;
    partial void OnDolarPrecioChanged(string value) => PrecioGramoDescuento = null;
    partial void OnLeyPrecioChanged(string value) { PrecioGramoDescuento = null; OnPropertyChanged(nameof(LeyNeta)); }

    [RelayCommand]
    private void CalcularPrecioGramo()
    {
        string? falta = null;
        if (Formato.Decimal(OnzaPrecio) is not > 0) falta = "el precio de la onza (USD)";
        else if (Formato.Decimal(DolarPrecio) is not > 0) falta = "el dólar (soles por US$)";
        else if (LeyFraccion is not { } l || !CalculadoraOro.LeyValida(l)) falta = "la ley (0.900 o 90)";
        if (falta is not null)
        {
            Notificaciones.Advertencia("Dato incompleto", $"Revisa {falta}.");
            return;
        }
        PrecioGramoDescuento = CalculadoraOro.PrecioGramoConDescuento(Formato.Decimal(OnzaPrecio)!.Value, LeyFraccion!.Value,
            DescuentoPrecio, Formato.Decimal(DolarPrecio)!.Value);
    }

    /// <summary>Copia la onza y el dólar vigentes a los campos del cálculo.</summary>
    [RelayCommand]
    private void UsarCotizacionActual()
    {
        if (Vigente is not { Disponible: true } v) return;
        OnzaPrecio = Formato.Numero(v.OnzaUsd, 2);
        DolarPrecio = Formato.Numero(v.TipoCambio, 4);
    }

    public decimal? GramoUsd => Vigente is { Disponible: true } v ? CalculadoraOro.PrecioGramoFinoUsd(v.OnzaUsd) : null;
    public decimal? GramoLocal => Vigente is { Disponible: true } v ? CalculadoraOro.PrecioGramoFinoLocal(v.OnzaUsd, v.TipoCambio) : null;
    public decimal? OnzaLocal => Vigente is { Disponible: true } v ? CalculadoraOro.PrecioOnzaLocal(v.OnzaUsd, v.TipoCambio) : null;
    public string Antiguedad => Vigente is { Disponible: true } v
        ? $"Fuente: {v.Fuente} · {v.FechaHora.ToLocalTime():dd/MM/yyyy HH:mm:ss} ({Formato.Antiguedad(v.FechaHora)})"
        : "Sin datos de cotización. Usa \"Ingresar a mano\" (referencia visual: kitco.com).";
    public string? QuilatesEquivalentes => !LeyEnQuilates && Formato.Decimal(Ley) is { } e
        && CalculadoraOro.LeyDesdeEntrada(e) is var l && CalculadoraOro.LeyValida(l)
        ? $"≈ {Formato.Numero(CalculadoraOro.QuilatesDesdeLey(l), 1)} K" : null;

    private EventHandler<CotizacionVigenteDto>? _suscripcion;

    public override async Task AlCargarAsync(object? parametro)
    {
        MostrarManual = parametro as string == "manual";
        var cfg = await config.ObtenerAsync();
        Margen = Formato.Numero(cfg.MargenObjetivo * 100, 1);
        DescuentoPrecio = cfg.DescuentoPorcentaje;
        OnPropertyChanged(nameof(LeyNeta));
        _suscripcion = (_, c) => System.Windows.Application.Current.Dispatcher.BeginInvoke(() => Vigente = c);
        cotizacion.CotizacionActualizada += _suscripcion;
        await Ejecutar(async () => Vigente = await cotizacion.ObtenerVigenteAsync());
        TcManual = Formato.Numero(Vigente?.TipoCambio ?? cfg.TipoCambioPorDefecto, 4);
        if (Vigente is { Disponible: true }) UsarCotizacionActual();
        else DolarPrecio = TcManual;
    }

    public override void AlSalir()
    {
        if (_suscripcion is not null) cotizacion.CotizacionActualizada -= _suscripcion;
    }

    partial void OnVigenteChanged(CotizacionVigenteDto? value)
    {
        OnPropertyChanged(nameof(GramoUsd)); OnPropertyChanged(nameof(GramoLocal)); OnPropertyChanged(nameof(OnzaLocal));
        OnPropertyChanged(nameof(Antiguedad)); Recalcular();
    }
    partial void OnPesoBrutoChanged(string value) => Recalcular();
    partial void OnLeyChanged(string value) { OnPropertyChanged(nameof(QuilatesEquivalentes)); Recalcular(); }
    partial void OnLeyEnQuilatesChanged(bool value) { OnPropertyChanged(nameof(QuilatesEquivalentes)); Recalcular(); }
    partial void OnMargenChanged(string value) => Recalcular();

    private void Recalcular()
    {
        if (Vigente is not { Disponible: true } v) { Calculo = null; return; }
        Calculo = compras.Previsualizar(Formato.Decimal(PesoBruto) ?? 0, Formato.Decimal(Ley) ?? 0, LeyEnQuilates, 0,
            Entidades.Modelos.Monedas.PEN, v.TipoCambio, null, v.OnzaUsd, (Formato.Decimal(Margen) ?? 12) / 100m, null, 0);
    }

    [RelayCommand] private Task Actualizar() => Ejecutar(async () => Vigente = await cotizacion.RefrescarAsync());

    [RelayCommand] private void AlternarManual() => MostrarManual = !MostrarManual;

    [RelayCommand]
    private async Task GuardarManual()
    {
        if (Formato.Decimal(OnzaManual) is not { } onza || Formato.Decimal(TcManual) is not { } tc)
        {
            Notificaciones.Advertencia("Datos incompletos", "Escribe el precio de la onza (USD) y el tipo de cambio.");
            return;
        }
        if (await Ejecutar(async () => Vigente = await cotizacion.RegistrarManualAsync(onza, tc),
                "Cotización manual registrada")) { MostrarManual = false; OnzaManual = ""; }
    }

    [RelayCommand] private void VerGrafico() => nav.Ir<GraficoViewModel>();
}
