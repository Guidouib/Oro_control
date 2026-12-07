/* =====================================================================================
   OroControl · Base de datos para SQL Server 2022
   -------------------------------------------------------------------------------------
   Traducción del modelo SQLite actual (EF Core, migración 20261115230946_Inicial) a
   SQL Server 2022, con tipos exactos, claves foráneas, catálogos, restricciones que
   hacen cumplir las reglas de negocio (R1–R10, C1–C8) y la descripción de cada tabla
   y cada campo como propiedad extendida MS_Description.

   Uso (sqlcmd):
       sqlcmd -S .\MI_INSTANCIA -E -i OroControl_SqlServer2022.sql
   o abrir en SSMS / Azure Data Studio y ejecutar (F5).

   Secciones:
       0. Base de datos
       1. Catálogos (enumeraciones de la aplicación)
       2. Tablas maestras        (Usuario, Proveedor, Comprador)
       3. Tablas de operación    (Lote, Compra, Venta, Gasto, CajaDia, CajaMovimiento, PaqueteImportado)
       4. Tablas de cotización   (CotizacionTick, CotizacionAgregada, CotizacionDiaria)
       5. Configuración          (Parametro)
       6. Datos iniciales        (catálogos y parámetros por defecto)
       7. Descripciones          (MS_Description de cada tabla y cada campo)
       8. Vista de diccionario   (vw_DiccionarioDatos)

   Incluye el cambio 2026-12-01 (usuarios, autor de cada registro y caja diaria).
   El script es para una base VACÍA: si ya existen las tablas, se detiene sin tocar nada.
   ===================================================================================== */

SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;   -- obligatorio para los índices filtrados (sqlcmd lo trae en OFF)
GO

/* =====================================================================================
   0. BASE DE DATOS
   ===================================================================================== */
IF DB_ID(N'BD_RegistroCompraVenta_Gold') IS NULL
BEGIN
    CREATE DATABASE BD_RegistroCompraVenta_Gold COLLATE Modern_Spanish_CI_AS;
    PRINT N'Base BD_RegistroCompraVenta_Gold creada.';
END
GO

-- SIMPLE: la app hace respaldos completos (BACKUP … COPY_ONLY); sin respaldos de log, FULL haría crecer el log sin límite.
ALTER DATABASE BD_RegistroCompraVenta_Gold SET RECOVERY SIMPLE;
ALTER DATABASE BD_RegistroCompraVenta_Gold SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
GO

USE BD_RegistroCompraVenta_Gold;
GO

IF OBJECT_ID(N'dbo.Lote', N'U') IS NOT NULL
BEGIN
    RAISERROR (N'La base BD_RegistroCompraVenta_Gold ya tiene tablas. El script es solo para una base vacía; no se modificó nada.', 16, 1);
    SET NOEXEC ON;
END
GO

/* =====================================================================================
   1. CATÁLOGOS
   Cada enumeración del código (OroControl.Entidades.Enums) tiene su tabla, para que la
   base se explique sola y las claves foráneas impidan valores inválidos.
   Los Id coinciden EXACTAMENTE con los valores del enum en C#: no cambiarlos.
   ===================================================================================== */

CREATE TABLE dbo.CatMoneda (
    Codigo      CHAR(3)       NOT NULL CONSTRAINT PK_CatMoneda PRIMARY KEY,
    Nombre      NVARCHAR(40)  NOT NULL,
    Simbolo     NVARCHAR(5)   NOT NULL,
    EsBase      BIT           NOT NULL CONSTRAINT DF_CatMoneda_EsBase DEFAULT (0)
);
-- Solo una moneda puede ser la base de la contabilidad.
CREATE UNIQUE INDEX UX_CatMoneda_UnaBase ON dbo.CatMoneda (EsBase) WHERE EsBase = 1;

CREATE TABLE dbo.CatEstadoLote (
    Id          TINYINT       NOT NULL CONSTRAINT PK_CatEstadoLote PRIMARY KEY,
    Nombre      NVARCHAR(30)  NOT NULL CONSTRAINT UQ_CatEstadoLote_Nombre UNIQUE,
    Descripcion NVARCHAR(200) NOT NULL
);

CREATE TABLE dbo.CatMetodoLey (
    Id          TINYINT       NOT NULL CONSTRAINT PK_CatMetodoLey PRIMARY KEY,
    Nombre      NVARCHAR(30)  NOT NULL CONSTRAINT UQ_CatMetodoLey_Nombre UNIQUE,
    Descripcion NVARCHAR(200) NOT NULL
);

CREATE TABLE dbo.CatCategoriaGasto (
    Id          TINYINT       NOT NULL CONSTRAINT PK_CatCategoriaGasto PRIMARY KEY,
    Nombre      NVARCHAR(30)  NOT NULL CONSTRAINT UQ_CatCategoriaGasto_Nombre UNIQUE,
    Descripcion NVARCHAR(200) NOT NULL
);

CREATE TABLE dbo.CatOrigenRegistro (
    Id          TINYINT       NOT NULL CONSTRAINT PK_CatOrigenRegistro PRIMARY KEY,
    Nombre      NVARCHAR(30)  NOT NULL CONSTRAINT UQ_CatOrigenRegistro_Nombre UNIQUE,
    Descripcion NVARCHAR(200) NOT NULL
);

CREATE TABLE dbo.CatTipoMovimientoCaja (
    Id          TINYINT       NOT NULL CONSTRAINT PK_CatTipoMovimientoCaja PRIMARY KEY,
    Nombre      NVARCHAR(30)  NOT NULL CONSTRAINT UQ_CatTipoMovimientoCaja_Nombre UNIQUE,
    Signo       SMALLINT      NOT NULL CONSTRAINT CK_CatTipoMovimientoCaja_Signo CHECK (Signo IN (-1, 1)),
    Descripcion NVARCHAR(200) NOT NULL
);

CREATE TABLE dbo.CatResolucion (
    Id          TINYINT       NOT NULL CONSTRAINT PK_CatResolucion PRIMARY KEY,
    Codigo      VARCHAR(5)    NOT NULL CONSTRAINT UQ_CatResolucion_Codigo UNIQUE,
    Minutos     INT           NULL,
    Descripcion NVARCHAR(200) NOT NULL
);

CREATE TABLE dbo.CatOrigenCotizacion (
    Id          TINYINT       NOT NULL CONSTRAINT PK_CatOrigenCotizacion PRIMARY KEY,
    Nombre      NVARCHAR(30)  NOT NULL CONSTRAINT UQ_CatOrigenCotizacion_Nombre UNIQUE,
    Descripcion NVARCHAR(200) NOT NULL
);

CREATE TABLE dbo.CatRolUsuario (
    Id          TINYINT       NOT NULL CONSTRAINT PK_CatRolUsuario PRIMARY KEY,
    Nombre      NVARCHAR(30)  NOT NULL CONSTRAINT UQ_CatRolUsuario_Nombre UNIQUE,
    Descripcion NVARCHAR(200) NULL
);

CREATE TABLE dbo.CatEstadoCajaDia (
    Id          TINYINT       NOT NULL CONSTRAINT PK_CatEstadoCajaDia PRIMARY KEY,
    Nombre      NVARCHAR(30)  NOT NULL CONSTRAINT UQ_CatEstadoCajaDia_Nombre UNIQUE,
    Descripcion NVARCHAR(200) NULL
);
GO

/* =====================================================================================
   2. TABLAS MAESTRAS
   ===================================================================================== */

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

CREATE TABLE dbo.Proveedor (
    Id            INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_Proveedor PRIMARY KEY,
    Nombre        NVARCHAR(150)  NOT NULL,
    Documento     NVARCHAR(20)   NULL,
    Telefono      NVARCHAR(30)   NULL,
    Zona          NVARCHAR(100)  NULL,
    CodigoReinfo  NVARCHAR(30)   NULL,
    Confiable     BIT            NOT NULL CONSTRAINT DF_Proveedor_Confiable DEFAULT (1),
    Observacion   NVARCHAR(500)  NULL,
    UsuarioId     INT            NULL CONSTRAINT FK_Proveedor_Usuario REFERENCES dbo.Usuario (Id),
    CONSTRAINT CK_Proveedor_Nombre CHECK (LEN(LTRIM(RTRIM(Nombre))) > 0)
);
CREATE INDEX IX_Proveedor_Documento ON dbo.Proveedor (Documento) WHERE Documento IS NOT NULL;
CREATE INDEX IX_Proveedor_Nombre    ON dbo.Proveedor (Nombre);

