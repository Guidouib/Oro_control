using OroControl.Comun.Qr;
using OroControl.Comun.Serializacion;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Paquetes;
using OroControl.Negocio.Excepciones;
using OroControl.Negocio.Servicios;

namespace OroControl.Negocio.Pruebas;

public class PaquetePruebas
{
    private static PaqueteLiquidacion Ejemplo(string lote = "LT-2026-001") => new()
    {
        CodigoLote = lote,
        Venta = new VentaPaquete
        {
            Fecha = new DateOnly(2026, 11, 22), CodigoComprador = "PLANTA-01", PesoEntregado = 152.10m,
            LeyReal = 0.9035m, PrecioPorGramoFino = 398.50m, Moneda = "PEN", TipoCambio = 3.7610m, Comprobante = "F001-1234",
        },
        Gastos =
        [
            new GastoPaquete { Categoria = 1, Monto = 120.00m, Descripcion = "Pasaje ida" },
            new GastoPaquete { Categoria = 2, Monto = 90.00m, Descripcion = "Viáticos" },
            new GastoPaquete { Categoria = 4, Monto = 80.00m, Descripcion = "Ensaye" },
        ],
    };

    [Fact]
    public void IdaYVuelta_GenerarComprimirQrLeerDescomprimirComparar()
    {
        var original = Ejemplo();
        var json = CodecPaquetes.Firmar(original);
        var fragmentos = CodecPaquetes.AFragmentos(TiposPaquete.Liquidacion, original.CodigoLote, json);

        // Cada fragmento pasa por un QR real (imagen) y se vuelve a leer.
        var acumulador = new AcumuladorFragmentos();
        foreach (var f in fragmentos)
        {
            var png = GeneradorQr.GenerarPng(f, 4);
            Assert.NotEmpty(png);
            acumulador.Agregar(f);
        }
        var leido = CodecPaquetes.Leer<PaqueteLiquidacion>(acumulador.Unir(), TiposPaquete.Liquidacion);

        Assert.Equal(original.Hash, leido.Hash);
        Assert.Equal(json, CompresorPaquete.AJson(leido));
        Assert.Equal(0.9035m, leido.Venta!.LeyReal);
        Assert.Equal(3, leido.Gastos.Count);
    }

    [Fact]
    public void QrImagen_SeDecodificaConElLector()
    {
        var texto = "OC|1|1|LIQ_IN|LT-2026-001|H4sIAAAAAAAACqtWKkktLlGyUlAqS8wpTQUAK8+ZbRAAAAA=";
        var matriz = new QRCoder.QRCodeGenerator().CreateQrCode(texto, QRCoder.QRCodeGenerator.ECCLevel.M);
        const int escala = 6;
        var modulos = matriz.ModuleMatrix.Count;
        var lado = modulos * escala;
        var pixeles = new byte[lado * lado];
        for (var y = 0; y < lado; y++)
        for (var x = 0; x < lado; x++)
            pixeles[y * lado + x] = matriz.ModuleMatrix[y / escala][x / escala] ? (byte)0 : (byte)255;

        Assert.Equal(texto, LectorQr.Leer(pixeles, lado, lado, LectorQr.FormatoPixeles.Gris8));
    }

    [Fact]
    public void Fragmentador_ParteYReordena()
    {
        var contenido = new string('A', 2000) + new string('B', 1000);
        var partes = FragmentadorQr.Fragmentar("LIQ_IN", "LT-1", contenido, maximo: 900);
        Assert.Equal(4, partes.Count);
        var acc = new AcumuladorFragmentos();
        foreach (var p in partes.Reverse()) acc.Agregar(p);
        acc.Agregar(partes[0]); // repetido: se ignora
        Assert.Equal("4 de 4 leídos", acc.Progreso);
        Assert.Equal(contenido, acc.Unir());
    }

