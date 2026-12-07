/* ============================================================================
   Cambio 2026-11-26 · Venta.CotizacionOnzaUsd y Venta.DescuentoPorcentaje
   ----------------------------------------------------------------------------
   Guarda en cada venta la onza (USD) y el descuento % con que liquidó el
   comprador, para verlos después (solo lectura). Son referencia: el monto sigue
   siendo PesoEntregado × PrecioPorGramoFino. Nulos en ventas anteriores.
   Requiere antes 2026-11-26_Venta_IngresoPesoPorPrecio.sql.
   Se puede ejecutar más de una vez.
   Ejecutar con: sqlcmd -S <servidor> -E -C -I -d BD_RegistroCompraVenta_Gold -f 65001 -i este_archivo.sql
   ============================================================================ */
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF COL_LENGTH(N'dbo.Venta', N'CotizacionOnzaUsd') IS NULL
BEGIN
    BEGIN TRAN;
    ALTER TABLE dbo.Venta ADD CotizacionOnzaUsd DECIMAL(14,6) NULL, DescuentoPorcentaje DECIMAL(5,2) NULL;
    -- Dinámico: en el mismo lote las columnas aún no existen cuando se compila el CHECK.
    EXEC (N'ALTER TABLE dbo.Venta ADD
        CONSTRAINT CK_Venta_Cotizacion CHECK (CotizacionOnzaUsd IS NULL OR CotizacionOnzaUsd > 0),
        CONSTRAINT CK_Venta_Descuento  CHECK (DescuentoPorcentaje IS NULL OR (DescuentoPorcentaje >= 0 AND DescuentoPorcentaje < 100));');
    EXEC sys.sp_addextendedproperty @name = N'MS_Description',
        @value = N'Onza troy (USD) con la que liquidó el comprador. Referencia: el monto sale de PesoEntregado × PrecioPorGramoFino. NULL en ventas registradas sin ella.',
        @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Venta',
        @level2type = N'COLUMN', @level2name = N'CotizacionOnzaUsd';
    EXEC sys.sp_addextendedproperty @name = N'MS_Description',
        @value = N'Descuento % que aplicó el comprador sobre la ley (6 = 6 %): precio = onza / 31.1035 × ley × (1 − descuento) × dólar. NULL en ventas registradas sin él.',
        @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Venta',
        @level2type = N'COLUMN', @level2name = N'DescuentoPorcentaje';
    COMMIT;
    PRINT 'Columnas Venta.CotizacionOnzaUsd y Venta.DescuentoPorcentaje creadas.';
END
ELSE PRINT 'Venta.CotizacionOnzaUsd ya existe: nada que hacer.';
