using Microsoft.EntityFrameworkCore;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Negocio.Excepciones;

namespace OroControl.Negocio.Pruebas;

public class CajaDiariaPruebas
{
    [Fact]
    public async Task R11_CompraSinCajaAbiertaSeRechaza()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Compras.RegistrarAsync(
            new NuevaCompraDto(p, e.Reloj.Ahora, 10, 0.9m, false, MetodoLey.Toque, 300, "PEN", 3.75m, null, null, null)));
        Assert.Equal("R11", ex.Regla);
    }

    [Fact]
    public async Task Apertura_ConMasEfectivoQueElLibro_RegistraAporte_ConMenos_Retiro()
    {
        await using var e = new Entorno();
        await e.Caja.RegistrarAporteAsync(10_000m, "Capital");

        var c = await e.CajaDiaria.AbrirAsync(50_000m, null);
        Assert.Equal(10_000m, c.SaldoAnterior);
        Assert.Equal(50_000m, c.MontoApertura);
        Assert.Equal(50_000m, await e.Caja.SaldoAsync());
        var aporte = (await e.Caja.ListarAsync()).First();
        Assert.Equal(TipoMovimientoCaja.Aporte, aporte.Tipo);
        Assert.Equal(40_000m, aporte.Monto);
        Assert.Equal(c.Id, aporte.CajaDiaId);

        await e.CajaDiaria.CerrarAsync(50_000m, null);
        e.Reloj.Avanzar(TimeSpan.FromDays(1));
        await e.CajaDiaria.AbrirAsync(30_000m, null);
        var retiro = (await e.Caja.ListarAsync()).First();
        Assert.Equal(TipoMovimientoCaja.Retiro, retiro.Tipo);
        Assert.Equal(-20_000m, retiro.Monto);
        Assert.Equal(30_000m, await e.Caja.SaldoAsync());
    }

    [Fact]
    public async Task R11_UnaSolaAbierta_YUnaPorDia()
    {
        await using var e = new Entorno();
        await e.CajaDiaria.AbrirAsync(1_000m, null);

        e.Reloj.Avanzar(TimeSpan.FromDays(1));
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => e.CajaDiaria.AbrirAsync(1_000m, null));
        Assert.Contains("sigue abierta", ex.Message);

        await e.CajaDiaria.CerrarAsync(1_000m, null);
        await e.CajaDiaria.AbrirAsync(1_000m, null);
        await e.CajaDiaria.CerrarAsync(1_000m, null);
        ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => e.CajaDiaria.AbrirAsync(1_000m, null));
        Assert.Contains("ya se abrió y se cerró", ex.Message);
    }

    /// <summary>El día de la propuesta: 50 000 de apertura, tres compras, almuerzo y aseo, faltante de 20.</summary>
    [Fact]
    public async Task DiaCompleto_ResumenYArqueoConFaltante()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        await e.CajaDiaria.AbrirAsync(50_000m, null);
        await e.ComprarAsync(p, peso: 12.5m, ley: 0.90m, precio: 280m);
        await e.ComprarAsync(p, peso: 30m, ley: 0.85m, precio: 265m);
        await e.ComprarAsync(p, peso: 8m, ley: 0.95m, precio: 280m);
        await e.Gastos.RegistrarTiendaAsync(new NuevoGastoTiendaDto(CategoriaGasto.Alimentacion, 15m, "Almuerzo"));
        await e.Gastos.RegistrarTiendaAsync(new NuevoGastoTiendaDto(CategoriaGasto.Limpieza, 25m, "Aseo"));

        var r = (await e.CajaDiaria.ResumenAbiertaAsync())!;
        Assert.Equal(50_000m, r.Apertura);
        Assert.Equal(3, r.NumeroCompras);
        Assert.Equal(13_690m, r.Compras);
        Assert.Equal(50.5m, r.PesoComprado);
        Assert.Equal(40m, r.GastosTienda);
        Assert.Equal(0m, r.GastosViaje);
        Assert.Equal(36_270m, r.SaldoEsperado);
        Assert.Equal(36_270m, await e.Caja.SaldoAsync());

        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => e.CajaDiaria.CerrarAsync(36_250m, null));
        Assert.Contains("faltante", ex.Message);

        var cerrada = await e.CajaDiaria.CerrarAsync(36_250m, "Vuelto mal dado");
        Assert.Equal(EstadoCajaDia.Cerrada, cerrada.Estado);
        Assert.Equal(36_270m, cerrada.SaldoEsperado);
        Assert.Equal(-20m, cerrada.Diferencia);
        Assert.Equal(36_250m, await e.Caja.SaldoAsync());
        var ajuste = (await e.Caja.ListarAsync()).First();
        Assert.Equal(TipoMovimientoCaja.FaltanteArqueo, ajuste.Tipo);
        Assert.Equal(-20m, ajuste.Monto);

        var cerradoResumen = await e.CajaDiaria.ResumenAsync(cerrada.Id);
        Assert.Equal(-20m, cerradoResumen.Ajustes);
        Assert.Equal(36_270m, cerradoResumen.SaldoEsperado);
        Assert.Null(await e.CajaDiaria.ObtenerAbiertaAsync());
    }

    [Fact]
    public async Task R12_GastoDeTiendaExigeCaja_YBajaElMargenDelLote()
    {
        await using var e = new Entorno();
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() =>
            e.Gastos.RegistrarTiendaAsync(new NuevoGastoTiendaDto(CategoriaGasto.Alimentacion, 15m, null)));
        Assert.Equal("R11", ex.Regla);

        var p = await e.CrearProveedorAsync();
        await e.ComprarAsync(p, peso: 100m, ley: 0.9m, precio: 300m);          // costo 30 000
        var (gasto, codigo) = await e.Gastos.RegistrarTiendaAsync(new NuevoGastoTiendaDto(CategoriaGasto.Alimentacion, 100m, "Almuerzos"));
        var lote = (await e.Lotes.ObtenerAbiertoAsync())!;
        Assert.Equal(lote.Codigo, codigo);
        Assert.True(gasto.EsDeTienda);

        await e.Lotes.CerrarAsync(lote.Id);
        await e.Gastos.RegistrarAsync(new NuevoGastoDto(lote.Id, e.Reloj.Ahora, CategoriaGasto.Pasaje, null, 200m, "PEN", 1m, OrigenRegistro.Escritorio));
        await e.Ventas.RegistrarAsync(new NuevaVentaDto(lote.Id, "PLANTA", null, e.Reloj.Ahora, 100m, 0.9m, 330m, "PEN", 1m, null,
            OrigenRegistro.Escritorio));                                         // ingreso 33 000

        var l = await e.Liquidacion.CalcularAsync(lote.Id);
        Assert.Equal(300m, l.Gastos);
        Assert.Equal(100m, l.GastosTienda);
        Assert.Equal(200m, l.GastosViaje);
        Assert.Equal(2_700m, l.Utilidad);                                       // 33 000 − 30 000 − 300
        Assert.Equal(9m, l.MargenPorcentaje);
    }

    [Fact]
    public async Task GastoDeTienda_SinLoteAbierto_AbreUno()
    {
        await using var e = new Entorno();
        await e.CajaDiaria.AbrirAsync(500m, null);
        var (_, codigo) = await e.Gastos.RegistrarTiendaAsync(new NuevoGastoTiendaDto(CategoriaGasto.Utiles, 12m, null));
        Assert.Equal(codigo, (await e.Lotes.ObtenerAbiertoAsync())!.Codigo);
    }

    [Fact]
    public async Task Categorias_DeTiendaYDeViaje_NoSeMezclan()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        await e.ComprarAsync(p);
        var lote = (await e.Lotes.ObtenerAbiertoAsync())!;
        await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Gastos.RegistrarAsync(
            new NuevoGastoDto(lote.Id, e.Reloj.Ahora, CategoriaGasto.Alimentacion, null, 10m, "PEN", 1m, OrigenRegistro.Escritorio)));
        await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Gastos.RegistrarTiendaAsync(
            new NuevoGastoTiendaDto(CategoriaGasto.Pasaje, 10m, null)));
        Assert.DoesNotContain(CategoriaGasto.Alimentacion, CategoriasGasto.Viaje);
        Assert.Contains(CategoriaGasto.Alimentacion, CategoriasGasto.Tienda);
    }

    [Fact]
    public async Task Reabrir_SoloLaUltima()
    {
        await using var e = new Entorno();
        var ayer = await e.CajaDiaria.AbrirAsync(100m, null);
        await e.CajaDiaria.CerrarAsync(100m, null);
        e.Reloj.Avanzar(TimeSpan.FromDays(1));
        await e.CajaDiaria.AbrirAsync(100m, null);
        var hoy = await e.CajaDiaria.CerrarAsync(90m, "Faltan 10");

        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => e.CajaDiaria.ReabrirAsync(ayer.Id, "error"));
        Assert.Contains("última", ex.Message);

        var reabierta = await e.CajaDiaria.ReabrirAsync(hoy.Id, "Llegó un proveedor tarde");
        Assert.True(reabierta.Abierta);
        Assert.Null(reabierta.Diferencia);
        Assert.Contains("Llegó un proveedor tarde", reabierta.Observacion);
        Assert.Equal(90m, await e.Caja.SaldoAsync());           // el faltante ya registrado se mantiene
        var otra = await e.CajaDiaria.CerrarAsync(90m, null);
        Assert.Equal(0m, otra.Diferencia);
    }

    [Fact]
    public async Task MovimientosFueraDeHorario_NoPertenecenANingunDia()
    {
        await using var e = new Entorno();
        await e.Caja.RegistrarAporteAsync(100m, null);
        await using var ctx = e.Base.CreateDbContext();
        Assert.Null((await ctx.CajaMovimientos.SingleAsync()).CajaDiaId);
    }
}
