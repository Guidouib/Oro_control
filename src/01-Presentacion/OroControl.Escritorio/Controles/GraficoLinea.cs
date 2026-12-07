using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using OroControl.Entidades.Dtos;
using OroControl.Escritorio.Infraestructura;

namespace OroControl.Escritorio.Controles;

public enum FormatoEje { Soles, Porcentaje }

/// <summary>
/// Línea + área con degradado sutil, valor actual destacado y tooltip (brief §8). Solo datos históricos:
/// no dibuja tendencias ni proyecciones.
/// </summary>
public sealed class GraficoLinea : FrameworkElement
{
    public static readonly DependencyProperty PuntosProperty = DependencyProperty.Register(nameof(Puntos),
        typeof(IReadOnlyList<PuntoSerieDto>), typeof(GraficoLinea), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(nameof(Color),
        typeof(Color), typeof(GraficoLinea), new FrameworkPropertyMetadata(Color.FromRgb(0x00, 0xB8, 0xFF), FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FormatoProperty = DependencyProperty.Register(nameof(Formato),
        typeof(FormatoEje), typeof(GraficoLinea), new FrameworkPropertyMetadata(FormatoEje.Soles, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ComoBarrasProperty = DependencyProperty.Register(nameof(ComoBarras),
        typeof(bool), typeof(GraficoLinea), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<PuntoSerieDto>? Puntos { get => (IReadOnlyList<PuntoSerieDto>?)GetValue(PuntosProperty); set => SetValue(PuntosProperty, value); }
    public Color Color { get => (Color)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }
    public FormatoEje Formato { get => (FormatoEje)GetValue(FormatoProperty); set => SetValue(FormatoProperty, value); }
    public bool ComoBarras { get => (bool)GetValue(ComoBarrasProperty); set => SetValue(ComoBarrasProperty, value); }

    private int? _hover;
    private static readonly Typeface Letra = new("Segoe UI");
    private static readonly Typeface LetraNegrita = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Brush Texto3 = Congelar(new SolidColorBrush(Color.FromRgb(0x6E, 0x84, 0x9A)));
    private static readonly Pen Rejilla = Congelar(new Pen(new SolidColorBrush(Color.FromArgb(0x30, 0x5A, 0x7A, 0x99)), 1) { DashStyle = new DashStyle([2, 4], 0) });
    private static readonly Pen LineaCero = Congelar(new Pen(new SolidColorBrush(Color.FromArgb(0x70, 0xA8, 0xB8, 0xC8)), 1));

    public GraficoLinea()
    {
        ClipToBounds = true;
        MouseMove += (_, e) => { _hover = Indice(e.GetPosition(this)); InvalidateVisual(); };
        MouseLeave += (_, _) => { _hover = null; InvalidateVisual(); };
    }

    private const double MargenDer = 16, MargenSup = 14, MargenInf = 28;
    private double _margenIzq = 70;   // se ajusta al ancho de la etiqueta más larga del eje Y
    private Rect Area => new(_margenIzq, MargenSup, Math.Max(1, ActualWidth - _margenIzq - MargenDer), Math.Max(1, ActualHeight - MargenSup - MargenInf));

    private string Fmt(decimal v) => Formato == FormatoEje.Porcentaje ? Infraestructura.Formato.Porcentaje(v) : Infraestructura.Formato.Soles(v);

    private int? Indice(Point p)
    {
        var pts = Puntos;
        if (pts is null || pts.Count == 0) return null;
        var a = Area;
        if (ComoBarras) return Math.Clamp((int)((p.X - a.Left) / (a.Width / pts.Count)), 0, pts.Count - 1);
        var paso = pts.Count == 1 ? 0 : a.Width / (pts.Count - 1);
        var i = paso == 0 ? 0 : (int)Math.Round((p.X - a.Left) / paso);
        return Math.Clamp(i, 0, pts.Count - 1);
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var pts = Puntos;
        if (pts is null || pts.Count == 0)
        {
            var ft = Texto("Sin datos registrados todavía", 13, Texto3, dpi);
            dc.DrawText(ft, new Point((ActualWidth - ft.Width) / 2, (ActualHeight - ft.Height) / 2));
            return;
        }

        var min = Math.Min(0, pts.Min(p => p.Valor));
        var max = Math.Max(0, pts.Max(p => p.Valor));
        if (max == min) max = min + 1;
        var rango = max - min;
        // Solo se deja aire bajo cero si hay valores negativos: un eje con "S/ -1,471" sin pérdidas confunde.
        if (min < 0) min -= rango * 0.08m;
        max += rango * 0.12m;
        _margenIzq = Math.Max(Texto(Fmt(min), 11, Texto3, dpi).Width, Texto(Fmt(max), 11, Texto3, dpi).Width) + 14;
        var a = Area;
        double Y(decimal v) => a.Bottom - (double)((v - min) / (max - min)) * a.Height;
        // Línea: los extremos tocan los bordes. Barras: cada una centrada en su franja, sin invadir el eje.
        var paso = ComoBarras ? a.Width / pts.Count : pts.Count == 1 ? 0 : a.Width / (pts.Count - 1);
        double X(int i) => ComoBarras ? a.Left + (i + 0.5) * paso : pts.Count == 1 ? a.Left + a.Width / 2 : a.Left + i * paso;

        // Rejilla y eje Y
        for (var k = 0; k <= 4; k++)
        {
            var v = min + (max - min) * k / 4;
            var y = Y(v);
            dc.DrawLine(Rejilla, new Point(a.Left, y), new Point(a.Right, y));
            var ft = Texto(Fmt(v), 11, Texto3, dpi);
            dc.DrawText(ft, new Point(a.Left - ft.Width - 8, y - ft.Height / 2));
        }
        if (min < 0) dc.DrawLine(LineaCero, new Point(a.Left, Y(0)), new Point(a.Right, Y(0)));

        // Eje X: se omiten etiquetas que se solaparían con la anterior
        var finAnterior = double.NegativeInfinity;
        for (var i = 0; i < pts.Count; i++)
        {
            var ft = Texto(pts[i].Etiqueta, 11, Texto3, dpi);
            var x = Math.Clamp(X(i) - ft.Width / 2, a.Left - 20, a.Right - ft.Width);
            if (x < finAnterior + 10) continue;
            dc.DrawText(ft, new Point(x, a.Bottom + 8));
            finAnterior = x + ft.Width;
        }

        var color = new SolidColorBrush(Color); color.Freeze();
        if (ComoBarras)
        {
            var ancho = Math.Max(4, Math.Min(36, paso * 0.55));
            for (var i = 0; i < pts.Count; i++)
            {
                var y0 = Y(0); var y1 = Y(pts[i].Valor);
                var brocha = pts[i].Valor >= 0 ? color : Pinceles.Error;
                dc.DrawRoundedRectangle(_hover == i ? Brochas.Claro(brocha) : brocha, null,
                    new Rect(X(i) - ancho / 2, Math.Min(y0, y1), ancho, Math.Max(1, Math.Abs(y1 - y0))), 3, 3);
            }
        }
        else
        {
            var linea = new StreamGeometry();
            var area = new StreamGeometry();
            using (var g = linea.Open())
            {
                g.BeginFigure(new Point(X(0), Y(pts[0].Valor)), false, false);
                for (var i = 1; i < pts.Count; i++) g.LineTo(new Point(X(i), Y(pts[i].Valor)), true, true);
            }
            using (var g = area.Open())
            {
                g.BeginFigure(new Point(X(0), a.Bottom), true, true);
                for (var i = 0; i < pts.Count; i++) g.LineTo(new Point(X(i), Y(pts[i].Valor)), true, true);
                g.LineTo(new Point(X(pts.Count - 1), a.Bottom), true, true);
            }
            var degradado = new LinearGradientBrush(Color.FromArgb(0x55, Color.R, Color.G, Color.B), Color.FromArgb(0x00, Color.R, Color.G, Color.B), 90);
            degradado.Freeze();
            dc.DrawGeometry(degradado, null, area);
            dc.DrawGeometry(null, new Pen(color, 2.4) { LineJoin = PenLineJoin.Round }, linea);
            for (var i = 0; i < pts.Count; i++)
                dc.DrawEllipse(Brochas.Fondo, new Pen(color, 2), new Point(X(i), Y(pts[i].Valor)), 3.2, 3.2);
        }

        // Valor actual destacado (oro)
        var ult = pts.Count - 1;
        if (!ComoBarras) dc.DrawEllipse(Brochas.Oro, new Pen(Brochas.Fondo, 2), new Point(X(ult), Y(pts[ult].Valor)), 5.5, 5.5);

        if (_hover is int h)
        {
            var x = X(h); var y = Y(pts[h].Valor);
            dc.DrawLine(new Pen(Brochas.Guia, 1), new Point(x, a.Top), new Point(x, a.Bottom));
            var t1 = Texto(pts[h].Etiqueta, 11, Texto3, dpi);
            var t2 = Texto(Fmt(pts[h].Valor), 14, Brushes.White, dpi, negrita: true);
            var w = Math.Max(t1.Width, t2.Width) + 22; var hh = t1.Height + t2.Height + 14;
            var bx = x + 12 + w > a.Right ? x - 12 - w : x + 12;
            var by = Math.Clamp(y - hh - 8, a.Top, a.Bottom - hh);
            dc.DrawRoundedRectangle(Brochas.Tooltip, new Pen(Brochas.BordeTooltip, 1), new Rect(bx, by, w, hh), 8, 8);
            dc.DrawText(t1, new Point(bx + 11, by + 6));
            dc.DrawText(t2, new Point(bx + 11, by + 6 + t1.Height + 2));
        }
    }

    private FormattedText Texto(string s, double tam, Brush b, double dpi, bool negrita = false)
        => new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, negrita ? LetraNegrita : Letra, tam, b, dpi);

    private static T Congelar<T>(T f) where T : Freezable { f.Freeze(); return f; }
}

internal static class Brochas
{
    private static SolidColorBrush C(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }
    public static readonly SolidColorBrush Fondo = C(0xFF, 0x0B, 0x1E, 0x33);
    public static readonly SolidColorBrush Oro = C(0xFF, 0xF4, 0xC5, 0x42);
    public static readonly SolidColorBrush Guia = C(0x66, 0xA8, 0xB8, 0xC8);
    public static readonly SolidColorBrush Tooltip = C(0xF2, 0x10, 0x2D, 0x4A);
    public static readonly SolidColorBrush BordeTooltip = C(0xFF, 0x1A, 0x3A, 0x5C);
    public static readonly SolidColorBrush Verde = C(0xFF, 0x22, 0xC5, 0x5E);
    public static readonly SolidColorBrush Rojo = C(0xFF, 0xEF, 0x44, 0x44);
    public static readonly SolidColorBrush Azul = C(0xFF, 0x00, 0xB8, 0xFF);
    public static readonly SolidColorBrush Texto2 = C(0xFF, 0xA8, 0xB8, 0xC8);
    public static readonly SolidColorBrush Texto3 = C(0xFF, 0x6E, 0x84, 0x9A);

    public static Brush Claro(Brush b) => b is SolidColorBrush s
        ? new SolidColorBrush(Color.FromArgb(0xFF, (byte)Math.Min(255, s.Color.R + 40), (byte)Math.Min(255, s.Color.G + 40), (byte)Math.Min(255, s.Color.B + 40)))
        : b;
}
