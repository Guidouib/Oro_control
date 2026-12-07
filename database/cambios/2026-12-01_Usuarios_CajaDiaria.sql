/* ============================================================================
   Cambio 2026-12-01 · Usuarios, autor de cada registro y caja diaria
   ----------------------------------------------------------------------------
   1. Usuario (+ CatRolUsuario): inicio de sesión con contraseña cifrada (PBKDF2).
      El primer administrador se crea desde la aplicación al abrirla.
   2. UsuarioId en Proveedor, Comprador, Lote, Compra, Venta, Gasto,
      CajaMovimiento y PaqueteImportado: quién registró cada fila.
      Compra.UsuarioAnulacionId: quién la anuló. NULL en los datos anteriores.
   3. CajaDia (+ CatEstadoCajaDia): apertura y cierre (arqueo) diario.
      CajaMovimiento.CajaDiaId: a qué día de caja pertenece cada movimiento.
   4. Catálogos: gastos de tienda (10–15) y sobrante / faltante de arqueo (7, 8).
   Se puede ejecutar más de una vez. HACER UN RESPALDO ANTES.
   Ejecutar con: sqlcmd -S <servidor> -E -C -I -d BD_RegistroCompraVenta_Gold -f 65001 -i este_archivo.sql
   ============================================================================ */
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;   -- índices filtrados
SET ANSI_NULLS ON;

BEGIN TRAN;

