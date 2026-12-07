using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using OroControl.Entidades.Excepciones;

namespace OroControl.AccesoDatos;

/// <summary>
/// Convierte los rechazos de la base de datos en mensajes en español. Sin esto, un texto largo o una regla
/// de SQL Server (R1, R4, R9…) llegarían a la pantalla como "An error occurred while saving the entity changes".
/// </summary>
internal static partial class TraductorErrores
{
    /// <summary>Valida los largos de texto del modelo antes de enviar nada a la base.</summary>
    public static void ValidarLargos(ChangeTracker tracker)
    {
        foreach (var entrada in tracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            foreach (var p in entrada.Properties)
            {
                if (p.Metadata.GetMaxLength() is not { } max || p.CurrentValue is not string texto || texto.Length <= max) continue;
                throw new DatoRechazadoException(
                    $"{Campo(entrada.Metadata.ClrType.Name, p.Metadata.Name)} admite hasta {max} caracteres y tiene {texto.Length}. Acórtalo e intenta de nuevo.");
            }
        }
    }

    public static Exception Traducir(DbUpdateException ex)
    {
        if (ex.InnerException is not SqlException sql) return ex;
        var objeto = NombreObjeto().Match(sql.Message) is { Success: true } m ? m.Value : null;

        var mensaje = sql.Number switch
        {
            2601 or 2627 => objeto switch
            {
                "UX_Lote_UnSoloAbierto" => "Ya hay un lote abierto. Solo puede existir uno a la vez (R1): ciérralo antes de abrir otro.",
                "UQ_Lote_Codigo" => "Ya existe un lote con ese código.",
                "UQ_Comprador_Codigo" => "Ya existe un comprador con ese código.",
                "UQ_PaqueteImportado_Hash" => "Este paquete ya fue importado: no se duplica nada (R9).",
                "IX_Agr_ResFecha" => "Ya existe la vela de ese período.",
                "UQ_Usuario_NombreUsuario" => "Ya existe un usuario con ese nombre de usuario.",
                "UQ_CajaDia_Fecha" => "La caja de hoy ya se abrió y se cerró. Para seguir operando hoy, un administrador debe reabrirla.",
                "UX_CajaDia_UnaAbierta" => "Ya hay una caja abierta. Ciérrala antes de abrir otra.",
                _ => $"Ya existe un registro con ese mismo valor ({objeto ?? "clave duplicada"}).",
            },
            547 when sql.Message.Contains("DELETE", StringComparison.OrdinalIgnoreCase)
                => "No se puede eliminar: hay otros registros que dependen de este.",
            547 => objeto switch
            {
                "CK_Compra_Ley" or "CK_Venta_LeyReal" => "La ley debe ser mayor que 0 y como máximo 1 (R4).",
                "CK_Compra_Anulacion" => "Una compra anulada debe tener fecha y motivo de anulación (R6).",
                "CK_Compra_GramosFinos" or "CK_Venta_GramosFinos" => "Los gramos finos no pueden superar el peso.",
                "CK_CajaMovimiento_Monto" => "Un movimiento de caja no puede ser de monto cero.",
                "CK_CotizacionAgregada_Vela" => "La vela tiene máximo, mínimo, apertura o cierre incoherentes.",
                not null when objeto.EndsWith("_Moneda", StringComparison.Ordinal) && objeto.StartsWith("FK_", StringComparison.Ordinal)
                    => "Moneda no válida: solo se admiten PEN y USD.",
                not null when objeto.StartsWith("FK_", StringComparison.Ordinal)
                    => $"El registro relacionado no existe ({objeto}).",
                not null => $"La base de datos rechazó el dato por la regla {objeto}.",
                _ => "La base de datos rechazó el dato por una de sus reglas.",
            },
            2628 or 8152 => "Un texto es más largo de lo que admite la base de datos.",
            _ => $"La base de datos rechazó la operación: {sql.Message}",
        };
        return new DatoRechazadoException(mensaje, ex);
    }

    private static string Campo(string entidad, string propiedad) => (entidad, propiedad) switch
    {
        (_, "Nombre") => $"El nombre ({entidad.ToLowerInvariant()})",
        ("Proveedor", "Documento") => "El documento del proveedor",
        (_, "Telefono") => "El teléfono",
        (_, "Zona") => "La zona",
        (_, "CodigoReinfo") => "El código REINFO",
        (_, "Observacion") => "La observación",
        ("Comprador", "Codigo") => "El código del comprador",
        (_, "MotivoAnulacion") => "El motivo de anulación",
        (_, "FotoRuta") => "La ruta de la foto",
        (_, "NumeroComprobante") => "El número de comprobante",
        ("Gasto", "Descripcion") => "La descripción del gasto",
        (_, "Glosa") => "La glosa",
        ("Parametro", "Valor") => "El valor de configuración",
        ("Usuario", "NombreUsuario") => "El nombre de usuario",
        ("Usuario", "NombreCompleto") => "El nombre completo",
        _ => $"El campo {propiedad} ({entidad})",
    };

    /// <summary>Nombre de la restricción o índice en el mensaje de SQL Server, en cualquier idioma.</summary>
    [GeneratedRegex(@"\b(?:PK|UQ|UX|IX|FK|CK)_[A-Za-z0-9_]+")]
    private static partial Regex NombreObjeto();
}