CREATE TABLE dbo.Comprador (
    Id            INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_Comprador PRIMARY KEY,
    Codigo        NVARCHAR(40)   NOT NULL CONSTRAINT UQ_Comprador_Codigo UNIQUE,
    Nombre        NVARCHAR(150)  NOT NULL,
    Observacion   NVARCHAR(500)  NULL,
    UsuarioId     INT            NULL CONSTRAINT FK_Comprador_Usuario REFERENCES dbo.Usuario (Id),
    CONSTRAINT CK_Comprador_Codigo CHECK (LEN(LTRIM(RTRIM(Codigo))) > 0)
);
GO

/* =====================================================================================
   3. TABLAS DE OPERACIÓN
   Montos: DECIMAL(19,4). Pesos y gramos: DECIMAL(12,4). Ley: DECIMAL(5,4).
   Tipo de cambio: DECIMAL(12,6). Onza: DECIMAL(14,6). Nunca FLOAT/REAL (§8).
   ===================================================================================== */

CREATE TABLE dbo.Lote (
    Id                INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_Lote PRIMARY KEY,
    Codigo            NVARCHAR(30)   NOT NULL CONSTRAINT UQ_Lote_Codigo UNIQUE,
    FechaApertura     DATETIME2(3)   NOT NULL,
    FechaCierre       DATETIME2(3)   NULL,
    FechaEnViaje      DATETIME2(3)   NULL,
    FechaLiquidacion  DATETIME2(3)   NULL,
    Estado            TINYINT        NOT NULL CONSTRAINT DF_Lote_Estado DEFAULT (1)
                                     CONSTRAINT FK_Lote_Estado REFERENCES dbo.CatEstadoLote (Id),
    SpotSalidaUsd     DECIMAL(14,6)  NULL,
    TipoCambioSalida  DECIMAL(12,6)  NULL,
    Observacion       NVARCHAR(500)  NULL,
    UsuarioId         INT            NULL CONSTRAINT FK_Lote_Usuario REFERENCES dbo.Usuario (Id),
    CONSTRAINT CK_Lote_FechaCierre      CHECK (FechaCierre      IS NULL OR FechaCierre      >= FechaApertura),
    CONSTRAINT CK_Lote_FechaEnViaje     CHECK (FechaEnViaje     IS NULL OR FechaEnViaje     >= FechaApertura),
    CONSTRAINT CK_Lote_FechaLiquidacion CHECK (FechaLiquidacion IS NULL OR FechaLiquidacion >= FechaApertura),
    CONSTRAINT CK_Lote_SpotSalida       CHECK (SpotSalidaUsd    IS NULL OR SpotSalidaUsd    > 0),
    CONSTRAINT CK_Lote_TipoCambioSalida CHECK (TipoCambioSalida IS NULL OR TipoCambioSalida > 0)
);
CREATE INDEX IX_Lote_Estado ON dbo.Lote (Estado);
-- R1: solo puede existir un lote en estado Abierto (1) a la vez.
CREATE UNIQUE INDEX UX_Lote_UnSoloAbierto ON dbo.Lote (Estado) WHERE Estado = 1;

CREATE TABLE dbo.Compra (
    Id                 INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_Compra PRIMARY KEY,
    LoteId             INT            NOT NULL CONSTRAINT FK_Compra_Lote      REFERENCES dbo.Lote (Id),
    ProveedorId        INT            NOT NULL CONSTRAINT FK_Compra_Proveedor REFERENCES dbo.Proveedor (Id),
    Fecha              DATETIME2(3)   NOT NULL,
    PesoBruto          DECIMAL(12,4)  NOT NULL,
    Ley                DECIMAL(5,4)   NOT NULL,
    MetodoLey          TINYINT        NOT NULL CONSTRAINT FK_Compra_MetodoLey REFERENCES dbo.CatMetodoLey (Id),
    PrecioPorGramo     DECIMAL(14,4)  NOT NULL,
    Moneda             CHAR(3)        NOT NULL CONSTRAINT DF_Compra_Moneda DEFAULT ('PEN')
                                      CONSTRAINT FK_Compra_Moneda REFERENCES dbo.CatMoneda (Codigo),
    TipoCambio         DECIMAL(12,6)  NOT NULL,
    CotizacionOnzaUsd  DECIMAL(14,6)  NULL,
    DescuentoPorcentaje DECIMAL(5,2)  NOT NULL CONSTRAINT DF_Compra_Descuento DEFAULT (0),
    MontoPagado        DECIMAL(19,4)  NOT NULL,
    MontoPagadoBase    DECIMAL(19,4)  NOT NULL,
    GramosFinos        DECIMAL(12,4)  NOT NULL,
    CostoPorGramoFino  DECIMAL(14,4)  NOT NULL,
    Anulada            BIT            NOT NULL CONSTRAINT DF_Compra_Anulada DEFAULT (0),
    FechaAnulacion     DATETIME2(3)   NULL,
    MotivoAnulacion    NVARCHAR(300)  NULL,
    FotoRuta           NVARCHAR(400)  NULL,
    Observacion        NVARCHAR(500)  NULL,
    UsuarioId          INT            NULL CONSTRAINT FK_Compra_Usuario REFERENCES dbo.Usuario (Id),
    UsuarioAnulacionId INT            NULL CONSTRAINT FK_Compra_UsuarioAnulacion REFERENCES dbo.Usuario (Id),
    CONSTRAINT CK_Compra_PesoBruto     CHECK (PesoBruto > 0),
    CONSTRAINT CK_Compra_Ley           CHECK (Ley > 0 AND Ley <= 1),                      -- R4
    CONSTRAINT CK_Compra_Precio        CHECK (PrecioPorGramo >= 0),
    CONSTRAINT CK_Compra_TipoCambio    CHECK (TipoCambio > 0),
    CONSTRAINT CK_Compra_Cotizacion    CHECK (CotizacionOnzaUsd IS NULL OR CotizacionOnzaUsd > 0), -- C2
    CONSTRAINT CK_Compra_Descuento     CHECK (DescuentoPorcentaje >= 0 AND DescuentoPorcentaje < 100),
    CONSTRAINT CK_Compra_Montos        CHECK (MontoPagado >= 0 AND MontoPagadoBase >= 0),
    CONSTRAINT CK_Compra_GramosFinos   CHECK (GramosFinos >= 0 AND GramosFinos <= PesoBruto),
    CONSTRAINT CK_Compra_Costo         CHECK (CostoPorGramoFino >= 0),
    -- R6: una compra anulada debe tener fecha y motivo; una vigente no.
    CONSTRAINT CK_Compra_Anulacion     CHECK (
        (Anulada = 0 AND FechaAnulacion IS NULL     AND MotivoAnulacion IS NULL) OR
        (Anulada = 1 AND FechaAnulacion IS NOT NULL AND MotivoAnulacion IS NOT NULL))
);
CREATE INDEX IX_Compra_Fecha       ON dbo.Compra (Fecha);
CREATE INDEX IX_Compra_LoteId      ON dbo.Compra (LoteId) INCLUDE (GramosFinos, MontoPagadoBase, Anulada);
CREATE INDEX IX_Compra_ProveedorId ON dbo.Compra (ProveedorId, Fecha);

