namespace OroControl.Entidades.Modelos;

/// <summary>Monedas admitidas. La moneda base de la contabilidad (caja, lotes, liquidación) es PEN.</summary>
public static class Monedas
{
    public const string PEN = "PEN";
    public const string USD = "USD";
    public const string Base = PEN;
    public static readonly string[] Todas = [PEN, USD];
}
