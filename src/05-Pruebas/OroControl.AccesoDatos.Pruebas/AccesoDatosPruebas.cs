using Microsoft.EntityFrameworkCore;
using OroControl.AccesoDatos.Contexto;
using OroControl.AccesoDatos.Respaldo;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;

namespace OroControl.AccesoDatos.Pruebas;

public sealed class AccesoDatosPruebas : IDisposable
{
    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "oc-pruebas-" + Guid.NewGuid().ToString("N"));
    private readonly string _ruta;

    public AccesoDatosPruebas()
    {
        Directory.CreateDirectory(_carpeta);
        _ruta = Path.Combine(_carpeta, "orocontrol.db");
    }

    private ContextoOro Contexto() => new(new DbContextOptionsBuilder<ContextoOro>().UseSqlite($"Data Source={_ruta};Pooling=False").Options);

    [Fact]
    public async Task Decimales_SeGuardanComoTextoSinPerderPrecision()
    {
        await using (var ctx = Contexto())
        {
            await ctx.Database.MigrateAsync();
            ctx.CotizacionTicks.Add(new CotizacionTick
            {
                FechaHora = DateTime.UtcNow, OnzaUsd = 3885.123456789m, Fuente = "x", Origen = OrigenCotizacion.Api,
            });
            await ctx.SaveChangesAsync();
        }
        await using (var ctx = Contexto())
        {
            Assert.Equal(3885.123456789m, (await ctx.CotizacionTicks.SingleAsync()).OnzaUsd);
            var tipo = await ctx.Database.SqlQueryRaw<string>("SELECT typeof(OnzaUsd) AS Value FROM CotizacionTick").SingleAsync();
            Assert.Equal("text", tipo);   // nunca REAL (§8)
        }
    }

    [Fact]
    public async Task UnidadDeTrabajo_TransaccionFallidaNoGuardaNada()
    {
        await using (var ctx = Contexto()) await ctx.Database.MigrateAsync();
        await using (var uow = new UnidadDeTrabajo(Contexto()))
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => uow.EjecutarEnTransaccionAsync(async () =>
            {
                await uow.Proveedores.AgregarAsync(new Proveedor { Nombre = "X" });
                await uow.GuardarCambiosAsync();
                throw new InvalidOperationException("falla a mitad");
            }));
        }
        await using (var ctx = Contexto()) Assert.Equal(0, await ctx.Proveedores.CountAsync());
    }

    [Fact]
    public async Task Respaldo_CreaCopiaLegible_YConservaSoloN()
    {
        await using (var ctx = Contexto())
        {
            await ctx.Database.MigrateAsync();
            ctx.Proveedores.Add(new Proveedor { Nombre = "Respaldado" });
            await ctx.SaveChangesAsync();
        }
        var servicio = new ServicioRespaldo(new OpcionesBaseDatos { RutaArchivo = _ruta });
        var nube = Directory.CreateDirectory(Path.Combine(_carpeta, "nube")).FullName;
        var copia = await servicio.RespaldarAsync(nube);
        Assert.True(File.Exists(copia));
        Assert.Single(Directory.GetFiles(nube));

        await using var leido = new ContextoOro(new DbContextOptionsBuilder<ContextoOro>().UseSqlite($"Data Source={copia};Pooling=False").Options);
        Assert.Equal("Respaldado", (await leido.Proveedores.SingleAsync()).Nombre);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_carpeta, true); } catch (IOException) { }
    }
}