CREATE TABLE dbo.Venta (
    Id                  INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_Venta PRIMARY KEY,
    LoteId              INT            NOT NULL CONSTRAINT FK_Venta_Lote      REFERENCES dbo.Lote (Id),
    CompradorId         INT            NOT NULL CONSTRAINT FK_Venta_Comprador REFERENCES dbo.Comprador (Id),
    Fecha               DATETIME2(3)   NOT NULL,
    PesoEntregado       DECIMAL(12,4)  NOT NULL,
    LeyReal             DECIMAL(5,4)   NOT NULL,
    GramosFinosReales   DECIMAL(12,4)  NOT NULL,
    PrecioPorGramoFino  DECIMAL(14,4)  NOT NULL,
    Moneda              CHAR(3)        NOT NULL CONSTRAINT DF_Venta_Moneda DEFAULT ('PEN')
                                       CONSTRAINT FK_Venta_Moneda REFERENCES dbo.CatMoneda (Codigo),
    TipoCambio          DECIMAL(12,6)  NOT NULL,
    CotizacionOnzaUsd   DECIMAL(14,6)  NULL,
    DescuentoPorcentaje DECIMAL(5,2)   NULL,
    IngresoBruto        DECIMAL(19,4)  NOT NULL,
    IngresoBrutoBase    DECIMAL(19,4)  NOT NULL,
    NumeroComprobante   NVARCHAR(40)   NULL,
    OrigenRegistro      TINYINT        NOT NULL CONSTRAINT FK_Venta_OrigenRegistro REFERENCES dbo.CatOrigenRegistro (Id),
    UsuarioId           INT            NULL CONSTRAINT FK_Venta_Usuario REFERENCES dbo.Usuario (Id),
    CONSTRAINT CK_Venta_Peso        CHECK (PesoEntregado > 0),
    CONSTRAINT CK_Venta_LeyReal     CHECK (LeyReal > 0 AND LeyReal <= 1),                 -- R4
    CONSTRAINT CK_Venta_GramosFinos CHECK (GramosFinosReales >= 0 AND GramosFinosReales <= PesoEntregado),
    CONSTRAINT CK_Venta_Precio      CHECK (PrecioPorGramoFino >= 0),
    CONSTRAINT CK_Venta_TipoCambio  CHECK (TipoCambio > 0),
    CONSTRAINT CK_Venta_Cotizacion  CHECK (CotizacionOnzaUsd IS NULL OR CotizacionOnzaUsd > 0),
    CONSTRAINT CK_Venta_Descuento   CHECK (DescuentoPorcentaje IS NULL OR (DescuentoPorcentaje >= 0 AND DescuentoPorcentaje < 100)),
    CONSTRAINT CK_Venta_Ingresos    CHECK (IngresoBruto >= 0 AND IngresoBrutoBase >= 0)
);
CREATE INDEX IX_Venta_LoteId      ON dbo.Venta (LoteId);
CREATE INDEX IX_Venta_CompradorId ON dbo.Venta (CompradorId);

CREATE TABLE dbo.Gasto (
    Id              INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_Gasto PRIMARY KEY,
    LoteId          INT            NOT NULL CONSTRAINT FK_Gasto_Lote REFERENCES dbo.Lote (Id),
    Fecha           DATETIME2(3)   NOT NULL,
    Categoria       TINYINT        NOT NULL CONSTRAINT FK_Gasto_Categoria REFERENCES dbo.CatCategoriaGasto (Id),
    Descripcion     NVARCHAR(300)  NULL,
    Monto           DECIMAL(19,4)  NOT NULL,
    Moneda          CHAR(3)        NOT NULL CONSTRAINT DF_Gasto_Moneda DEFAULT ('PEN')
                                   CONSTRAINT FK_Gasto_Moneda REFERENCES dbo.CatMoneda (Codigo),
    TipoCambio      DECIMAL(12,6)  NOT NULL,
    MontoBase       DECIMAL(19,4)  NOT NULL,
    OrigenRegistro  TINYINT        NOT NULL CONSTRAINT FK_Gasto_OrigenRegistro REFERENCES dbo.CatOrigenRegistro (Id),
    UsuarioId       INT            NULL CONSTRAINT FK_Gasto_Usuario REFERENCES dbo.Usuario (Id),
    CONSTRAINT CK_Gasto_Monto      CHECK (Monto >= 0 AND MontoBase >= 0),
    CONSTRAINT CK_Gasto_TipoCambio CHECK (TipoCambio > 0)
);
CREATE INDEX IX_Gasto_LoteId ON dbo.Gasto (LoteId) INCLUDE (MontoBase);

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

CREATE TABLE dbo.CajaMovimiento (
    Id            INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_CajaMovimiento PRIMARY KEY,
    Fecha         DATETIME2(3)   NOT NULL,
    Tipo          TINYINT        NOT NULL CONSTRAINT FK_CajaMovimiento_Tipo REFERENCES dbo.CatTipoMovimientoCaja (Id),
    ReferenciaId  INT            NULL,
    Monto         DECIMAL(19,4)  NOT NULL,
    Saldo         DECIMAL(19,4)  NOT NULL,
    Glosa         NVARCHAR(300)  NULL,
    CajaDiaId     INT            NULL CONSTRAINT FK_CajaMovimiento_CajaDia REFERENCES dbo.CajaDia (Id),
    UsuarioId     INT            NULL CONSTRAINT FK_CajaMovimiento_Usuario REFERENCES dbo.Usuario (Id),
    CONSTRAINT CK_CajaMovimiento_Monto CHECK (Monto <> 0)
);
CREATE INDEX IX_CajaMovimiento_Fecha      ON dbo.CajaMovimiento (Fecha);
CREATE INDEX IX_CajaMovimiento_Referencia ON dbo.CajaMovimiento (Tipo, ReferenciaId) WHERE ReferenciaId IS NOT NULL;

CREATE TABLE dbo.PaqueteImportado (
    Id                INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_PaqueteImportado PRIMARY KEY,
    Hash              VARCHAR(64)    NOT NULL CONSTRAINT UQ_PaqueteImportado_Hash UNIQUE,   -- R9
    Tipo              VARCHAR(10)    NOT NULL,
    CodigoLote        NVARCHAR(30)   NOT NULL,
    FechaImportacion  DATETIME2(3)   NOT NULL,
    UsuarioId         INT            NULL CONSTRAINT FK_PaqueteImportado_Usuario REFERENCES dbo.Usuario (Id),
    CONSTRAINT CK_PaqueteImportado_Tipo CHECK (Tipo IN ('LOTE_OUT', 'LIQ_IN'))
);
CREATE INDEX IX_PaqueteImportado_CodigoLote ON dbo.PaqueteImportado (CodigoLote);
CREATE INDEX IX_CajaMovimiento_CajaDiaId    ON dbo.CajaMovimiento (CajaDiaId) WHERE CajaDiaId IS NOT NULL;

-- Autor de cada registro (filtrados: las filas anteriores a los usuarios quedan fuera).
CREATE INDEX IX_Proveedor_UsuarioId        ON dbo.Proveedor        (UsuarioId) WHERE UsuarioId IS NOT NULL;
CREATE INDEX IX_Comprador_UsuarioId        ON dbo.Comprador        (UsuarioId) WHERE UsuarioId IS NOT NULL;
CREATE INDEX IX_Lote_UsuarioId             ON dbo.Lote             (UsuarioId) WHERE UsuarioId IS NOT NULL;
CREATE INDEX IX_Compra_UsuarioId           ON dbo.Compra           (UsuarioId) WHERE UsuarioId IS NOT NULL;
CREATE INDEX IX_Venta_UsuarioId            ON dbo.Venta            (UsuarioId) WHERE UsuarioId IS NOT NULL;
CREATE INDEX IX_Gasto_UsuarioId            ON dbo.Gasto            (UsuarioId) WHERE UsuarioId IS NOT NULL;
CREATE INDEX IX_CajaMovimiento_UsuarioId   ON dbo.CajaMovimiento   (UsuarioId) WHERE UsuarioId IS NOT NULL;
CREATE INDEX IX_PaqueteImportado_UsuarioId ON dbo.PaqueteImportado (UsuarioId) WHERE UsuarioId IS NOT NULL;
GO

/* =====================================================================================
   4. TABLAS DE COTIZACIÓN
   ===================================================================================== */

