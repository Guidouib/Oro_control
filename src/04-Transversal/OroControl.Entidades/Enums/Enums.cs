namespace OroControl.Entidades.Enums;

public enum EstadoLote { Abierto = 1, Cerrado = 2, EnViaje = 3, Liquidado = 4 }

/// <summary>Cómo se estimó la ley. "Declarada" cubre el pendiente §13.2 (la declara el proveedor).</summary>
public enum MetodoLey { Toque = 1, Acido = 2, Densidad = 3, Ensaye = 4, Declarada = 5 }

/// <summary>
/// 1–9: gastos del viaje de venta (los trae también el celular). 10 en adelante: gastos de la tienda, que salen
/// de la caja del día y se cargan al lote abierto (bajan su margen). Ver <see cref="CategoriasGasto"/>.
/// </summary>
public enum CategoriaGasto
{
    Pasaje = 1, Viatico = 2, Hospedaje = 3, Ensaye = 4, Fundicion = 5,
    Comision = 6, Transferencia = 7, Seguridad = 8, Otro = 9,
    Alimentacion = 10, Limpieza = 11, Utiles = 12, Servicios = 13, Alquiler = 14, OtroTienda = 15
}

public static class CategoriasGasto
{
    public const int PrimeraDeTienda = 10;
    public static bool EsDeTienda(CategoriaGasto c) => (int)c >= PrimeraDeTienda;
    public static IReadOnlyList<CategoriaGasto> Viaje { get; } = Enum.GetValues<CategoriaGasto>().Where(c => !EsDeTienda(c)).ToList();
    public static IReadOnlyList<CategoriaGasto> Tienda { get; } = Enum.GetValues<CategoriaGasto>().Where(EsDeTienda).ToList();
}

public enum OrigenRegistro { Escritorio = 1, Qr = 2, Manual = 3 }

public enum TipoMovimientoCaja
{
    Aporte = 1, Retiro = 2, Compra = 3, Venta = 4, Gasto = 5,
    /// <summary>Reversa de una compra anulada (R6 + R8).</summary>
    AnulacionCompra = 6,
    /// <summary>Al cerrar la caja del día se contó más de lo esperado.</summary>
    SobranteArqueo = 7,
    /// <summary>Al cerrar la caja del día se contó menos de lo esperado.</summary>
    FaltanteArqueo = 8
}

public enum RolUsuario { Administrador = 1, Operador = 2 }

public enum EstadoCajaDia { Abierta = 1, Cerrada = 2 }

public enum Resolucion { M1 = 1, M5 = 2, M15 = 3, H1 = 4, H4 = 5, D1 = 6, S1 = 7, MES1 = 8 }

public enum EstadoFrescura { EnLinea = 1, Desactualizado = 2, SinConexion = 3 }

public enum OrigenCotizacion { Api = 1, Manual = 2, Cache = 3 }

public enum SemaforoCompra { SinDatos = 0, Verde = 1, Ambar = 2, Rojo = 3 }

public enum NivelAlerta { Info = 1, Advertencia = 2, Riesgo = 3 }
