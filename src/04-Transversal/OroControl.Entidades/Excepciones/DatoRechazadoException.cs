namespace OroControl.Entidades.Excepciones;

/// <summary>
/// La base de datos rechazó un dato (texto demasiado largo, valor duplicado, regla de la base…).
/// El mensaje ya está en español y listo para mostrar al usuario.
/// </summary>
public sealed class DatoRechazadoException(string mensaje, Exception? interna = null) : Exception(mensaje, interna);
