using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OroControl.Escritorio.Vistas;
using OroControl.Negocio.Excepciones;

namespace OroControl.Escritorio.Infraestructura;

public interface IDialogos
{
    bool Confirmar(string titulo, string mensaje, string aceptar = "Aceptar", bool peligro = false);
    string? PedirTexto(string titulo, string etiqueta, string? inicial = null);
    void Informar(string titulo, string mensaje);
    string? GuardarArchivo(string nombre, string filtro);
    string? AbrirArchivo(string filtro);
}

public sealed class Dialogos : IDialogos
{
    public bool Confirmar(string titulo, string mensaje, string aceptar = "Aceptar", bool peligro = false)
        => DialogoWindow.Mostrar(titulo, mensaje, aceptar, "Cancelar", peligro, pedirTexto: false, out _);

    public string? PedirTexto(string titulo, string etiqueta, string? inicial = null)
        => DialogoWindow.Mostrar(titulo, etiqueta, "Aceptar", "Cancelar", false, pedirTexto: true, out var t, inicial) ? t : null;

    public void Informar(string titulo, string mensaje)
        => DialogoWindow.Mostrar(titulo, mensaje, "Entendido", null, false, pedirTexto: false, out _);

    public string? GuardarArchivo(string nombre, string filtro)
    {
        var d = new Microsoft.Win32.SaveFileDialog { FileName = nombre, Filter = filtro };
        return d.ShowDialog() == true ? d.FileName : null;
    }

    public string? AbrirArchivo(string filtro)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = filtro };
        return d.ShowDialog() == true ? d.FileName : null;
    }
}

public enum TipoNotificacion { Exito, Advertencia, Error, Info }

public sealed partial class Notificacion(TipoNotificacion tipo, string titulo, string mensaje) : ObservableObject
{
    public TipoNotificacion Tipo { get; } = tipo;
    public string Titulo { get; } = titulo;
    public string Mensaje { get; } = mensaje;
}

/// <summary>Toasts abajo a la derecha: confirmación de acciones sin ventanas modales (brief §30).</summary>
public sealed partial class Notificaciones : ObservableObject
{
    public ObservableCollection<Notificacion> Items { get; } = [];

    public void Mostrar(TipoNotificacion tipo, string titulo, string mensaje, int segundos = 5)
    {
        var n = new Notificacion(tipo, titulo, mensaje);
        Application.Current.Dispatcher.Invoke(() => Items.Add(n));
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(segundos) };
        t.Tick += (_, _) => { t.Stop(); Items.Remove(n); };
        t.Start();
    }

    [RelayCommand]
    private void Cerrar(Notificacion n) => Items.Remove(n);

    public void Exito(string titulo, string mensaje = "") => Mostrar(TipoNotificacion.Exito, titulo, mensaje);
    public void Advertencia(string titulo, string mensaje) => Mostrar(TipoNotificacion.Advertencia, titulo, mensaje, 8);
    public void Error(string titulo, string mensaje) => Mostrar(TipoNotificacion.Error, titulo, mensaje, 9);
}

/// <summary>Cada pantalla es un ViewModel. La navegación crea uno nuevo por visita.</summary>
public abstract partial class PaginaVM(Notificaciones notificaciones) : ObservableObject
{
    protected Notificaciones Notificaciones { get; } = notificaciones;

    [ObservableProperty] private bool _ocupado;

    public virtual Task AlCargarAsync(object? parametro) => Task.CompletedTask;
    public virtual void AlSalir() { }

    /// <summary>Corre una operación mostrando las reglas de negocio como notificación, sin romper la app.</summary>
    protected async Task<bool> Ejecutar(Func<Task> accion, string? exito = null)
    {
        Ocupado = true;
        try
        {
            await accion();
            if (exito is not null) Notificaciones.Exito(exito);
            return true;
        }
        catch (ReglaNegocioException e)
        {
            Notificaciones.Advertencia("No se pudo completar", e.Message);
            return false;
        }
        catch (Entidades.Excepciones.DatoRechazadoException e)
        {
            Notificaciones.Advertencia("No se pudo guardar", e.Message);
            return false;
        }
        catch (Exception e)
        {
            Notificaciones.Error("Error inesperado", e.Message);
            return false;
        }
        finally { Ocupado = false; }
    }
}

public interface INavegador
{
    void Ir<T>(object? parametro = null) where T : PaginaVM;
}
