using Microsoft.EntityFrameworkCore;
using OroControl.AccesoDatos.Contexto;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Excepciones;
using OroControl.Entidades.Modelos;

namespace OroControl.AccesoDatos.Pruebas;

/// <summary>
/// Mapeo contra SQL Server real. Solo corren con OROCONTROL_PRUEBAS_SQLSERVER=&lt;cadena&gt; apuntando a una base
/// de PRUEBA creada con database/OroControl_SqlServer2022.sql; sin la variable terminan sin hacer nada.
/// Cada prueba trabaja dentro de una transacción que se deshace al final: no deja datos.
/// </summary>
public sealed class SqlServerPruebas
{
    private static readonly string? Cadena = Environment.GetEnvironmentVariable("OROCONTROL_PRUEBAS_SQLSERVER");

    private static async Task EnTransaccionAsync(Func<ContextoOro, UnidadDeTrabajo, Task> prueba)
    {
        if (string.IsNullOrWhiteSpace(Cadena)) return;
        var opciones = new DbContextOptionsBuilder<ContextoOro>().UseSqlServer(Cadena).Options;
        await using var ctx = new ContextoOro(opciones);
        await using var tx = await ctx.Database.BeginTransactionAsync();   // se deshace al salir: sin Commit
        var uow = new UnidadDeTrabajo(ctx);
        await prueba(ctx, uow);
    }

    private static async Task<Lote> LoteAsync(UnidadDeTrabajo uow, EstadoLote estado = EstadoLote.Cerrado)
    {
        var lote = new Lote { Codigo = "PR-" + Guid.NewGuid().ToString("N")[..8], FechaApertura = DateTime.Now, Estado = estado };
        await uow.Lotes.AgregarAsync(lote);
        await uow.GuardarCambiosAsync();
        return lote;
    }

    [Fact]
    public Task Decimales_OnzaYTipoCambio_SeGuardanExactos() => EnTransaccionAsync(async (ctx, uow) =>
    {
        await uow.Cotizaciones.AgregarTickAsync(new CotizacionTick
        {
            FechaHora = DateTime.UtcNow, OnzaUsd = 3753.219971m, TipoCambio = 3.41413m, Fuente = "prueba", Origen = OrigenCotizacion.Api,
        });
        await uow.GuardarCambiosAsync();
        ctx.ChangeTracker.Clear();
        var t = await ctx.CotizacionTicks.OrderByDescending(x => x.Id).FirstAsync();
        Assert.Equal(3753.219971m, t.OnzaUsd);    // DECIMAL(14,6): no se redondea a 4
        Assert.Equal(3.41413m, t.TipoCambio);
        Assert.Equal(OrigenCotizacion.Api, t.Origen);
    });

    [Fact]
    public Task Compra_EnumsTinyintYMontos_IdaYVuelta() => EnTransaccionAsync(async (ctx, uow) =>
    {
        var lote = await LoteAsync(uow, EstadoLote.EnViaje);
        var prov = new Proveedor { Nombre = "Prueba SQL" };
        await uow.Proveedores.AgregarAsync(prov);
        await uow.Compras.AgregarAsync(new Compra
        {
            Lote = lote, Proveedor = prov, Fecha = DateTime.Now, PesoBruto = 152.43m, Ley = 0.95m, MetodoLey = MetodoLey.Ensaye,
            PrecioPorGramo = 356.0059m, Moneda = Monedas.PEN, TipoCambio = 3.37m, CotizacionOnzaUsd = 3780m,
            MontoPagado = 54265.98m, MontoPagadoBase = 54265.98m, GramosFinos = 144.8085m, CostoPorGramoFino = 374.7404m,
        });
        await uow.GuardarCambiosAsync();
        ctx.ChangeTracker.Clear();

        var c = await ctx.Compras.Include(x => x.Lote).SingleAsync(x => x.LoteId == lote.Id);
        Assert.Equal(EstadoLote.EnViaje, c.Lote!.Estado);
        Assert.Equal(MetodoLey.Ensaye, c.MetodoLey);
        Assert.Equal(356.0059m, c.PrecioPorGramo);
        Assert.Equal(144.8085m, c.GramosFinos);
        Assert.Equal("PEN", c.Moneda);   // CHAR(3)
    });

    [Fact]
    public Task CotizacionDiaria_DateOnly_IdaYVuelta() => EnTransaccionAsync(async (ctx, uow) =>
    {
        var dia = new DateOnly(1999, 1, 2);
        await uow.Cotizaciones.GuardarDiariaAsync(new CotizacionDiaria { Fecha = dia, OnzaUsd = 287.5m, TipoCambio = 3.4m, Origen = OrigenCotizacion.Manual });
        await uow.GuardarCambiosAsync();
        ctx.ChangeTracker.Clear();
        Assert.Equal(287.5m, (await uow.Cotizaciones.DiariaAsync(dia))!.OnzaUsd);
    });

    [Fact]
    public Task R1_SegundoLoteAbierto_MensajeClaro() => EnTransaccionAsync(async (ctx, uow) =>
    {
        if (await ctx.Lotes.AnyAsync(l => l.Estado == EstadoLote.Abierto) is false) await LoteAsync(uow, EstadoLote.Abierto);
        var ex = await Assert.ThrowsAsync<DatoRechazadoException>(() => LoteAsync(uow, EstadoLote.Abierto));
        Assert.Contains("R1", ex.Message);
    });

    [Fact]
    public Task TextoLargo_SeRechazaAntesDeLlegarALaBase() => EnTransaccionAsync(async (_, uow) =>
    {
        await uow.Proveedores.AgregarAsync(new Proveedor { Nombre = "X", Documento = new string('9', 25) });
        var ex = await Assert.ThrowsAsync<DatoRechazadoException>(uow.GuardarCambiosAsync);
        Assert.Contains("documento del proveedor", ex.Message);
        Assert.Contains("20", ex.Message);
    });

    [Fact]
    public Task MonedaInexistente_MensajeClaro() => EnTransaccionAsync(async (_, uow) =>
    {
        var lote = await LoteAsync(uow);
        await uow.Gastos.AgregarAsync(new Gasto
        {
            LoteId = lote.Id, Fecha = DateTime.Now, Categoria = CategoriaGasto.Pasaje, Monto = 10, Moneda = "EUR", TipoCambio = 1, MontoBase = 10,
            OrigenRegistro = OrigenRegistro.Escritorio,
        });
        var ex = await Assert.ThrowsAsync<DatoRechazadoException>(uow.GuardarCambiosAsync);
        Assert.Contains("PEN y USD", ex.Message);
    });
}
