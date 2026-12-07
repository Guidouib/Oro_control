using OroControl.AccesoDatos.Contratos;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Validadores;

namespace OroControl.Negocio.Servicios;

/// <summary>
/// R8: los servicios que mueven dinero llaman a <see cref="RegistrarEnAsync"/> con su propia unidad de
/// trabajo, dentro de su transacción. Así el movimiento de caja y la operación se guardan juntos o nada.
/// </summary>
public sealed class ServicioCaja(IFabricaUnidadDeTrabajo fabrica, IReloj reloj) : IServicioCaja
{
    public const int LargoGlosa = 300;

    internal static async Task<CajaMovimiento> RegistrarEnAsync(IUnidadDeTrabajo uow, DateTime fecha,
        TipoMovimientoCaja tipo, decimal montoConSigno, int? referenciaId, string? glosa)
    {
        var saldo = await uow.Caja.UltimoSaldoAsync();
        var cajaDia = await uow.CajasDia.ObtenerAbiertaAsync();
        var mov = new CajaMovimiento
        {
            CajaDiaId = cajaDia?.Id,
            Fecha = fecha, Tipo = tipo, ReferenciaId = referenciaId,
            Monto = Math.Round(montoConSigno, 2),
            Saldo = Math.Round(saldo + montoConSigno, 2),
            // La glosa se arma con nombres y descripciones del usuario: se recorta al largo de la columna (300).
            Glosa = glosa is { Length: > LargoGlosa } ? glosa[..(LargoGlosa - 1)] + "…" : glosa,
        };
        await uow.Caja.AgregarAsync(mov);
        return mov;
    }

    public async Task<decimal> SaldoAsync()
    {
        await using var uow = fabrica.Crear();
        return await uow.Caja.UltimoSaldoAsync();
    }

    public async Task<IReadOnlyList<CajaMovimientoDto>> ListarAsync(DateTime? desde = null, DateTime? hasta = null)
    {
        await using var uow = fabrica.Crear();
        var nombres = await ServicioUsuario.NombresAsync(uow);
        return (await uow.Caja.ListarRangoAsync(desde, hasta)).Select(m => Mapeo.ADto(m, nombres)).ToList();
    }

    public async Task<(decimal Entradas, decimal Salidas)> ResumenMesAsync()
    {
        var inicio = new DateTime(reloj.Ahora.Year, reloj.Ahora.Month, 1);
        await using var uow = fabrica.Crear();
        var movs = await uow.Caja.ListarRangoAsync(inicio, null);
        return (movs.Where(m => m.Monto > 0).Sum(m => m.Monto), movs.Where(m => m.Monto < 0).Sum(m => -m.Monto));
    }

    public Task<CajaMovimientoDto> RegistrarAporteAsync(decimal monto, string? glosa)
        => MovimientoManualAsync(TipoMovimientoCaja.Aporte, monto, glosa ?? "Aporte de capital");

    public Task<CajaMovimientoDto> RegistrarRetiroAsync(decimal monto, string? glosa)
        => MovimientoManualAsync(TipoMovimientoCaja.Retiro, -monto, glosa ?? "Retiro");

    private async Task<CajaMovimientoDto> MovimientoManualAsync(TipoMovimientoCaja tipo, decimal montoConSigno, string glosa)
    {
        Validar.Positivo(Math.Abs(montoConSigno), "El monto");
        await using var uow = fabrica.Crear();
        var mov = await uow.EjecutarEnTransaccionAsync(() =>
            RegistrarEnAsync(uow, reloj.Ahora, tipo, montoConSigno, null, glosa));
        return Mapeo.ADto(mov);
    }
}
