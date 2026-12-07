namespace OroControl.Negocio.Excepciones;

/// <summary>Una regla de negocio impide la operación. El mensaje se muestra tal cual al usuario.</summary>
public sealed class ReglaNegocioException(string regla, string mensaje) : Exception(mensaje)
{
    /// <summary>Código de la regla del documento (R1…R10, C1…C8) o "VAL" para validaciones.</summary>
    public string Regla { get; } = regla;
}
