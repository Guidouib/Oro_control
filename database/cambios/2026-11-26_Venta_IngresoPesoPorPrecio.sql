/* ============================================================================
   Cambio 2026-11-26 · Venta: ingreso = PesoEntregado × PrecioPorGramoFino
   ----------------------------------------------------------------------------
   El comprador cotiza el precio por gramo ENTREGADO con la ley ya descontada.
   Antes el sistema calculaba PesoEntregado × LeyReal × Precio y aplicaba la ley
   dos veces. La columna PrecioPorGramoFino conserva su nombre (histórico); solo
   cambian su significado y las descripciones. No hay cambio de estructura.

   Solo actualiza descripciones (MS_Description). Los datos de cada base se
   corrigen aparte, si hace falta.
   Se puede ejecutar más de una vez.
   Ejecutar con: sqlcmd -S <servidor> -E -C -I -d BD_RegistroCompraVenta_Gold -f 65001 -i este_archivo.sql
   ============================================================================ */
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @desc TABLE (columna SYSNAME, texto NVARCHAR(500));
INSERT @desc VALUES
(N'PrecioPorGramoFino', N'Precio por gramo entregado (ley ya descontada por el comprador), en la moneda de la venta. El nombre de la columna es histórico.'),
(N'IngresoBruto',       N'Total cobrado en la moneda de la venta: PesoEntregado × PrecioPorGramoFino.');

DECLARE @col SYSNAME, @texto NVARCHAR(500);
DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT columna, texto FROM @desc;
OPEN c;
FETCH NEXT FROM c INTO @col, @texto;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF EXISTS (SELECT 1 FROM sys.extended_properties
               WHERE major_id = OBJECT_ID(N'dbo.Venta') AND name = N'MS_Description'
                 AND minor_id = COLUMNPROPERTY(OBJECT_ID(N'dbo.Venta'), @col, 'ColumnId'))
        EXEC sys.sp_updateextendedproperty @name = N'MS_Description', @value = @texto,
             @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Venta',
             @level2type = N'COLUMN', @level2name = @col;
    ELSE
        EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = @texto,
             @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Venta',
             @level2type = N'COLUMN', @level2name = @col;
    FETCH NEXT FROM c INTO @col, @texto;
END
CLOSE c; DEALLOCATE c;
PRINT 'Descripciones de Venta.PrecioPorGramoFino e IngresoBruto actualizadas.';
