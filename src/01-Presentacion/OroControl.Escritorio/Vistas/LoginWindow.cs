using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using OroControl.Entidades.Dtos;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Excepciones;

namespace OroControl.Escritorio.Vistas;

/// <summary>
/// Inicio de sesión. Si la base no tiene usuarios (primer arranque), pide crear el administrador.
/// Devuelve el usuario que ingresó, o null si se cerró la ventana.
/// </summary>
public sealed class LoginWindow : Window
{
    private readonly IServicioUsuario _usuarios;
    private readonly bool _primerUsuario;
    private readonly TextBox _usuario = new();
    private readonly TextBox? _nombre;
    private readonly PasswordBox _clave = Clave();
    private readonly PasswordBox? _confirmar;
    private readonly TextBlock _error;
    private readonly Button _ingresar;

    public UsuarioDto? Resultado { get; private set; }

    private LoginWindow(IServicioUsuario usuarios, bool primerUsuario, string? ultimoUsuario)
    {
        _usuarios = usuarios;
        _primerUsuario = primerUsuario;
        R<Style>("T.Seccion");   // falla aquí, y no a medio dibujar, si faltan los recursos del tema

        Title = "OroControl · Iniciar sesión";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = R<FontFamily>("Fuente");
        Foreground = R<Brush>("B.Texto");

        var panel = new StackPanel { Width = 380 };

        var marca = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 22) };
        marca.Children.Add(new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(10), Background = R<Brush>("B.BotonOro"),
            Child = new Path
            {
                Data = R<Geometry>("Ico.Lingote"), Style = R<Style>("Icono"), Stroke = new SolidColorBrush(Color.FromRgb(0x1A, 0x12, 0x00)),
                StrokeThickness = 2, Width = 22, Height = 22,
            },
        });
        var titulo = new TextBlock { FontSize = 20, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        titulo.Inlines.Add(new System.Windows.Documents.Run("Oro") { Foreground = R<Brush>("B.OroBrillante") });
        titulo.Inlines.Add(new System.Windows.Documents.Run("Control"));
        marca.Children.Add(titulo);
        panel.Children.Add(marca);

        panel.Children.Add(new TextBlock
        {
            Text = primerUsuario ? "Crea el administrador" : "Iniciar sesión",
            Style = R<Style>("T.Seccion"), FontSize = 18,
        });
        panel.Children.Add(new TextBlock
        {
            Text = primerUsuario
                ? "Es la primera vez que se abre esta base. El administrador podrá crear los demás usuarios en Sistema › Usuarios."
                : "Cada compra, gasto y movimiento de caja queda registrado a nombre de quien ingresa.",
            Style = R<Style>("T.Secundario"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 18),
        });

        _usuario.Text = ultimoUsuario ?? "";
        panel.Children.Add(Campo("Usuario", _usuario));
        if (primerUsuario)
        {
            _nombre = new TextBox();
            panel.Children.Add(Campo("Nombre completo", _nombre));
        }
        panel.Children.Add(Campo("Contraseña", _clave));
        if (primerUsuario)
        {
            _confirmar = Clave();
            panel.Children.Add(Campo("Repite la contraseña", _confirmar));
        }

        _error = new TextBlock
        {
            Foreground = R<Brush>("B.Error"), TextWrapping = TextWrapping.Wrap, FontSize = 13,
            Margin = new Thickness(2, 0, 0, 12), Visibility = Visibility.Collapsed,
        };
        panel.Children.Add(_error);

        var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        var salir = new Button { Content = "Salir", Style = R<Style>("BotonSecundario"), IsCancel = true, Margin = new Thickness(0, 0, 10, 0) };
        salir.Click += (_, _) => DialogResult = false;
        _ingresar = new Button { Content = primerUsuario ? "Crear e ingresar" : "Ingresar", Style = R<Style>("BotonPrimario"), IsDefault = true };
        _ingresar.Click += async (_, _) => await IngresarAsync();
        botones.Children.Add(salir);
        botones.Children.Add(_ingresar);
        panel.Children.Add(botones);

        Content = new Border
        {
            Child = panel, Margin = new Thickness(24), Padding = new Thickness(30, 26, 30, 26), CornerRadius = new CornerRadius(14),
            Background = R<Brush>("B.Panel"), BorderBrush = R<Brush>("B.BordeTarjeta"), BorderThickness = new Thickness(1),
            Effect = R<System.Windows.Media.Effects.Effect>("Sombra"),
        };
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        Loaded += (_, _) => (string.IsNullOrEmpty(_usuario.Text) ? (IInputElement)_usuario : _clave).Focus();
    }

    /// <summary>Muestra la ventana (modal) y devuelve el usuario que ingresó; null si la cerró.</summary>
    public static async Task<UsuarioDto?> MostrarAsync(IServicioUsuario usuarios, string? ultimoUsuario = null)
    {
        var primer = !await usuarios.ExistenUsuariosAsync();
        var w = new LoginWindow(usuarios, primer, ultimoUsuario);
        return w.ShowDialog() == true ? w.Resultado : null;
    }

    private async Task IngresarAsync()
    {
        _error.Visibility = Visibility.Collapsed;
        _ingresar.IsEnabled = false;
        try
        {
            if (_primerUsuario)
            {
                if (_clave.Password != _confirmar!.Password) { Error("Las contraseñas no coinciden."); return; }
                Resultado = await _usuarios.CrearPrimerAdministradorAsync(_usuario.Text, _nombre!.Text, _clave.Password);
            }
            else
                Resultado = await _usuarios.IniciarSesionAsync(_usuario.Text, _clave.Password);
            DialogResult = true;
        }
        catch (ReglaNegocioException e) { Error(e.Message); _clave.Clear(); _clave.Focus(); }
        catch (Entidades.Excepciones.DatoRechazadoException e) { Error(e.Message); }
        catch (Exception e) { Error("No se pudo ingresar: " + e.Message); }
        finally { _ingresar.IsEnabled = true; }
    }

    private void Error(string texto)
    {
        _error.Text = texto;
        _error.Visibility = Visibility.Visible;
    }

    private static ContentControl Campo(string etiqueta, Control control)
        => new() { Style = R<Style>("Campo"), Tag = etiqueta, Content = control };

    /// <summary>PasswordBox con la misma apariencia que los TextBox del tema.</summary>
    private static PasswordBox Clave() => new()
    {
        Background = R<Brush>("B.FondoSecundario"), Foreground = R<Brush>("B.Texto"), BorderBrush = R<Brush>("B.Borde"),
        BorderThickness = new Thickness(1), CaretBrush = R<Brush>("B.AzulBrillante"), SelectionBrush = R<Brush>("B.Azul"),
        FontSize = 14, Padding = new Thickness(10, 8, 10, 8), VerticalContentAlignment = VerticalAlignment.Center, MinHeight = 51,
    };

    private static T R<T>(string clave) => (T)Application.Current.Resources[clave];
}