CREATE TABLE dbo.CotizacionTick (
    Id          INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_CotizacionTick PRIMARY KEY,
    FechaHora   DATETIME2(3)   NOT NULL,
    OnzaUsd     DECIMAL(14,6)  NOT NULL,
    Bid         DECIMAL(14,6)  NULL,
    Ask         DECIMAL(14,6)  NULL,
    TipoCambio  DECIMAL(12,6)  NULL,
    Fuente      NVARCHAR(60)   NOT NULL,
    Origen      TINYINT        NOT NULL CONSTRAINT FK_CotizacionTick_Origen REFERENCES dbo.CatOrigenCotizacion (Id),
    CONSTRAINT CK_CotizacionTick_Onza       CHECK (OnzaUsd > 0),
    CONSTRAINT CK_CotizacionTick_BidAsk     CHECK (Bid IS NULL OR Ask IS NULL OR Bid <= Ask),
    CONSTRAINT CK_CotizacionTick_TipoCambio CHECK (TipoCambio IS NULL OR TipoCambio > 0)
);
CREATE INDEX IX_Tick_Fecha ON dbo.CotizacionTick (FechaHora) INCLUDE (OnzaUsd, TipoCambio, Origen);

CREATE TABLE dbo.CotizacionAgregada (
    Id          INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_CotizacionAgregada PRIMARY KEY,
    Resolucion  TINYINT        NOT NULL CONSTRAINT FK_CotizacionAgregada_Resolucion REFERENCES dbo.CatResolucion (Id),
    FechaHora   DATETIME2(3)   NOT NULL,
    Apertura    DECIMAL(14,6)  NOT NULL,
    Maximo      DECIMAL(14,6)  NOT NULL,
    Minimo      DECIMAL(14,6)  NOT NULL,
    Cierre      DECIMAL(14,6)  NOT NULL,
    Muestras    INT            NOT NULL,
    CONSTRAINT CK_CotizacionAgregada_Vela CHECK (
        Minimo > 0 AND Maximo >= Minimo
        AND Apertura BETWEEN Minimo AND Maximo
        AND Cierre   BETWEEN Minimo AND Maximo),
    CONSTRAINT CK_CotizacionAgregada_Muestras CHECK (Muestras > 0)                     -- C6
);
CREATE UNIQUE INDEX IX_Agr_ResFecha ON dbo.CotizacionAgregada (Resolucion, FechaHora);

CREATE TABLE dbo.CotizacionDiaria (
    Fecha       DATE           NOT NULL CONSTRAINT PK_CotizacionDiaria PRIMARY KEY,
    OnzaUsd     DECIMAL(14,6)  NOT NULL,
    TipoCambio  DECIMAL(12,6)  NOT NULL,
    Origen      TINYINT        NOT NULL CONSTRAINT FK_CotizacionDiaria_Origen REFERENCES dbo.CatOrigenCotizacion (Id),
    CONSTRAINT CK_CotizacionDiaria_Onza       CHECK (OnzaUsd > 0),
    CONSTRAINT CK_CotizacionDiaria_TipoCambio CHECK (TipoCambio > 0)
);
GO

/* =====================================================================================
   5. CONFIGURACIÓN
   ===================================================================================== */

CREATE TABLE dbo.Parametro (
    Clave        NVARCHAR(100)   NOT NULL CONSTRAINT PK_Parametro PRIMARY KEY,
    Valor        NVARCHAR(1000)  NOT NULL CONSTRAINT DF_Parametro_Valor DEFAULT (N''),
    Descripcion  NVARCHAR(300)   NULL
);
GO

/* =====================================================================================
   6. DATOS INICIALES
   ===================================================================================== */

INSERT INTO dbo.CatMoneda (Codigo, Nombre, Simbolo, EsBase) VALUES
    ('PEN', N'Sol peruano',            N'S/',  1),
    ('USD', N'Dólar estadounidense',   N'US$', 0);

INSERT INTO dbo.CatEstadoLote (Id, Nombre, Descripcion) VALUES
    (1, N'Abierto',   N'Recibe compras. Solo puede haber uno a la vez (R1).'),
    (2, N'Cerrado',   N'Ya no recibe compras; listo para exportar el viaje (R3: requiere al menos una compra).'),
    (3, N'EnViaje',   N'Exportado por QR al celular; el oro está en camino al comprador.'),
    (4, N'Liquidado', N'Venta importada y resultados calculados (R7: requiere venta registrada).');

INSERT INTO dbo.CatMetodoLey (Id, Nombre, Descripcion) VALUES
    (1, N'Toque',     N'Piedra de toque y comparación con agujas de ley conocida.'),
    (2, N'Acido',     N'Prueba con ácidos de distinta concentración.'),
    (3, N'Densidad',  N'Cálculo por peso en aire y en agua (balanza hidrostática).'),
    (4, N'Ensaye',    N'Ensaye de laboratorio (copelación); el método más exacto.'),
    (5, N'Declarada', N'Ley declarada por el proveedor, sin verificación propia.');

INSERT INTO dbo.CatCategoriaGasto (Id, Nombre, Descripcion) VALUES
    (1, N'Pasaje',        N'Transporte del viaje de venta.'),
    (2, N'Viatico',       N'Alimentación y gastos menores del viaje.'),
    (3, N'Hospedaje',     N'Alojamiento durante el viaje.'),
    (4, N'Ensaye',        N'Pago por análisis de ley en laboratorio.'),
    (5, N'Fundicion',     N'Fundición o refinación del material.'),
    (6, N'Comision',      N'Comisiones a intermediarios.'),
    (7, N'Transferencia', N'Costos bancarios o de envío de dinero.'),
    (8, N'Seguridad',     N'Custodia, resguardo o traslado seguro.'),
    (9, N'Otro',          N'Cualquier gasto no clasificado.'),
    (10, N'Alimentacion', N'Tienda: almuerzos y refrigerios del día.'),
    (11, N'Limpieza',     N'Tienda: artículos de limpieza y aseo.'),
    (12, N'Utiles',       N'Tienda: útiles, insumos y materiales.'),
    (13, N'Servicios',    N'Tienda: luz, agua, internet, teléfono.'),
    (14, N'Alquiler',     N'Tienda: alquiler del local.'),
    (15, N'OtroTienda',   N'Tienda: cualquier otro gasto del local.');

INSERT INTO dbo.CatOrigenRegistro (Id, Nombre, Descripcion) VALUES
    (1, N'Escritorio', N'Registrado directamente en la aplicación de escritorio.'),
    (2, N'Qr',         N'Importado desde el celular mediante código QR (paquete LIQ_IN).'),
    (3, N'Manual',     N'Tipeado a mano en la PC a partir de la vista legible del celular.');

INSERT INTO dbo.CatTipoMovimientoCaja (Id, Nombre, Signo, Descripcion) VALUES
    (1, N'Aporte',          1, N'Ingreso de capital a la caja.'),
    (2, N'Retiro',         -1, N'Salida de dinero de la caja (retiro del dueño).'),
    (3, N'Compra',         -1, N'Pago a un proveedor por una compra de oro. ReferenciaId = Compra.Id.'),
    (4, N'Venta',           1, N'Cobro por una venta de oro. ReferenciaId = Venta.Id.'),
    (5, N'Gasto',          -1, N'Pago de un gasto del lote. ReferenciaId = Gasto.Id.'),
    (6, N'AnulacionCompra', 1, N'Reversa del pago de una compra anulada (R6 + R8). ReferenciaId = Compra.Id.'),
    (7, N'SobranteArqueo',  1, N'Al cerrar la caja del día se contó más de lo esperado. ReferenciaId = CajaDia.Id.'),
    (8, N'FaltanteArqueo', -1, N'Al cerrar la caja del día se contó menos de lo esperado. ReferenciaId = CajaDia.Id.');

INSERT INTO dbo.CatRolUsuario (Id, Nombre, Descripcion) VALUES
    (1, N'Administrador', N'Todo, además de gestionar usuarios y reabrir cajas cerradas.'),
    (2, N'Operador',      N'Registra compras, gastos, ventas y abre y cierra la caja del día.');

INSERT INTO dbo.CatEstadoCajaDia (Id, Nombre, Descripcion) VALUES
    (1, N'Abierta', N'Admite compras y gastos de tienda. Solo una a la vez (R11).'),
    (2, N'Cerrada', N'Arqueo hecho: efectivo contado y diferencia registrados.');

