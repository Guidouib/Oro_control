using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;

namespace OroControl.AccesoDatos;

/// <summary>Quién tiene la sesión iniciada en esta instancia de la app. Lo fija el servicio de usuarios al ingresar.</summary>
public interface IUsuarioActual
{
    int? Id { get; }
}

/// <summary>Singleton: una sola sesión por aplicación abierta.</summary>
public sealed class SesionUsuario : IUsuarioActual
{
    public int? Id { get; set; }
}

/// <summary>
/// Pone el autor en cada registro antes de guardarlo, para que ningún servicio tenga que acordarse:
/// <list type="bullet">
/// <item>al insertar cualquier <see cref="IConUsuario"/>: <c>UsuarioId</c>;</item>
/// <item>al anular una compra: <c>UsuarioAnulacionId</c>;</item>
/// <item>al cerrar una caja del día: <c>UsuarioCierreId</c>.</item>
/// </list>
/// Sin sesión (pruebas, sembrador de demo) deja los campos en NULL. Nunca pisa un valor ya puesto.
/// </summary>
public sealed class InterceptorAuditoria(IUsuarioActual usuario) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData e, InterceptionResult<int> resultado)
    {
        Marcar(e.Context);
        return resultado;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e, InterceptionResult<int> resultado,
        CancellationToken ct = default)
    {
        Marcar(e.Context);
        return ValueTask.FromResult(resultado);
    }

    private void Marcar(DbContext? ctx)
    {
        if (ctx is null || usuario.Id is not { } id) return;
        foreach (var entrada in ctx.ChangeTracker.Entries())
        {
            switch (entrada.Entity)
            {
                case IConUsuario r when entrada.State == EntityState.Added && r.UsuarioId is null:
                    r.UsuarioId = id;
                    break;
                case Compra c when entrada.State == EntityState.Modified && c.Anulada && c.UsuarioAnulacionId is null:
                    c.UsuarioAnulacionId = id;
                    break;
            }
            if (entrada.Entity is CajaDia d && d.Estado == EstadoCajaDia.Cerrada && d.UsuarioCierreId is null)
                d.UsuarioCierreId = id;
        }
    }
}
