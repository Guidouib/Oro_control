using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Servicios;

namespace OroControl.Negocio.Pruebas;

public class CotizacionPruebas
{
    [Fact]
    public async Task ProveedorPrincipalResponde_EnLinea()
    {
        await using var e = new Entorno();
        var r = await e.Cotizacion.ObtenerVigenteAsync();
        Assert.True(r.Disponible);
        Assert.Equal(3885.40m, r.OnzaUsd);
        Assert.Equal(EstadoFrescura.EnLinea, r.Frescura);
        Assert.Equal(3.75m, r.TipoCambio);
    }

    [Fact]
    public async Task CachéDeCincoMinutos_NoVuelveAConsultar()
    {
        await using var e = new Entorno();
        await e.Cotizacion.ObtenerVigenteAsync();
        e.Reloj.Avanzar(TimeSpan.FromMinutes(4));
        await e.Cotizacion.ObtenerVigenteAsync();
        Assert.Equal(1, e.Principal.Llamadas);
        e.Reloj.Avanzar(TimeSpan.FromMinutes(2));
        await e.Cotizacion.ObtenerVigenteAsync();
        Assert.Equal(2, e.Principal.Llamadas);
    }

    [Fact]
    public async Task PrincipalCaido_UsaRespaldo()
    {
        await using var e = new Entorno();
        e.Principal.Precio = null;
        e.Respaldo.Precio = 3900m;
        var r = await e.Cotizacion.RefrescarAsync();
        Assert.Equal(3900m, r.OnzaUsd);
        Assert.Equal("Respaldo", r.Fuente);
    }

    [Fact]
    public async Task ServicioCotizacion_SinRed_DevuelveUltimoTickComoDesactualizado()
    {
        await using var e = new Entorno();
        await e.Cotizacion.RefrescarAsync();          // guarda un tick
        e.Principal.Precio = null;                    // caen todas las fuentes
        e.Reloj.Avanzar(TimeSpan.FromMinutes(1));
        var r = await e.Cotizacion.RefrescarAsync();  // no lanza
        Assert.True(r.Disponible);
        Assert.Equal(EstadoFrescura.Desactualizado, r.Frescura);
        Assert.Equal(OrigenCotizacion.Cache, r.Origen);
    }

    [Fact]
    public async Task SinRedNiTicks_NoDisponibleSinExcepcion()
    {
        await using var e = new Entorno();
        e.Principal.Precio = null;
        var r = await e.Cotizacion.ObtenerVigenteAsync();
        Assert.False(r.Disponible);
        Assert.Equal(EstadoFrescura.SinConexion, r.Frescura);
    }

    [Fact]
    public async Task TickViejo_MasDeSeisHoras_SinConexion()
    {
        await using var e = new Entorno();
        await e.Cotizacion.RefrescarAsync();
        e.Principal.Precio = null;
        e.Reloj.Avanzar(TimeSpan.FromHours(7));
        Assert.Equal(EstadoFrescura.SinConexion, (await e.Cotizacion.RefrescarAsync()).Frescura);
    }

    [Fact]
    public async Task C5_Manual_SeMarcaManual_YEsRojo()
    {
        await using var e = new Entorno();
        var r = await e.Cotizacion.RegistrarManualAsync(3880m, 3.76m);
        Assert.Equal(OrigenCotizacion.Manual, r.Origen);
        Assert.Equal(EstadoFrescura.SinConexion, r.Frescura);
        Assert.Equal("Manual", r.Fuente);
    }

    [Fact]
    public async Task Diaria_ManualNoPisaDatoDeApi()
    {
        await using var e = new Entorno();
        await e.Cotizacion.RefrescarAsync();
        await e.Cotizacion.RegistrarManualAsync(3000m, 3.9m);
        var d = await e.Cotizacion.ObtenerDeFechaAsync(e.Reloj.Ahora);
        Assert.Equal(3885.40m, d!.OnzaUsd);
        Assert.Equal(OrigenCotizacion.Api, d.Origen);
    }

    [Theory]
    [InlineData(5, Resolucion.M1)]
    [InlineData(6, Resolucion.M15)]       // límite exacto: 6 h
    [InlineData(47, Resolucion.M15)]
    [InlineData(48, Resolucion.H1)]       // 2 días
    [InlineData(335, Resolucion.H1)]
    [InlineData(336, Resolucion.D1)]      // 2 semanas
    [InlineData(4392, Resolucion.S1)]     // 183 días
    [InlineData(43800, Resolucion.MES1)]  // 5 años
    public void ResolucionRecomendada_LimitesDeLaTabla(int horas, Resolucion esperada)
        => Assert.Equal(esperada, new ServicioSerieCotizacion(null!).ResolucionRecomendada(TimeSpan.FromHours(horas)));