INSERT INTO dbo.CatResolucion (Id, Codigo, Minutos, Descripcion) VALUES
    (1, 'M1',   1,     N'Vela de 1 minuto.'),
    (2, 'M5',   5,     N'Vela de 5 minutos.'),
    (3, 'M15',  15,    N'Vela de 15 minutos.'),
    (4, 'H1',   60,    N'Vela de 1 hora.'),
    (5, 'H4',   240,   N'Vela de 4 horas.'),
    (6, 'D1',   1440,  N'Vela diaria.'),
    (7, 'S1',   10080, N'Vela semanal.'),
    (8, 'MES1', NULL,  N'Vela mensual (duración variable).');

INSERT INTO dbo.CatOrigenCotizacion (Id, Nombre, Descripcion) VALUES
    (1, N'Api',    N'Obtenida de una fuente web (gold-api.com u otra configurada).'),
    (2, N'Manual', N'Ingresada a mano por el usuario; nunca se presenta como dato de mercado (C5).'),
    (3, N'Cache',  N'Último dato guardado, mostrado cuando no hay conexión.');

-- Valores por defecto de ServicioConfiguracion.PorDefecto. Los números se guardan con
-- punto decimal (cultura invariante) y los porcentajes de margen como fracción (0.12 = 12 %).
INSERT INTO dbo.Parametro (Clave, Valor, Descripcion) VALUES
    (N'MargenObjetivo',            N'0.12',     N'Margen objetivo como fracción (0.12 = 12 %). Define el precio máximo a pagar por gramo bruto.'),
    (N'DescuentoPorcentaje',       N'8.5',      N'Descuento % sobre la ley en el precio por gramo: onza / 31.1035 × ley × (1 − descuento) × dólar.'),
    (N'TipoCambioPorDefecto',      N'3.75',     N'Soles por dólar a usar cuando no hay tipo de cambio de la web ni guardado.'),
    (N'IntervaloSondeoMinutos',    N'5',        N'Cada cuántos minutos se consulta la cotización (1 a 1440).'),
    (N'UmbralPesoPorcentaje',      N'1',        N'% de diferencia entre peso comprado y entregado a partir del cual se advierte.'),
    (N'AlertaCaidaSpotPorcentaje', N'2',        N'% de caída del spot desde el inicio del lote que dispara una alerta de exposición.'),
    (N'AlertaDiasLote',            N'10',       N'Días con un lote abierto a partir de los cuales se alerta.'),
    (N'AlertaEquilibrioPorcentaje',N'3',        N'% de distancia al punto de equilibrio que dispara una alerta.'),
    (N'ToleranciaSemaforoPuntos',  N'2',        N'Puntos de tolerancia del semáforo de compra (verde / ámbar / rojo).'),
    (N'CarpetaRespaldoNube',       N'',         N'Carpeta opcional (OneDrive, Drive…) donde copiar los respaldos. Vacío = sin copia.'),
    (N'NombreUsuario',             N'Admin',    N'Nombre que se muestra en la aplicación.'),
    (N'FuentePrincipalUrl',        N'https://api.gold-api.com/price/XAU', N'URL de la fuente principal del precio de la onza.'),
    (N'FuentePrincipalRuta',       N'price',    N'Ruta JSON del precio en la respuesta de la fuente principal.'),
    (N'FuenteRespaldoUrl',         N'https://api.metalcharts.org/v1/prices', N'URL de la fuente de respaldo.'),
    (N'FuenteRespaldoRuta',        N'data.gold.price', N'Ruta JSON del precio en la fuente de respaldo.'),
    (N'FuenteRespaldoClave',       N'',         N'API key de la fuente de respaldo (si la requiere).'),
    (N'FuenteRespaldoHabilitada',  N'0',        N'1 = usar la fuente de respaldo cuando falla la principal; 0 = no.'),
    (N'TipoCambioUrl',             N'https://open.er-api.com/v6/latest/USD', N'URL de la fuente del tipo de cambio USD → PEN.'),
    (N'TipoCambioRuta',            N'rates.PEN', N'Ruta JSON de los soles por dólar en la respuesta.');
GO

/* =====================================================================================
   7. DESCRIPCIONES (MS_Description)
   Visibles en SSMS (Propiedades → Propiedades extendidas), en herramientas de
   diagramas y en la vista vw_DiccionarioDatos.
   Columna = NULL → descripción de la tabla.
   ===================================================================================== */

DECLARE @d TABLE (Tabla SYSNAME, Columna SYSNAME NULL, Descripcion NVARCHAR(1000));

INSERT INTO @d (Tabla, Columna, Descripcion) VALUES
-- ── Catálogos ───────────────────────────────────────────────────────────────────────
(N'CatMoneda', NULL,          N'Monedas admitidas. La contabilidad (caja, lotes, liquidación) se lleva en la moneda base (PEN).'),
(N'CatMoneda', N'Codigo',     N'Código ISO 4217 de la moneda (PEN, USD). Clave primaria.'),
(N'CatMoneda', N'Nombre',     N'Nombre de la moneda.'),
(N'CatMoneda', N'Simbolo',    N'Símbolo que se muestra en pantalla (S/, US$).'),
(N'CatMoneda', N'EsBase',     N'1 = moneda base de la contabilidad. Solo una fila puede tener 1.'),

(N'CatEstadoLote', NULL,           N'Estados del ciclo de vida de un lote: Abierto → Cerrado → EnViaje → Liquidado. Id = enum EstadoLote.'),
(N'CatEstadoLote', N'Id',          N'Valor del enum EstadoLote en la aplicación. Clave primaria.'),
(N'CatEstadoLote', N'Nombre',      N'Nombre del estado.'),
(N'CatEstadoLote', N'Descripcion', N'Qué significa el estado y qué regla lo gobierna.'),

(N'CatMetodoLey', NULL,           N'Métodos con que se estima la ley (pureza) del oro al comprar. Id = enum MetodoLey.'),
(N'CatMetodoLey', N'Id',          N'Valor del enum MetodoLey en la aplicación. Clave primaria.'),
(N'CatMetodoLey', N'Nombre',      N'Nombre del método.'),
(N'CatMetodoLey', N'Descripcion', N'En qué consiste el método.'),

(N'CatCategoriaGasto', NULL,           N'Categorías de gasto: 1–9 del viaje de venta, 10–15 de la tienda (salen de la caja del día y se cargan al lote abierto). Id = enum CategoriaGasto.'),
(N'CatCategoriaGasto', N'Id',          N'Valor del enum CategoriaGasto en la aplicación. Clave primaria.'),
(N'CatCategoriaGasto', N'Nombre',      N'Nombre de la categoría.'),
(N'CatCategoriaGasto', N'Descripcion', N'Qué gastos agrupa.'),

(N'CatOrigenRegistro', NULL,           N'Desde dónde se registró una venta o un gasto. Id = enum OrigenRegistro.'),
(N'CatOrigenRegistro', N'Id',          N'Valor del enum OrigenRegistro en la aplicación. Clave primaria.'),
(N'CatOrigenRegistro', N'Nombre',      N'Nombre del origen.'),
(N'CatOrigenRegistro', N'Descripcion', N'Explicación del origen.'),

(N'CatTipoMovimientoCaja', NULL,           N'Tipos de movimiento de caja. Id = enum TipoMovimientoCaja.'),
(N'CatTipoMovimientoCaja', N'Id',          N'Valor del enum TipoMovimientoCaja en la aplicación. Clave primaria.'),
(N'CatTipoMovimientoCaja', N'Nombre',      N'Nombre del tipo de movimiento.'),
(N'CatTipoMovimientoCaja', N'Signo',       N'Sentido esperado del dinero: 1 = entra a caja, -1 = sale de caja.'),
(N'CatTipoMovimientoCaja', N'Descripcion', N'Qué operación lo genera y a qué tabla apunta CajaMovimiento.ReferenciaId.'),

(N'CatResolucion', NULL,           N'Resoluciones (temporalidades) de las velas del gráfico de cotización. Id = enum Resolucion.'),
(N'CatResolucion', N'Id',          N'Valor del enum Resolucion en la aplicación. Clave primaria.'),
(N'CatResolucion', N'Codigo',      N'Código corto de la resolución (M1, M5, M15, H1, H4, D1, S1, MES1).'),
(N'CatResolucion', N'Minutos',     N'Duración de la vela en minutos. NULL para la mensual (duración variable).'),
(N'CatResolucion', N'Descripcion', N'Descripción de la resolución.'),

