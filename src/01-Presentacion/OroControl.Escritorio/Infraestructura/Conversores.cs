using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using OroControl.Entidades.Enums;
using OroControl.Negocio.Servicios;

namespace OroControl.Escritorio.Infraestructura;

/// <summary>
/// Formato único para toda la app (es-PE: punto decimal, coma de miles, "S/ 18,750.00").
/// Solo formatea: ningún cálculo de dinero vive en la presentación (§2.2).
/// </summary>
public static class Formato
{
    public static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    public static string Soles(decimal? v) => v is null ? "—" : "S/ " + v.Value.ToString("N2", Cultura);
    public static string SolesConSigno(decimal? v) => v is null ? "—" : (v >= 0 ? "+" : "−") + "S/ " + Math.Abs(v.Value).ToString("N2", Cultura);
    public static string Usd(decimal? v) => v is null ? "—" : "US$ " + v.Value.ToString("N2", Cultura);
    public static string Gramos(decimal? v, int dec = 2) => v is null ? "—" : v.Value.ToString("N" + dec, Cultura) + " g";
    public static string Porcentaje(decimal? v) => v is null ? "—" : v.Value.ToString("N2", Cultura) + " %";
    public static string PorcentajeConSigno(decimal? v) => v is null ? "—" : (v >= 0 ? "+" : "−") + Math.Abs(v.Value).ToString("N2", Cultura) + " %";
    public static string Numero(decimal? v, int dec = 2) => v is null ? "—" : v.Value.ToString("N" + dec, Cultura);
    public static string Antiguedad(DateTime utc)
    {
        if (utc == DateTime.MinValue) return "sin datos";
        var t = DateTime.UtcNow - DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        if (t.TotalSeconds < 60) return "hace segundos";
        if (t.TotalMinutes < 60) return $"hace {(int)t.TotalMinutes} min";
        if (t.TotalHours < 48) return $"hace {(int)t.TotalHours} h";
        return $"hace {(int)t.TotalDays} días";
    }

    /// <summary>Acepta punto o coma como decimal. Sin separador de miles.</summary>
    public static bool TryDecimal(string? texto, out decimal valor)
    {
        valor = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var t = texto.Trim().Replace(" ", "").Replace("S/", "").Replace("US$", "");
        var ultimoPunto = t.LastIndexOf('.');
        var ultimaComa = t.LastIndexOf(',');
        if (ultimoPunto >= 0 && ultimaComa >= 0)
            t = ultimoPunto > ultimaComa ? t.Replace(",", "") : t.Replace(".", "").Replace(',', '.');
        else if (ultimaComa >= 0)
            t = t.Replace(',', '.');
        return decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out valor);
    }

    public static decimal? Decimal(string? texto) => TryDecimal(texto, out var v) ? v : null;
}

