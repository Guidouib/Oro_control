using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Negocio.Servicios;

namespace OroControl.Escritorio.Controles;

/// <summary>
/// Gráfico de la onza (§7.10): rueda = zoom alrededor del cursor, arrastre = desplazar. Expone el rango
/// visible (Desde/Hasta, en UTC) en dos vías; el ViewModel elige la resolución y recarga con debounce.
/// Huecos sin ticks se dibujan como huecos (C6). Sin indicadores predictivos (C7).
/// </summary>
public sealed class GraficoCotizacion : FrameworkElement
{
    public static readonly DependencyProperty VelasProperty = DependencyProperty.Register(nameof(Velas), typeof(IReadOnlyList<VelaDto>),
        typeof(GraficoCotizacion), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty CierreAnteriorProperty = DependencyProperty.Register(nameof(CierreAnterior), typeof(decimal?),
        typeof(GraficoCotizacion), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ComoVelasProperty = DependencyProperty.Register(nameof(ComoVelas), typeof(bool),
        typeof(GraficoCotizacion), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ResolucionProperty = DependencyProperty.Register(nameof(Resolucion), typeof(Resolucion),
        typeof(GraficoCotizacion), new FrameworkPropertyMetadata(Resolucion.M15, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty DesdeProperty = DependencyProperty.Register(nameof(Desde), typeof(DateTime),
        typeof(GraficoCotizacion), new FrameworkPropertyMetadata(DateTime.UtcNow.AddDays(-1), FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
    public static readonly DependencyProperty HastaProperty = DependencyProperty.Register(nameof(Hasta), typeof(DateTime),
        typeof(GraficoCotizacion), new FrameworkPropertyMetadata(DateTime.UtcNow, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public IReadOnlyList<VelaDto>? Velas { get => (IReadOnlyList<VelaDto>?)GetValue(VelasProperty); set => SetValue(VelasProperty, value); }
    public decimal? CierreAnterior { get => (decimal?)GetValue(CierreAnteriorProperty); set => SetValue(CierreAnteriorProperty, value); }
    public bool ComoVelas { get => (bool)GetValue(ComoVelasProperty); set => SetValue(ComoVelasProperty, value); }
    public Resolucion Resolucion { get => (Resolucion)GetValue(ResolucionProperty); set => SetValue(ResolucionProperty, value); }
    public DateTime Desde { get => (DateTime)GetValue(DesdeProperty); set => SetValue(DesdeProperty, value); }
    public DateTime Hasta { get => (DateTime)GetValue(HastaProperty); set => SetValue(HastaProperty, value); }

    private static readonly TimeSpan RangoMinimo = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan RangoMaximo = TimeSpan.FromDays(365 * 30);
    private const double MIzq = 12, MDer = 78, MSup = 16, MInf = 30;
    private static readonly Typeface Letra = new("Segoe UI");
    private static readonly Typeface LetraNegrita = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-PE");

    private Point? _cursor;
    private Point? _arrastre;
    private DateTime _arrastreDesde, _arrastreHasta;

    public GraficoCotizacion()
    {
        ClipToBounds = true;
        Focusable = true;
        Cursor = Cursors.Cross;
    }

    private Rect Area => new(MIzq, MSup, Math.Max(1, ActualWidth - MIzq - MDer), Math.Max(1, ActualHeight - MSup - MInf));
    private double X(DateTime t) => Area.Left + (t - Desde).TotalSeconds / Math.Max(1, (Hasta - Desde).TotalSeconds) * Area.Width;
    private DateTime T(double x) => Desde + TimeSpan.FromSeconds((x - Area.Left) / Area.Width * (Hasta - Desde).TotalSeconds);

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        var factor = e.Delta > 0 ? 0.8 : 1.25;
        var centro = T(e.GetPosition(this).X);
        var nuevoDesde = centro - TimeSpan.FromTicks((long)((centro - Desde).Ticks * factor));
        var nuevoHasta = centro + TimeSpan.FromTicks((long)((Hasta - centro).Ticks * factor));
        if (nuevoHasta - nuevoDesde < RangoMinimo || nuevoHasta - nuevoDesde > RangoMaximo) return;
        Desde = nuevoDesde; Hasta = nuevoHasta;
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _arrastre = e.GetPosition(this); _arrastreDesde = Desde; _arrastreHasta = Hasta;
        CaptureMouse(); Cursor = Cursors.SizeWE;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        _arrastre = null; ReleaseMouseCapture(); Cursor = Cursors.Cross;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (_arrastre is { } inicio)
        {
            var delta = TimeSpan.FromSeconds((inicio.X - p.X) / Area.Width * (_arrastreHasta - _arrastreDesde).TotalSeconds);
            Desde = _arrastreDesde + delta; Hasta = _arrastreHasta + delta;
        }
        _cursor = p;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e) { _cursor = null; InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var a = Area;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));

        var velas = (Velas ?? []).Where(v => v.FechaHora >= Desde - Periodos.Duracion(Resolucion) && v.FechaHora <= Hasta).ToList();
        if (velas.Count == 0)
        {
            var ft = Txt("Sin datos en este rango. Los ticks se guardan desde que la app empezó a registrarlos.", 13, Brochas.Texto3, dpi);
            dc.DrawText(ft, new Point(Math.Max(8, (ActualWidth - ft.Width) / 2), ActualHeight / 2 - ft.Height));
            return;
        }

        var min = velas.Min(v => v.Minimo);
        var max = velas.Max(v => v.Maximo);
        if (CierreAnterior is { } ca && ca > min * 0.97m && ca < max * 1.03m) { min = Math.Min(min, ca); max = Math.Max(max, ca); }
        if (max == min) { max += 1; min -= 1; }
        var pad = (max - min) * 0.08m; min -= pad; max += pad;
        double Y(decimal v) => a.Bottom - (double)((v - min) / (max - min)) * a.Height;

        // Rejilla y eje de precios (derecha, convención del rubro)
        var rejilla = new Pen(new SolidColorBrush(Color.FromArgb(0x26, 0x5A, 0x7A, 0x99)), 1);
        for (var k = 0; k <= 5; k++)
        {
            var v = min + (max - min) * k / 5;
            var y = Y(v);
            dc.DrawLine(rejilla, new Point(a.Left, y), new Point(a.Right, y));
            dc.DrawText(Txt(v.ToString("N2", Es), 11, Brochas.Texto3, dpi), new Point(a.Right + 8, y - 7));
        }
        DibujarEjeTiempo(dc, a, rejilla, dpi);

        dc.PushClip(new RectangleGeometry(a));
        var periodo = Periodos.Duracion(Resolucion);
        var yCierre = CierreAnterior is { } c ? Y(c) : (double?)null;

        if (ComoVelas)
        {
            var anchoPeriodo = periodo.TotalSeconds / (Hasta - Desde).TotalSeconds * a.Width;
            var cuerpo = Math.Clamp(anchoPeriodo * 0.7, 1, 18);
            foreach (var v in velas)
            {
                var x = X(v.FechaHora + periodo / 2);
                var sube = v.Cierre >= v.Apertura;
                var b = sube ? Brochas.Verde : Brochas.Rojo;
                dc.DrawLine(new Pen(b, 1), new Point(x, Y(v.Maximo)), new Point(x, Y(v.Minimo)));
                var y1 = Y(Math.Max(v.Apertura, v.Cierre)); var y2 = Y(Math.Min(v.Apertura, v.Cierre));
                dc.DrawRectangle(b, null, new Rect(x - cuerpo / 2, y1, cuerpo, Math.Max(1, y2 - y1)));
            }
        }
        else
        {
            // Segmentos continuos; si falta más de 1,5 períodos, se corta la línea (hueco visible).
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                for (var i = 0; i < velas.Count; i++)
                {
                    var p = new Point(X(velas[i].FechaHora + periodo / 2), Y(velas[i].Cierre));
                    var corte = i == 0 || velas[i].FechaHora - velas[i - 1].FechaHora > periodo * 1.5 && Resolucion < Resolucion.D1;
                    if (corte) g.BeginFigure(p, false, false); else g.LineTo(p, true, true);
                }
            }
            geo.Freeze();
            if (yCierre is { } yc)
            {
                // Verde por encima del cierre anterior, rojo por debajo (§7.10).
                dc.PushClip(new RectangleGeometry(new Rect(a.Left, a.Top, a.Width, Math.Max(0, yc - a.Top))));
                dc.DrawGeometry(null, new Pen(Brochas.Verde, 2) { LineJoin = PenLineJoin.Round }, geo);
                dc.Pop();
                dc.PushClip(new RectangleGeometry(new Rect(a.Left, yc, a.Width, Math.Max(0, a.Bottom - yc))));
                dc.DrawGeometry(null, new Pen(Brochas.Rojo, 2) { LineJoin = PenLineJoin.Round }, geo);
                dc.Pop();
            }
            else dc.DrawGeometry(null, new Pen(Brochas.Azul, 2) { LineJoin = PenLineJoin.Round }, geo);
        }

        // Cierre del día anterior: línea punteada
        if (yCierre is { } ycl && CierreAnterior is { } cav)
        {
            dc.DrawLine(new Pen(Brochas.Texto2, 1) { DashStyle = new DashStyle([4, 4], 0) }, new Point(a.Left, ycl), new Point(a.Right, ycl));
            var ft = Txt($"Cierre ant. {cav.ToString("N2", Es)}", 11, Brochas.Texto2, dpi);
            dc.DrawRoundedRectangle(Brochas.Fondo, null, new Rect(a.Left + 6, ycl - ft.Height - 4, ft.Width + 10, ft.Height + 2), 4, 4);
            dc.DrawText(ft, new Point(a.Left + 11, ycl - ft.Height - 3));
        }

        // Máximo y mínimo del período visible
        var vMax = velas.MaxBy(v => v.Maximo)!; var vMin = velas.MinBy(v => v.Minimo)!;
        Marca(dc, X(vMax.FechaHora + periodo / 2), Y(vMax.Maximo), $"Máx {vMax.Maximo.ToString("N2", Es)}", arriba: true, dpi);
        Marca(dc, X(vMin.FechaHora + periodo / 2), Y(vMin.Minimo), $"Mín {vMin.Minimo.ToString("N2", Es)}", arriba: false, dpi);
        dc.Pop();

        // Último precio en el eje
        var ultimo = velas[^1].Cierre;
        var yu = Y(ultimo);
        if (yu >= a.Top && yu <= a.Bottom)
        {
            var ft = Txt(ultimo.ToString("N2", Es), 11.5, Brushes.Black, dpi, negrita: true);
            dc.DrawRoundedRectangle(Brochas.Oro, null, new Rect(a.Right + 2, yu - 10, ft.Width + 12, 20), 4, 4);
            dc.DrawText(ft, new Point(a.Right + 8, yu - ft.Height / 2));
        }

        if (_cursor is { } cur && a.Contains(cur) && _arrastre is null) Cruz(dc, a, cur, velas, periodo, Y, dpi);
    }

    private void Cruz(DrawingContext dc, Rect a, Point cur, List<VelaDto> velas, TimeSpan periodo, Func<decimal, double> Y, double dpi)
    {
        var t = T(cur.X);
        var v = velas.MinBy(x => Math.Abs((x.FechaHora + periodo / 2 - t).Ticks))!;
        var x = X(v.FechaHora + periodo / 2);
        var guia = new Pen(Brochas.Guia, 1) { DashStyle = new DashStyle([3, 3], 0) };
        dc.DrawLine(guia, new Point(x, a.Top), new Point(x, a.Bottom));
        dc.DrawLine(guia, new Point(a.Left, cur.Y), new Point(a.Right, cur.Y));
        dc.DrawEllipse(Brochas.Oro, null, new Point(x, Y(v.Cierre)), 4, 4);

        var local = v.FechaHora.ToLocalTime();
        var lineas = new[]
        {
            Resolucion >= Resolucion.D1 ? local.ToString("dd MMM yyyy", Es) : local.ToString("dd MMM yyyy · HH:mm", Es),
            $"Ap {v.Apertura.ToString("N2", Es)}   Máx {v.Maximo.ToString("N2", Es)}",
            $"Cie {v.Cierre.ToString("N2", Es)}   Mín {v.Minimo.ToString("N2", Es)}",
        };
        var fts = lineas.Select((l, i) => Txt(l, i == 0 ? 11 : 12, i == 0 ? Brochas.Texto3 : Brushes.White, dpi, negrita: i > 0)).ToList();
        var w = fts.Max(f => f.Width) + 22; var h = fts.Sum(f => f.Height) + 16;
        var bx = x + 14 + w > a.Right ? x - 14 - w : x + 14;
        var by = Math.Clamp(cur.Y - h - 10, a.Top, a.Bottom - h);
        dc.DrawRoundedRectangle(Brochas.Tooltip, new Pen(Brochas.BordeTooltip, 1), new Rect(bx, by, w, h), 8, 8);
        var yy = by + 8;
        foreach (var f in fts) { dc.DrawText(f, new Point(bx + 11, yy)); yy += f.Height; }
    }

    private void Marca(DrawingContext dc, double x, double y, string texto, bool arriba, double dpi)
    {
        var ft = Txt(texto, 10.5, Brochas.Texto2, dpi);
        var ty = arriba ? y - ft.Height - 6 : y + 6;
        var tx = Math.Clamp(x - ft.Width / 2, Area.Left, Area.Right - ft.Width);
        dc.DrawEllipse(null, new Pen(Brochas.Texto2, 1.2), new Point(x, y), 3, 3);
        dc.DrawText(ft, new Point(tx, Math.Clamp(ty, Area.Top, Area.Bottom - ft.Height)));
    }

    private void DibujarEjeTiempo(DrawingContext dc, Rect a, Pen rejilla, double dpi)
    {
        // Formato según la resolución: HH:mm · dd MMM · MMM yyyy
        var formato = Resolucion switch
        {
            <= Resolucion.H4 => (Hasta - Desde) > TimeSpan.FromDays(1) ? "dd MMM HH:mm" : "HH:mm",
            Resolucion.MES1 => "MMM yyyy",
            _ => (Hasta - Desde) > TimeSpan.FromDays(400) ? "MMM yyyy" : "dd MMM",
        };
        const int etiquetas = 7;
        for (var i = 0; i <= etiquetas; i++)
        {
            var t = Desde + TimeSpan.FromTicks((Hasta - Desde).Ticks * i / etiquetas);
            var x = X(t);
            dc.DrawLine(rejilla, new Point(x, a.Top), new Point(x, a.Bottom));
            var ft = Txt(DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime().ToString(formato, Es), 11, Brochas.Texto3, dpi);
            dc.DrawText(ft, new Point(Math.Clamp(x - ft.Width / 2, a.Left, a.Right - ft.Width), a.Bottom + 8));
        }
    }

    private FormattedText Txt(string s, double tam, Brush b, double dpi, bool negrita = false)
        => new(s, Es, FlowDirection.LeftToRight, negrita ? LetraNegrita : Letra, tam, b, dpi);
}