(N'CatOrigenCotizacion', NULL,           N'De dónde proviene un precio del oro. Id = enum OrigenCotizacion.'),
(N'CatOrigenCotizacion', N'Id',          N'Valor del enum OrigenCotizacion en la aplicación. Clave primaria.'),
(N'CatOrigenCotizacion', N'Nombre',      N'Nombre del origen.'),
(N'CatOrigenCotizacion', N'Descripcion', N'Explicación del origen y cómo se presenta en pantalla.'),
(N'CatRolUsuario', NULL,           N'Roles de usuario. Id = enum RolUsuario.'),
(N'CatRolUsuario', N'Id',          N'Valor del enum RolUsuario en la aplicación. Clave primaria.'),
(N'CatRolUsuario', N'Nombre',      N'Nombre del rol.'),
(N'CatRolUsuario', N'Descripcion', N'Qué puede hacer el rol.'),

(N'CatEstadoCajaDia', NULL,           N'Estados de la caja del día. Id = enum EstadoCajaDia.'),
(N'CatEstadoCajaDia', N'Id',          N'Valor del enum EstadoCajaDia en la aplicación. Clave primaria.'),
(N'CatEstadoCajaDia', N'Nombre',      N'Nombre del estado.'),
(N'CatEstadoCajaDia', N'Descripcion', N'Qué significa el estado.'),

-- ── Usuario ─────────────────────────────────────────────────────────────────────────
(N'Usuario', NULL,             N'Personas que usan la aplicación. Cada registro de operación guarda quién lo hizo (UsuarioId).'),
(N'Usuario', N'Id',            N'Identificador interno autoincremental. Clave primaria.'),
(N'Usuario', N'NombreUsuario', N'Nombre con el que se inicia sesión: minúsculas, sin espacios. Único.'),
(N'Usuario', N'NombreCompleto',N'Nombre que se muestra en pantallas y reportes.'),
(N'Usuario', N'HashClave',     N'Contraseña cifrada con PBKDF2-SHA256 y sal: "PBKDF2-SHA256$iteraciones$sal$hash". Nunca la contraseña.'),
(N'Usuario', N'Rol',           N'Permisos. FK a CatRolUsuario (1 Administrador, 2 Operador).'),
(N'Usuario', N'Activo',        N'0 = no puede iniciar sesión. Los usuarios no se borran: sus registros los siguen referenciando.'),
(N'Usuario', N'FechaCreacion', N'Fecha y hora (local) de creación.'),
(N'Usuario', N'UltimoIngreso', N'Último inicio de sesión. NULL si nunca ingresó.'),

-- ── CajaDia ─────────────────────────────────────────────────────────────────────────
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
(N'CajaDia', N'UsuarioCierreId',N'Usuario que cerró la caja. FK a Usuario.'),

-- ── Proveedor ───────────────────────────────────────────────────────────────────────
(N'Proveedor', NULL,           N'Personas o mineros a quienes se les compra oro. Una fila por proveedor; su historial está en Compra.'),
(N'Proveedor', N'Id',          N'Identificador interno autoincremental. Clave primaria.'),
(N'Proveedor', N'Nombre',      N'Nombre o razón social del proveedor. Obligatorio.'),
(N'Proveedor', N'Documento',   N'DNI, RUC u otro documento de identidad. Opcional; indexado para búsqueda.'),
(N'Proveedor', N'Telefono',    N'Teléfono de contacto.'),
(N'Proveedor', N'Zona',        N'Zona o localidad de procedencia del oro.'),
(N'Proveedor', N'CodigoReinfo',N'Código de inscripción en el REINFO (Registro Integral de Formalización Minera).'),
(N'Proveedor', N'Confiable',   N'1 = proveedor confiable; 0 = se le marcó como no confiable (p. ej. por diferencias de ley).'),
(N'Proveedor', N'Observacion', N'Notas libres sobre el proveedor.'),
(N'Proveedor', N'UsuarioId', N'Usuario que registró la fila. FK a Usuario. NULL en datos anteriores a los usuarios (2026-12-01).'),

-- ── Comprador ───────────────────────────────────────────────────────────────────────
(N'Comprador', NULL,           N'Plantas, acopiadores o personas que compran el oro en el viaje de venta.'),
(N'Comprador', N'Id',          N'Identificador interno autoincremental. Clave primaria.'),
(N'Comprador', N'Codigo',      N'Código corto y único que viaja en el paquete QR de liquidación (campo "cp").'),
(N'Comprador', N'Nombre',      N'Nombre o razón social del comprador.'),
(N'Comprador', N'Observacion', N'Notas libres sobre el comprador.'),
(N'Comprador', N'UsuarioId', N'Usuario que registró la fila. FK a Usuario. NULL en datos anteriores a los usuarios (2026-12-01).'),

-- ── Lote ────────────────────────────────────────────────────────────────────────────
(N'Lote', NULL,                N'Agrupa las compras que se venden juntas en un viaje. Ciclo: Abierto → Cerrado → EnViaje → Liquidado. Solo un lote abierto a la vez (R1).'),
(N'Lote', N'Id',               N'Identificador interno autoincremental. Clave primaria.'),
(N'Lote', N'Codigo',           N'Código legible y único del lote (p. ej. LT-2026-001). Viaja en los paquetes QR.'),
(N'Lote', N'FechaApertura',    N'Fecha y hora (local) en que se abrió el lote.'),
(N'Lote', N'FechaCierre',      N'Fecha y hora en que se cerró el lote (dejó de recibir compras). NULL mientras está abierto.'),
(N'Lote', N'FechaEnViaje',     N'Fecha y hora en que se exportó al celular (paso a EnViaje).'),
(N'Lote', N'FechaLiquidacion', N'Fecha y hora en que se importó la liquidación (paso a Liquidado).'),
(N'Lote', N'Estado',           N'Estado actual del lote. FK a CatEstadoLote (1 Abierto, 2 Cerrado, 3 EnViaje, 4 Liquidado).'),
(N'Lote', N'SpotSalidaUsd',    N'Precio de la onza troy (USD) congelado al exportar el viaje. Viaja en el paquete como "sp".'),
(N'Lote', N'TipoCambioSalida', N'Tipo de cambio (soles por dólar) congelado al exportar el viaje. Viaja en el paquete como "tc".'),
(N'Lote', N'Observacion',      N'Notas libres sobre el lote.'),
(N'Lote', N'UsuarioId', N'Usuario que registró la fila. FK a Usuario. NULL en datos anteriores a los usuarios (2026-12-01).'),

