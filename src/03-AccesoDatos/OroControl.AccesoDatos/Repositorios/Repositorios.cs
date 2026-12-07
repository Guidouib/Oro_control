using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using OroControl.AccesoDatos.Contexto;
using OroControl.AccesoDatos.Contratos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;

namespace OroControl.AccesoDatos.Repositorios;

// Nota: los decimales son TEXT en SQLite, así que las sumas y ordenamientos por monto se hacen en
// memoria (capa de negocio). Aquí solo se filtra por claves, fechas y estados.

public class RepositorioBase<T>(ContextoOro contexto) : IRepositorio<T> where T : class
{
    protected readonly ContextoOro Contexto = contexto;
    protected DbSet<T> Set => Contexto.Set<T>();

    public virtual async Task<T?> ObtenerPorIdAsync(int id) => await Set.FindAsync(id);

    public virtual async Task<IReadOnlyList<T>> ListarAsync(Expression<Func<T, bool>>? filtro = null)
        => filtro is null ? await Set.ToListAsync() : await Set.Where(filtro).ToListAsync();

    public Task<bool> ExisteAsync(Expression<Func<T, bool>> filtro) => Set.AnyAsync(filtro);

    public async Task AgregarAsync(T entidad) => await Set.AddAsync(entidad);
    public void Actualizar(T entidad) => Set.Update(entidad);
    public void Eliminar(T entidad) => Set.Remove(entidad);
}

public sealed class RepositorioCompra(ContextoOro contexto) : RepositorioBase<Compra>(contexto), IRepositorioCompra
{
    private IQueryable<Compra> ConRelaciones => Set.Include(c => c.Proveedor).Include(c => c.Lote);

    public async Task<IReadOnlyList<Compra>> ListarPorLoteAsync(int loteId, bool incluirAnuladas = true)
        => await ConRelaciones.Where(c => c.LoteId == loteId && (incluirAnuladas || !c.Anulada))
                              .OrderBy(c => c.Fecha).ThenBy(c => c.Id).ToListAsync();

    public async Task<IReadOnlyList<Compra>> ListarDesdeAsync(DateTime desde)
        => await ConRelaciones.Where(c => c.Fecha >= desde).OrderBy(c => c.Fecha).ToListAsync();

    public async Task<IReadOnlyList<Compra>> ListarPorProveedorAsync(int proveedorId)
        => await ConRelaciones.Where(c => c.ProveedorId == proveedorId).OrderByDescending(c => c.Fecha).ToListAsync();

    public async Task<IReadOnlyList<Compra>> ListarTodasAsync()
        => await ConRelaciones.OrderBy(c => c.Fecha).ToListAsync();
}

public sealed class RepositorioLote(ContextoOro contexto) : RepositorioBase<Lote>(contexto), IRepositorioLote
{
    private IQueryable<Lote> Completo => Set
        .Include(l => l.Compras).ThenInclude(c => c.Proveedor)
        .Include(l => l.Gastos)
        .Include(l => l.Ventas).ThenInclude(v => v.Comprador)
        .AsSplitQuery();

    public Task<Lote?> ObtenerAbiertoAsync()
        => Set.Where(l => l.Estado == EstadoLote.Abierto).OrderByDescending(l => l.Id).FirstOrDefaultAsync();

    public Task<Lote?> ObtenerPorCodigoAsync(string codigo)
        => Set.FirstOrDefaultAsync(l => l.Codigo == codigo);

    public Task<Lote?> ObtenerCompletoAsync(int id) => Completo.FirstOrDefaultAsync(l => l.Id == id);

    public async Task<IReadOnlyList<Lote>> ListarCompletosAsync(Expression<Func<Lote, bool>>? filtro = null)
        => filtro is null ? await Completo.OrderBy(l => l.Id).ToListAsync()
                          : await Completo.Where(filtro).OrderBy(l => l.Id).ToListAsync();

    public Task<int> ContarDelAnioAsync(int anio)
        => Set.CountAsync(l => l.Codigo.StartsWith($"LT-{anio}-"));

    public async Task<IReadOnlyList<Lote>> ListarPorEstadoAsync(params EstadoLote[] estados)
        => await Set.Where(l => estados.Contains(l.Estado)).OrderByDescending(l => l.Id).ToListAsync();
}

public sealed class RepositorioCaja(ContextoOro contexto) : RepositorioBase<CajaMovimiento>(contexto), IRepositorioCaja
{
    public async Task<decimal> UltimoSaldoAsync()
    {
        var pendiente = Contexto.ChangeTracker.Entries<CajaMovimiento>()
            .Where(e => e.State == EntityState.Added).Select(e => e.Entity).LastOrDefault();
        if (pendiente is not null) return pendiente.Saldo;

        var ultimo = await Set.OrderByDescending(m => m.Id).FirstOrDefaultAsync();
        return ultimo?.Saldo ?? 0m;
    }

