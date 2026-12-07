using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace OroControl.Escritorio;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => BarraDeTituloOscura();
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanio);

    /// <summary>Barra de título del sistema en oscuro (Windows 10 20H1+ / 11), coherente con el fondo.</summary>
    private void BarraDeTituloOscura()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var si = 1;
        DwmSetWindowAttribute(hwnd, 20, ref si, sizeof(int));        // DWMWA_USE_IMMERSIVE_DARK_MODE
        var color = 0x00331E0B;                                       // COLORREF de #0B1E33 (BGR)
        DwmSetWindowAttribute(hwnd, 35, ref color, sizeof(int));     // DWMWA_CAPTION_COLOR (Windows 11)
    }
}