/* ── Catálogos nuevos ─────────────────────────────────────────────────────── */
IF OBJECT_ID(N'dbo.CatRolUsuario', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CatRolUsuario (
        Id          TINYINT       NOT NULL CONSTRAINT PK_CatRolUsuario PRIMARY KEY,
        Nombre      NVARCHAR(30)  NOT NULL CONSTRAINT UQ_CatRolUsuario_Nombre UNIQUE,
        Descripcion NVARCHAR(200) NULL
    );
    INSERT INTO dbo.CatRolUsuario (Id, Nombre, Descripcion) VALUES
        (1, N'Administrador', N'Todo, además de gestionar usuarios y reabrir cajas cerradas.'),
        (2, N'Operador',      N'Registra compras, gastos, ventas y abre y cierra la caja del día.');
    PRINT 'CatRolUsuario creado.';
END

IF OBJECT_ID(N'dbo.CatEstadoCajaDia', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CatEstadoCajaDia (
        Id          TINYINT       NOT NULL CONSTRAINT PK_CatEstadoCajaDia PRIMARY KEY,
        Nombre      NVARCHAR(30)  NOT NULL CONSTRAINT UQ_CatEstadoCajaDia_Nombre UNIQUE,
        Descripcion NVARCHAR(200) NULL
    );
    INSERT INTO dbo.CatEstadoCajaDia (Id, Nombre, Descripcion) VALUES
        (1, N'Abierta', N'Admite compras y gastos de tienda. Solo una a la vez (R11).'),
        (2, N'Cerrada', N'Arqueo hecho: efectivo contado y diferencia registrados.');
    PRINT 'CatEstadoCajaDia creado.';
END

IF NOT EXISTS (SELECT 1 FROM dbo.CatCategoriaGasto WHERE Id = 10)
    INSERT INTO dbo.CatCategoriaGasto (Id, Nombre, Descripcion) VALUES
        (10, N'Alimentacion', N'Tienda: almuerzos y refrigerios del día.'),
        (11, N'Limpieza',     N'Tienda: artículos de limpieza y aseo.'),
        (12, N'Utiles',       N'Tienda: útiles, insumos y materiales.'),
        (13, N'Servicios',    N'Tienda: luz, agua, internet, teléfono.'),
        (14, N'Alquiler',     N'Tienda: alquiler del local.'),
        (15, N'OtroTienda',   N'Tienda: cualquier otro gasto del local.');

IF NOT EXISTS (SELECT 1 FROM dbo.CatTipoMovimientoCaja WHERE Id = 7)
    INSERT INTO dbo.CatTipoMovimientoCaja (Id, Nombre, Signo, Descripcion) VALUES
        (7, N'SobranteArqueo',  1, N'Al cerrar la caja del día se contó más de lo esperado. ReferenciaId = CajaDia.Id.'),
        (8, N'FaltanteArqueo', -1, N'Al cerrar la caja del día se contó menos de lo esperado. ReferenciaId = CajaDia.Id.');

/* ── Usuario ──────────────────────────────────────────────────────────────── */
IF OBJECT_ID(N'dbo.Usuario', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Usuario (
        Id              INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_Usuario PRIMARY KEY,
        NombreUsuario   NVARCHAR(50)   NOT NULL CONSTRAINT UQ_Usuario_NombreUsuario UNIQUE,
        NombreCompleto  NVARCHAR(150)  NOT NULL,
        HashClave       VARCHAR(200)   NOT NULL,
        Rol             TINYINT        NOT NULL CONSTRAINT FK_Usuario_Rol REFERENCES dbo.CatRolUsuario (Id),
        Activo          BIT            NOT NULL CONSTRAINT DF_Usuario_Activo DEFAULT (1),
        FechaCreacion   DATETIME2(3)   NOT NULL,
        UltimoIngreso   DATETIME2(3)   NULL,
        CONSTRAINT CK_Usuario_NombreUsuario CHECK (LEN(LTRIM(RTRIM(NombreUsuario))) > 0 AND NombreUsuario NOT LIKE N'% %'),
        CONSTRAINT CK_Usuario_HashClave     CHECK (HashClave LIKE 'PBKDF2-SHA256$%')
    );
    PRINT 'Tabla Usuario creada.';
END

/* ── CajaDia ──────────────────────────────────────────────────────────────── */
IF OBJECT_ID(N'dbo.CajaDia', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CajaDia (
        Id               INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_CajaDia PRIMARY KEY,
        Fecha            DATE           NOT NULL CONSTRAINT UQ_CajaDia_Fecha UNIQUE,
        Estado           TINYINT        NOT NULL CONSTRAINT DF_CajaDia_Estado DEFAULT (1)
                                        CONSTRAINT FK_CajaDia_Estado REFERENCES dbo.CatEstadoCajaDia (Id),
        FechaApertura    DATETIME2(3)   NOT NULL,
        SaldoAnterior    DECIMAL(19,4)  NOT NULL,
        MontoApertura    DECIMAL(19,4)  NOT NULL,
        FechaCierre      DATETIME2(3)   NULL,
        SaldoEsperado    DECIMAL(19,4)  NULL,
        MontoContado     DECIMAL(19,4)  NULL,
        Diferencia       DECIMAL(19,4)  NULL,
        Observacion      NVARCHAR(500)  NULL,
        UsuarioId        INT            NULL CONSTRAINT FK_CajaDia_Usuario       REFERENCES dbo.Usuario (Id),
        UsuarioCierreId  INT            NULL CONSTRAINT FK_CajaDia_UsuarioCierre REFERENCES dbo.Usuario (Id),
        CONSTRAINT CK_CajaDia_Apertura CHECK (MontoApertura >= 0),
        CONSTRAINT CK_CajaDia_Contado  CHECK (MontoContado IS NULL OR MontoContado >= 0),
        CONSTRAINT CK_CajaDia_Cierre   CHECK (FechaCierre IS NULL OR FechaCierre >= FechaApertura),
        -- Cerrada ⇔ tiene fecha de cierre, esperado, contado y diferencia.
        CONSTRAINT CK_CajaDia_Estado   CHECK (
            (Estado = 1 AND FechaCierre IS NULL     AND SaldoEsperado IS NULL     AND MontoContado IS NULL     AND Diferencia IS NULL) OR
            (Estado = 2 AND FechaCierre IS NOT NULL AND SaldoEsperado IS NOT NULL AND MontoContado IS NOT NULL AND Diferencia IS NOT NULL))
    );
    -- R11: una sola caja abierta a la vez.
    CREATE UNIQUE INDEX UX_CajaDia_UnaAbierta ON dbo.CajaDia (Estado) WHERE Estado = 1;
    PRINT 'Tabla CajaDia creada.';
END

/* ── Autor en las tablas de operación ─────────────────────────────────────── */
DECLARE @t SYSNAME, @sql NVARCHAR(MAX);
DECLARE tablas CURSOR LOCAL FAST_FORWARD FOR
    SELECT v FROM (VALUES (N'Proveedor'), (N'Comprador'), (N'Lote'), (N'Compra'), (N'Venta'),
                          (N'Gasto'), (N'CajaMovimiento'), (N'PaqueteImportado')) x(v);
OPEN tablas;
FETCH NEXT FROM tablas INTO @t;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF COL_LENGTH(N'dbo.' + @t, N'UsuarioId') IS NULL
    BEGIN
        SET @sql = N'ALTER TABLE dbo.' + QUOTENAME(@t) + N' ADD UsuarioId INT NULL CONSTRAINT FK_' + @t
                 + N'_Usuario REFERENCES dbo.Usuario (Id);';
        EXEC (@sql);
        -- Lote aparte: el índice no compila en el mismo lote que crea la columna.
        SET @sql = N'CREATE INDEX IX_' + @t + N'_UsuarioId ON dbo.' + QUOTENAME(@t) + N' (UsuarioId) WHERE UsuarioId IS NOT NULL;';
        EXEC (@sql);
        EXEC sys.sp_addextendedproperty @name = N'MS_Description',
            @value = N'Usuario que registró la fila. FK a Usuario. NULL en datos anteriores a los usuarios (2026-12-01).',
            @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = @t,
            @level2type = N'COLUMN', @level2name = N'UsuarioId';
        PRINT @t + '.UsuarioId creada.';
    END
    FETCH NEXT FROM tablas INTO @t;
END
CLOSE tablas; DEALLOCATE tablas;

IF COL_LENGTH(N'dbo.Compra', N'UsuarioAnulacionId') IS NULL
BEGIN
    ALTER TABLE dbo.Compra ADD UsuarioAnulacionId INT NULL CONSTRAINT FK_Compra_UsuarioAnulacion REFERENCES dbo.Usuario (Id);
    EXEC sys.sp_addextendedproperty @name = N'MS_Description',
        @value = N'Usuario que anuló la compra. NULL si está vigente o se anuló antes de existir los usuarios.',
        @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Compra',
        @level2type = N'COLUMN', @level2name = N'UsuarioAnulacionId';
    PRINT 'Compra.UsuarioAnulacionId creada.';
END

IF COL_LENGTH(N'dbo.CajaMovimiento', N'CajaDiaId') IS NULL
BEGIN
    ALTER TABLE dbo.CajaMovimiento ADD CajaDiaId INT NULL CONSTRAINT FK_CajaMovimiento_CajaDia REFERENCES dbo.CajaDia (Id);
    EXEC (N'CREATE INDEX IX_CajaMovimiento_CajaDiaId ON dbo.CajaMovimiento (CajaDiaId) WHERE CajaDiaId IS NOT NULL;');
    EXEC sys.sp_addextendedproperty @name = N'MS_Description',
        @value = N'Día de caja abierto cuando se registró el movimiento. FK a CajaDia. NULL si no había ninguno abierto (ventas o gastos de viaje fuera de horario) y en datos anteriores.',
        @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'CajaMovimiento',
        @level2type = N'COLUMN', @level2name = N'CajaDiaId';
    PRINT 'CajaMovimiento.CajaDiaId creada.';
END

/* ── Descripciones de las tablas nuevas ───────────────────────────────────── */
DECLARE @d TABLE (Tabla SYSNAME, Columna SYSNAME NULL, Descripcion NVARCHAR(1000));
INSERT INTO @d (Tabla, Columna, Descripcion) VALUES
(N'CatRolUsuario', NULL,           N'Roles de usuario. Id = enum RolUsuario.'),
(N'CatRolUsuario', N'Id',          N'Valor del enum RolUsuario en la aplicación. Clave primaria.'),
(N'CatRolUsuario', N'Nombre',      N'Nombre del rol.'),
(N'CatRolUsuario', N'Descripcion', N'Qué puede hacer el rol.'),
(N'CatEstadoCajaDia', NULL,           N'Estados de la caja del día. Id = enum EstadoCajaDia.'),
(N'CatEstadoCajaDia', N'Id',          N'Valor del enum EstadoCajaDia en la aplicación. Clave primaria.'),
(N'CatEstadoCajaDia', N'Nombre',      N'Nombre del estado.'),
(N'CatEstadoCajaDia', N'Descripcion', N'Qué significa el estado.'),
(N'Usuario', NULL,             N'Personas que usan la aplicación. Cada registro de operación guarda quién lo hizo (UsuarioId).'),
(N'Usuario', N'Id',            N'Identificador interno autoincremental. Clave primaria.'),
(N'Usuario', N'NombreUsuario', N'Nombre con el que se inicia sesión: minúsculas, sin espacios. Único.'),
(N'Usuario', N'NombreCompleto',N'Nombre que se muestra en pantallas y reportes.'),
(N'Usuario', N'HashClave',     N'Contraseña cifrada con PBKDF2-SHA256 y sal: "PBKDF2-SHA256$iteraciones$sal$hash". Nunca la contraseña.'),
(N'Usuario', N'Rol',           N'Permisos. FK a CatRolUsuario (1 Administrador, 2 Operador).'),
(N'Usuario', N'Activo',        N'0 = no puede iniciar sesión. Los usuarios no se borran: sus registros los siguen referenciando.'),
(N'Usuario', N'FechaCreacion', N'Fecha y hora (local) de creación.'),
(N'Usuario', N'UltimoIngreso', N'Último inicio de sesión. NULL si nunca ingresó.'),
(N'CajaDia', NULL,              N'Un día de caja: apertura en la mañana con el efectivo contado y cierre en la noche con el arqueo. Las compras y los gastos de tienda exigen una caja abierta (R11).'),
(N'CajaDia', N'Id',             N'Identificador interno autoincremental. Clave primaria.'),
(N'CajaDia', N'Fecha',          N'Día calendario de la caja. Único: una caja por día.'),
(N'CajaDia', N'Estado',         N'FK a CatEstadoCajaDia (1 Abierta, 2 Cerrada). Solo una abierta a la vez.'),
(N'CajaDia', N'FechaApertura',  N'Fecha y hora (local) de apertura.'),
(N'CajaDia', N'SaldoAnterior',  N'Saldo del libro de caja justo antes de abrir.'),
(N'CajaDia', N'MontoApertura',  N'Efectivo contado al abrir. La diferencia con SaldoAnterior se registró como aporte o retiro (ReferenciaId = esta caja).'),
(N'CajaDia', N'FechaCierre',    N'Fecha y hora (local) de cierre. NULL si está abierta.'),
(N'CajaDia', N'SaldoEsperado',  N'Saldo del libro al cerrar, antes del ajuste: apertura − compras − gastos + ventas ± aportes y retiros.'),
(N'CajaDia', N'MontoContado',   N'Efectivo contado al cerrar.'),
(N'CajaDia', N'Diferencia',     N'MontoContado − SaldoEsperado: positivo = sobrante, negativo = faltante. Se registró como movimiento de arqueo.'),
(N'CajaDia', N'Observacion',    N'Notas de apertura, cierre (obligatoria si hay diferencia) y reaperturas.'),
(N'CajaDia', N'UsuarioId',      N'Usuario que abrió la caja. FK a Usuario.'),
(N'CajaDia', N'UsuarioCierreId',N'Usuario que cerró la caja. FK a Usuario.');

DECLARE @tabla SYSNAME, @columna SYSNAME, @texto NVARCHAR(1000);
DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT Tabla, Columna, Descripcion FROM @d;
OPEN c;
FETCH NEXT FROM c INTO @tabla, @columna, @texto;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.extended_properties
                   WHERE major_id = OBJECT_ID(N'dbo.' + @tabla) AND name = N'MS_Description'
                     AND minor_id = ISNULL(COLUMNPROPERTY(OBJECT_ID(N'dbo.' + @tabla), @columna, 'ColumnId'), 0))
    BEGIN
        IF @columna IS NULL
            EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = @texto,
                 @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = @tabla;
        ELSE
            EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = @texto,
                 @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = @tabla,
                 @level2type = N'COLUMN', @level2name = @columna;
    END
    FETCH NEXT FROM c INTO @tabla, @columna, @texto;
END
CLOSE c; DEALLOCATE c;

-- Descripciones existentes que cambian de sentido.
EXEC sys.sp_updateextendedproperty @name = N'MS_Description',
    @value = N'Gastos de un lote: del viaje (1–9: pasaje, ensaye, fundición…) y de la tienda (10–15: almuerzo, limpieza…). Todos se descuentan en la liquidación del lote.',
    @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'Gasto';
EXEC sys.sp_updateextendedproperty @name = N'MS_Description',
    @value = N'Categorías de gasto: 1–9 del viaje de venta, 10–15 de la tienda (salen de la caja del día y se cargan al lote abierto). Id = enum CategoriaGasto.',
    @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'CatCategoriaGasto';
EXEC sys.sp_updateextendedproperty @name = N'MS_Description',
    @value = N'Id de la operación origen; la tabla depende de Tipo (Compra, Venta o Gasto). En aportes y retiros de apertura y en el arqueo apunta a CajaDia. NULL en aportes y retiros manuales. Referencia polimórfica: sin FK.',
    @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'CajaMovimiento',
    @level2type = N'COLUMN', @level2name = N'ReferenciaId';

COMMIT;
PRINT 'Cambio 2026-12-01 aplicado.';