public sealed class SolesConv : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c) => Formato.Soles(v as decimal?);
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class GramosConv : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c)
        => Formato.Gramos(v as decimal?, p is string s && int.TryParse(s, out var d) ? d : 2);
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class PorcentajeConv : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c) => Formato.Porcentaje(v as decimal?);
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class NumeroConv : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c)
        => Formato.Numero(v as decimal?, p is string s && int.TryParse(s, out var d) ? d : 2);
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class VisibleSiConv : IValueConverter
{
    public bool Invertir { get; set; }
    public object Convert(object? v, Type t, object? p, CultureInfo c)
    {
        var visible = v switch
        {
            bool b => b,
            null => false,
            string s => !string.IsNullOrWhiteSpace(s),
            int i => i != 0,
            decimal d => d != 0,
            System.Collections.ICollection col => col.Count > 0,
            _ => true,
        };
        return visible ^ Invertir ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

/// <summary>Valor numérico → verde / rojo (/ ámbar si es cero).</summary>
public sealed class SignoBrushConv : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c) => v switch
    {
        decimal d when d > 0 => Pinceles.Exito,
        decimal d when d < 0 => Pinceles.Error,
        _ => Pinceles.TextoSecundario,
    };
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class EstadoLoteConv : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c)
    {
        if (v is not EstadoLote e) return Binding.DoNothing;
        if (p as string == "texto") return Etiquetas.Estado(e).ToUpperInvariant();
        return e switch
        {
            EstadoLote.Abierto => Pinceles.Exito,
            EstadoLote.Cerrado => Pinceles.Advertencia,
            EstadoLote.EnViaje => Pinceles.Info,
            _ => Pinceles.Oro,
        };
    }
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class FrescuraConv : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c)
    {
        if (v is not EstadoFrescura f) return Binding.DoNothing;
        if (p as string == "texto")
            return f switch { EstadoFrescura.EnLinea => "En línea", EstadoFrescura.Desactualizado => "Desactualizado", _ => "Sin conexión" };
        return f switch { EstadoFrescura.EnLinea => Pinceles.Exito, EstadoFrescura.Desactualizado => Pinceles.Advertencia, _ => Pinceles.Error };
    }
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class SemaforoConv : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c)
    {
        var s = v is SemaforoCompra x ? x : SemaforoCompra.SinDatos;
        if (p as string == "fondo")
            return s switch
            {
                SemaforoCompra.Verde => Pinceles.ExitoTenue, SemaforoCompra.Ambar => Pinceles.AdvertenciaTenue,
                SemaforoCompra.Rojo => Pinceles.ErrorTenue, _ => Pinceles.Hover,
            };
        if (p as string == "texto")
            return s switch
            {
                SemaforoCompra.Verde => "FAVORABLE", SemaforoCompra.Ambar => "ELEVADO",
                SemaforoCompra.Rojo => "SOBRE EL LÍMITE", _ => "SIN EVALUAR",
            };
        return s switch
        {
            SemaforoCompra.Verde => Pinceles.Exito, SemaforoCompra.Ambar => Pinceles.Advertencia,
            SemaforoCompra.Rojo => Pinceles.Error, _ => Pinceles.TextoSecundario,
        };
    }
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class NivelAlertaConv : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c) => v switch
    {
        NivelAlerta.Riesgo => p as string == "fondo" ? Pinceles.ErrorTenue : Pinceles.Error,
        NivelAlerta.Advertencia => p as string == "fondo" ? Pinceles.AdvertenciaTenue : Pinceles.Advertencia,
        _ => p as string == "fondo" ? Pinceles.AzulTenue : Pinceles.Info,
    };
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class MovimientoConv : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c)
    {
        if (v is not TipoMovimientoCaja m) return Binding.DoNothing;
        if (p as string == "texto") return Etiquetas.Movimiento(m);
        return m switch
        {
            TipoMovimientoCaja.Aporte or TipoMovimientoCaja.AnulacionCompra or TipoMovimientoCaja.SobranteArqueo => Pinceles.Exito,
            TipoMovimientoCaja.Venta => Pinceles.Oro,
            TipoMovimientoCaja.Compra => Pinceles.Info,
            TipoMovimientoCaja.Gasto => Pinceles.Advertencia,
            _ => Pinceles.Error,
        };
    }
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

public sealed class EtiquetaConv : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c) => v switch
    {
        CategoriaGasto g => Etiquetas.Categoria(g),
        MetodoLey m => Etiquetas.Metodo(m),
        OrigenRegistro o => Etiquetas.Origen(o),
        EstadoLote e => Etiquetas.Estado(e),
        RolUsuario r => Etiquetas.Rol(r),
        _ => v?.ToString() ?? "",
    };
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c) => Binding.DoNothing;
}

/// <summary>Para RadioButton/segmentos: IsChecked = (valor == parámetro); al marcar, devuelve el parámetro.</summary>
public sealed class IgualConv : IValueConverter
{
    public object Convert(object? v, Type t, object? p, CultureInfo c) => Equals(v?.ToString(), p?.ToString());
    public object ConvertBack(object? v, Type t, object? p, CultureInfo c)
    {
        if (v is not true || p is null) return Binding.DoNothing;
        return t.IsEnum ? Enum.Parse(t, p.ToString()!) : t == typeof(bool) ? bool.Parse(p.ToString()!) : p;
    }
}

public static class Pinceles
{
    private static Brush B(string clave) => (Brush)Application.Current.Resources[clave];
    public static Brush Exito => B("B.Exito");
    public static Brush Error => B("B.Error");
    public static Brush Advertencia => B("B.Advertencia");
    public static Brush Info => B("B.Info");
    public static Brush Oro => B("B.OroBrillante");
    public static Brush TextoSecundario => B("B.TextoSecundario");
    public static Brush ExitoTenue => B("B.ExitoTenue");
    public static Brush ErrorTenue => B("B.ErrorTenue");
    public static Brush AdvertenciaTenue => B("B.AdvertenciaTenue");
    public static Brush AzulTenue => B("B.AzulTenue");
    public static Brush Hover => B("B.Hover");
}