-- ── Compra ──────────────────────────────────────────────────────────────────────────
(N'Compra', NULL,                 N'Cada compra de oro a un proveedor. Los valores se congelan al registrar (R5, C1) y no se editan: se anulan y se registran de nuevo (R6).'),
(N'Compra', N'Id',                N'Identificador interno autoincremental. Clave primaria.'),
(N'Compra', N'LoteId',            N'Lote al que pertenece la compra; siempre el lote abierto al registrar (R2). FK a Lote.'),
(N'Compra', N'ProveedorId',       N'Proveedor que vendió el oro. FK a Proveedor.'),
(N'Compra', N'Fecha',             N'Fecha y hora (local) de la compra.'),
(N'Compra', N'PesoBruto',         N'Peso del material en gramos, tal como se pesó (incluye impurezas).'),
(N'Compra', N'Ley',               N'Pureza como fracción: 0 < ley ≤ 1 (0.900 = 90 %, 21.6 K). Si se ingresó en quilates se convierte antes de guardar (R4).'),
(N'Compra', N'MetodoLey',         N'Cómo se estimó la ley. FK a CatMetodoLey.'),
(N'Compra', N'PrecioPorGramo',    N'Precio pactado por gramo bruto, en la moneda de la compra.'),
(N'Compra', N'Moneda',            N'Moneda en que se pagó (PEN o USD). FK a CatMoneda.'),
(N'Compra', N'TipoCambio',        N'Soles por dólar vigente al registrar; congelado (R5).'),
(N'Compra', N'CotizacionOnzaUsd', N'Precio de la onza troy (USD) usado en la compra: el vigente o el que escribió el usuario; congelado (C1). NULL si se compró sin cotización (C2).'),
(N'Compra', N'DescuentoPorcentaje', N'Descuento % de Configuración vigente al registrar (9 = 9 %); congelado (R5).'),
(N'Compra', N'MontoPagado',       N'Total pagado al proveedor, en la moneda de la compra (PesoBruto × PrecioPorGramo).'),
(N'Compra', N'MontoPagadoBase',   N'MontoPagado convertido a la moneda base (PEN) con el TipoCambio de la compra; congelado (R5).'),
(N'Compra', N'GramosFinos',       N'Oro puro contenido: PesoBruto × Ley, redondeado a 4 decimales; congelado (R5).'),
(N'Compra', N'CostoPorGramoFino', N'Lo que costó cada gramo de oro puro en moneda base: MontoPagadoBase / GramosFinos.'),
(N'Compra', N'Anulada',           N'1 = compra anulada (no cuenta en el lote ni en caja). Nunca se borra (R6).'),
(N'Compra', N'FechaAnulacion',    N'Fecha y hora de la anulación. Obligatoria si Anulada = 1, NULL si no.'),
(N'Compra', N'MotivoAnulacion',   N'Motivo de la anulación. Obligatorio si Anulada = 1, NULL si no.'),
(N'Compra', N'FotoRuta',          N'Ruta local de la foto del material o del comprobante.'),
(N'Compra', N'Observacion',       N'Notas libres sobre la compra.'),
(N'Compra', N'UsuarioId', N'Usuario que registró la fila. FK a Usuario. NULL en datos anteriores a los usuarios (2026-12-01).'),
(N'Compra', N'UsuarioAnulacionId', N'Usuario que anuló la compra. NULL si está vigente o se anuló antes de existir los usuarios.'),

-- ── Venta ───────────────────────────────────────────────────────────────────────────
(N'Venta', NULL,                   N'Venta del oro de un lote a un comprador, normalmente registrada en el celular durante el viaje e importada por QR. Un lote sin venta no se liquida (R7).'),
(N'Venta', N'Id',                  N'Identificador interno autoincremental. Clave primaria.'),
(N'Venta', N'LoteId',              N'Lote vendido. FK a Lote.'),
(N'Venta', N'CompradorId',         N'Comprador que recibió el oro. FK a Comprador.'),
(N'Venta', N'Fecha',               N'Fecha y hora (local) de la venta.'),
(N'Venta', N'PesoEntregado',       N'Peso en gramos entregado al comprador (puede diferir del comprado por merma).'),
(N'Venta', N'LeyReal',             N'Ley determinada por el comprador (ensaye), como fracción 0 < ley ≤ 1.'),
(N'Venta', N'GramosFinosReales',   N'Oro puro reconocido por el comprador: PesoEntregado × LeyReal.'),
(N'Venta', N'PrecioPorGramoFino',  N'Precio por gramo entregado (ley ya descontada por el comprador), en la moneda de la venta. El nombre de la columna es histórico.'),
(N'Venta', N'Moneda',              N'Moneda en que se cobró (PEN o USD). FK a CatMoneda.'),
(N'Venta', N'TipoCambio',          N'Soles por dólar al momento de la venta; congelado.'),
(N'Venta', N'CotizacionOnzaUsd',   N'Onza troy (USD) con la que liquidó el comprador. Referencia: el monto sale de PesoEntregado × PrecioPorGramoFino. NULL en ventas registradas sin ella.'),
(N'Venta', N'DescuentoPorcentaje', N'Descuento % que aplicó el comprador sobre la ley (6 = 6 %): precio = onza / 31.1035 × ley × (1 − descuento) × dólar. NULL en ventas registradas sin él.'),
(N'Venta', N'IngresoBruto',        N'Total cobrado en la moneda de la venta: PesoEntregado × PrecioPorGramoFino.'),
(N'Venta', N'IngresoBrutoBase',    N'IngresoBruto convertido a moneda base (PEN).'),
(N'Venta', N'NumeroComprobante',   N'Número de liquidación, factura o comprobante entregado por el comprador.'),
(N'Venta', N'OrigenRegistro',      N'Cómo llegó el dato al sistema. FK a CatOrigenRegistro (1 Escritorio, 2 QR, 3 Manual).'),
(N'Venta', N'UsuarioId', N'Usuario que registró la fila. FK a Usuario. NULL en datos anteriores a los usuarios (2026-12-01).'),

-- ── Gasto ───────────────────────────────────────────────────────────────────────────
(N'Gasto', NULL,                N'Gastos de un lote: del viaje (1–9: pasaje, ensaye, fundición…) y de la tienda (10–15: almuerzo, limpieza…). Todos se descuentan en la liquidación del lote.'),
(N'Gasto', N'Id',               N'Identificador interno autoincremental. Clave primaria.'),
(N'Gasto', N'LoteId',           N'Lote al que se imputa el gasto. FK a Lote.'),
(N'Gasto', N'Fecha',            N'Fecha y hora (local) del gasto.'),
(N'Gasto', N'Categoria',        N'Tipo de gasto. FK a CatCategoriaGasto.'),
(N'Gasto', N'Descripcion',      N'Detalle libre del gasto.'),
(N'Gasto', N'Monto',            N'Importe del gasto en la moneda indicada.'),
(N'Gasto', N'Moneda',           N'Moneda del gasto (PEN o USD). FK a CatMoneda.'),
(N'Gasto', N'TipoCambio',       N'Soles por dólar usado para convertir el gasto; congelado.'),
(N'Gasto', N'MontoBase',        N'Monto convertido a moneda base (PEN).'),
(N'Gasto', N'OrigenRegistro',   N'Cómo llegó el dato al sistema. FK a CatOrigenRegistro.'),
(N'Gasto', N'UsuarioId', N'Usuario que registró la fila. FK a Usuario. NULL en datos anteriores a los usuarios (2026-12-01).'),

-- ── CajaMovimiento ──────────────────────────────────────────────────────────────────
(N'CajaMovimiento', NULL,            N'Libro de caja en moneda base. Toda operación que mueve dinero genera su movimiento en la misma transacción (R8).'),
(N'CajaMovimiento', N'Id',           N'Identificador interno autoincremental. Clave primaria; define el orden del libro.'),
(N'CajaMovimiento', N'Fecha',        N'Fecha y hora (local) del movimiento.'),
(N'CajaMovimiento', N'Tipo',         N'Tipo de movimiento. FK a CatTipoMovimientoCaja.'),
(N'CajaMovimiento', N'ReferenciaId', N'Id de la operación origen; la tabla depende de Tipo (Compra, Venta o Gasto). En aportes y retiros de apertura y en el arqueo apunta a CajaDia. NULL en aportes y retiros manuales. Referencia polimórfica: sin FK.'),
(N'CajaMovimiento', N'Monto',        N'Importe con signo en moneda base (PEN): positivo entra a caja, negativo sale. Nunca 0.'),
(N'CajaMovimiento', N'Saldo',        N'Saldo de caja acumulado después de este movimiento. Puede quedar negativo (R10: se advierte, no se bloquea).'),
(N'CajaMovimiento', N'Glosa',        N'Texto descriptivo del movimiento.'),
(N'CajaMovimiento', N'CajaDiaId', N'Día de caja abierto cuando se registró el movimiento. FK a CajaDia. NULL si no había ninguno abierto (ventas o gastos de viaje fuera de horario) y en datos anteriores.'),
(N'CajaMovimiento', N'UsuarioId', N'Usuario que registró la fila. FK a Usuario. NULL en datos anteriores a los usuarios (2026-12-01).'),

-- ── PaqueteImportado ────────────────────────────────────────────────────────────────
(N'PaqueteImportado', NULL,                N'Registro de paquetes QR ya importados, para que importar dos veces el mismo no duplique nada (R9, idempotencia).'),
(N'PaqueteImportado', N'Id',               N'Identificador interno autoincremental. Clave primaria.'),
(N'PaqueteImportado', N'Hash',             N'Huella SHA-256 del contenido del paquete (16 caracteres hexadecimales). Única.'),
(N'PaqueteImportado', N'Tipo',             N'Tipo de paquete: LOTE_OUT (PC → celular) o LIQ_IN (celular → PC).'),
(N'PaqueteImportado', N'CodigoLote',       N'Código del lote al que corresponde el paquete.'),
(N'PaqueteImportado', N'FechaImportacion', N'Fecha y hora (local) en que se importó.'),
(N'PaqueteImportado', N'UsuarioId', N'Usuario que registró la fila. FK a Usuario. NULL en datos anteriores a los usuarios (2026-12-01).'),

