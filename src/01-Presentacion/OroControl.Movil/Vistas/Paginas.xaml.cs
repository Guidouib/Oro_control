using System.Globalization;
using OroControl.Movil.Nucleo;
using ZXing.Net.Maui;

namespace OroControl.Movil.Vistas;

// Páginas delgadas: toda la lógica está en ViajeViewModel (OroControl.Movil.Nucleo).

public partial class ResumenPage : ContentPage
{
    public ResumenPage(ViajeViewModel vm) { InitializeComponent(); BindingContext = vm; }
    private async void IrGastos(object? s, EventArgs e) => await Shell.Current.GoToAsync("//gastos");
    private async void IrVenta(object? s, EventArgs e) => await Shell.Current.GoToAsync("//venta");
    private async void IrLote(object? s, EventArgs e) => await Shell.Current.GoToAsync("//lote");
}

public partial class RecibirLotePage : ContentPage
{
    private readonly ViajeViewModel _vm;

    public RecibirLotePage(ViajeViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
        Camara.Options = new BarcodeReaderOptions { Formats = BarcodeFormat.QrCode, AutoRotate = true, Multiple = false };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var permiso = await Permissions.RequestAsync<Permissions.Camera>();
        Camara.IsDetecting = permiso == PermissionStatus.Granted;
        if (!Camara.IsDetecting) _vm.ProgresoQr = "Sin permiso de cámara: usa el ingreso manual.";
    }

    protected override void OnDisappearing()
    {
        Camara.IsDetecting = false;
        base.OnDisappearing();
    }

    private void AlDetectar(object? sender, BarcodeDetectionEventArgs e)
    {
        var texto = e.Results.FirstOrDefault()?.Value;
        if (texto is null) return;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (_vm.ProcesarQr(texto))
            {
                try { HapticFeedback.Default.Perform(HapticFeedbackType.LongPress); } catch { /* sin vibrador */ }
                await Shell.Current.GoToAsync("//resumen");
            }
        });
    }
}

public partial class GastosPage : ContentPage
{
    public GastosPage(ViajeViewModel vm) { InitializeComponent(); BindingContext = vm; }
}

public partial class VentaPage : ContentPage
{
    public VentaPage(ViajeViewModel vm) { InitializeComponent(); BindingContext = vm; }
    private async void IrRetorno(object? s, EventArgs e) => await Shell.Current.GoToAsync("//retorno");
}

public partial class RetornoPage : ContentPage
{
    private readonly ViajeViewModel _vm;

    public RetornoPage(ViajeViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ViajeViewModel.QrActual)) MostrarQr();
        };
        MostrarQr();
    }

    private void MostrarQr()
        => ImagenQr.Source = _vm.QrActual is { } png ? ImageSource.FromStream(() => new MemoryStream(png)) : null;

    private async void Finalizar(object? s, EventArgs e)
    {
        if (await DisplayAlert("Finalizar viaje", "Confirma que la PC ya importó este retorno. Se borrarán los datos del viaje de este celular.",
                "Finalizar", "Cancelar"))
            _vm.FinalizarViajeCommand.Execute(null);
    }
}

public sealed class NegarConvertidor : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c) => v is not true;
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => v is not true;
}
