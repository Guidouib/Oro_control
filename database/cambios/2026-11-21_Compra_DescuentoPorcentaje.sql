/* ============================================================================
   Cambio 2026-11-21 · Compra.DescuentoPorcentaje
   ----------------------------------------------------------------------------
   Guarda en cada compra el descuento % de Configuración vigente al registrarla
   (congelado, R5). Para bases creadas con una versión anterior de
   OroControl_SqlServer2022.sql; una base nueva ya trae la columna.
   Se puede ejecutar más de una vez.
   Ejecutar con: sqlcmd -S <servidor> -E -C -I -d BD_RegistroCompraVenta_Gold -f 65001 -i este_archivo.sql
   ============================================================================ */
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF COL_LENGTH(N'dbo.Compra', N'DescuentoPorcentaje') IS NULL
BEGIN
    BEGIN TRAN;
    ALTER TABLE dbo.Compra ADD DescuentoPorcentaje DECIMAL(5,2) NOT NULL
        CONSTRAINT DF_Compra_Descuento DEFAULT (0);
    -- Dinámico: en el mismo lote la columna aún no existe cuando se compila el CHECK.
    EXEC (N'ALTER TABLE dbo.Compra ADD CONSTRAINT CK_Compra_Descuento CHECK (DescuentoPorcentaje >= 0 AND DescuentoPorcentaje < 100);');
    EXEC sys.sp_addextendedproperty @name = N'MS_Description',
        @value = N'Descuento % de Configuración vigente al registrar (9 = 9 %); congelado (R5).',
        @level0type = N'SCHEMA', @level0name = N'dbo',
        @level1type = N'TABLE',  @level1name = N'Compra',
        @level2type = N'COLUMN', @level2name = N'DescuentoPorcentaje';
    COMMIT;
    PRINT 'Columna Compra.DescuentoPorcentaje creada.';
END
ELSE PRINT 'Compra.DescuentoPorcentaje ya existe: nada que hacer.';
