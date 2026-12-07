using OroControl.AccesoDatos.Contratos;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Contratos;

namespace OroControl.Negocio.Servicios;

/// <summary>Períodos de vela. Todo en UTC; D1/S1/MES1 siguen el calendario (no 7 ni 30 días fijos).</summary>
public static class Periodos
{
    public static TimeSpan Duracion(Resolucion r) => r switch
    {
        Resolucion.M1 => TimeSpan.FromMinutes(1),
        Resolucion.M5 => TimeSpan.FromMinutes(5),
        Resolucion.M15 => TimeSpan.FromMinutes(15),
        Resolucion.H1 => TimeSpan.FromHours(1),
        Resolucion.H4 => TimeSpan.FromHours(4),
        Resolucion.D1 => TimeSpan.FromDays(1),
        Resolucion.S1 => TimeSpan.FromDays(7),
        Resolucion.MES1 => TimeSpan.FromDays(30),
        _ => throw new ArgumentOutOfRangeException(nameof(r)),
    };

    public static DateTime Inicio(DateTime utc, Resolucion r)
    {
        utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        switch (r)
        {
            case Resolucion.D1: return utc.Date;
            case Resolucion.S1:
                var desdeLunes = ((int)utc.DayOfWeek + 6) % 7;
                return utc.Date.AddDays(-desdeLunes);
            case Resolucion.MES1: return new DateTime(utc.Year, utc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            default:
                var d = Duracion(r).Ticks;
                return new DateTime(utc.Ticks - utc.Ticks % d, DateTimeKind.Utc);
        }
    }

    public static DateTime Siguiente(DateTime inicio, Resolucion r)
        => r == Resolucion.MES1 ? inicio.AddMonths(1) : inicio + Duracion(r);

    /// <summary>
    /// C6: sin ticks no hay vela, no se interpola. Apertura = primer tick, cierre = último.
    /// </summary>
    public static IReadOnlyList<CotizacionAgregada> Agregar(IEnumerable<CotizacionTick> ticks, Resolucion r)
        => ticks.OrderBy(t => t.FechaHora).ThenBy(t => t.Id)
            .GroupBy(t => Inicio(t.FechaHora, r))
            .Select(g =>
            {
                var lista = g.ToList();
                return new CotizacionAgregada
                {
                    Resolucion = r, FechaHora = g.Key,
                    Apertura = lista[0].OnzaUsd, Cierre = lista[^1].OnzaUsd,
                    Maximo = lista.Max(t => t.OnzaUsd), Minimo = lista.Min(t => t.OnzaUsd),
                    Muestras = lista.Count,
                };
            }).ToList();

    public static readonly Resolucion[] Todas = Enum.GetValues<Resolucion>();
}

/// <summary>§7.9: ticks → velas en todos los niveles. Corre al iniciar y cada hora.</summary>
public sealed class ServicioAgregacion(IFabricaUnidadDeTrabajo fabrica, IReloj reloj) : IServicioAgregacion
{
    public static readonly TimeSpan RetencionTicks = TimeSpan.FromDays(90);

    public async Task<int> AgregarAsync()
    {
        await using var uow = fabrica.Crear();
        var cambios = 0;
        var ahora = reloj.AhoraUtc;
        foreach (var r in Periodos.Todas)
        {
            // Se rehace desde la última vela (puede estar incompleta) hacia adelante.
            var ultima = await uow.Cotizaciones.UltimaVelaAsync(r);
            var desde = ultima?.FechaHora ?? (await uow.Cotizaciones.PrimerTickAsync())?.FechaHora;
            if (desde is null) return 0;

            var ticks = await uow.Cotizaciones.TicksAsync(Periodos.Inicio(desde.Value, r), ahora.AddMinutes(1));
            foreach (var vela in Periodos.Agregar(ticks, r))
            {
                var existente = await uow.Cotizaciones.VelaAsync(r, vela.FechaHora);
                if (existente is null) { await uow.Cotizaciones.AgregarVelaAsync(vela); cambios++; }
                else if (existente.Muestras != vela.Muestras || existente.Cierre != vela.Cierre)
                {
                    existente.Apertura = vela.Apertura; existente.Maximo = vela.Maximo;
                    existente.Minimo = vela.Minimo; existente.Cierre = vela.Cierre; existente.Muestras = vela.Muestras;
                    cambios++;
                }
            }
        }
        await uow.GuardarCambiosAsync();
        return cambios;
    }

    /// <summary>Los ticks crudos se conservan 90 días; las velas, indefinidamente.</summary>
    public async Task<int> AplicarRetencionAsync()
    {
        await AgregarAsync(); // nunca borrar un tick que todavía no está resumido
        await using var uow = fabrica.Crear();
        return await uow.Cotizaciones.EliminarTicksAnterioresAsync(reloj.AhoraUtc - RetencionTicks);
    }
}

public sealed class ServicioSerieCotizacion(IFabricaUnidadDeTrabajo fabrica) : IServicioSerieCotizacion
{
    /// <summary>
    /// Tabla de §7.10. Nota: el documento también pide 300–1000 puntos visibles, lo que no siempre se cumple
    /// con esta tabla (p. ej. 6 h en M15 son 24 puntos). Se respeta la tabla, que es la regla explícita.
    /// </summary>
    public Resolucion ResolucionRecomendada(TimeSpan rango) => rango switch
    {
        _ when rango < TimeSpan.FromHours(6) => Resolucion.M1,
        _ when rango < TimeSpan.FromDays(2) => Resolucion.M15,
        _ when rango < TimeSpan.FromDays(14) => Resolucion.H1,
        _ when rango < TimeSpan.FromDays(183) => Resolucion.D1,
        _ when rango < TimeSpan.FromDays(5 * 365) => Resolucion.S1,
        _ => Resolucion.MES1,
    };

    public async Task<IReadOnlyList<VelaDto>> ObtenerAsync(DateTime desdeUtc, DateTime hastaUtc, Resolucion r)
    {
        await using var uow = fabrica.Crear();
        var guardadas = await uow.Cotizaciones.VelasAsync(r, Periodos.Inicio(desdeUtc, r), hastaUtc);

        // Lo posterior a la última vela guardada (la agregación corre cada hora) se arma desde los ticks.
        var desdeTicks = guardadas.Count > 0 ? guardadas[^1].FechaHora : Periodos.Inicio(desdeUtc, r);
        var recientes = Periodos.Agregar(await uow.Cotizaciones.TicksAsync(desdeTicks, hastaUtc), r);

        return guardadas.Where(v => recientes.All(n => n.FechaHora != v.FechaHora))
            .Concat(recientes)
            .OrderBy(v => v.FechaHora)
            .Select(v => new VelaDto(DateTime.SpecifyKind(v.FechaHora, DateTimeKind.Utc), v.Apertura, v.Maximo, v.Minimo, v.Cierre))
            .ToList();
    }

    public async Task<decimal?> CierreAnteriorAsync(DateTime fechaUtc)
    {
        await using var uow = fabrica.Crear();
        var dia = DateOnly.FromDateTime(DateTime.SpecifyKind(fechaUtc, DateTimeKind.Utc).ToLocalTime());
        return (await uow.Cotizaciones.DiariaAnteriorAsync(dia))?.OnzaUsd;
    }
}
