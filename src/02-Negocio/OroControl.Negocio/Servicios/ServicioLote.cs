using OroControl.AccesoDatos.Contratos;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Excepciones;

namespace OroControl.Negocio.Servicios;

/// <summary>
/// Las transiciones de estado del lote viven SOLO aquí (§4.4). Los demás servicios usan los métodos
/// internos con su propia unidad de trabajo para quedar dentro de la misma transacción.
/// </summary>
public sealed class ServicioLote(IFabricaUnidadDeTrabajo fabrica, IReloj reloj) : IServicioLote
{
    // ───── Uso interno (misma transacción que el llamador) ─────

    internal static async Task<(Lote Lote, bool Creado)> ObtenerOAbrirEnAsync(IUnidadDeTrabajo uow, DateTime ahora)
    {
        var abierto = await uow.Lotes.ObtenerAbiertoAsync();
        if (abierto is not null) return (abierto, false);                        // R2
        return (await AbrirEnAsync(uow, ahora), true);
    }

    internal static async Task<Lote> AbrirEnAsync(IUnidadDeTrabajo uow, DateTime ahora)
    {
        if (await uow.Lotes.ObtenerAbiertoAsync() is { } existente)
            throw new ReglaNegocioException("R1", $"Ya existe un lote abierto ({existente.Codigo}). Ciérralo antes de abrir otro.");

        var numero = await uow.Lotes.ContarDelAnioAsync(ahora.Year) + 1;
        string codigo;
        do codigo = $"LT-{ahora.Year}-{numero++:000}";
        while (await uow.Lotes.ObtenerPorCodigoAsync(codigo) is not null);

        var lote = new Lote { Codigo = codigo, FechaApertura = ahora, Estado = EstadoLote.Abierto };
        await uow.Lotes.AgregarAsync(lote);
        return lote;
    }

    internal static void Transicionar(Lote lote, EstadoLote destino, DateTime ahora)
    {
        var permitido = (lote.Estado, destino) switch
        {
            (EstadoLote.Abierto, EstadoLote.Cerrado) => true,
            (EstadoLote.Cerrado, EstadoLote.EnViaje) => true,
            (EstadoLote.EnViaje, EstadoLote.Liquidado) => true,
            _ => false,
        };
        if (!permitido)
            throw new ReglaNegocioException("ESTADO",
                $"El lote {lote.Codigo} está {Etiquetas.Estado(lote.Estado)} y no puede pasar a {Etiquetas.Estado(destino)}.");

        lote.Estado = destino;
        switch (destino)
        {
            case EstadoLote.Cerrado: lote.FechaCierre = ahora; break;
            case EstadoLote.EnViaje: lote.FechaEnViaje = ahora; break;
            case EstadoLote.Liquidado: lote.FechaLiquidacion = ahora; break;
        }
    }

    // ───── API pública ─────

    public async Task<ResumenLoteDto?> ObtenerAbiertoAsync()
    {
        await using var uow = fabrica.Crear();
        var abierto = await uow.Lotes.ObtenerAbiertoAsync();
        if (abierto is null) return null;
        var completo = await uow.Lotes.ObtenerCompletoAsync(abierto.Id);
        return Mapeo.Resumen(completo!, reloj.Ahora);
    }

    public async Task<ResumenLoteDto> AbrirAsync()
    {
        await using var uow = fabrica.Crear();
        var lote = await uow.EjecutarEnTransaccionAsync(() => AbrirEnAsync(uow, reloj.Ahora));
        return Mapeo.Resumen(lote, reloj.Ahora);
    }

    public async Task CerrarAsync(int loteId)
    {
        await using var uow = fabrica.Crear();
        await uow.EjecutarEnTransaccionAsync(async () =>
        {
            var lote = await ObtenerCompletoOFallarAsync(uow, loteId);
            if (!lote.Compras.Any(c => !c.Anulada))
                throw new ReglaNegocioException("R3", "No se puede cerrar un lote sin al menos una compra vigente.");
            Transicionar(lote, EstadoLote.Cerrado, reloj.Ahora);
        });
    }

    public async Task MarcarEnViajeAsync(int loteId)
    {
        await using var uow = fabrica.Crear();
        await uow.EjecutarEnTransaccionAsync(async () =>
        {
            var lote = await ObtenerCompletoOFallarAsync(uow, loteId);
            Transicionar(lote, EstadoLote.EnViaje, reloj.Ahora);
        });
    }

    public async Task<ResumenLoteDto> ResumenAsync(int loteId)
    {
        await using var uow = fabrica.Crear();
        return Mapeo.Resumen(await ObtenerCompletoOFallarAsync(uow, loteId), reloj.Ahora);
    }

    public async Task<IReadOnlyList<ResumenLoteDto>> ListarAsync(params EstadoLote[] estados)
    {
        await using var uow = fabrica.Crear();
        var lotes = estados.Length == 0
            ? await uow.Lotes.ListarCompletosAsync()
            : await uow.Lotes.ListarCompletosAsync(l => estados.Contains(l.Estado));
        return lotes.OrderByDescending(l => l.Id).Select(l => Mapeo.Resumen(l, reloj.Ahora)).ToList();
    }

    internal static async Task<Lote> ObtenerCompletoOFallarAsync(IUnidadDeTrabajo uow, int loteId)
        => await uow.Lotes.ObtenerCompletoAsync(loteId)
           ?? throw new ReglaNegocioException("VAL", $"No existe el lote {loteId}.");
}

/// <summary>Textos de presentación de enums, compartidos por escritorio y móvil.</summary>
public static class Etiquetas
{
    public static string Estado(EstadoLote e) => e switch
    {
        EstadoLote.Abierto => "Abierto",
        EstadoLote.Cerrado => "Cerrado",
        EstadoLote.EnViaje => "En viaje",
        EstadoLote.Liquidado => "Liquidado",
        _ => e.ToString(),
    };

    public static string Categoria(CategoriaGasto c) => Mapeo.NombreCategoria(c);

    public static string Metodo(MetodoLey m) => m switch
    {
        MetodoLey.Toque => "Piedra de toque",
        MetodoLey.Acido => "Ácido",
        MetodoLey.Densidad => "Densidad",
        MetodoLey.Ensaye => "Ensaye",
        MetodoLey.Declarada => "Declarada por proveedor",
        _ => m.ToString(),
    };

    public static string Movimiento(TipoMovimientoCaja t) => t switch
    {
        TipoMovimientoCaja.Aporte => "Aporte",
        TipoMovimientoCaja.Retiro => "Retiro",
        TipoMovimientoCaja.Compra => "Compra",
        TipoMovimientoCaja.Venta => "Venta",
        TipoMovimientoCaja.Gasto => "Gasto",
        TipoMovimientoCaja.AnulacionCompra => "Anulación compra",
        TipoMovimientoCaja.SobranteArqueo => "Sobrante de arqueo",
        TipoMovimientoCaja.FaltanteArqueo => "Faltante de arqueo",
        _ => t.ToString(),
    };

    public static string Origen(OrigenRegistro o) => o switch
    {
        OrigenRegistro.Escritorio => "Escritorio",
        OrigenRegistro.Qr => "QR",
        OrigenRegistro.Manual => "Manual",
        _ => o.ToString(),
    };

    public static string Rol(RolUsuario r) => r switch
    {
        RolUsuario.Administrador => "Administrador",
        RolUsuario.Operador => "Operador",
        _ => r.ToString(),
    };

    public static string Simbolo(string moneda) => moneda == Monedas.USD ? "US$" : "S/";
}
