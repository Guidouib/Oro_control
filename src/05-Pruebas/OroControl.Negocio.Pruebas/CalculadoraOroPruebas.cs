using OroControl.Negocio.Calculo;

namespace OroControl.Negocio.Pruebas;

public class CalculadoraOroPruebas
{
    [Theory]
    [InlineData(100.0000, 0.7500, 75.0000)]
    [InlineData(152.4300, 0.9000, 137.1870)]
    [InlineData(0.5000, 0.9990, 0.4995)]
    public void GramosFinos_CalculaCorrectamente(decimal peso, decimal ley, decimal esperado)
        => Assert.Equal(esperado, CalculadoraOro.GramosFinos(peso, ley));

    [Fact]
    public void CostoPorGramoFino_ConGramosFinosCero_NoLanzaExcepcion()
        => Assert.Equal(0m, CalculadoraOro.CostoPorGramoFino(1000m, 0m));

    [Theory]
    [InlineData(18, 0.75)]
    [InlineData(24, 1.0)]
    [InlineData(21.6, 0.9)]
    [InlineData(14, 0.5833)]
    public void LeyDesdeQuilates_Convierte(decimal k, decimal ley) => Assert.Equal(ley, CalculadoraOro.LeyDesdeQuilates(k));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(24.1)]
    public void LeyDesdeQuilates_FueraDeRango_Lanza(decimal k)
        => Assert.Throws<ArgumentOutOfRangeException>(() => CalculadoraOro.LeyDesdeQuilates(k));

    [Theory]
    [InlineData(0, false)]
    [InlineData(-0.1, false)]
    [InlineData(1.0001, false)]
    [InlineData(0.0001, true)]
    [InlineData(1, true)]
    public void LeyValida_R4(decimal ley, bool valida) => Assert.Equal(valida, CalculadoraOro.LeyValida(ley));

    /// <summary>
    /// El documento (§10) espera 124,9215, pero 3885,40 / 31,1035 = 124,91842 → 124,9184.
    /// Su propia pantalla de ejemplo (§7.2) muestra 124,92, que es consistente con este valor.
    /// </summary>
    [Fact]
    public void PrecioGramoFino_ConvierteOnzaCorrectamente()
        => Assert.Equal(124.9184m, CalculadoraOro.PrecioGramoFinoUsd(3885.40m));

    /// <summary>onza / 31,1035 × ley × (1 − descuento %) × dólar. El primer caso es el del usuario: debe dar ~356.</summary>
    [Theory]
    [InlineData(3780, 0.95, 8.5, 3.37, 356.0059)]
    [InlineData(3885.40, 0.750, 0, 3.80, 356.0175)]
    public void PrecioGramoConDescuento_AplicaElDescuentoSobreLaLey(decimal onza, decimal ley, decimal desc, decimal tc, decimal esperado)
        => Assert.Equal(esperado, CalculadoraOro.PrecioGramoConDescuento(onza, ley, desc, tc));

    [Fact]
    public void PrecioGramoFinoLocal_RedondeaSoloAlFinal()
        => Assert.Equal(468.4441m, CalculadoraOro.PrecioGramoFinoLocal(3885.40m, 3.75m));

    [Fact]
    public void ValorSpot_EjemploPantalla72()
        // §7.2 muestra 64 254,16; el valor correcto con esos datos es 64 264,44.
        => Assert.Equal(64264.44m, CalculadoraOro.ValorSpotMaterial(152.43m, 0.9m, 3885.40m, 3.75m));

    [Fact]
    public void PrecioMaximoPorGramoBruto_EjemploPantalla72()
        // §7.2 muestra 370,86; el valor correcto es 371,0077.
        => Assert.Equal(371.0077m, CalculadoraOro.PrecioMaximoPorGramoBruto(0.9m, 3885.40m, 3.75m, 0.12m));

    [Fact]
    public void PorcentajeDelSpot_PagarElSpotEs100()
    {
        var spotLocal = 3885.40m / CalculadoraOro.GRAMOS_POR_ONZA_TROY * 3.75m;
        Assert.Equal(100m, CalculadoraOro.PorcentajeDelSpot(spotLocal, 3.75m, 3885.40m));
    }

    [Theory]
    [InlineData(0, 3.75, 3885.40)]
    [InlineData(100, 0, 3885.40)]
    [InlineData(100, 3.75, 0)]
    public void PorcentajeDelSpot_DatosCeroDevuelveCero(decimal cgf, decimal tc, decimal sp)
        => Assert.Equal(0m, CalculadoraOro.PorcentajeDelSpot(cgf, tc, sp));

    [Fact]
    public void Utilidad_Negativa_SeCalculaSinProblemas()
    {
        var u = CalculadoraOro.Utilidad(ingresoBruto: 9000m, gastos: 500m, costoLote: 10000m);
        Assert.Equal(-1500m, u);
        Assert.Equal(-15m, CalculadoraOro.MargenPorcentaje(u, 10000m));
    }

    [Fact]
    public void MargenPorcentaje_CostoCero() => Assert.Equal(0m, CalculadoraOro.MargenPorcentaje(100m, 0m));

    [Fact]
    public void Roi_CicloDeUnDia_MargenModerado()
        => Assert.Equal(44.03m, CalculadoraOro.RoiAnualizado(0.1m, 1));

    [Fact]
    public void Roi_CicloDeUnDia_MargenAlto_NoDesborda()
        // (1,5)^365 ≈ 1,9e64 no cabe en decimal: el borrador del documento lanzaba OverflowException.
        => Assert.Equal(CalculadoraOro.ROI_MAXIMO, CalculadoraOro.RoiAnualizado(50m, 1));

    [Theory]
    [InlineData(-100)]
    [InlineData(-150)]
    public void Roi_PerdidaTotal_DevuelveMenos100(decimal margen)
        => Assert.Equal(-100m, CalculadoraOro.RoiAnualizado(margen, 10));

    [Fact]
    public void Roi_CicloAnual_IgualAlMargen() => Assert.Equal(12m, CalculadoraOro.RoiAnualizado(12m, 365));

    [Fact]
    public void Roi_DiasCero() => Assert.Equal(0m, CalculadoraOro.RoiAnualizado(12m, 0));

    [Fact]
    public void GastoPorGramoFino_CeroGramos() => Assert.Equal(0m, CalculadoraOro.GastoPorGramoFino(290m, 0m));

    [Fact]
    public void DiferenciaLey_PositivaSiLaRealEsMayor()
        => Assert.Equal(1.2m, CalculadoraOro.DiferenciaLey(137.187m, 138.387m));

    [Theory]
    [InlineData("USD", 100, 3.75, 375)]
    [InlineData("PEN", 100, 3.75, 100)]
    public void AMonedaBase(string m, decimal monto, decimal tc, decimal esperado)
        => Assert.Equal(esperado, CalculadoraOro.AMonedaBase(monto, m, tc));

    [Fact]
    public void DiasCiclo_MismoDiaEsUno()
        => Assert.Equal(1, CalculadoraOro.DiasCiclo(new DateTime(2026, 11, 15, 8, 0, 0), new DateTime(2026, 11, 15, 20, 0, 0)));

    [Fact]
    public void PorcentajeLimite() => Assert.Equal(88m, CalculadoraOro.PorcentajeLimite(0.12m));

    [Theory]
    [InlineData(167.5, 353.30, 59_177.75)]   // venta 01 de LT-2026-001
    [InlineData(101.9, 291.90, 29_744.61)]   // venta 02
    public void IngresoVenta_EsPesoPorPrecio_SinLey(decimal peso, decimal precio, decimal esperado)
        => Assert.Equal(esperado, CalculadoraOro.IngresoVenta(peso, precio));
}