-- ── CotizacionTick ──────────────────────────────────────────────────────────────────
(N'CotizacionTick', NULL,          N'Cada lectura del precio del oro (web o manual). Se guarda cada sondeo (por defecto 5 min) y se conserva 90 días; luego queda resumida en CotizacionAgregada.'),
(N'CotizacionTick', N'Id',         N'Identificador interno autoincremental. Clave primaria.'),
(N'CotizacionTick', N'FechaHora',  N'Momento de la lectura, en UTC.'),
(N'CotizacionTick', N'OnzaUsd',    N'Precio de la onza troy de oro en dólares.'),
(N'CotizacionTick', N'Bid',        N'Precio de compra del mercado (si la fuente lo informa).'),
(N'CotizacionTick', N'Ask',        N'Precio de venta del mercado (si la fuente lo informa).'),
(N'CotizacionTick', N'TipoCambio', N'Soles por dólar obtenido en la misma operación que la onza (C8).'),
(N'CotizacionTick', N'Fuente',     N'Nombre de la fuente (gold-api.com, MetalCharts, Manual…).'),
(N'CotizacionTick', N'Origen',     N'Origen del dato. FK a CatOrigenCotizacion (1 Api, 2 Manual, 3 Cache). Un manual nunca se presenta como dato de mercado (C5).'),

-- ── CotizacionAgregada ──────────────────────────────────────────────────────────────
(N'CotizacionAgregada', NULL,          N'Velas OHLC (apertura, máximo, mínimo, cierre) calculadas a partir de los ticks, por resolución. Sin ticks en un período no hay vela: no se interpola (C6).'),
(N'CotizacionAgregada', N'Id',         N'Identificador interno autoincremental. Clave primaria.'),
(N'CotizacionAgregada', N'Resolucion', N'Temporalidad de la vela. FK a CatResolucion. Única junto con FechaHora.'),
(N'CotizacionAgregada', N'FechaHora',  N'Inicio del período de la vela, en UTC.'),
(N'CotizacionAgregada', N'Apertura',   N'Primer precio de la onza (USD) del período.'),
(N'CotizacionAgregada', N'Maximo',     N'Precio más alto de la onza (USD) del período.'),
(N'CotizacionAgregada', N'Minimo',     N'Precio más bajo de la onza (USD) del período.'),
(N'CotizacionAgregada', N'Cierre',     N'Último precio de la onza (USD) del período.'),
(N'CotizacionAgregada', N'Muestras',   N'Cantidad de ticks que formaron la vela (> 0).'),

-- ── CotizacionDiaria ────────────────────────────────────────────────────────────────
(N'CotizacionDiaria', NULL,          N'Cierre del día para cálculos contables y "variación del día". Una fila por fecha; un dato manual no reemplaza a uno de la web.'),
(N'CotizacionDiaria', N'Fecha',      N'Día calendario (hora local). Clave primaria.'),
(N'CotizacionDiaria', N'OnzaUsd',    N'Precio de la onza troy (USD) al cierre del día.'),
(N'CotizacionDiaria', N'TipoCambio', N'Soles por dólar al cierre del día.'),
(N'CotizacionDiaria', N'Origen',     N'Origen del dato de cierre. FK a CatOrigenCotizacion.'),

-- ── Parametro ───────────────────────────────────────────────────────────────────────
(N'Parametro', NULL,           N'Configuración editable desde la pantalla Configuración, en formato clave-valor (margen, descuento, umbrales, fuentes de cotización…).'),
(N'Parametro', N'Clave',       N'Nombre del parámetro; coincide con la propiedad de ConfiguracionDto. Clave primaria.'),
(N'Parametro', N'Valor',       N'Valor como texto en cultura invariante (punto decimal; booleanos 1/0; vacío = sin valor).'),
(N'Parametro', N'Descripcion', N'Para qué sirve el parámetro y en qué unidad se expresa. Solo documentación: la aplicación no lo lee.');

DECLARE @tabla SYSNAME, @columna SYSNAME, @texto NVARCHAR(1000);
DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT Tabla, Columna, Descripcion FROM @d;
OPEN c;
FETCH NEXT FROM c INTO @tabla, @columna, @texto;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF @columna IS NULL
        EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = @texto,
             @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = @tabla;
    ELSE
        EXEC sys.sp_addextendedproperty @name = N'MS_Description', @value = @texto,
             @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = @tabla,
             @level2type = N'COLUMN', @level2name = @columna;
    FETCH NEXT FROM c INTO @tabla, @columna, @texto;
END
CLOSE c; DEALLOCATE c;
GO

/* =====================================================================================
   8. VISTA DE DICCIONARIO DE DATOS
   SELECT * FROM dbo.vw_DiccionarioDatos ORDER BY Tabla, Orden;
   ===================================================================================== */
CREATE VIEW dbo.vw_DiccionarioDatos
AS
SELECT
    t.name                                                    AS Tabla,
    CAST(dt.value AS NVARCHAR(1000))                          AS DescripcionTabla,
    c.column_id                                               AS Orden,
    c.name                                                    AS Campo,
    UPPER(ty.name) +
        CASE
            WHEN ty.name IN (N'decimal', N'numeric') THEN CONCAT(N'(', c.precision, N',', c.scale, N')')
            WHEN ty.name IN (N'nvarchar', N'nchar') THEN
                 CASE WHEN c.max_length = -1 THEN N'(MAX)' ELSE CONCAT(N'(', c.max_length / 2, N')') END
            WHEN ty.name IN (N'varchar', N'char') THEN
                 CASE WHEN c.max_length = -1 THEN N'(MAX)' ELSE CONCAT(N'(', c.max_length, N')') END
            WHEN ty.name = N'datetime2' THEN CONCAT(N'(', c.scale, N')')
            ELSE N''
        END                                                   AS Tipo,
    CASE WHEN c.is_nullable = 1 THEN N'Sí' ELSE N'No' END     AS AceptaNulos,
    CASE WHEN pk.column_id IS NOT NULL THEN N'PK' ELSE N'' END
      + CASE WHEN fk.parent_column_id IS NOT NULL
             THEN CASE WHEN pk.column_id IS NOT NULL THEN N', ' ELSE N'' END + N'FK → ' + OBJECT_NAME(fk.referenced_object_id)
             ELSE N'' END                                     AS Clave,
    CAST(dc.value AS NVARCHAR(1000))                          AS DescripcionCampo
FROM sys.tables t
JOIN sys.columns c                 ON c.object_id = t.object_id
JOIN sys.types ty                  ON ty.user_type_id = c.user_type_id
LEFT JOIN sys.extended_properties dt ON dt.major_id = t.object_id AND dt.minor_id = 0           AND dt.name = N'MS_Description'
LEFT JOIN sys.extended_properties dc ON dc.major_id = t.object_id AND dc.minor_id = c.column_id AND dc.name = N'MS_Description'
LEFT JOIN (SELECT ic.object_id, ic.column_id
           FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
           WHERE i.is_primary_key = 1) pk ON pk.object_id = t.object_id AND pk.column_id = c.column_id
LEFT JOIN sys.foreign_key_columns fk ON fk.parent_object_id = t.object_id AND fk.parent_column_id = c.column_id
WHERE t.is_ms_shipped = 0;
GO

EXEC sys.sp_addextendedproperty @name = N'MS_Description',
     @value = N'Diccionario de datos: cada tabla y campo con su tipo, nulabilidad, claves y descripción (MS_Description).',
     @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'VIEW', @level1name = N'vw_DiccionarioDatos';
GO

PRINT N'OroControl: esquema creado (10 catálogos + 14 tablas + vw_DiccionarioDatos).';
GO

SET NOEXEC OFF;
GO