    private static CotizacionTick T(DateTime utc, decimal p) => new() { FechaHora = utc, OnzaUsd = p, Fuente = "x" };

    [Fact]
    public void Agregacion_PeriodoSinTicks_NoGeneraVela()
    {
        var b = new DateTime(2026, 11, 15, 10, 0, 0, DateTimeKind.Utc);
        var velas = Periodos.Agregar([T(b, 1), T(b.AddMinutes(3), 2)], Resolucion.M1);
        Assert.Equal(2, velas.Count);   // 10:00 y 10:03; 10:01–10:02 quedan como hueco (C6)
    }

    [Fact]
    public void Agregacion_VelaConUnSoloTick()
    {
        var v = Assert.Single(Periodos.Agregar([T(new DateTime(2026, 11, 15, 10, 0, 30, DateTimeKind.Utc), 5)], Resolucion.H1));
        Assert.Equal((5m, 5m, 5m, 5m, 1), (v.Apertura, v.Maximo, v.Minimo, v.Cierre, v.Muestras));
    }

    [Fact]
    public void Agregacion_OHLC()
    {
        var b = new DateTime(2026, 11, 15, 10, 0, 0, DateTimeKind.Utc);
        var v = Assert.Single(Periodos.Agregar([T(b, 10), T(b.AddMinutes(5), 15), T(b.AddMinutes(10), 8), T(b.AddMinutes(14), 12)], Resolucion.M15));
        Assert.Equal((10m, 15m, 8m, 12m, 4), (v.Apertura, v.Maximo, v.Minimo, v.Cierre, v.Muestras));
    }

    [Fact]
    public void Periodos_SemanaEmpiezaLunes_MesEsCalendario()
    {
        var domingo = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 11, 9), Periodos.Inicio(domingo, Resolucion.S1));
        Assert.Equal(new DateTime(2026, 11, 1), Periodos.Inicio(domingo, Resolucion.MES1));
        Assert.Equal(new DateTime(2026, 12, 1), Periodos.Siguiente(new DateTime(2026, 11, 1), Resolucion.MES1));
    }

    [Fact]
    public async Task AgregacionYSerie_DeTicksAVelas()
    {
        await using var e = new Entorno();
        for (var i = 0; i < 6; i++)
        {
            e.Principal.Precio = 3880m + i;
            await e.Cotizacion.RefrescarAsync();
            e.Reloj.Avanzar(TimeSpan.FromMinutes(5));
        }
        Assert.True(await e.Agregacion.AgregarAsync() > 0);
        var velas = await e.Serie.ObtenerAsync(e.Reloj.AhoraUtc.AddHours(-2), e.Reloj.AhoraUtc, Resolucion.M15);
        Assert.Equal(2, velas.Count);
        Assert.Equal(3880m, velas[0].Apertura);
        Assert.Equal(3885m, velas[^1].Cierre);
    }

    [Fact]
    public async Task Exposicion_CaidaDelSpotGeneraAlerta()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        await e.ComprarAsync(p, spot: 3952.10m);
        e.Principal.Precio = 3850m;   // −2,58 %
        var x = await e.Exposicion.EvaluarLoteAbiertoAsync(await e.Cotizacion.RefrescarAsync());
        Assert.Equal(-2.58m, x!.VariacionPorcentaje);
        Assert.Contains(x.Alertas, a => a.Titulo == "Caída de exposición");
    }

    [Fact]
    public async Task Exposicion_LoteAñejo()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        await e.ComprarAsync(p);
        e.Reloj.Avanzar(TimeSpan.FromDays(11));
        var x = await e.Exposicion.EvaluarLoteAbiertoAsync();
        Assert.Contains(x!.Alertas, a => a.Titulo == "Lote añejo");
    }

    [Fact]
    public void Semaforo_RangosVerdeAmbarRojo()
    {
        Assert.Equal(SemaforoCompra.Verde, ServicioCompra.Semaforo(85m, null, 0.12m, 2m).Item1);
        Assert.Equal(SemaforoCompra.Ambar, ServicioCompra.Semaforo(89m, null, 0.12m, 2m).Item1);
        Assert.Equal(SemaforoCompra.Rojo, ServicioCompra.Semaforo(91m, null, 0.12m, 2m).Item1);
        Assert.Equal(SemaforoCompra.Ambar, ServicioCompra.Semaforo(87m, 84m, 0.12m, 2m).Item1);  // caro vs. tu costumbre
        Assert.Equal(SemaforoCompra.SinDatos, ServicioCompra.Semaforo(null, null, 0.12m, 2m).Item1);
    }
}