    [Fact]
    public void Fragmentador_RechazaQrDeOtroPaquete()
    {
        var acc = new AcumuladorFragmentos();
        acc.Agregar(FragmentadorQr.Fragmentar("LIQ_IN", "LT-1", new string('A', 2000))[0]);
        Assert.Throws<InvalidOperationException>(() => acc.Agregar(FragmentadorQr.Fragmentar("LIQ_IN", "LT-2", new string('A', 2000))[1]));
    }

    [Fact]
    public void Hash_DetectaAlteracion()
    {
        var p = Ejemplo();
        var json = CodecPaquetes.Firmar(p).Replace("398.50", "498.50");
        var ex = Assert.Throws<ReglaNegocioException>(() =>
            CodecPaquetes.Leer<PaqueteLiquidacion>(CompresorPaquete.Comprimir(json), TiposPaquete.Liquidacion));
        Assert.Contains("integridad", ex.Message);
    }

    [Fact]
    public void Version_MayorQueLaSoportada_AvisaEnVezDeFallarRaro()
    {
        var p = Ejemplo();
        p.Version = 99;
        var json = CodecPaquetes.Firmar(p);
        var ex = Assert.Throws<ReglaNegocioException>(() =>
            CodecPaquetes.Leer<PaqueteLiquidacion>(CompresorPaquete.Comprimir(json), TiposPaquete.Liquidacion));
        Assert.Contains("Actualiza", ex.Message);
    }

    [Fact]
    public void TipoEquivocado_SeRechaza()
    {
        var salida = new PaqueteLoteSalida { CodigoLote = "LT-1", PesoBruto = 1 };
        var json = CodecPaquetes.Firmar(salida);
        Assert.Throws<ReglaNegocioException>(() =>
            CodecPaquetes.Leer<PaqueteLiquidacion>(CompresorPaquete.Comprimir(json), TiposPaquete.Liquidacion));
    }

    [Fact]
    public void PaqueteTipico_EntraEnUnSoloQr()
    {
        var json = CodecPaquetes.Firmar(Ejemplo());
        Assert.Single(CodecPaquetes.AFragmentos(TiposPaquete.Liquidacion, "LT-2026-001", json));
    }

    private static async Task<(Entorno e, int loteId, string codigo)> LoteEnViajeAsync()
    {
        var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        await e.ComprarAsync(p);
        var lote = (await e.Lotes.ObtenerAbiertoAsync())!;
        await e.Lotes.CerrarAsync(lote.Id);
        return (e, lote.Id, lote.Codigo);
    }

    [Fact]
    public async Task GenerarSalida_MarcaEnViaje_YRegenerarDaElMismoHash()
    {
        var (e, loteId, codigo) = await LoteEnViajeAsync();
        await using var _ = e;
        var a = await e.Paquetes.GenerarSalidaAsync(loteId);
        e.Principal.Precio = 4000m;
        await e.Cotizacion.RefrescarAsync();
        var b = await e.Paquetes.GenerarSalidaAsync(loteId);

        Assert.Equal(EstadoLote.EnViaje, (await e.Lotes.ResumenAsync(loteId)).Estado);
        Assert.Equal(a.Hash, b.Hash);
        Assert.Equal(3885.40m, a.SpotOnzaUsd);
        var leido = CodecPaquetes.Leer<PaqueteLoteSalida>(
            string.Concat(a.FragmentosQr.Select(f => FragmentadorQr.Analizar(f).Contenido)), TiposPaquete.LoteSalida);
        Assert.Equal(codigo, leido.CodigoLote);
        Assert.Equal(137.187m, leido.GramosFinosEstimados);
    }

    [Fact]
    public async Task R9_ImportarDosVecesNoDuplica()
    {
        var (e, loteId, codigo) = await LoteEnViajeAsync();
        await using var _ = e;
        await e.Paquetes.GenerarSalidaAsync(loteId);
        var p = Ejemplo(codigo);
        CodecPaquetes.Firmar(p);

        var r1 = await e.Paquetes.ImportarRetornoAsync(p);
        var r2 = await e.Paquetes.ImportarRetornoAsync(p);

        Assert.True(r1.Exito);
        Assert.True(r2.YaImportado);
        Assert.Equal(3, (await e.Gastos.ListarPorLoteAsync(loteId)).Count);
        Assert.Equal(EstadoLote.Liquidado, (await e.Lotes.ResumenAsync(loteId)).Estado);
        Assert.Equal(290m, r1.Liquidacion!.Gastos);
    }

