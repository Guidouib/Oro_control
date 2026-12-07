using System.Text.Json.Serialization;

namespace OroControl.Entidades.Paquetes;

// Formato §6.3: claves cortas para que el payload entre en un solo QR.

public static class TiposPaquete
{
    public const string LoteSalida = "LOTE_OUT";
    public const string Liquidacion = "LIQ_IN";
    public const int VersionActual = 1;
}

public sealed class PaqueteLoteSalida
{
    [JsonPropertyName("t")] public string Tipo { get; set; } = TiposPaquete.LoteSalida;
    [JsonPropertyName("v")] public int Version { get; set; } = TiposPaquete.VersionActual;
    [JsonPropertyName("l")] public string CodigoLote { get; set; } = "";
    [JsonPropertyName("f")] public DateOnly Fecha { get; set; }
    [JsonPropertyName("pb")] public decimal PesoBruto { get; set; }
    [JsonPropertyName("gfe")] public decimal GramosFinosEstimados { get; set; }
    [JsonPropertyName("ct")] public decimal CostoTotal { get; set; }
    [JsonPropertyName("m")] public string Moneda { get; set; } = "PEN";
    [JsonPropertyName("tc")] public decimal TipoCambio { get; set; }
    [JsonPropertyName("cgf")] public decimal CostoPorGramoFino { get; set; }
    [JsonPropertyName("sp")] public decimal? SpotOnzaUsd { get; set; }
    [JsonPropertyName("h")] public string? Hash { get; set; }
}

public sealed class PaqueteLiquidacion
{
    [JsonPropertyName("t")] public string Tipo { get; set; } = TiposPaquete.Liquidacion;
    [JsonPropertyName("v")] public int Version { get; set; } = TiposPaquete.VersionActual;
    [JsonPropertyName("l")] public string CodigoLote { get; set; } = "";
    [JsonPropertyName("vt")] public VentaPaquete? Venta { get; set; }
    [JsonPropertyName("gs")] public List<GastoPaquete> Gastos { get; set; } = [];
    [JsonPropertyName("h")] public string? Hash { get; set; }
}

public sealed class VentaPaquete
{
    [JsonPropertyName("f")] public DateOnly Fecha { get; set; }
    [JsonPropertyName("cp")] public string CodigoComprador { get; set; } = "";
    [JsonPropertyName("pe")] public decimal PesoEntregado { get; set; }
    [JsonPropertyName("lr")] public decimal LeyReal { get; set; }
    [JsonPropertyName("pgf")] public decimal PrecioPorGramoFino { get; set; }
    [JsonPropertyName("m")] public string Moneda { get; set; } = "PEN";
    [JsonPropertyName("tc")] public decimal TipoCambio { get; set; }
    [JsonPropertyName("cmp")] public string? Comprobante { get; set; }
    /// <summary>Opcionales (referencia de la liquidación del comprador). Nulos no se serializan: los paquetes antiguos no cambian de hash.</summary>
    [JsonPropertyName("oz")] public decimal? OnzaUsd { get; set; }
    [JsonPropertyName("ds")] public decimal? DescuentoPorcentaje { get; set; }
}

public sealed class GastoPaquete
{
    /// <summary>CategoriaGasto como entero.</summary>
    [JsonPropertyName("c")] public int Categoria { get; set; }
    [JsonPropertyName("mo")] public decimal Monto { get; set; }
    [JsonPropertyName("d")] public string? Descripcion { get; set; }
    /// <summary>Opcionales: el ejemplo de §6.3 los omite; por defecto PEN y fecha de la venta.</summary>
    [JsonPropertyName("f")] public DateOnly? Fecha { get; set; }
    [JsonPropertyName("m")] public string? Moneda { get; set; }
    [JsonPropertyName("tc")] public decimal? TipoCambio { get; set; }
}
