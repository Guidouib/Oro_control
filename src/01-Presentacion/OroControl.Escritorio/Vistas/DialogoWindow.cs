using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace OroControl.Escritorio.Vistas;

/// <summary>Modal / ConfirmationDialog del design system, en oscuro.</summary>
public sealed class DialogoWindow : Window
{
    private readonly TextBox? _entrada;

    private DialogoWindow(string titulo, string mensaje, string aceptar, string? cancelar, bool peligro, bool pedirTexto, string? inicial)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Owner = Application.Current.MainWindow is { IsLoaded: true } w ? w : null;
        ShowInTaskbar = false;
        FontFamily = (FontFamily)Application.Current.Resources["Fuente"];

        var panel = new StackPanel { Width = 440 };
        panel.Children.Add(new TextBlock { Text = titulo, Style = (Style)Application.Current.Resources["T.Seccion"], FontSize = 17 });
        panel.Children.Add(new TextBlock
        {
            Text = mensaje, Style = (Style)Application.Current.Resources["T.Secundario"],
            Margin = new Thickness(0, 10, 0, 0), FontSize = 13.5,
        });
        if (pedirTexto)
        {
            _entrada = new TextBox { Text = inicial ?? "", Margin = new Thickness(0, 14, 0, 0) };
            panel.Children.Add(_entrada);
        }

        var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        if (cancelar is not null)
        {
            var bc = new Button { Content = cancelar, Style = (Style)Application.Current.Resources["BotonSecundario"], IsCancel = true, Margin = new Thickness(0, 0, 10, 0) };
            bc.Click += (_, _) => DialogResult = false;
            botones.Children.Add(bc);
        }
        var ba = new Button
        {
            Content = aceptar, IsDefault = true,
            Style = (Style)Application.Current.Resources[peligro ? "BotonPeligro" : "BotonPrimario"],
        };
        ba.Click += (_, _) => DialogResult = true;
        botones.Children.Add(ba);
        panel.Children.Add(botones);

        Content = new Border
        {
            Child = panel, Margin = new Thickness(24), Padding = new Thickness(26, 22, 26, 22), CornerRadius = new CornerRadius(14),
            Background = (Brush)Application.Current.Resources["B.Panel"],
            BorderBrush = (Brush)Application.Current.Resources[peligro ? "B.Error" : "B.BordeTarjeta"], BorderThickness = new Thickness(1),
            Effect = (System.Windows.Media.Effects.Effect)Application.Current.Resources["Sombra"],
        };
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        Loaded += (_, _) => (_entrada as IInputElement ?? ba).Focus();
    }

    public static bool Mostrar(string titulo, string mensaje, string aceptar, string? cancelar, bool peligro, bool pedirTexto,
        out string? texto, string? inicial = null)
    {
        var d = new DialogoWindow(titulo, mensaje, aceptar, cancelar, peligro, pedirTexto, inicial);
        var ok = d.ShowDialog() == true;
        texto = d._entrada?.Text;
        return ok;
    }
}
