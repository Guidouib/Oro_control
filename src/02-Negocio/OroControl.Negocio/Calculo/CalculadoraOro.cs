using OroControl.Entidades.Modelos;

namespace OroControl.Negocio.Calculo;

/// <summary>
/// Funciones puras (§4.1): sin base de datos, sin interfaz, sin fechas del sistema.
/// Aquí se gana o se pierde el dinero: todo lo de aquí tiene pruebas unitarias.
/// </summary>
/// <remarks>
/// Diferencias respecto al borrador del documento de arquitectura:
/// <list type="bullet">
/// <item>LeyDesdeQuilates acepta decimales (21,6 K aparece en §7.2) y valida el rango.</item>
/// <item>Las conversiones encadenadas redondean solo al final, no en cada paso intermedio.</item>
/// <item>RoiAnualizado no desborda con márgenes altos en ciclos cortos ni con pérdidas ≥ 100 %.</item>
/// <item>SpotPorGramo y PrecioGramoFinoUsd eran la misma fórmula: SpotPorGramo queda como alias.</item>
/// </list>
/// </remarks>
public static class CalculadoraOro
{
    public const decimal GRAMOS_POR_ONZA_TROY = 31.1035m;
    public const decimal QUILATES_ORO_PURO = 24m;
    /// <summary>Tope del ROI anualizado mostrado (en %). Por encima, la cifra deja de significar algo.</summary>
    public const decimal ROI_MAXIMO = 999_999.99m;

    // ───── Ley y gramos finos ─────

    /// <summary>Quilates a ley como fracción (18 K → 0,7500).</summary>
    public static decimal LeyDesdeQuilates(decimal quilates)
    {
        if (quilates <= 0 || quilates > QUILATES_ORO_PURO)
            throw new ArgumentOutOfRangeException(nameof(quilates), quilates, "Los quilates deben estar entre 0 y 24.");
        return Math.Round(quilates / QUILATES_ORO_PURO, 4);
    }

    public static decimal QuilatesDesdeLey(decimal ley) => Math.Round(ley * QUILATES_ORO_PURO, 1);

    /// <summary>R4: 0 &lt; ley ≤ 1.</summary>
    public static bool LeyValida(decimal ley) => ley > 0 && ley <= 1;

    /// <summary>Decimales que admite la ley escrita como porcentaje (81,74 %).</summary>
    public const int DECIMALES_LEY_PORCENTAJE = 2;

    /// <summary>
    /// Ley tal como se escribe en una compra: fracción (0,8174) o porcentaje (81,74).
    /// Por encima de 1 se toma como porcentaje. No valida el rango: eso lo hace <see cref="LeyValida"/>.
    /// </summary>
    public static decimal LeyDesdeEntrada(decimal valor) => valor > 1 ? valor / 100m : valor;

    /// <summary>Si el valor escrito como porcentaje tiene más decimales de los admitidos (81,745).</summary>
    public static bool PorcentajeConDemasiadosDecimales(decimal valor)
        => valor > 1 && decimal.Round(valor, DECIMALES_LEY_PORCENTAJE) != valor;

    /// <summary>Oro puro contenido en el material.</summary>
    public static decimal GramosFinos(decimal pesoBruto, decimal ley) => Math.Round(pesoBruto * ley, 4);

    /// <summary>Lo que realmente pagaste por cada gramo de oro puro.</summary>
    public static decimal CostoPorGramoFino(decimal montoPagado, decimal gramosFinos)
        => gramosFinos == 0 ? 0 : Math.Round(montoPagado / gramosFinos, 4);

    public static decimal DiferenciaLey(decimal gfEstimados, decimal gfReales) => Math.Round(gfReales - gfEstimados, 4);

    /// <summary>
    /// Total cobrado en una venta: peso entregado × precio por gramo. El comprador cotiza el precio por gramo
    /// entregado con la ley ya descontada, así que la ley real NO vuelve a multiplicar (solo da los gramos finos).
    /// </summary>
    public static decimal IngresoVenta(decimal pesoEntregado, decimal precioPorGramo) => Math.Round(pesoEntregado * precioPorGramo, 2);

    // ───── Monedas ─────

    /// <summary>Convierte un monto a la moneda base (PEN). tipoCambio = soles por dólar.</summary>
    public static decimal AMonedaBase(decimal monto, string moneda, decimal tipoCambio)
        => moneda == Monedas.USD ? Math.Round(monto * tipoCambio, 2) : Math.Round(monto, 2);

    // ───── Cotización ─────

    /// <summary>Precio de un gramo fino en USD a partir de la onza troy.</summary>
    public static decimal PrecioGramoFinoUsd(decimal precioOnzaUsd)
        => Math.Round(precioOnzaUsd / GRAMOS_POR_ONZA_TROY, 4);

    /// <summary>Alias histórico de <see cref="PrecioGramoFinoUsd"/>.</summary>
    public static decimal SpotPorGramo(decimal cotizacionOnzaUsd) => PrecioGramoFinoUsd(cotizacionOnzaUsd);

