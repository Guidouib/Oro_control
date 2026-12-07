using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OroControl.Escritorio.Controles;
using OroControl.Escritorio.ViewModels;

namespace OroControl.Escritorio.Vistas;

// Vistas sin lógica: todo vive en sus ViewModels. Solo Transferencia maneja hardware (cámara, impresora).

public partial class InicioView : UserControl { public InicioView() => InitializeComponent(); }
public partial class CompraView : UserControl { public CompraView() => InitializeComponent(); }
public partial class LotesView : UserControl { public LotesView() => InitializeComponent(); }
public partial class CotizacionView : UserControl { public CotizacionView() => InitializeComponent(); }
public partial class GraficoCotizacionView : UserControl { public GraficoCotizacionView() => InitializeComponent(); }
public partial class ProveedoresView : UserControl { public ProveedoresView() => InitializeComponent(); }
public partial class CajaView : UserControl { public CajaView() => InitializeComponent(); }
public partial class LiquidacionView : UserControl { public LiquidacionView() => InitializeComponent(); }
public partial class ReportesView : UserControl { public ReportesView() => InitializeComponent(); }
public partial class ConfiguracionView : UserControl { public ConfiguracionView() => InitializeComponent(); }
public partial class UsuariosView : UserControl
{
    public UsuariosView()
    {
        InitializeComponent();
        // PasswordBox no admite binding: la vista copia la clave al ViewModel y la limpia cuando el ViewModel la vacía.
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is UsuariosViewModel vm)
                vm.PropertyChanged += (_, a) =>
                {
                    if (a.PropertyName == nameof(UsuariosViewModel.Clave) && vm.Clave.Length == 0 && CajaClave.Password.Length > 0)
                        CajaClave.Clear();
                };
        };
    }

    private void AlCambiarClave(object sender, RoutedEventArgs e)
    {
        if (DataContext is UsuariosViewModel vm) vm.Clave = CajaClave.Password;
    }
}

public partial class TransferenciaView : UserControl
{
    private TransferenciaViewModel Vm => (TransferenciaViewModel)DataContext;

    public TransferenciaView()
    {
        InitializeComponent();
        Camara.QrLeido += (_, texto) => Vm.ProcesarQr(texto);
        Camara.Fallo += (_, motivo) =>
        {
            Vm.EstadoCamara = motivo + " Usa «Desde imagen», «Pegar captura» o el ingreso manual.";
            MarcadorCamara.Visibility = Visibility.Visible;
            TextoCamara.Text = "Activar cámara";
        };
    }

    private async void Camara_Click(object sender, RoutedEventArgs e)
    {
        if (Camara.Activa)
        {
            await Camara.DetenerAsync();
            MarcadorCamara.Visibility = Visibility.Visible;
            Vm.EstadoCamara = null;
            TextoCamara.Text = "Activar cámara";
            return;
        }
        Vm.EstadoCamara = "Iniciando cámara…";
        await Camara.IniciarAsync();
        if (Camara.Activa)
        {
            MarcadorCamara.Visibility = Visibility.Collapsed;
            TextoCamara.Text = "Detener cámara";
        }
    }

    private void Imagen_Click(object sender, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp" };
        if (d.ShowDialog() == true) Vm.ProcesarImagen(Imagenes.DesdeArchivo(d.FileName));
    }

    private void Portapapeles_Click(object sender, RoutedEventArgs e)
    {
        if (Clipboard.ContainsImage() && Clipboard.GetImage() is { } img) Vm.ProcesarImagen(img);
        else if (Clipboard.ContainsText()) Vm.ProcesarQr(Clipboard.GetText());
        else Vm.EstadoCamara = "El portapapeles no tiene una imagen ni texto.";
    }

    /// <summary>Hoja imprimible: QR(s) + datos legibles para el modo manual, en blanco y negro.</summary>
    private void Imprimir_Click(object sender, RoutedEventArgs e)
    {
        if (Vm.Salida is not { } s) return;
        var dialogo = new PrintDialog();
        if (dialogo.ShowDialog() != true) return;

        var doc = new FlowDocument
        {
            PagePadding = new Thickness(48), ColumnWidth = double.PositiveInfinity,
            FontFamily = new FontFamily("Segoe UI"), Foreground = Brushes.Black, Background = Brushes.White,
        };
        doc.Blocks.Add(new Paragraph(new Run($"OroControl · Lote {s.CodigoLote}")) { FontSize = 22, FontWeight = FontWeights.Bold });
        doc.Blocks.Add(new Paragraph(new Run($"Paquete de salida (LOTE_OUT) · {DateTime.Now:dd/MM/yyyy HH:mm}")) { FontSize = 12, Foreground = Brushes.Gray });
        for (var i = 0; i < Vm.ImagenesQr.Count; i++)
        {
            var img = new Image { Source = Vm.ImagenesQr[i], Width = 300, Height = 300 };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            doc.Blocks.Add(new BlockUIContainer(new StackPanel
            {
                Children =
                {
                    img,
                    new TextBlock { Text = Vm.ImagenesQr.Count > 1 ? $"QR {i + 1} de {Vm.ImagenesQr.Count}" : "", HorizontalAlignment = HorizontalAlignment.Center },
                },
            }));
        }
        doc.Blocks.Add(new Paragraph(new Run("Datos para ingreso manual")) { FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 16, 0, 4) });
        doc.Blocks.Add(new Paragraph(new Run(s.TextoLegible)) { FontFamily = new FontFamily("Consolas"), FontSize = 13 });

        dialogo.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, $"OroControl {s.CodigoLote}");
    }
}

public static class Convertidores
{
    /// <summary>Botón "anular": solo compras vigentes de un lote abierto (R6).</summary>
    public static readonly IMultiValueConverter AnulableVisible = new AnulableConv();

    private sealed class AnulableConv : IMultiValueConverter
    {
        public object Convert(object[] v, Type t, object? p, CultureInfo c)
            => v.Length == 2 && v[0] is false && v[1] is true ? Visibility.Visible : Visibility.Collapsed;
        public object[] ConvertBack(object v, Type[] t, object? p, CultureInfo c) => throw new NotSupportedException();
    }
}
