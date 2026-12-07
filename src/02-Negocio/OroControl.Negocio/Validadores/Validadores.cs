using OroControl.Entidades.Dtos;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Calculo;
using OroControl.Negocio.Excepciones;

namespace OroControl.Negocio.Validadores;

internal static class Validar
{
    public static void Positivo(decimal valor, string campo)
    {
        if (valor <= 0) throw new ReglaNegocioException("VAL", $"{campo} debe ser mayor que cero.");
    }

    public static void NoNegativo(decimal valor, string campo)
    {
        if (valor < 0) throw new ReglaNegocioException("VAL", $"{campo} no puede ser negativo.");
    }

    public static void Ley(decimal ley)
    {
        if (!CalculadoraOro.LeyValida(ley))
            throw new ReglaNegocioException("R4",
                "La ley debe ser una fracción entre 0 y 1 (0.8174) o un porcentaje entre 0 y 100 (81.74). Si es en quilates, márcalo.");
    }

    public static void Moneda(string moneda, decimal tipoCambio)
    {
        if (!Monedas.Todas.Contains(moneda))
            throw new ReglaNegocioException("VAL", $"Moneda no admitida: {moneda}.");
        Positivo(tipoCambio, "El tipo de cambio");
    }

    public static void Requerido(string? texto, string campo)
    {
        if (string.IsNullOrWhiteSpace(texto)) throw new ReglaNegocioException("VAL", $"{campo} es obligatorio.");
    }
}

public static class ValidadorCompra
{
    /// <summary>Devuelve la ley normalizada como fracción (desde quilates o porcentaje si corresponde, R4).</summary>
    public static decimal Validar(NuevaCompraDto dto)
    {
        if (dto.ProveedorId <= 0) throw new ReglaNegocioException("VAL", "Selecciona un proveedor.");
        Validadores.Validar.Positivo(dto.PesoBruto, "El peso bruto");
        Validadores.Validar.Positivo(dto.PrecioPorGramo, "El precio por gramo");
        Validadores.Validar.Moneda(dto.Moneda, dto.TipoCambio);
        if (dto.MontoPagado is not null) Validadores.Validar.Positivo(dto.MontoPagado.Value, "El monto pagado");
        if (dto.CotizacionOnzaUsd is not null) Validadores.Validar.Positivo(dto.CotizacionOnzaUsd.Value, "La cotización");

        decimal ley;
        if (dto.LeyEnQuilates)
        {
            try { ley = CalculadoraOro.LeyDesdeQuilates(dto.Ley); }
            catch (ArgumentOutOfRangeException) { throw new ReglaNegocioException("R4", "Los quilates deben estar entre 0 y 24."); }
        }
        else
        {
            if (CalculadoraOro.PorcentajeConDemasiadosDecimales(dto.Ley))
                throw new ReglaNegocioException("R4",
                    $"La ley en porcentaje admite hasta {CalculadoraOro.DECIMALES_LEY_PORCENTAJE} decimales (por ejemplo 81.74).");
            ley = CalculadoraOro.LeyDesdeEntrada(dto.Ley);
        }
        Validadores.Validar.Ley(ley);
        return ley;
    }
}
