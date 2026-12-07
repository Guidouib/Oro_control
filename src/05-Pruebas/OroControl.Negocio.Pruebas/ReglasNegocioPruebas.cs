using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Excepciones;

namespace OroControl.Negocio.Pruebas;

public class ReglasNegocioPruebas
{
    [Fact]
    public async Task R2_PrimeraCompraCreaLote_YLaSegundaVaAlMismo()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        var a = await e.ComprarAsync(p);
        var b = await e.ComprarAsync(p, peso: 10m);
        Assert.True(a.LoteCreado);
        Assert.False(b.LoteCreado);
        Assert.Equal(a.CodigoLote, b.CodigoLote);
        Assert.Equal("LT-2026-001", a.CodigoLote);
    }

    [Fact]
    public async Task R1_NoSeAbreUnSegundoLote()
    {
        await using var e = new Entorno();
        await e.Lotes.AbrirAsync();
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Lotes.AbrirAsync());
        Assert.Equal("R1", ex.Regla);
    }

    [Fact]
    public async Task R3_NoSeCierraLoteSinCompras()
    {
        await using var e = new Entorno();
        var lote = await e.Lotes.AbrirAsync();
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Lotes.CerrarAsync(lote.Id));
        Assert.Equal("R3", ex.Regla);
    }

    [Fact]
    public async Task R3_NoSeCierraLoteConSoloComprasAnuladas()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        var c = await e.ComprarAsync(p);
        await e.Compras.AnularAsync(c.CompraId, "Error de peso");
        var lote = await e.Lotes.ObtenerAbiertoAsync();
        await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Lotes.CerrarAsync(lote!.Id));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(150, false)]
    [InlineData(81.745, false)]
    [InlineData(25, true)]
    public async Task R4_LeyFueraDeRangoSeRechaza(decimal ley, bool quilates)
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Compras.RegistrarAsync(
            new NuevaCompraDto(p, e.Reloj.Ahora, 10, ley, quilates, MetodoLey.Toque, 300, "PEN", 3.75m, null, null, null)));
        Assert.Equal("R4", ex.Regla);
    }

    [Fact]
    public async Task R4_QuilatesSeConviertenAntesDePersistir()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        await e.AsegurarCajaAbiertaAsync();
        var r = await e.Compras.RegistrarAsync(new NuevaCompraDto(p, e.Reloj.Ahora, 100, 18, true, MetodoLey.Acido,
            300, "PEN", 3.75m, null, null, null));
        Assert.Equal(75m, r.GramosFinos);
        var compra = (await e.Compras.ListarPorLoteAsync((await e.Lotes.ObtenerAbiertoAsync())!.Id)).Single();
        Assert.Equal(0.75m, compra.Ley);
    }

    [Theory]
    [InlineData(81.74)]
    [InlineData(0.8174)]
    public async Task R4_LeyEnPorcentajeOFraccionSeGuardaComoFraccion(decimal ley)
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        await e.AsegurarCajaAbiertaAsync();
        var r = await e.Compras.RegistrarAsync(new NuevaCompraDto(p, e.Reloj.Ahora, 100, ley, false, MetodoLey.Toque,
            300, "PEN", 3.75m, null, null, null));
        Assert.Equal(81.74m, r.GramosFinos);
        var compra = (await e.Compras.ListarPorLoteAsync((await e.Lotes.ObtenerAbiertoAsync())!.Id)).Single();
        Assert.Equal(0.8174m, compra.Ley);
    }

    [Fact]
    public async Task R5_C1_CompraCongelaValores_AunqueCambieLaCotizacion()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        var r = await e.ComprarAsync(p, spot: 3885.40m);
        e.Principal.Precio = 4500m;
        await e.Cotizacion.RefrescarAsync();
        var c = (await e.Compras.ListarPorLoteAsync((await e.Lotes.ObtenerAbiertoAsync())!.Id)).Single();
        Assert.Equal(3885.40m, c.CotizacionOnzaUsd);
        Assert.Equal(r.CostoPorGramoFino, c.CostoPorGramoFino);
        Assert.Equal(137.187m, c.GramosFinos);
    }

    [Fact]
    public async Task R5_CompraGuardaLaOnzaEscritaYElDescuentoDeConfiguracion()
    {
        await using var e = new Entorno();
        await e.Config.GuardarAsync((await e.Config.ObtenerAsync()) with { DescuentoPorcentaje = 9m });
        var p = await e.CrearProveedorAsync();
        await e.ComprarAsync(p, spot: 3600.50m);   // onza escrita a mano, distinta de la vigente (3885.40)

        // Cambiar Configuración después no altera la compra ya registrada.
        await e.Config.GuardarAsync((await e.Config.ObtenerAsync()) with { DescuentoPorcentaje = 7.5m });
        var c = (await e.Compras.ListarPorLoteAsync((await e.Lotes.ObtenerAbiertoAsync())!.Id)).Single();
        Assert.Equal(3600.50m, c.CotizacionOnzaUsd);
        Assert.Equal(9m, c.DescuentoPorcentaje);
    }

    [Theory]
    [InlineData("PEN", 3.75, 356.1027)]   // 3885.40 / 31.1035 × 0.8174 × 0.93 × 3.75
    [InlineData("USD", 3.75, 94.9607)]    // mismo cálculo sin el dólar
    public async Task PrecioSugerido_UsaOnzaLeyDescuentoYMoneda(string moneda, decimal tc, decimal esperado)
    {
        await using var e = new Entorno();
        Assert.Equal(esperado, e.Compras.PrecioSugeridoPorGramo(81.74m, false, 3885.40m, 7m, moneda, tc));
    }

    [Fact]
    public async Task PrecioSugerido_SinOnzaEsNulo()
    {
        await using var e = new Entorno();
        Assert.Null(e.Compras.PrecioSugeridoPorGramo(81.74m, false, null, 7m, "PEN", 3.75m));
    }

    [Fact]
    public async Task C2_CompraSinCotizacionSeRegistra_YSinPorcentaje()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        var r = await e.ComprarAsync(p, spot: null);
        Assert.Null(r.PorcentajeDelSpot);
    }

    [Fact]
    public async Task R6_CompraAnuladaRevierteCaja_YNoSeAnulaDosVeces()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        await e.Caja.RegistrarAporteAsync(100_000m, null);
        var c = await e.ComprarAsync(p);
        Assert.Equal(100_000m - c.MontoPagadoBase, await e.Caja.SaldoAsync());
        await e.Compras.AnularAsync(c.CompraId, "Peso mal tipeado");
        Assert.Equal(100_000m, await e.Caja.SaldoAsync());
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Compras.AnularAsync(c.CompraId, "otra vez"));
        Assert.Equal("R6", ex.Regla);
    }

    [Fact]
    public async Task R6_NoSeAnulaCompraDeLoteCerrado()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        var c = await e.ComprarAsync(p);
        var lote = await e.Lotes.ObtenerAbiertoAsync();
        await e.Lotes.CerrarAsync(lote!.Id);
        await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Compras.AnularAsync(c.CompraId, "tarde"));
    }

    [Fact]
    public async Task R7_NoSeLiquidaSinVenta()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        await e.ComprarAsync(p);
        var lote = (await e.Lotes.ObtenerAbiertoAsync())!;
        await e.Lotes.CerrarAsync(lote.Id);
        await e.Lotes.MarcarEnViajeAsync(lote.Id);
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Liquidacion.ConfirmarAsync(lote.Id));
        Assert.Equal("R7", ex.Regla);
    }

    [Fact]
    public async Task R8_CompraYCajaSeGuardanJuntas()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        var c = await e.ComprarAsync(p);
        var movs = await e.Caja.ListarAsync();
        var mov = Assert.Single(movs);
        Assert.Equal(TipoMovimientoCaja.Compra, mov.Tipo);
        Assert.Equal(-c.MontoPagadoBase, mov.Monto);
        Assert.Equal(c.CompraId, mov.ReferenciaId);
    }

    [Fact]
    public async Task R8_SiFallaLaCompraNoQuedaMovimientoDeCaja()
    {
        await using var e = new Entorno();
        await Assert.ThrowsAsync<ReglaNegocioException>(() => e.ComprarAsync(proveedorId: 999));
        Assert.Empty(await e.Caja.ListarAsync());
        Assert.Null(await e.Lotes.ObtenerAbiertoAsync());
    }

    [Fact]
    public async Task R10_SaldoInsuficienteAdvierteSinBloquear()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        var r = await e.ComprarAsync(p);
        Assert.NotNull(r.AdvertenciaCaja);
        Assert.True(r.CompraId > 0);
    }

    [Fact]
    public async Task CompraEnDolares_SeConvierteAMonedaBase()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        var r = await e.ComprarAsync(p, peso: 100m, ley: 0.9m, precio: 100m, moneda: Monedas.USD, tc: 3.75m);
        Assert.Equal(37_500m, r.MontoPagadoBase);
        Assert.Equal(416.6667m, r.CostoPorGramoFino);
    }

    [Fact]
    public async Task TransicionInvalida_Lanza()
    {
        await using var e = new Entorno();
        var lote = await e.Lotes.AbrirAsync();
        await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Lotes.MarcarEnViajeAsync(lote.Id));
    }

    [Fact]
    public async Task CicloCompleto_LiquidacionCalculaUtilidadMargenYRoi()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        await e.Caja.RegistrarAporteAsync(60_000m, null);
        await e.ComprarAsync(p, peso: 100m, ley: 0.9m, precio: 400m);  // 40 000, 90 gf
        var lote = (await e.Lotes.ObtenerAbiertoAsync())!;
        await e.Lotes.CerrarAsync(lote.Id);
        await e.Lotes.MarcarEnViajeAsync(lote.Id);
        e.Reloj.Avanzar(TimeSpan.FromDays(10));
        await e.Gastos.RegistrarAsync(new NuevoGastoDto(lote.Id, e.Reloj.Ahora, CategoriaGasto.Pasaje, "ida", 200m, "PEN", 1m, OrigenRegistro.Escritorio));
        await e.Ventas.RegistrarAsync(new NuevaVentaDto(lote.Id, "planta-01", "Planta Uno", e.Reloj.Ahora, 99.8m, 0.91m, 480m,
            "PEN", 3.75m, "F001-1", OrigenRegistro.Escritorio));
        var liq = await e.Liquidacion.ConfirmarAsync(lote.Id);

        Assert.Equal(EstadoLote.Liquidado, liq.Estado);
        Assert.Equal(40_000m, liq.CostoLote);
        Assert.Equal(90.818m, liq.GramosFinosReales);
        Assert.Equal(47_904m, liq.IngresoBruto);              // 99.8 g × 480 (la ley no vuelve a multiplicar)
        Assert.Equal(7_704m, liq.Utilidad);
        Assert.Equal(19.26m, liq.MargenPorcentaje);
        Assert.Equal(10, liq.DiasCiclo);
        Assert.Equal(0.818m, liq.DiferenciaLey);
        Assert.Equal(60_000m - 40_000m - 200m + 47_904m, await e.Caja.SaldoAsync());
    }
}