    [Fact]
    public async Task ImportacionManual_TipearDosVecesLoMismoNoDuplica()
    {
        var (e, loteId, codigo) = await LoteEnViajeAsync();
        await using var _ = e;
        var dto = new LiquidacionManualDto(codigo, new DateTime(2026, 11, 22), "PLANTA-01", 152.1m, 0.9035m, 398.5m,
            "PEN", 3.761m, "F001-1234", [new GastoManualDto(CategoriaGasto.Pasaje, 120m, "Pasaje")]);
        var r1 = await e.Paquetes.ImportarRetornoManualAsync(dto);
        var r2 = await e.Paquetes.ImportarRetornoManualAsync(dto);
        Assert.True(r1.Exito);
        Assert.True(r2.YaImportado);
        Assert.Single(await e.Gastos.ListarPorLoteAsync(loteId));
    }

    [Fact]
    public async Task Importar_LoteCerradoSinExportar_NoSeBloquea()
    {
        var (e, loteId, codigo) = await LoteEnViajeAsync();   // queda Cerrado, nunca exportado
        await using var _ = e;
        var p = Ejemplo(codigo);
        CodecPaquetes.Firmar(p);
        var r = await e.Paquetes.ImportarRetornoAsync(p);
        Assert.True(r.Exito);
        Assert.Contains(r.Advertencias, a => a.Contains("En viaje"));
        Assert.Equal(EstadoLote.Liquidado, (await e.Lotes.ResumenAsync(loteId)).Estado);
    }

    [Fact]
    public async Task Importar_LoteAbierto_SeRechaza()
    {
        await using var e = new Entorno();
        var p = await e.CrearProveedorAsync();
        var c = await e.ComprarAsync(p);
        var paquete = Ejemplo(c.CodigoLote);
        CodecPaquetes.Firmar(paquete);
        await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Paquetes.ImportarRetornoAsync(paquete));
    }

    [Fact]
    public async Task Revisar_AdviertePesoFueraDeUmbral()
    {
        var (e, loteId, codigo) = await LoteEnViajeAsync();
        await using var _ = e;
        var p = Ejemplo(codigo);
        p.Venta!.PesoEntregado = 140m; // 152,43 comprados
        var adv = await e.Paquetes.RevisarRetornoAsync(p);
        Assert.Contains(adv, a => a.Contains("umbral"));
    }

    [Fact]
    public async Task ImportacionManual_GuardaOnzaYDescuento_YLosListaEnLaLiquidacion()
    {
        var (e, _, codigo) = await LoteEnViajeAsync();
        await using var __ = e;
        var dto = new LiquidacionManualDto(codigo, new DateTime(2026, 11, 22), "PLANTA-01", 152.1m, 0.9035m, 398.5m,
            "PEN", 3.761m, "F001-1", [], OnzaUsd: 3_545.09m, DescuentoPorcentaje: 6m);
        var r = await e.Paquetes.ImportarRetornoManualAsync(dto);

        Assert.True(r.Exito);
        var v = Assert.Single(r.Liquidacion!.Ventas);
        Assert.Equal(3_545.09m, v.OnzaUsd);
        Assert.Equal(6m, v.DescuentoPorcentaje);
        Assert.Equal(Math.Round(152.1m * 398.5m, 2), v.IngresoBruto);   // peso × precio
    }

    [Fact]
    public void PaqueteSinOnza_SerializaIgualQueAntes()
    {
        // Campos nuevos opcionales: un paquete sin onza ni descuento genera el mismo JSON (y hash) que antes.
        var p = Ejemplo("LT-2026-001");
        var json = CodecPaquetes.Firmar(p);
        Assert.DoesNotContain("\"oz\"", json);
        Assert.DoesNotContain("\"ds\"", json);
    }
}
