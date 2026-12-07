using OroControl.Comun.Qr;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Movil.Nucleo;
using OroControl.Negocio.Calculo;
using OroControl.Negocio.Excepciones;
using OroControl.Negocio.Servicios;

namespace OroControl.Negocio.Pruebas;

public class MovilPruebas
{
    /// <summary>
    /// Ciclo completo entre las dos aplicaciones, pasando por QR reales:
    /// PC exporta → celular recibe → gastos y venta → QR de retorno → PC importa y liquida.
    /// </summary>
    [Fact]
    public async Task CicloCompleto_PcCelularPc()
    {
        await using var pc = new Entorno();
        var prov = await pc.CrearProveedorAsync();
        await pc.Caja.RegistrarAporteAsync(100_000m, null);
        await pc.ComprarAsync(prov, peso: 100m, ley: 0.9m, precio: 400m);
        var lote = (await pc.Lotes.ObtenerAbiertoAsync())!;
        await pc.Lotes.CerrarAsync(lote.Id);
        var salida = await pc.Paquetes.GenerarSalidaAsync(lote.Id);

        var cel = new ServicioViaje(new AlmacenMemoria());
        var recibido = false;
        foreach (var f in salida.FragmentosQr) recibido = cel.RecibirFragmentoQr(f);
        Assert.True(recibido);
        Assert.Equal(40_000m, cel.Estado.Lote!.CostoTotal);
        Assert.Equal(90m, cel.Estado.Lote.GramosFinosEstimados);

        cel.AgregarGasto(CategoriaGasto.Pasaje, 120m, "Pasaje ida");
        cel.AgregarGasto(CategoriaGasto.Viatico, 90m);
        cel.AgregarGasto(CategoriaGasto.Ensaye, 20m, "Ensaye", Monedas.USD, 3.75m);   // 75 soles

        // Negociando: con 480/g ofrecido sobre 100 g brutos → ingreso 48 000, gastos 285, costo 40 000
        var negociacion = cel.Resumen(480m);
        Assert.Equal(BaseEstimacion.PrecioOfrecido, negociacion.Base);
        Assert.Equal(7_715m, negociacion.Utilidad);

        cel.RegistrarVenta(new VentaViaje
        {
            Fecha = new DateTime(2026, 11, 22), CodigoComprador = "planta-01", PesoEntregado = 99.8m, LeyReal = 0.91m,
            PrecioPorGramoFino = 480m, Moneda = Monedas.PEN, TipoCambio = 3.75m, Comprobante = "F001-9",
        });
        var resumenCel = cel.Resumen();
        Assert.Equal(BaseEstimacion.VentaRegistrada, resumenCel.Base);

        var (_, fragmentos, texto) = cel.GenerarRetorno();
        Assert.Contains("PLANTA-01", texto);
        var acumulador = new AcumuladorFragmentos();
        foreach (var f in fragmentos) acumulador.Agregar(f);
        var paquete = pc.Paquetes.LeerRetorno(acumulador.Unir());
        var r = await pc.Paquetes.ImportarRetornoAsync(paquete);

        Assert.True(r.Exito);
        // El celular y la PC calculan exactamente lo mismo (D4: una sola CalculadoraOro).
        Assert.Equal(resumenCel.Utilidad, r.Liquidacion!.Utilidad);
        Assert.Equal(285m, r.Liquidacion.Gastos);
        Assert.Equal(EstadoLote.Liquidado, (await pc.Lotes.ResumenAsync(lote.Id)).Estado);
    }

    [Fact]
    public void Resumen_SinVenta_UsaSpotDeSalida()
    {
        var cel = new ServicioViaje(new AlmacenMemoria());
        cel.RecibirManual("LT-2026-001", 40_000m, 90m, spot: 3885.40m, tipoCambio: 3.75m);
        var r = cel.Resumen();
        Assert.Equal(BaseEstimacion.PrecioSpotSalida, r.Base);
        Assert.Equal(Math.Round(90m * CalculadoraOro.PrecioGramoFinoLocal(3885.40m, 3.75m), 2), r.Ingreso);
    }

    [Fact]
    public void DegradacionExtrema_SoloCodigo_PermiteGastos()
    {
        var cel = new ServicioViaje(new AlmacenMemoria());
        cel.RecibirManual("lt-2026-001", null, null);
        cel.AgregarGasto(CategoriaGasto.Pasaje, 50m);
        var r = cel.Resumen();
        Assert.Equal("LT-2026-001", r.CodigoLote);
        Assert.Null(r.Utilidad);
        Assert.Single(cel.ArmarRetorno().Gastos);
    }

    [Fact]
    public void NoSeRecibeOtroLoteConDatosPendientes()
    {
        var cel = new ServicioViaje(new AlmacenMemoria());
        cel.RecibirManual("LT-1", 1m, 1m);
        cel.AgregarGasto(CategoriaGasto.Pasaje, 50m);
        Assert.Throws<ReglaNegocioException>(() => cel.RecibirManual("LT-2", 1m, 1m));
        cel.FinalizarViaje();
        cel.RecibirManual("LT-2", 1m, 1m);
    }

    [Fact]
    public void Almacen_SobreviveAlReinicio()
    {
        var ruta = Path.Combine(Path.GetTempPath(), $"oc-viaje-{Guid.NewGuid():N}.json");
        try
        {
            var a = new ServicioViaje(new AlmacenArchivoJson(ruta));
            a.RecibirManual("LT-9", 100m, 9m);
            a.AgregarGasto(CategoriaGasto.Hospedaje, 80m);
            var b = new ServicioViaje(new AlmacenArchivoJson(ruta));
            Assert.Equal("LT-9", b.Estado.Lote!.Codigo);
            Assert.Single(b.Estado.Gastos);
        }
        finally { File.Delete(ruta); }
    }

    [Fact]
    public void ViewModel_GastoEnDosToques()
    {
        var vm = new ViajeViewModel(new ServicioViaje(new AlmacenMemoria()), new ServicioQr());
        vm.CodigoManual = "LT-1"; vm.CostoManual = "1000"; vm.GramosManual = "10";
        vm.RecibirManualCommand.Execute(null);
        vm.ElegirCategoriaCommand.Execute(ViajeViewModel.CategoriasRapidas[0]);
        vm.MontoGasto = "35,50";
        vm.AgregarGastoCommand.Execute(null);
        Assert.False(vm.EsError);
        Assert.Single(vm.Gastos);
        Assert.Equal("S/ 35.50", vm.GastosTexto);
    }

    [Fact]
    public void QrDeOtroTipo_SeRechazaEnElCelular()
    {
        var p = new Entidades.Paquetes.PaqueteLiquidacion { CodigoLote = "LT-1" };
        var json = CodecPaquetes.Firmar(p);
        var cel = new ServicioViaje(new AlmacenMemoria());
        Assert.Throws<ReglaNegocioException>(() =>
            cel.RecibirFragmentoQr(CodecPaquetes.AFragmentos(Entidades.Paquetes.TiposPaquete.Liquidacion, "LT-1", json)[0]));
    }
}
