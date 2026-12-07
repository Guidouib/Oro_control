using OroControl.AccesoDatos.Contratos;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Entidades.Paquetes;
using OroControl.Negocio.Contratos;

namespace OroControl.Negocio.Servicios;

/// <summary>
/// Datos de demostración para probar la interfaz (opción --demo). Todo pasa por los servicios reales,
/// así que respeta las mismas reglas que el uso normal. Solo siembra si la base está vacía.
/// </summary>
public sealed class SembradorDemo(IFabricaUnidadDeTrabajo fabrica, IServicioProveedor proveedores)
{
    public async Task<bool> SembrarAsync()
    {
        // El usuario va primero: una base demo creada antes de existir los usuarios también lo necesita.
        await using (var uow = fabrica.Crear())
        {
            if (!await uow.Usuarios.ExisteAsync(_ => true))
                await uow.Usuarios.AgregarAsync(new Usuario
                {
                    NombreUsuario = "demo", NombreCompleto = "Usuario demo", Rol = RolUsuario.Administrador,
                    HashClave = Clave.Hash("demo"), FechaCreacion = DateTime.Now,
                });
            await uow.GuardarCambiosAsync();
        }

        await using (var uow = fabrica.Crear())
            if (await uow.Proveedores.ExisteAsync(_ => true)) return false;

        var azar = new Random(14);
        var nombres = new[] { ("Juan Mamani Quispe", "Ananea"), ("Rosa Condori", "La Rinconada"), ("Comunidad Untuca", "Quiaca"),
            ("Pedro Huanca", "Cuyocuyo"), ("Minera Señor de Qoyllur", "Ananea") };
        var ids = new List<int>();
        foreach (var (n, z) in nombres)
            ids.Add((await proveedores.GuardarAsync(new GuardarProveedorDto(0, n, azar.Next(10_000_000, 99_999_999).ToString(), null, z,
                null, true, null))).Id);

        // Reloj simulado: seis meses de operación, un lote cada ~4 semanas.
        var reloj = new RelojDemo(DateTime.Today.AddDays(-150).AddHours(9));
        var cfg = new ServicioConfiguracion(fabrica);
        var cajaSim = new ServicioCaja(fabrica, reloj);
        var compras = new ServicioCompra(fabrica, reloj, cfg);
        var lotes = new ServicioLote(fabrica, reloj);
        var paquetes = new ServicioPaquete(fabrica, reloj, cfg, new CotizacionFija(), new ServicioQr());
        var cajaDia = new ServicioCajaDiaria(fabrica, reloj);
        var gastos = new ServicioGasto(fabrica, reloj);
        await cajaSim.RegistrarAporteAsync(180_000m, "Capital inicial");

        // Cada día de compras: se abre la caja con lo que hay, se compra, a veces hay un gasto de tienda, y se cierra.
        async Task AbrirDiaAsync()
        {
            if (await cajaDia.ObtenerAbiertaAsync() is { } abierta)
            {
                if (abierta.Fecha == DateOnly.FromDateTime(reloj.Ahora)) return;
                await CerrarDiaAsync();
            }
            await cajaDia.AbrirAsync(await cajaSim.SaldoAsync(), null);
            if (azar.Next(3) == 0)
                await gastos.RegistrarTiendaAsync(new NuevoGastoTiendaDto(CategoriaGasto.Alimentacion, azar.Next(12, 25), "Almuerzo"));
        }
        async Task CerrarDiaAsync()
        {
            var r = await cajaDia.ResumenAbiertaAsync();
            if (r is not null) await cajaDia.CerrarAsync(r.SaldoEsperado, null);
        }

        var spot = 3480m;
        for (var ciclo = 0; ciclo < 7; ciclo++)
        {
            var ultimo = ciclo == 6;
            var nCompras = azar.Next(5, 10);
            for (var i = 0; i < nCompras; i++)
            {
                await AbrirDiaAsync();
                spot += azar.Next(-25, 45);
                var ley = Math.Round(0.82m + (decimal)azar.NextDouble() * 0.13m, 3);
                var peso = Math.Round(12m + (decimal)azar.NextDouble() * 38m, 2);
                var precioGf = spot / 31.1035m * 3.74m * (0.86m + (decimal)azar.NextDouble() * 0.05m);
                await compras.RegistrarAsync(new NuevaCompraDto(ids[azar.Next(ids.Count)], reloj.Ahora, peso, ley, false,
                    (MetodoLey)azar.Next(1, 4), Math.Round(precioGf * ley, 2), Monedas.PEN, 3.74m, spot, null, null));
                reloj.Avanzar(TimeSpan.FromHours(azar.Next(20, 70)));
            }
            await CerrarDiaAsync();
            if (ultimo) break;

            var lote = (await lotes.ObtenerAbiertoAsync())!;
            await lotes.CerrarAsync(lote.Id);
            await paquetes.GenerarSalidaAsync(lote.Id);
            reloj.Avanzar(TimeSpan.FromDays(azar.Next(3, 7)));
            var leyReal = Math.Round(0.86m + (decimal)azar.NextDouble() * 0.06m, 4);
            var paquete = new PaqueteLiquidacion
            {
                CodigoLote = lote.Codigo,
                Venta = new VentaPaquete
                {
                    Fecha = DateOnly.FromDateTime(reloj.Ahora), CodigoComprador = azar.Next(2) == 0 ? "PLANTA-01" : "AURUM-SAC",
                    PesoEntregado = Math.Round(lote.PesoBruto * (0.995m + (decimal)azar.NextDouble() * 0.006m), 2),
                    LeyReal = leyReal, PrecioPorGramoFino = Math.Round(spot / 31.1035m * 3.74m * 0.975m * leyReal, 2),
                    Moneda = Monedas.PEN, TipoCambio = 3.74m, Comprobante = $"F001-{1200 + ciclo}",
                },
                Gastos =
                [
                    new GastoPaquete { Categoria = (int)CategoriaGasto.Pasaje, Monto = 240, Descripcion = "Pasajes ida y vuelta" },
                    new GastoPaquete { Categoria = (int)CategoriaGasto.Viatico, Monto = azar.Next(90, 180), Descripcion = "Alimentación" },
                    new GastoPaquete { Categoria = (int)CategoriaGasto.Hospedaje, Monto = azar.Next(80, 160), Descripcion = "Hotel" },
                    new GastoPaquete { Categoria = (int)CategoriaGasto.Ensaye, Monto = 80, Descripcion = "Ensaye en planta" },
                ],
            };
            CodecPaquetes.Firmar(paquete);
            await paquetes.ImportarRetornoAsync(paquete);
            reloj.Avanzar(TimeSpan.FromDays(azar.Next(2, 5)));
        }

        // Serie de la onza generada hacia atrás desde ~3 890 (cerca del precio real de hoy), para que el
        // gráfico y la "variación del día" no muestren un salto artificial al llegar el primer dato real.
        await using (var uow = fabrica.Crear())
        {
            var p = 3890m;
            var ahoraUtc = DateTime.UtcNow;
            for (var t = ahoraUtc.AddMinutes(-5); t > ahoraUtc.AddHours(-48); t = t.AddMinutes(-5))
            {
                p -= (decimal)(azar.NextDouble() - 0.5) * 3.2m;
                await uow.Cotizaciones.AgregarTickAsync(new CotizacionTick
                { FechaHora = t, OnzaUsd = Math.Round(p, 2), TipoCambio = 3.74m, Fuente = "demo", Origen = OrigenCotizacion.Api });
            }
            for (var d = 1; d <= 182; d++)
            {
                p -= azar.Next(-30, 30) + 1.2m;   // tendencia suave al alza vista hacia adelante
                var dia = DateTime.Today.AddDays(-d);
                if (d > 1)
                    for (var h = 0; h < 24; h += 2)
                        await uow.Cotizaciones.AgregarTickAsync(new CotizacionTick
                        {
                            FechaHora = dia.ToUniversalTime().AddHours(h), OnzaUsd = p + azar.Next(-12, 12),
                            TipoCambio = 3.74m, Fuente = "demo", Origen = OrigenCotizacion.Api,
                        });
                await uow.Cotizaciones.GuardarDiariaAsync(new CotizacionDiaria
                { Fecha = DateOnly.FromDateTime(dia), OnzaUsd = d == 1 ? 3884m : p, TipoCambio = 3.74m, Origen = OrigenCotizacion.Api });
            }
            await uow.GuardarCambiosAsync();
        }
        return true;
    }

    private sealed class RelojDemo(DateTime inicio) : IReloj
    {
        public DateTime Ahora { get; private set; } = inicio;
        public DateTime AhoraUtc => Ahora.ToUniversalTime();
        public void Avanzar(TimeSpan t) => Ahora += t;
    }

    private sealed class CotizacionFija : IServicioCotizacion
    {
        public event EventHandler<CotizacionVigenteDto>? CotizacionActualizada { add { } remove { } }
        public Task<CotizacionVigenteDto> ObtenerVigenteAsync() => Task.FromResult(CotizacionVigenteDto.NoDisponible(3.74m));
        public Task<CotizacionVigenteDto> RefrescarAsync() => ObtenerVigenteAsync();
        public Task<CotizacionVigenteDto> RegistrarManualAsync(decimal onzaUsd, decimal tipoCambio) => ObtenerVigenteAsync();
        public Task<CotizacionDiaria?> ObtenerDeFechaAsync(DateTime fecha) => Task.FromResult<CotizacionDiaria?>(null);
    }
}
