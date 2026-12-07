using Microsoft.EntityFrameworkCore;
using OroControl.AccesoDatos.Contexto;
using OroControl.AccesoDatos.Contratos;
using OroControl.AccesoDatos.Repositorios;
using OroControl.Entidades.Modelos;

namespace OroControl.AccesoDatos;

public sealed class UnidadDeTrabajo(ContextoOro contexto) : IUnidadDeTrabajo
{
    private IRepositorioCompra? _compras;
    private IRepositorioLote? _lotes;
    private IRepositorio<Venta>? _ventas;
    private IRepositorio<Gasto>? _gastos;
    private IRepositorio<Proveedor>? _proveedores;
    private IRepositorio<Comprador>? _compradores;
    private IRepositorioCaja? _caja;
    private IRepositorio<PaqueteImportado>? _paquetes;
    private IRepositorioCotizacion? _cotizaciones;
    private IRepositorio<Parametro>? _parametros;
    private IRepositorio<Usuario>? _usuarios;
    private IRepositorioCajaDia? _cajasDia;

    public IRepositorioCompra Compras => _compras ??= new RepositorioCompra(contexto);
    public IRepositorioLote Lotes => _lotes ??= new RepositorioLote(contexto);
    public IRepositorio<Venta> Ventas => _ventas ??= new RepositorioBase<Venta>(contexto);
    public IRepositorio<Gasto> Gastos => _gastos ??= new RepositorioBase<Gasto>(contexto);
    public IRepositorio<Proveedor> Proveedores => _proveedores ??= new RepositorioBase<Proveedor>(contexto);
    public IRepositorio<Comprador> Compradores => _compradores ??= new RepositorioBase<Comprador>(contexto);
    public IRepositorioCaja Caja => _caja ??= new RepositorioCaja(contexto);
    public IRepositorio<PaqueteImportado> Paquetes => _paquetes ??= new RepositorioBase<PaqueteImportado>(contexto);
    public IRepositorioCotizacion Cotizaciones => _cotizaciones ??= new RepositorioCotizacion(contexto);
    public IRepositorio<Parametro> Parametros => _parametros ??= new RepositorioParametro(contexto);
    public IRepositorio<Usuario> Usuarios => _usuarios ??= new RepositorioBase<Usuario>(contexto);
    public IRepositorioCajaDia CajasDia => _cajasDia ??= new RepositorioCajaDia(contexto);

    public async Task<int> GuardarCambiosAsync()
    {
        TraductorErrores.ValidarLargos(contexto.ChangeTracker);
        try { return await contexto.SaveChangesAsync(); }
        catch (DbUpdateException ex) { throw TraductorErrores.Traducir(ex); }
    }

    public Task EjecutarEnTransaccionAsync(Func<Task> operacion)
        => EjecutarEnTransaccionAsync(async () => { await operacion(); return 0; });

    public async Task<T> EjecutarEnTransaccionAsync<T>(Func<Task<T>> operacion)
    {
        if (contexto.Database.CurrentTransaction is not null)
            return await operacion();   // ya dentro de una transacción externa

        await using var tx = await contexto.Database.BeginTransactionAsync();
        try
        {
            var resultado = await operacion();
            await GuardarCambiosAsync();
            await tx.CommitAsync();
            return resultado;
        }
        catch
        {
            await tx.RollbackAsync();
            contexto.ChangeTracker.Clear();
            throw;
        }
    }

    public void Dispose() => contexto.Dispose();
    public ValueTask DisposeAsync() => contexto.DisposeAsync();
}

internal sealed class RepositorioParametro(ContextoOro contexto) : RepositorioBase<Parametro>(contexto)
{
    // La clave de Parametro es texto; ObtenerPorIdAsync(int) no aplica.
    public override Task<Parametro?> ObtenerPorIdAsync(int id) => Task.FromResult<Parametro?>(null);
}

public sealed class FabricaUnidadDeTrabajo(IDbContextFactory<ContextoOro> fabrica) : IFabricaUnidadDeTrabajo
{
    public IUnidadDeTrabajo Crear() => new UnidadDeTrabajo(fabrica.CreateDbContext());
}
