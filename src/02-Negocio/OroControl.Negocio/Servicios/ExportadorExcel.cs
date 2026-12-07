using ClosedXML.Excel;
using OroControl.Entidades.Dtos;

namespace OroControl.Negocio.Servicios;

internal static class ExportadorExcel
{
    private const string Moneda = "\"S/\" #,##0.00";
    private const string Pct = "0.00\" %\"";
    private const string Gramos = "#,##0.0000";

    public static byte[] Generar(ReporteDto r, DateTime ahora)
    {
        using var libro = new XLWorkbook();

        var hl = libro.Worksheets.Add("Lotes liquidados");
        Encabezado(hl, "Código", "Apertura", "Liquidación", "Días", "Costo", "Ingreso", "Gastos", "Utilidad",
            "Margen", "ROI anual", "Dif. ley (gf)");
        var f = 2;
        foreach (var l in r.Lotes)
        {
            hl.Cell(f, 1).Value = l.Codigo;
            hl.Cell(f, 2).Value = l.FechaApertura;
            hl.Cell(f, 3).Value = l.FechaLiquidacion;
            hl.Cell(f, 4).Value = l.Dias;
            hl.Cell(f, 5).Value = l.Costo;
            hl.Cell(f, 6).Value = l.Ingreso;
            hl.Cell(f, 7).Value = l.Gastos;
            hl.Cell(f, 8).Value = l.Utilidad;
            hl.Cell(f, 9).Value = l.Margen;
            hl.Cell(f, 10).Value = l.Roi;
            hl.Cell(f, 11).Value = l.DiferenciaLey;
            f++;
        }
        hl.Range(2, 2, Math.Max(2, f), 3).Style.NumberFormat.Format = "dd/MM/yyyy";
        hl.Range(2, 5, Math.Max(2, f), 8).Style.NumberFormat.Format = Moneda;
        hl.Range(2, 9, Math.Max(2, f), 10).Style.NumberFormat.Format = Pct;
        hl.Range(2, 11, Math.Max(2, f), 11).Style.NumberFormat.Format = Gramos;
        hl.Cell(f + 1, 7).Value = "Total";
        hl.Cell(f + 1, 8).Value = r.UtilidadTotal;
        hl.Cell(f + 1, 8).Style.NumberFormat.Format = Moneda;
        hl.Cell(f + 1, 9).Value = r.MargenPromedio;
        hl.Cell(f + 1, 9).Style.NumberFormat.Format = Pct;
        hl.Row(f + 1).Style.Font.Bold = true;

        var hr = libro.Worksheets.Add("Ranking proveedores");
        Encabezado(hr, "Proveedor", "Compras", "Gramos finos", "Monto", "Costo / gf", "Dif. ley (gf, prorrateada)");
        f = 2;
        foreach (var p in r.Ranking)
        {
            hr.Cell(f, 1).Value = p.Proveedor;
            hr.Cell(f, 2).Value = p.Compras;
            hr.Cell(f, 3).Value = p.GramosFinos;
            hr.Cell(f, 4).Value = p.MontoTotal;
            hr.Cell(f, 5).Value = p.CostoPromedioGf;
            hr.Cell(f, 6).Value = p.DiferenciaLeyGf;
            f++;
        }
        hr.Range(2, 3, Math.Max(2, f), 3).Style.NumberFormat.Format = Gramos;
        hr.Range(2, 4, Math.Max(2, f), 5).Style.NumberFormat.Format = Moneda;
        hr.Range(2, 6, Math.Max(2, f), 6).Style.NumberFormat.Format = Gramos;

        var hm = libro.Worksheets.Add("Utilidad por mes");
        Encabezado(hm, "Mes", "Utilidad");
        f = 2;
        foreach (var m in r.UtilidadPorMes)
        {
            hm.Cell(f, 1).Value = m.Fecha;
            hm.Cell(f, 1).Style.NumberFormat.Format = "mmm yyyy";
            hm.Cell(f, 2).Value = m.Valor;
            hm.Cell(f, 2).Style.NumberFormat.Format = Moneda;
            f++;
        }

        foreach (var hoja in libro.Worksheets) hoja.Columns().AdjustToContents();
        libro.Properties.Title = $"OroControl — reporte {ahora:dd/MM/yyyy HH:mm}";

        using var ms = new MemoryStream();
        libro.SaveAs(ms);
        return ms.ToArray();
    }

    private static void Encabezado(IXLWorksheet hoja, params string[] titulos)
    {
        for (var i = 0; i < titulos.Length; i++) hoja.Cell(1, i + 1).Value = titulos[i];
        var rango = hoja.Range(1, 1, 1, titulos.Length);
        rango.Style.Font.Bold = true;
        rango.Style.Fill.BackgroundColor = XLColor.FromHtml("#0E263F");
        rango.Style.Font.FontColor = XLColor.FromHtml("#F4C542");
        hoja.SheetView.FreezeRows(1);
    }
}
