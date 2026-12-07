using System.Globalization;
using OroControl.AccesoDatos.Contratos;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Excepciones;
using OroControl.Negocio.Validadores;

namespace OroControl.Negocio.Servicios;

/// <summary>
/// Caja del día (R11). En la mañana se abre con el efectivo contado; durante el día las compras y los gastos de
/// tienda salen de ella; en la noche se cierra contando el efectivo (arqueo).
/// <list type="bullet">
/// <item>Si al abrir se cuenta más o menos que el saldo del libro, la diferencia queda como aporte o retiro.</item>
/// <item>Si al cerrar se cuenta distinto de lo esperado, la diferencia queda como sobrante o faltante, con nota obligatoria.</item>
/// <item>Solo una caja abierta a la vez y una por fecha. Para abrir la de hoy hay que cerrar la anterior.</item>
/// </list>
/// Los movimientos de apertura y de arqueo llevan ReferenciaId = CajaDia.Id.
/// </summary>
public sealed class ServicioCajaDiaria(IFabricaUnidadDeTrabajo fabrica, IReloj reloj) : IServicioCajaDiaria
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-PE");

    // ───── Uso interno (misma transacción que el llamador) ─────

    internal static async Task<CajaDia> ExigirAbiertaEnAsync(IUnidadDeTrabajo uow, string accion)
        => await uow.CajasDia.ObtenerAbiertaAsync()
           ?? throw new ReglaNegocioException("R11", $"La caja del día está cerrada. Ábrela en Caja antes de {accion}.");

    // ───── API pública ─────

    public async Task<CajaDiaDto?> ObtenerAbiertaAsync()
    {
        await using var uow = fabrica.Crear();
        var c = await uow.CajasDia.ObtenerAbiertaAsync();
        return c is null ? null : ADto(c, await ServicioUsuario.NombresAsync(uow));
    }

    public async Task<CajaDiaDto> AbrirAsync(decimal montoContado, string? observacion)
    {
        Validar.NoNegativo(montoContado, "El efectivo contado");
        var ahora = reloj.Ahora;
        var hoy = DateOnly.FromDateTime(ahora);
        await using var uow = fabrica.Crear();
        var caja = await uow.EjecutarEnTransaccionAsync(async () =>
        {
            if (await uow.CajasDia.ObtenerAbiertaAsync() is { } abierta)
                throw new ReglaNegocioException("R11", abierta.Fecha == hoy
                    ? "La caja de hoy ya está abierta."
                    : $"La caja del {abierta.Fecha:dd/MM/yyyy} sigue abierta. Ciérrala (con su arqueo) antes de abrir la de hoy.");
            if (await uow.CajasDia.ObtenerPorFechaAsync(hoy) is not null)
                throw new ReglaNegocioException("R11", "La caja de hoy ya se abrió y se cerró. Para seguir operando hoy, un administrador debe reabrirla.");

            var saldo = await uow.Caja.UltimoSaldoAsync();
            var caja = new CajaDia
            {
                Fecha = hoy, Estado = EstadoCajaDia.Abierta, FechaApertura = ahora,
                SaldoAnterior = saldo, MontoApertura = Math.Round(montoContado, 2), Observacion = Limpio(observacion),
            };
            await uow.CajasDia.AgregarAsync(caja);
            await uow.GuardarCambiosAsync();   // Id de la caja, y que ya figure como abierta para el movimiento

            var diferencia = caja.MontoApertura - saldo;
            if (diferencia > 0)
                await ServicioCaja.RegistrarEnAsync(uow, ahora, TipoMovimientoCaja.Aporte, diferencia, caja.Id,
                    $"Apertura de caja {hoy:dd/MM}: efectivo agregado");
            else if (diferencia < 0)
                await ServicioCaja.RegistrarEnAsync(uow, ahora, TipoMovimientoCaja.Retiro, diferencia, caja.Id,
                    $"Apertura de caja {hoy:dd/MM}: efectivo que no está en caja");
            return caja;
        });
        return ADto(caja, await NombresAsync());
    }

    public async Task<CajaDiaDto> CerrarAsync(decimal montoContado, string? observacion)
    {
        Validar.NoNegativo(montoContado, "El efectivo contado");
        var ahora = reloj.Ahora;
        await using var uow = fabrica.Crear();
        var caja = await uow.EjecutarEnTransaccionAsync(async () =>
        {
            var caja = await uow.CajasDia.ObtenerAbiertaAsync()
                       ?? throw new ReglaNegocioException("R11", "No hay una caja abierta para cerrar.");
            var esperado = await uow.Caja.UltimoSaldoAsync();
            var contado = Math.Round(montoContado, 2);
            var diferencia = contado - esperado;
            var nota = Limpio(observacion);
            if (diferencia != 0 && nota is null)
                throw new ReglaNegocioException("R11",
                    $"Hay un {(diferencia > 0 ? "sobrante" : "faltante")} de S/ {Math.Abs(diferencia).ToString("N2", Es)}. Escribe una nota que lo explique.");

            if (diferencia != 0)
                await ServicioCaja.RegistrarEnAsync(uow, ahora,
                    diferencia > 0 ? TipoMovimientoCaja.SobranteArqueo : TipoMovimientoCaja.FaltanteArqueo, diferencia, caja.Id,
                    $"Arqueo {caja.Fecha:dd/MM}: {(diferencia > 0 ? "sobrante" : "faltante")} · {nota}");

            caja.Estado = EstadoCajaDia.Cerrada;
            caja.FechaCierre = ahora;
            caja.SaldoEsperado = esperado;
            caja.MontoContado = contado;
            caja.Diferencia = diferencia;
            if (nota is not null) caja.Observacion = Unir(caja.Observacion, $"Cierre: {nota}");
            return caja;
        });
        return ADto(caja, await NombresAsync());
    }

    /// <summary>Solo la última caja y solo si no hay otra abierta. El ajuste de arqueo ya registrado se mantiene.</summary>
    public async Task<CajaDiaDto> ReabrirAsync(int cajaDiaId, string motivo)
    {
        Validar.Requerido(motivo, "El motivo");
        await using var uow = fabrica.Crear();
        var caja = await uow.EjecutarEnTransaccionAsync(async () =>
        {
            var caja = await uow.CajasDia.ObtenerPorIdAsync(cajaDiaId) ?? throw new ReglaNegocioException("VAL", "La caja no existe.");
            if (caja.Estado == EstadoCajaDia.Abierta) throw new ReglaNegocioException("R11", "Esa caja ya está abierta.");
            if (await uow.CajasDia.ObtenerAbiertaAsync() is not null)
                throw new ReglaNegocioException("R11", "Ya hay otra caja abierta. Ciérrala primero.");
            if ((await uow.CajasDia.UltimaAsync())!.Id != caja.Id)
                throw new ReglaNegocioException("R11", "Solo se puede reabrir la última caja.");

            caja.Estado = EstadoCajaDia.Abierta;
            caja.FechaCierre = null;
            caja.SaldoEsperado = caja.MontoContado = caja.Diferencia = null;
            caja.UsuarioCierreId = null;
            caja.Observacion = Unir(caja.Observacion, $"Reabierta {reloj.Ahora:dd/MM HH:mm}: {motivo.Trim()}");
            return caja;
        });
        return ADto(caja, await NombresAsync());
    }

    public async Task<ResumenCajaDiaDto?> ResumenAbiertaAsync()
    {
        await using var uow = fabrica.Crear();
        var c = await uow.CajasDia.ObtenerAbiertaAsync();
        return c is null ? null : await ResumenEnAsync(uow, c);
    }

    public async Task<ResumenCajaDiaDto> ResumenAsync(int cajaDiaId)
    {
        await using var uow = fabrica.Crear();
        var c = await uow.CajasDia.ObtenerPorIdAsync(cajaDiaId) ?? throw new ReglaNegocioException("VAL", "La caja no existe.");
        return await ResumenEnAsync(uow, c);
    }

    public async Task<IReadOnlyList<CajaDiaDto>> HistorialAsync(int cantidad = 60)
    {
        await using var uow = fabrica.Crear();
        var nombres = await ServicioUsuario.NombresAsync(uow);
        return (await uow.CajasDia.ListarRecientesAsync(cantidad)).Select(c => ADto(c, nombres)).ToList();
    }

    private static async Task<ResumenCajaDiaDto> ResumenEnAsync(IUnidadDeTrabajo uow, CajaDia c)
    {
        var nombres = await ServicioUsuario.NombresAsync(uow);
        var movs = await uow.Caja.ListarPorCajaDiaAsync(c.Id);
        // Los movimientos de apertura (y el arqueo) apuntan a la propia caja: ya están en MontoApertura o son el ajuste.
        bool DeLaCaja(CajaMovimiento m) => m.ReferenciaId == c.Id
            && m.Tipo is TipoMovimientoCaja.Aporte or TipoMovimientoCaja.Retiro or TipoMovimientoCaja.SobranteArqueo or TipoMovimientoCaja.FaltanteArqueo;
        decimal Suma(TipoMovimientoCaja t) => movs.Where(m => m.Tipo == t && !DeLaCaja(m)).Sum(m => Math.Abs(m.Monto));

        var idsCompra = movs.Where(m => m.Tipo == TipoMovimientoCaja.Compra && m.ReferenciaId is not null).Select(m => m.ReferenciaId!.Value).ToList();
        var compras = (await uow.Compras.ListarAsync(x => idsCompra.Contains(x.Id))).Where(x => !x.Anulada).ToList();
        var idsGasto = movs.Where(m => m.Tipo == TipoMovimientoCaja.Gasto && m.ReferenciaId is not null).Select(m => m.ReferenciaId!.Value).ToList();
        var gastos = await uow.Gastos.ListarAsync(x => idsGasto.Contains(x.Id));
        var gastosTienda = gastos.Where(g => CategoriasGasto.EsDeTienda(g.Categoria)).Sum(g => g.MontoBase);

        var comprasMonto = Suma(TipoMovimientoCaja.Compra);
        var gastosTotal = Suma(TipoMovimientoCaja.Gasto);
        var ventas = Suma(TipoMovimientoCaja.Venta);
        var aportes = Suma(TipoMovimientoCaja.Aporte);
        var retiros = Suma(TipoMovimientoCaja.Retiro);
        var anulaciones = Suma(TipoMovimientoCaja.AnulacionCompra);
        var ajustes = movs.Where(m => m.Tipo is TipoMovimientoCaja.SobranteArqueo or TipoMovimientoCaja.FaltanteArqueo).Sum(m => m.Monto);
        var esperado = c.MontoApertura - comprasMonto - gastosTotal + ventas + aportes - retiros + anulaciones;

        return new ResumenCajaDiaDto(ADto(c, nombres), c.MontoApertura, compras.Count,
            comprasMonto, compras.Sum(x => x.PesoBruto), compras.Sum(x => x.GramosFinos), gastosTienda, gastosTotal - gastosTienda,
            ventas, aportes, retiros, anulaciones, ajustes, c.SaldoEsperado ?? esperado,
            movs.OrderByDescending(m => m.Id).Select(m => Mapeo.ADto(m, nombres)).ToList());
    }

    private async Task<IReadOnlyDictionary<int, string>> NombresAsync()
    {
        await using var uow = fabrica.Crear();
        return await ServicioUsuario.NombresAsync(uow);
    }

    internal static CajaDiaDto ADto(CajaDia c, IReadOnlyDictionary<int, string> nombres) => new(
        c.Id, c.Fecha, c.Estado, c.FechaApertura, c.SaldoAnterior, c.MontoApertura, c.FechaCierre, c.SaldoEsperado,
        c.MontoContado, c.Diferencia, c.Observacion, Mapeo.Nombre(nombres, c.UsuarioId), Mapeo.Nombre(nombres, c.UsuarioCierreId));

    private static string? Limpio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string Unir(string? previo, string nuevo)
    {
        var t = previo is null ? nuevo : $"{previo} · {nuevo}";
        return t.Length > 500 ? t[..499] + "…" : t;
    }
}