    public async Task<IReadOnlyList<CajaMovimiento>> ListarRangoAsync(DateTime? desde, DateTime? hasta)
    {
        var q = Set.AsQueryable();
        if (desde is not null) q = q.Where(m => m.Fecha >= desde);
        if (hasta is not null) q = q.Where(m => m.Fecha <= hasta);
        return await q.OrderByDescending(m => m.Id).ToListAsync();
    }

    public async Task<IReadOnlyList<CajaMovimiento>> ListarPorCajaDiaAsync(int cajaDiaId)
        => await Set.Where(m => m.CajaDiaId == cajaDiaId).OrderBy(m => m.Id).ToListAsync();
}

public sealed class RepositorioCajaDia(ContextoOro contexto) : RepositorioBase<CajaDia>(contexto), IRepositorioCajaDia
{
    public Task<CajaDia?> ObtenerAbiertaAsync()
        => Set.Where(c => c.Estado == EstadoCajaDia.Abierta).OrderByDescending(c => c.Id).FirstOrDefaultAsync();

    public Task<CajaDia?> ObtenerPorFechaAsync(DateOnly fecha) => Set.FirstOrDefaultAsync(c => c.Fecha == fecha);

    public Task<CajaDia?> UltimaAsync() => Set.OrderByDescending(c => c.Fecha).FirstOrDefaultAsync();

    public async Task<IReadOnlyList<CajaDia>> ListarRecientesAsync(int cantidad)
        => await Set.OrderByDescending(c => c.Fecha).Take(cantidad).ToListAsync();
}

public sealed class RepositorioCotizacion(ContextoOro contexto) : IRepositorioCotizacion
{
    public async Task AgregarTickAsync(CotizacionTick tick) => await contexto.CotizacionTicks.AddAsync(tick);

    public Task<CotizacionTick?> UltimoTickAsync(bool soloApi = false)
        => contexto.CotizacionTicks.Where(t => !soloApi || t.Origen == OrigenCotizacion.Api)
                   .OrderByDescending(t => t.FechaHora).ThenByDescending(t => t.Id).FirstOrDefaultAsync();

    public async Task<IReadOnlyList<CotizacionTick>> TicksAsync(DateTime desdeUtc, DateTime hastaUtc)
        => await contexto.CotizacionTicks.Where(t => t.FechaHora >= desdeUtc && t.FechaHora < hastaUtc)
                         .OrderBy(t => t.FechaHora).ThenBy(t => t.Id).ToListAsync();

    public Task<int> EliminarTicksAnterioresAsync(DateTime limiteUtc)
        => contexto.CotizacionTicks.Where(t => t.FechaHora < limiteUtc).ExecuteDeleteAsync();

    public async Task<IReadOnlyList<CotizacionAgregada>> VelasAsync(Resolucion r, DateTime desdeUtc, DateTime hastaUtc)
        => await contexto.CotizacionesAgregadas
                         .Where(v => v.Resolucion == r && v.FechaHora >= desdeUtc && v.FechaHora < hastaUtc)
                         .OrderBy(v => v.FechaHora).ToListAsync();

    public Task<CotizacionAgregada?> VelaAsync(Resolucion r, DateTime inicioUtc)
        => contexto.CotizacionesAgregadas.FirstOrDefaultAsync(v => v.Resolucion == r && v.FechaHora == inicioUtc);

    public Task<CotizacionAgregada?> UltimaVelaAsync(Resolucion r)
        => contexto.CotizacionesAgregadas.Where(v => v.Resolucion == r).OrderByDescending(v => v.FechaHora).FirstOrDefaultAsync();

    public Task<CotizacionTick?> PrimerTickAsync()
        => contexto.CotizacionTicks.OrderBy(t => t.FechaHora).FirstOrDefaultAsync();

    public async Task AgregarVelaAsync(CotizacionAgregada vela) => await contexto.CotizacionesAgregadas.AddAsync(vela);

    public Task<CotizacionDiaria?> DiariaAsync(DateOnly fecha)
        => contexto.CotizacionesDiarias.FirstOrDefaultAsync(d => d.Fecha == fecha);

    public Task<CotizacionDiaria?> DiariaAnteriorAsync(DateOnly fecha)
        => contexto.CotizacionesDiarias.Where(d => d.Fecha < fecha).OrderByDescending(d => d.Fecha).FirstOrDefaultAsync();

    public async Task GuardarDiariaAsync(CotizacionDiaria diaria)
    {
        var existente = await contexto.CotizacionesDiarias.FindAsync(diaria.Fecha);
        if (existente is null) await contexto.CotizacionesDiarias.AddAsync(diaria);
        else
        {
            existente.OnzaUsd = diaria.OnzaUsd;
            existente.TipoCambio = diaria.TipoCambio;
            existente.Origen = diaria.Origen;
        }
    }
}
