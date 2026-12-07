using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Escritorio.Infraestructura;
using OroControl.Negocio.Contratos;

namespace OroControl.Escritorio.ViewModels;

/// <summary>
/// Nueva compra: formulario a la izquierda, "inteligencia de compra" a la derecha. Todos los números de
/// la derecha los calcula IServicioCompra.Previsualizar; aquí solo se capturan y formatean.
/// </summary>
public sealed partial class CompraViewModel(IServicioCompra compras, IServicioProveedor proveedores, IServicioCotizacion cotizacion,
    IServicioConfiguracion config, IServicioLote lotes, IDialogos dialogos, INavegador nav, Notificaciones n) : PaginaVM(n)
{
    public ObservableCollection<ProveedorDto> Proveedores { get; } = [];
    public IReadOnlyList<MetodoLey> Metodos { get; } = Enum.GetValues<MetodoLey>();
    public IReadOnlyList<string> MonedasDisponibles { get; } = Monedas.Todas;

    [ObservableProperty] private ProveedorDto? _proveedor;
    [ObservableProperty] private DateTime _fecha = DateTime.Now;
    [ObservableProperty] private string _pesoBruto = "";
    [ObservableProperty] private string _ley = "";
    [ObservableProperty] private bool _leyEnQuilates;
    [ObservableProperty] private MetodoLey _metodo = MetodoLey.Toque;
    [ObservableProperty] private string _precioPorGramo = "";
    [ObservableProperty] private string _moneda = Monedas.PEN;
    [ObservableProperty] private string _tipoCambio = "";
    [ObservableProperty] private string _montoPagado = "";
    [ObservableProperty] private string? _observacion;
    [ObservableProperty] private string _margenObjetivo = "12";
    /// <summary>Onza (US$) de la compra: se llena con la cotización vigente y se puede sobrescribir.</summary>
    [ObservableProperty] private string _onzaUsd = "";
    /// <summary>Descuento % de Configuración. No se edita aquí; el servidor lo congela al registrar.</summary>
    [ObservableProperty] private decimal _descuentoPorcentaje;
    [ObservableProperty] private decimal? _precioSugerido;

    [ObservableProperty] private CotizacionVigenteDto? _cotizacion;
    [ObservableProperty] private PreviaCompraDto? _previa;
    [ObservableProperty] private decimal? _promedio30d;
    [ObservableProperty] private ResumenLoteDto? _loteAbierto;
    [ObservableProperty] private ResultadoCompraDto? _ultimaCompra;
    private decimal _tolerancia = 2;

    public string SimboloMoneda => Moneda == Monedas.USD ? "US$" : "S/";
    public bool HayCotizacion => Formato.Decimal(OnzaUsd) is > 0;
    /// <summary>La onza escrita difiere de la cotización vigente (se avisa, no se bloquea).</summary>
    public bool OnzaManual => Cotizacion?.Disponible == true && Formato.Decimal(OnzaUsd) is { } o
        && Math.Round(o, 2) != Math.Round(Cotizacion.OnzaUsd, 2);

    public override async Task AlCargarAsync(object? parametro)
    {
        await Ejecutar(async () =>
        {
            var cfg = await config.ObtenerAsync();
            MargenObjetivo = Formato.Numero(cfg.MargenObjetivo * 100, 1);
            _tolerancia = cfg.ToleranciaSemaforoPuntos;
            DescuentoPorcentaje = cfg.DescuentoPorcentaje;
            Proveedores.Clear();
            foreach (var p in await proveedores.ListarAsync()) Proveedores.Add(p);
            Cotizacion = await cotizacion.ObtenerVigenteAsync();
            TipoCambio = Formato.Numero(Cotizacion.Disponible ? Cotizacion.TipoCambio : cfg.TipoCambioPorDefecto, 4);
            Promedio30d = await compras.PromedioPorcentajeSpotAsync();
            LoteAbierto = await lotes.ObtenerAbiertoAsync();
        });
        Recalcular();
    }

    partial void OnPesoBrutoChanged(string value) => Recalcular();
    partial void OnLeyChanged(string value) => Recalcular();
    partial void OnLeyEnQuilatesChanged(bool value) => Recalcular();
    partial void OnPrecioPorGramoChanged(string value) => Recalcular();
    partial void OnMonedaChanged(string value) { OnPropertyChanged(nameof(SimboloMoneda)); Recalcular(); }
    partial void OnTipoCambioChanged(string value) => Recalcular();
    partial void OnMontoPagadoChanged(string value) => Recalcular();
    partial void OnMargenObjetivoChanged(string value) => Recalcular();
    partial void OnDescuentoPorcentajeChanged(decimal value) => Recalcular();
    partial void OnOnzaUsdChanged(string value)
    {
        OnPropertyChanged(nameof(HayCotizacion));
        OnPropertyChanged(nameof(OnzaManual));
        Recalcular();
    }

    // Al cargar o actualizar la cotización, la onza del formulario toma el valor vigente.
    partial void OnCotizacionChanged(CotizacionVigenteDto? value)
    {
        if (value?.Disponible == true) OnzaUsd = Formato.Numero(value.OnzaUsd, 2).Replace(",", "");
        OnPropertyChanged(nameof(OnzaManual));
        Recalcular();
    }

    private decimal? Onza => Formato.Decimal(OnzaUsd) is > 0 and var o ? o : null;

    private void Recalcular()
    {
        var margen = (Formato.Decimal(MargenObjetivo) ?? 12) / 100m;
        Previa = compras.Previsualizar(
            Formato.Decimal(PesoBruto) ?? 0, Formato.Decimal(Ley) ?? 0, LeyEnQuilates, Formato.Decimal(PrecioPorGramo) ?? 0,
            Moneda, Formato.Decimal(TipoCambio) ?? 0, Formato.Decimal(MontoPagado),
            Onza, margen, Promedio30d, _tolerancia);
        PrecioSugerido = compras.PrecioSugeridoPorGramo(Formato.Decimal(Ley) ?? 0, LeyEnQuilates, Onza,
            DescuentoPorcentaje, Moneda, Formato.Decimal(TipoCambio) ?? 0);
    }

    [RelayCommand]
    private void UsarPrecioSugerido()
    {
        if (PrecioSugerido is { } p) PrecioPorGramo = Formato.Numero(p, 2).Replace(",", "");
    }

    [RelayCommand]
    private Task ActualizarCotizacion() => Ejecutar(async () => Cotizacion = await cotizacion.RefrescarAsync());

    [RelayCommand]
    private async Task NuevoProveedor()
    {
        var nombre = dialogos.PedirTexto("Nuevo proveedor", "Nombre del proveedor. Los demás datos se completan en Proveedores.");
        if (string.IsNullOrWhiteSpace(nombre)) return;
        await Ejecutar(async () =>
        {
            var p = await proveedores.GuardarAsync(new GuardarProveedorDto(0, nombre, null, null, null, null, true, null));
            Proveedores.Add(p);
            Proveedor = p;
        }, "Proveedor creado");
    }

    [RelayCommand]
    private async Task Registrar()
    {
        if (Proveedor is null) { Notificaciones.Advertencia("Falta el proveedor", "Selecciona o crea un proveedor."); return; }
        if (Formato.Decimal(PesoBruto) is not { } peso || Formato.Decimal(Ley) is not { } ley || Formato.Decimal(PrecioPorGramo) is not { } precio
            || Formato.Decimal(TipoCambio) is not { } tc)
        {
            Notificaciones.Advertencia("Datos incompletos", "Peso bruto, ley, precio por gramo y tipo de cambio deben ser números.");
            return;
        }
        if (!string.IsNullOrWhiteSpace(OnzaUsd) && Onza is null)
        {
            Notificaciones.Advertencia("Onza no válida", "La onza debe ser un número mayor que cero, o dejarse vacía para comprar sin cotización.");
            return;
        }

        // C1/C8: la onza (vigente o escrita), el TC y el descuento de Configuración se congelan con la compra.
        var dto = new NuevaCompraDto(Proveedor.Id, Fecha, peso, ley, LeyEnQuilates, Metodo, precio, Moneda, tc,
            Onza, Formato.Decimal(MontoPagado), Observacion);
        await Ejecutar(async () =>
        {
            UltimaCompra = await compras.RegistrarAsync(dto);
            Notificaciones.Exito($"Compra registrada en {UltimaCompra.CodigoLote}",
                $"{Formato.Gramos(UltimaCompra.GramosFinos, 4)} finos · {Formato.Soles(UltimaCompra.MontoPagadoBase)}"
                + (UltimaCompra.LoteCreado ? " · se abrió un lote nuevo" : ""));
            if (UltimaCompra.AdvertenciaCaja is { } adv) Notificaciones.Advertencia("Caja", adv);
            PesoBruto = ""; Ley = ""; PrecioPorGramo = ""; MontoPagado = ""; Observacion = null;
            LoteAbierto = await lotes.ObtenerAbiertoAsync();
            Promedio30d = await compras.PromedioPorcentajeSpotAsync();
            Recalcular();
        });
    }

    [RelayCommand] private void VerLote() => nav.Ir<LotesViewModel>();
}
