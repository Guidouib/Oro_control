using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;

namespace OroControl.Escritorio.Controles;

/// <summary>
/// QRScanner del brief: vista previa de la webcam y decodificación cada ~250 ms.
/// Si no hay cámara o falla, informa el motivo; la pantalla siempre ofrece modo manual (§6.1).
/// </summary>
public sealed class LectorCamara : Border
{
    public static readonly DependencyProperty DecodificadorProperty = DependencyProperty.Register(nameof(Decodificador),
        typeof(Func<byte[], int, int, string?>), typeof(LectorCamara));

    /// <summary>(píxeles BGRA, ancho, alto) → texto o null. Lo provee el ViewModel vía IServicioQr.</summary>
    public Func<byte[], int, int, string?>? Decodificador
    {
        get => (Func<byte[], int, int, string?>?)GetValue(DecodificadorProperty);
        set => SetValue(DecodificadorProperty, value);
    }

    public event EventHandler<string>? QrLeido;
    public event EventHandler<string>? Fallo;

    private readonly Image _imagen = new() { Stretch = Stretch.UniformToFill };
    private MediaCapture? _captura;
    private MediaFrameReader? _lector;
    private WriteableBitmap? _mapa;
    private DateTime _ultimaDecodificacion;
    private int _procesando;
    private string? _ultimoTexto;

    public LectorCamara()
    {
        ClipToBounds = true;
        Child = _imagen;
        Unloaded += async (_, _) => await DetenerAsync();
    }

    public bool Activa => _lector is not null;

    public async Task IniciarAsync()
    {
        if (_lector is not null) return;
        try
        {
            var grupos = await MediaFrameSourceGroup.FindAllAsync();
            var grupo = grupos.FirstOrDefault(g => g.SourceInfos.Any(s => s.SourceKind == MediaFrameSourceKind.Color))
                        ?? throw new InvalidOperationException("No se encontró ninguna cámara.");
            _captura = new MediaCapture();
            await _captura.InitializeAsync(new MediaCaptureInitializationSettings
            {
                SourceGroup = grupo,
                StreamingCaptureMode = StreamingCaptureMode.Video,
                MemoryPreference = MediaCaptureMemoryPreference.Cpu,
                SharingMode = MediaCaptureSharingMode.ExclusiveControl,
            });
            var fuente = _captura.FrameSources.Values.First(s => s.Info.SourceKind == MediaFrameSourceKind.Color);
            _lector = await _captura.CreateFrameReaderAsync(fuente, MediaEncodingSubtypes.Bgra8);
            _lector.FrameArrived += AlLlegarCuadro;
            var estado = await _lector.StartAsync();
            if (estado != MediaFrameReaderStartStatus.Success)
                throw new InvalidOperationException($"La cámara no pudo iniciar ({estado}).");
        }
        catch (Exception e)
        {
            await DetenerAsync();
            var motivo = e is UnauthorizedAccessException
                ? "Windows bloqueó el acceso a la cámara. Actívalo en Configuración › Privacidad › Cámara."
                : e.Message;
            Fallo?.Invoke(this, motivo);
        }
    }

    public async Task DetenerAsync()
    {
        if (_lector is not null)
        {
            _lector.FrameArrived -= AlLlegarCuadro;
            try { await _lector.StopAsync(); } catch { /* ya detenida */ }
            _lector.Dispose();
            _lector = null;
        }
        _captura?.Dispose();
        _captura = null;
        _ultimoTexto = null;
    }

    private void AlLlegarCuadro(MediaFrameReader lector, MediaFrameArrivedEventArgs args)
    {
        if (Interlocked.Exchange(ref _procesando, 1) == 1) return;
        try
        {
            using var cuadro = lector.TryAcquireLatestFrame();
            var origen = cuadro?.VideoMediaFrame?.SoftwareBitmap;
            if (origen is null) return;
            using var bgra = origen.BitmapPixelFormat == BitmapPixelFormat.Bgra8 && origen.BitmapAlphaMode == BitmapAlphaMode.Premultiplied
                ? SoftwareBitmap.Copy(origen)
                : SoftwareBitmap.Convert(origen, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
            int ancho = bgra.PixelWidth, alto = bgra.PixelHeight;
            var pixeles = new byte[ancho * alto * 4];
            bgra.CopyToBuffer(pixeles.AsBuffer());

            Dispatcher.BeginInvoke(() => Pintar(pixeles, ancho, alto));

            if (DateTime.UtcNow - _ultimaDecodificacion < TimeSpan.FromMilliseconds(250)) return;
            _ultimaDecodificacion = DateTime.UtcNow;
            var decodificar = Dispatcher.Invoke(() => Decodificador);
            var texto = decodificar?.Invoke(pixeles, ancho, alto);
            if (texto is not null && texto != _ultimoTexto)
            {
                _ultimoTexto = texto;
                Dispatcher.BeginInvoke(() => QrLeido?.Invoke(this, texto));
            }
        }
        catch { /* un cuadro defectuoso no detiene la lectura */ }
        finally { Interlocked.Exchange(ref _procesando, 0); }
    }

    private void Pintar(byte[] pixeles, int ancho, int alto)
    {
        if (_mapa is null || _mapa.PixelWidth != ancho || _mapa.PixelHeight != alto)
        {
            _mapa = new WriteableBitmap(ancho, alto, 96, 96, PixelFormats.Pbgra32, null);
            _imagen.Source = _mapa;
        }
        _mapa.WritePixels(new Int32Rect(0, 0, ancho, alto), pixeles, ancho * 4, 0);
    }
}

public static class Imagenes
{
    /// <summary>Carga una imagen (foto o captura de pantalla del QR) como píxeles BGRA.</summary>
    public static (byte[] Pixeles, int Ancho, int Alto) PixelesDe(BitmapSource origen)
    {
        var bgra = new FormatConvertedBitmap(origen, PixelFormats.Bgra32, null, 0);
        var stride = bgra.PixelWidth * 4;
        var pixeles = new byte[stride * bgra.PixelHeight];
        bgra.CopyPixels(pixeles, stride, 0);
        return (pixeles, bgra.PixelWidth, bgra.PixelHeight);
    }

    public static BitmapSource DesdeArchivo(string ruta)
    {
        var img = new BitmapImage();
        img.BeginInit();
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.UriSource = new Uri(ruta);
        img.EndInit();
        img.Freeze();
        return img;
    }

    public static BitmapSource DesdePng(byte[] png)
    {
        var img = new BitmapImage();
        using var ms = new MemoryStream(png);
        img.BeginInit();
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.StreamSource = ms;
        img.EndInit();
        img.Freeze();
        return img;
    }
}