    /// <summary>Precio de un gramo fino en moneda local.</summary>
    public static decimal PrecioGramoFinoLocal(decimal precioOnzaUsd, decimal tipoCambio)
        => Math.Round(precioOnzaUsd / GRAMOS_POR_ONZA_TROY * tipoCambio, 4);

    /// <summary>
    /// Precio por gramo con descuento: onza / 31,1035 × ley × (1 − descuento %) × dólar.
    /// ley como fracción (0,950); descuentoPorcentaje es un porcentaje de la ley (8,5 = 8,5 %).
    /// Ej.: 3780 / 31,1035 × 0,95 × 0,915 × 3,37 = 356,01.
    /// </summary>
    public static decimal PrecioGramoConDescuento(decimal precioOnzaUsd, decimal ley, decimal descuentoPorcentaje, decimal tipoCambio)
        => Math.Round(precioOnzaUsd / GRAMOS_POR_ONZA_TROY * ley * (1 - descuentoPorcentaje / 100m) * tipoCambio, 4);

    /// <summary>Precio de la onza troy en moneda local.</summary>
    public static decimal PrecioOnzaLocal(decimal precioOnzaUsd, decimal tipoCambio) => Math.Round(precioOnzaUsd * tipoCambio, 2);

    /// <summary>Valor teórico a precio spot de un material con cierta ley, en moneda local.</summary>
    public static decimal ValorSpotMaterial(decimal pesoBruto, decimal ley, decimal precioOnzaUsd, decimal tipoCambio)
        => Math.Round(GramosFinos(pesoBruto, ley) * precioOnzaUsd / GRAMOS_POR_ONZA_TROY * tipoCambio, 2);

    /// <summary>
    /// Precio máximo a pagar por GRAMO BRUTO para conservar un margen objetivo.
    /// margenObjetivo como fracción: 0,12 = 12 %. Es la cifra que se usa frente al proveedor.
    /// </summary>
    public static decimal PrecioMaximoPorGramoBruto(decimal ley, decimal precioOnzaUsd, decimal tipoCambio, decimal margenObjetivo)
        => Math.Round(ley * precioOnzaUsd / GRAMOS_POR_ONZA_TROY * tipoCambio * (1 - margenObjetivo), 4);

    /// <summary>
    /// Semáforo de compra: qué porcentaje del spot pagas. costoPorGramoFino en moneda local.
    /// </summary>
    public static decimal PorcentajeDelSpot(decimal costoPorGramoFino, decimal tipoCambio, decimal cotizacionOnzaUsd)
    {
        if (cotizacionOnzaUsd <= 0 || tipoCambio <= 0) return 0;
        return Math.Round(costoPorGramoFino / tipoCambio / (cotizacionOnzaUsd / GRAMOS_POR_ONZA_TROY) * 100m, 2);
    }

    /// <summary>% del spot máximo compatible con un margen objetivo (12 % → 88 %).</summary>
    public static decimal PorcentajeLimite(decimal margenObjetivo) => Math.Round((1 - margenObjetivo) * 100m, 2);

    public static decimal VariacionSpot(decimal spotInicial, decimal spotActual)
        => spotInicial == 0 ? 0 : Math.Round((spotActual - spotInicial) / spotInicial * 100m, 2);

    // ───── Resultados ─────

    public static decimal Utilidad(decimal ingresoBruto, decimal gastos, decimal costoLote)
        => Math.Round(ingresoBruto - gastos - costoLote, 2);

    public static decimal MargenPorcentaje(decimal utilidad, decimal costoLote)
        => costoLote == 0 ? 0 : Math.Round(utilidad / costoLote * 100m, 2);

    /// <summary>
    /// Rentabilidad anualizada del ciclo: (1 + m)^(365/días) − 1. Permite comparar contra otra inversión.
    /// Pérdida total (m ≤ −100 %) devuelve −100. Resultados que no caben se topan en ±ROI_MAXIMO.
    /// </summary>
    public static decimal RoiAnualizado(decimal margenPorcentaje, int diasCiclo)
    {
        if (diasCiclo <= 0) return 0;
        var m = (double)(margenPorcentaje / 100m);
        if (m <= -1) return -100m;
        var roi = (Math.Pow(1 + m, 365.0 / diasCiclo) - 1) * 100;
        if (double.IsNaN(roi) || roi >= (double)ROI_MAXIMO) return ROI_MAXIMO;
        return Math.Round((decimal)roi, 2);
    }

    public static decimal GastoPorGramoFino(decimal gastos, decimal gramosFinosReales)
        => gramosFinosReales == 0 ? 0 : Math.Round(gastos / gramosFinosReales, 4);

    /// <summary>Precio de venta por gramo fino a partir del cual no se pierde (costo + gastos).</summary>
    public static decimal PuntoEquilibrioPorGramoFino(decimal costoLote, decimal gastos, decimal gramosFinos)
        => gramosFinos == 0 ? 0 : Math.Round((costoLote + gastos) / gramosFinos, 4);

    /// <summary>Días entre dos fechas, mínimo 1 (un lote abierto y vendido el mismo día es un ciclo de 1 día).</summary>
    public static int DiasCiclo(DateTime inicio, DateTime fin) => Math.Max(1, (fin.Date - inicio.Date).Days);
}
