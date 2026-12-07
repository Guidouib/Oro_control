# OroControl · Base de datos SQL Server 2022

Esquema de la base de datos de OroControl para **SQL Server 2022**. Proviene del modelo que hoy usa la app en SQLite (EF Core, migración `20261115230946_Inicial`) y le agrega lo que SQLite no puede hacer: tipos decimales exactos, catálogos con claves foráneas, restricciones que aplican las reglas de negocio dentro de la propia base y la descripción de **cada tabla y cada campo** guardada en la base.

| Archivo | Qué es |
|---|---|
| [`OroControl_SqlServer2022.sql`](OroControl_SqlServer2022.sql) | Script completo: crea la base, 20 tablas, índices, restricciones, datos iniciales, descripciones y la vista `vw_DiccionarioDatos` |
| `README.md` | Este documento: instalación, análisis del modelo y diccionario de datos |

> **Estado:** la aplicación de escritorio **ya trabaja sobre esta base** (`GUIDO\GUIDO` → `BD_RegistroCompraVenta_Gold`). Ver [§7. Conexión de la aplicación](#7-conexión-de-la-aplicación).

---

## 1. Instalación

**Instalada en:** servidor `GUIDO\GUIDO` (SQL Server 2025 Express, versión 17.0, compatible), base `BD_RegistroCompraVenta_Gold`, autenticación de Windows.

```text
Server=GUIDO\GUIDO;Database=BD_RegistroCompraVenta_Gold;Trusted_Connection=True;TrustServerCertificate=True
```


**Requisitos:** SQL Server 2022 (cualquier edición, incluida Express) y `sqlcmd` o SSMS.

```powershell
# Servidor GUIDO\GUIDO, base BD_RegistroCompraVenta_Gold, autenticación de Windows
sqlcmd -S GUIDO\GUIDO -E -C -b -i OroControl_SqlServer2022.sql
```

En **SSMS** o **Azure Data Studio**: abre el archivo y ejecútalo (F5).

- **Para qué sirve:** el script crea una base **nueva**. Si `BD_RegistroCompraVenta_Gold` ya tiene tablas, se detiene con un mensaje y no toca nada.
- **Codificación:** el archivo está en UTF-8 con BOM. Así `sqlcmd` y SSMS guardan bien las tildes sin opciones extra. Si lo editas, guárdalo otra vez como *UTF-8 con BOM*. Si no, las descripciones quedarán con caracteres como `Ã³`.
- **Opciones que configura:** intercalación `Modern_Spanish_CI_AS` (sin distinguir mayúsculas), modelo de recuperación `SIMPLE` y `READ_COMMITTED_SNAPSHOT ON`. Con esta última opción, las lecturas de reportes no bloquean a las compras que se están registrando.
- **Para verificar**, después de ejecutarlo:

  ```sql
  USE BD_RegistroCompraVenta_Gold;
  SELECT * FROM dbo.vw_DiccionarioDatos ORDER BY Tabla, Orden;   -- 128 campos, todos con descripción
  ```

**Cómo se probó:** el script se ejecutó en una instancia LocalDB temporal. La instancia y sus archivos se borraron al terminar.
- Se crearon 20 tablas y 128 campos, y ninguno quedó sin descripción.
- Se insertaron datos válidos y se aceptaron.
- Se intentaron 6 casos inválidos y la base rechazó los 6 (ver §4.4).
- Al ejecutarlo de nuevo sobre la base ya creada, se detuvo sin modificar nada.

### Cambios sobre una base existente

Una base creada con una versión anterior del script se actualiza con los scripts de `cambios/`, **en orden** y con un respaldo antes de cada uno. Todos se pueden ejecutar más de una vez.

```powershell
sqlcmd -S GUIDO\GUIDO -E -C -I -d BD_RegistroCompraVenta_Gold -f 65001 -i cambios\<archivo>.sql
```

| Fecha | Script | Qué agrega |
|---|---|---|
| 2026-11-21 | `2026-11-21_Compra_DescuentoPorcentaje.sql` | `Compra.DescuentoPorcentaje` |
| 2026-11-26 | `2026-11-26_Venta_IngresoPesoPorPrecio.sql` | Solo descripciones: venta = peso entregado × precio |
| 2026-11-26 | `2026-11-26_Venta_OnzaDescuento.sql` | `Venta.CotizacionOnzaUsd`, `Venta.DescuentoPorcentaje` |
| 2026-12-01 | `2026-12-01_Usuarios_CajaDiaria.sql` | Tablas `Usuario` y `CajaDia` (con sus catálogos), `UsuarioId` en las 8 tablas de operación, `Compra.UsuarioAnulacionId`, `CajaMovimiento.CajaDiaId`, gastos de tienda (10–15) y sobrante/faltante de arqueo (7, 8) |

`-f 65001` es obligatorio: sin él, las tildes de las descripciones quedan mal guardadas. El script completo ya incluye todos estos cambios.

---

## 2. Modelo entidad-relación

```mermaid
erDiagram
    Proveedor ||--o{ Compra : "vende"
    Lote      ||--o{ Compra : "agrupa"
    Lote      ||--o{ Gasto  : "carga"
    Lote      ||--o{ Venta  : "se vende en"
    Comprador ||--o{ Venta  : "compra"

    CatEstadoLote         ||--o{ Lote               : Estado
    CatMetodoLey          ||--o{ Compra             : MetodoLey
    CatMoneda             ||--o{ Compra             : Moneda
    CatMoneda             ||--o{ Venta              : Moneda
    CatMoneda             ||--o{ Gasto              : Moneda
    CatOrigenRegistro     ||--o{ Venta              : OrigenRegistro
    CatOrigenRegistro     ||--o{ Gasto              : OrigenRegistro
    CatCategoriaGasto     ||--o{ Gasto              : Categoria
    CatTipoMovimientoCaja ||--o{ CajaMovimiento     : Tipo
    CatOrigenCotizacion   ||--o{ CotizacionTick     : Origen
    CatOrigenCotizacion   ||--o{ CotizacionDiaria   : Origen
    CatResolucion         ||--o{ CotizacionAgregada : Resolucion

    CajaMovimiento }o..o| Compra : "ReferenciaId (Tipo 3, 6)"
    CajaMovimiento }o..o| Venta  : "ReferenciaId (Tipo 4)"
    CajaMovimiento }o..o| Gasto  : "ReferenciaId (Tipo 5)"
```

Las líneas punteadas son la **referencia polimórfica** de `CajaMovimiento.ReferenciaId`. La tabla a la que apunta depende del `Tipo`, por eso no puede tener una clave foránea. Ver §5.

### Las tablas por área

| Área | Tablas | Para qué |
|---|---|---|
| **Maestros** | `Proveedor`, `Comprador` | A quién se le compra y a quién se le vende |
| **Operación** | `Lote`, `Compra`, `Venta`, `Gasto` | El ciclo del negocio: comprar → agrupar en lote → viajar → vender → liquidar |
| **Dinero** | `CajaMovimiento` | Libro de caja en soles, con saldo acumulado |
| **Sincronización** | `PaqueteImportado` | Evita importar dos veces el mismo QR del celular |
| **Cotización** | `CotizacionTick`, `CotizacionAgregada`, `CotizacionDiaria` | Precio del oro: cada lectura, velas para el gráfico y cierre diario |
| **Configuración** | `Parametro` | Margen, % de descuento, umbrales, URLs de las fuentes de precio |
| **Catálogos** | 8 tablas `Cat*` | Los valores válidos de cada lista: estados, métodos de ley, monedas, etc. |

---

## 3. Del modelo SQLite al de SQL Server

### 3.1 Tipos de datos

En SQLite todos los decimales se guardan como `TEXT` para no perder exactitud. SQL Server tiene `DECIMAL`, un tipo exacto, así que cada campo recibe una precisión según lo que guarda:

| Dato | SQLite | SQL Server | Por qué |
|---|---|---|---|
| Montos (soles o dólares) | TEXT | `DECIMAL(19,4)` | Hasta 999 billones con 4 decimales. La app redondea a 2 y los 4 dejan margen sin pérdida |
| Pesos y gramos finos | TEXT | `DECIMAL(12,4)` | Hasta 99 999 999 g. La app trabaja con 4 decimales (`GramosFinos` redondea a 4) |
| Ley | TEXT | `DECIMAL(5,4)` | De 0.0001 a 1.0000 (R4) |
| Precio por gramo | TEXT | `DECIMAL(14,4)` | Mismo redondeo que `CalculadoraOro` |
| Onza troy (USD) | TEXT | `DECIMAL(14,6)` | gold-api.com entrega 6 decimales (p. ej. `3753.219971`) |
| Tipo de cambio | TEXT | `DECIMAL(12,6)` | open.er-api.com entrega 5 decimales (`3.41413`) |
| Fechas y horas | TEXT ISO 8601 | `DATETIME2(3)` | Precisión de milisegundos y orden correcto |
| Fecha de cierre diario | TEXT | `DATE` | Es un día, no un instante |
| Enumeraciones | INTEGER | `TINYINT` + FK al catálogo | 1 byte. El catálogo impide valores inexistentes |
| Sí / no | INTEGER | `BIT` | |
| Textos | TEXT sin límite | `NVARCHAR(n)` con largo | Unicode (tildes y ñ) y largos acordes al dato |

Nunca se usa `FLOAT` ni `REAL` para dinero o pesos, porque son tipos aproximados (§8 de la arquitectura).

**Prueba con los datos actuales:** se midieron todos los valores de tu base SQLite y de la base demo de seis meses.
- **Tu base:** todos caben sin pérdida (onza con 6 decimales, tipo de cambio con 4).
- **Base demo:** las cotizaciones simuladas tienen hasta 19 decimales. Al pasarlas a SQL Server se redondearían a 6, lo que no afecta a ningún cálculo. Las fuentes reales nunca entregan más de 6.

### 3.2 Lo que se agregó respecto a SQLite

| Agregado | Motivo |
|---|---|
| **8 tablas de catálogo** (`CatEstadoLote`, `CatMoneda`, …) | En SQLite, `Estado = 3` no dice nada si no se mira el código C#. Ahora la base se explica sola y rechaza valores inválidos. Los `Id` son **iguales** a los del enum en C#, así que no hay que cambiar la aplicación |
| **Restricciones `CHECK`** | Hacen cumplir dentro de la base reglas que antes solo validaba la app (§4) |
| **Índices filtrados** | Implementan R1 (un solo lote abierto) sin escribir código |
| **`Parametro.Descripcion`** | Explica cada parámetro de configuración. La app no lo lee, así que no la afecta |
| **Descripciones `MS_Description`** | Cada tabla y campo documentado dentro de la base. SSMS las muestra en *Propiedades → Propiedades extendidas* |
| **`vw_DiccionarioDatos`** | Una consulta devuelve el diccionario completo: tipo, nulos, claves y descripción |
| **Datos iniciales** | Catálogos cargados y los 19 parámetros por defecto, incluido `DescuentoPorcentaje = 8.5` |

---

## 4. Reglas de negocio dentro de la base

### 4.1 Dónde se cumple cada regla

| Regla | Qué dice | En SQL Server | Cómo |
|---|---|---|---|
| R1 | Un solo lote abierto a la vez | ✅ Base | Índice único filtrado `UX_Lote_UnSoloAbierto` (`WHERE Estado = 1`) |
| R2 | La compra va al lote abierto | App | Depende del estado del momento; no se puede expresar como restricción |
| R3 | No se cierra un lote sin compras | App | Necesita mirar otra tabla |
| R4 | `0 < ley ≤ 1` | ✅ Base | `CK_Compra_Ley`, `CK_Venta_LeyReal` |
| R5 | Montos, gramos y tipo de cambio se congelan | Diseño + App | Los valores calculados se **guardan** en la fila (no se calculan al consultar) |
| R6 | Una compra no se edita: se anula | ✅ Base (parcial) | `CK_Compra_Anulacion`: si está anulada, exige fecha y motivo; si no lo está, ambos deben estar vacíos. Que no se *edite* lo asegura la app |
| R7 | No se liquida sin venta | App | Necesita mirar otra tabla |
| R8 | Todo movimiento de dinero va a caja en la misma transacción | App | La unidad de trabajo de EF Core guarda todo junto en una sola transacción |
| R9 | Importar dos veces no duplica | ✅ Base | `UQ_PaqueteImportado_Hash` |
| R10 | Saldo insuficiente: se advierte, no se bloquea | ✅ Base | `Saldo` **no** tiene restricción `>= 0` a propósito |
| R11 | Caja del día: una abierta a la vez, una por fecha; compras y gastos de tienda exigen una abierta | ✅ Base (parcial) + App | `UX_CajaDia_UnaAbierta`, `UQ_CajaDia_Fecha` y `CK_CajaDia_Estado`. Que la compra exija caja abierta lo controla la app |
| R12 | Los gastos de tienda salen de la caja del día y se cargan al lote abierto | App | Categorías 10–15 de `CatCategoriaGasto`; bajan el margen del lote en la liquidación |
| C1 | La cotización de la compra se congela | Diseño | `Compra.CotizacionOnzaUsd` se guarda en la fila |
| C2 | Se puede comprar sin cotización | ✅ Base | `CotizacionOnzaUsd` admite nulos |
| C5 | Un dato manual nunca se confunde con uno de la web | ✅ Base | `Origen` es obligatorio y tiene FK a `CatOrigenCotizacion` |
| C6 | Sin datos no hay vela | ✅ Base | `CK_CotizacionAgregada_Muestras` (`Muestras > 0`) |
| C8 | El tipo de cambio se guarda junto con la cotización | Diseño | `CotizacionTick.TipoCambio` está en la misma fila |

### 4.2 Otras restricciones de coherencia

- **Pesos y tipos de cambio:** siempre mayores que cero.
- **Montos e ingresos:** nunca negativos.
- **`CajaMovimiento.Monto`:** nunca cero.
- **Gramos finos:** nunca mayores que el peso (`GramosFinos ≤ PesoBruto`), porque la ley es ≤ 1.
- **Velas (`CotizacionAgregada`):** `Minimo ≤ Apertura, Cierre ≤ Maximo`.
- **Bid / Ask:** `Bid ≤ Ask` cuando la fuente informa ambos.
- **Fechas de un lote:** cierre, salida de viaje y liquidación no pueden ser anteriores a la apertura.
- **`PaqueteImportado.Tipo`:** solo `LOTE_OUT` o `LIQ_IN`.
- **`CatMoneda`:** solo una moneda puede ser la base.

Antes de crear estas restricciones se revisó el código, para confirmar que la app nunca genera un dato que las incumpla. Por ejemplo, al anular una compra la app siempre llena la fecha y el motivo. Y todos los montos pasan por `Validar.Positivo`.

### 4.3 Índices

| Tabla | Índice | Tipo | Columnas | Para qué |
|---|---|---|---|---|
| Lote | `UX_Lote_UnSoloAbierto` | Único, filtrado `Estado = 1` | Estado | R1 |
| Lote | `UQ_Lote_Codigo` | Único | Codigo | Búsqueda por código del QR |
| Lote | `IX_Lote_Estado` | | Estado | Pantalla de inicio, lote actual |
| Compra | `IX_Compra_LoteId` | Incluye `GramosFinos, MontoPagadoBase, Anulada` | LoteId | Totales del lote sin leer la fila entera |
| Compra | `IX_Compra_ProveedorId` | | ProveedorId, Fecha | Historial del proveedor |
| Compra | `IX_Compra_Fecha` | | Fecha | Reportes por período |
| Venta | `IX_Venta_LoteId`, `IX_Venta_CompradorId` | | | Liquidación y ranking |
| Gasto | `IX_Gasto_LoteId` | Incluye `MontoBase` | LoteId | Total de gastos del lote |
| CajaMovimiento | `IX_CajaMovimiento_Fecha` | | Fecha | Libro de caja |
| CajaMovimiento | `IX_CajaMovimiento_Referencia` | Filtrado `ReferenciaId IS NOT NULL` | Tipo, ReferenciaId | Encontrar el movimiento de una compra (para anularla) |
| PaqueteImportado | `UQ_PaqueteImportado_Hash` | Único | Hash | R9 |
| PaqueteImportado | `IX_PaqueteImportado_CodigoLote` | | CodigoLote | |
| CotizacionTick | `IX_Tick_Fecha` | Incluye `OnzaUsd, TipoCambio, Origen` | FechaHora | Último precio, agregación de velas, retención de 90 días |
| CotizacionAgregada | `IX_Agr_ResFecha` | Único | Resolucion, FechaHora | Gráfico: una vela por período |
| Proveedor | `IX_Proveedor_Documento` | Filtrado `Documento IS NOT NULL` | Documento | Búsqueda por DNI/RUC |
| Proveedor | `IX_Proveedor_Nombre` | | Nombre | Búsqueda por nombre |
| Comprador | `UQ_Comprador_Codigo` | Único | Codigo | El código viaja en el QR |

Cada catálogo tiene además un índice único sobre su `Nombre` o `Codigo`.

### 4.4 Pruebas de las restricciones

| Caso | Resultado |
|---|---|
| Lote + proveedor + compra + movimiento de caja válidos | ✅ Aceptado |
| Abrir un segundo lote estando otro abierto | ❌ `UX_Lote_UnSoloAbierto` |
| Compra con ley 1.05 | ❌ `CK_Compra_Ley` |
| Anular compra sin motivo | ❌ `CK_Compra_Anulacion` |
| Anular compra con fecha y motivo | ✅ Aceptado |
| Importar dos veces el mismo paquete | ❌ `UQ_PaqueteImportado_Hash` |
| Gasto en moneda `EUR` | ❌ `FK_Gasto_Moneda` |
| Vela con máximo menor que el mínimo | ❌ `CK_CotizacionAgregada_Vela` |

---

## 5. Análisis del diseño

### 5.1 Normalización

El modelo está en **tercera forma normal**. Las excepciones son **deliberadas** y vienen de las reglas del negocio:

| Dato repetido o calculado | Por qué se guarda igual |
|---|---|
| `Compra.GramosFinos`, `MontoPagadoBase`, `CostoPorGramoFino` | **R5:** se calculan una sola vez y se congelan. Si se recalcularan al consultar, un cambio de redondeo o de tipo de cambio alteraría compras pasadas |
| `Compra.TipoCambio`, `CotizacionOnzaUsd` | **C1:** cada compra guarda el precio del día en que se hizo, no el de hoy |
| `Venta.GramosFinosReales`, `IngresoBrutoBase`, `Gasto.MontoBase` | Mismo motivo: el resultado de la liquidación no puede cambiar después |
| `CajaMovimiento.Saldo` | Saldo acumulado: el libro de caja se muestra sin sumar toda la historia |
| `Lote.SpotSalidaUsd`, `TipoCambioSalida` | Precio que viajó al celular en el QR; es la referencia de la negociación |
| `PaqueteImportado.CodigoLote` (texto, sin FK) | El paquete se registra aunque su lote se haya renombrado o no exista. Es un registro, no una relación |

### 5.2 Volumen esperado

| Tabla | Crecimiento | Tamaño estimado |
|---|---|---|
| `CotizacionTick` | 288 filas/día (cada 5 min) y se borra lo anterior a 90 días | Se estabiliza en ~26 000 filas (~2 MB) |
| `CotizacionAgregada` | Velas M1…MES1, sin borrado | ~60 000 filas/año |
| `CotizacionDiaria` | 1 fila/día | 365 filas/año |
| `Compra` | Según la operación (la demo tiene ~8 por lote) | Miles de filas en años |
| Resto | Decenas o cientos de filas | Despreciable |

La base completa se mantiene por debajo de **100 MB por año**. Entra con holgura en **SQL Server Express**, cuyo límite es de 10 GB por base.

### 5.3 Observaciones y riesgos

1. **`CajaMovimiento.ReferenciaId` no tiene clave foránea.** Apunta a `Compra`, `Venta` o `Gasto` según el `Tipo`, y SQL Server no admite una FK hacia varias tablas. La coherencia depende de la app (R8).
   - *Alternativa si se necesita:* tres columnas `CompraId`, `VentaId` y `GastoId`, cada una con su FK, más un `CHECK` que exija que solo una esté llena.
2. **`CajaMovimiento.Saldo` con varios usuarios.** Cada movimiento se calcula como el saldo anterior más el monto. Si dos PCs registraran movimientos al mismo tiempo, ambos podrían leer el mismo saldo anterior y uno de los dos saldos quedaría mal.
   - Hoy no pasa, porque la app es de un solo usuario.
   - Si se usa en red: calcular el saldo con `SUM(Monto) OVER (ORDER BY Id)` en una vista, o tomar un bloqueo (`UPDLOCK`) al leer el último saldo.
3. **Cotizaciones duplicadas.** En tu base actual hay **73 ticks y solo 64 son distintos**: 9 son el mismo precio repetido en el mismo segundo. Ocurre cuando dos pantallas piden "Actualizar" a la vez. No afecta a los cálculos, pero ensucia las velas (`Muestras` sale inflado).
   - *Corrección recomendada en la app:* no guardar un tick si ya existe uno de la misma fuente con el mismo precio en los últimos segundos.
4. **Las fechas mezclan hora local y UTC.** Las cotizaciones (`CotizacionTick`, `CotizacionAgregada`) están en **UTC** y las operaciones (`Compra`, `Venta`, `Gasto`, `Lote`, `CajaMovimiento`) en **hora local**. Está documentado en cada campo.
   - Perú no tiene horario de verano, así que hoy no hay ambigüedad.
   - Si algún día se opera desde otra zona horaria, conviene pasar todo a UTC o a `DATETIMEOFFSET`.
5. **`Parametro` es clave-valor.** Los valores son texto, así que la base no puede impedir que alguien escriba `MargenObjetivo = 'abc'`. Lo valida `ServicioConfiguracion.GuardarAsync`.
   - Es aceptable para parámetros que solo se editan desde la pantalla de Configuración.
   - Si se editan con SQL directo, hay que respetar el formato: **punto decimal**, y el margen como fracción (`0.12`).
6. **Un lote puede tener varias ventas.** La app suma todas al liquidar, así que no se agregó una restricción de "una venta por lote". Es correcto si se vende en partes.
7. **El hash de los paquetes tiene 16 caracteres** (64 bits de SHA-256). La probabilidad de que dos paquetes distintos coincidan es despreciable para el volumen de este negocio. La columna admite hasta 64 por si se amplía.

---

## 6. Diccionario de datos

La misma información está dentro de la base:

```sql
SELECT * FROM BD_RegistroCompraVenta_Gold.dbo.vw_DiccionarioDatos ORDER BY Tabla, Orden;
```

### Tablas del negocio

#### `Proveedor`

Personas o mineros a quienes se les compra oro. Una fila por proveedor; su historial está en Compra.

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | INT | No | PK | Identificador interno autoincremental. Clave primaria. |
| `Nombre` | NVARCHAR(150) | No |  | Nombre o razón social del proveedor. Obligatorio. |
| `Documento` | NVARCHAR(20) | Sí |  | DNI, RUC u otro documento de identidad. Opcional; indexado para búsqueda. |
| `Telefono` | NVARCHAR(30) | Sí |  | Teléfono de contacto. |
| `Zona` | NVARCHAR(100) | Sí |  | Zona o localidad de procedencia del oro. |
| `CodigoReinfo` | NVARCHAR(30) | Sí |  | Código de inscripción en el REINFO (Registro Integral de Formalización Minera). |
| `Confiable` | BIT | No |  | 1 = proveedor confiable; 0 = se le marcó como no confiable (p. ej. por diferencias de ley). |
| `Observacion` | NVARCHAR(500) | Sí |  | Notas libres sobre el proveedor. |

#### `Comprador`

Plantas, acopiadores o personas que compran el oro en el viaje de venta.

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | INT | No | PK | Identificador interno autoincremental. Clave primaria. |
| `Codigo` | NVARCHAR(40) | No |  | Código corto y único que viaja en el paquete QR de liquidación (campo "cp"). |
| `Nombre` | NVARCHAR(150) | No |  | Nombre o razón social del comprador. |
| `Observacion` | NVARCHAR(500) | Sí |  | Notas libres sobre el comprador. |

#### `Lote`

Agrupa las compras que se venden juntas en un viaje. Ciclo: Abierto → Cerrado → EnViaje → Liquidado. Solo un lote abierto a la vez (R1).

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | INT | No | PK | Identificador interno autoincremental. Clave primaria. |
| `Codigo` | NVARCHAR(30) | No |  | Código legible y único del lote (p. ej. LT-2026-001). Viaja en los paquetes QR. |
| `FechaApertura` | DATETIME2(3) | No |  | Fecha y hora (local) en que se abrió el lote. |
| `FechaCierre` | DATETIME2(3) | Sí |  | Fecha y hora en que se cerró el lote (dejó de recibir compras). NULL mientras está abierto. |
| `FechaEnViaje` | DATETIME2(3) | Sí |  | Fecha y hora en que se exportó al celular (paso a EnViaje). |
| `FechaLiquidacion` | DATETIME2(3) | Sí |  | Fecha y hora en que se importó la liquidación (paso a Liquidado). |
| `Estado` | TINYINT | No | FK → CatEstadoLote | Estado actual del lote. FK a CatEstadoLote (1 Abierto, 2 Cerrado, 3 EnViaje, 4 Liquidado). |
| `SpotSalidaUsd` | DECIMAL(14,6) | Sí |  | Precio de la onza troy (USD) congelado al exportar el viaje. Viaja en el paquete como "sp". |
| `TipoCambioSalida` | DECIMAL(12,6) | Sí |  | Tipo de cambio (soles por dólar) congelado al exportar el viaje. Viaja en el paquete como "tc". |
| `Observacion` | NVARCHAR(500) | Sí |  | Notas libres sobre el lote. |

#### `Compra`

Cada compra de oro a un proveedor. Los valores se congelan al registrar (R5, C1) y no se editan: se anulan y se registran de nuevo (R6).

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | INT | No | PK | Identificador interno autoincremental. Clave primaria. |
| `LoteId` | INT | No | FK → Lote | Lote al que pertenece la compra; siempre el lote abierto al registrar (R2). FK a Lote. |
| `ProveedorId` | INT | No | FK → Proveedor | Proveedor que vendió el oro. FK a Proveedor. |
| `Fecha` | DATETIME2(3) | No |  | Fecha y hora (local) de la compra. |
| `PesoBruto` | DECIMAL(12,4) | No |  | Peso del material en gramos, tal como se pesó (incluye impurezas). |
| `Ley` | DECIMAL(5,4) | No |  | Pureza como fracción: 0 < ley ≤ 1 (0.900 = 90 %, 21.6 K). Si se ingresó en quilates se convierte antes de guardar (R4). |
| `MetodoLey` | TINYINT | No | FK → CatMetodoLey | Cómo se estimó la ley. FK a CatMetodoLey. |
| `PrecioPorGramo` | DECIMAL(14,4) | No |  | Precio pactado por gramo bruto, en la moneda de la compra. |
| `Moneda` | CHAR(3) | No | FK → CatMoneda | Moneda en que se pagó (PEN o USD). FK a CatMoneda. |
| `TipoCambio` | DECIMAL(12,6) | No |  | Soles por dólar vigente al registrar; congelado (R5). |
| `CotizacionOnzaUsd` | DECIMAL(14,6) | Sí |  | Precio de la onza troy (USD) usado en la compra: el vigente o el que escribió el usuario; congelado (C1). NULL si se compró sin cotización (C2). |
| `DescuentoPorcentaje` | DECIMAL(5,2) | No | 0 | Descuento % de Configuración vigente al registrar (9 = 9 %); congelado (R5). Cambio: `cambios/2026-11-21_Compra_DescuentoPorcentaje.sql`. |
| `MontoPagado` | DECIMAL(19,4) | No |  | Total pagado al proveedor, en la moneda de la compra (PesoBruto × PrecioPorGramo). |
| `MontoPagadoBase` | DECIMAL(19,4) | No |  | MontoPagado convertido a la moneda base (PEN) con el TipoCambio de la compra; congelado (R5). |
| `GramosFinos` | DECIMAL(12,4) | No |  | Oro puro contenido: PesoBruto × Ley, redondeado a 4 decimales; congelado (R5). |
| `CostoPorGramoFino` | DECIMAL(14,4) | No |  | Lo que costó cada gramo de oro puro en moneda base: MontoPagadoBase / GramosFinos. |
| `Anulada` | BIT | No |  | 1 = compra anulada (no cuenta en el lote ni en caja). Nunca se borra (R6). |
| `FechaAnulacion` | DATETIME2(3) | Sí |  | Fecha y hora de la anulación. Obligatoria si Anulada = 1, NULL si no. |
| `MotivoAnulacion` | NVARCHAR(300) | Sí |  | Motivo de la anulación. Obligatorio si Anulada = 1, NULL si no. |
| `FotoRuta` | NVARCHAR(400) | Sí |  | Ruta local de la foto del material o del comprobante. |
| `Observacion` | NVARCHAR(500) | Sí |  | Notas libres sobre la compra. |

#### `Venta`

Venta del oro de un lote a un comprador, normalmente registrada en el celular durante el viaje e importada por QR. Un lote sin venta no se liquida (R7).

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | INT | No | PK | Identificador interno autoincremental. Clave primaria. |
| `LoteId` | INT | No | FK → Lote | Lote vendido. FK a Lote. |
| `CompradorId` | INT | No | FK → Comprador | Comprador que recibió el oro. FK a Comprador. |
| `Fecha` | DATETIME2(3) | No |  | Fecha y hora (local) de la venta. |
| `PesoEntregado` | DECIMAL(12,4) | No |  | Peso en gramos entregado al comprador (puede diferir del comprado por merma). |
| `LeyReal` | DECIMAL(5,4) | No |  | Ley determinada por el comprador (ensaye), como fracción 0 < ley ≤ 1. |
| `GramosFinosReales` | DECIMAL(12,4) | No |  | Oro puro reconocido por el comprador: PesoEntregado × LeyReal. |
| `PrecioPorGramoFino` | DECIMAL(14,4) | No |  | Precio por gramo entregado (ley ya descontada por el comprador), en la moneda de la venta. El nombre de la columna es histórico. |
| `Moneda` | CHAR(3) | No | FK → CatMoneda | Moneda en que se cobró (PEN o USD). FK a CatMoneda. |
| `TipoCambio` | DECIMAL(12,6) | No |  | Soles por dólar al momento de la venta; congelado. |
| `CotizacionOnzaUsd` | DECIMAL(14,6) | Sí |  | Onza troy (USD) con la que liquidó el comprador. Referencia: el monto sale de PesoEntregado × PrecioPorGramoFino. NULL en ventas registradas sin ella. |
| `DescuentoPorcentaje` | DECIMAL(5,2) | Sí |  | Descuento % que aplicó el comprador sobre la ley (6 = 6 %): precio = onza / 31.1035 × ley × (1 − descuento) × dólar. NULL en ventas registradas sin él. |
| `IngresoBruto` | DECIMAL(19,4) | No |  | Total cobrado en la moneda de la venta: PesoEntregado × PrecioPorGramoFino. |
| `IngresoBrutoBase` | DECIMAL(19,4) | No |  | IngresoBruto convertido a moneda base (PEN). |
| `NumeroComprobante` | NVARCHAR(40) | Sí |  | Número de liquidación, factura o comprobante entregado por el comprador. |
| `OrigenRegistro` | TINYINT | No | FK → CatOrigenRegistro | Cómo llegó el dato al sistema. FK a CatOrigenRegistro (1 Escritorio, 2 QR, 3 Manual). |

#### `Gasto`

Gastos asociados a un lote (viaje, ensaye, fundición, comisiones…). Se descuentan en la liquidación.

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | INT | No | PK | Identificador interno autoincremental. Clave primaria. |
| `LoteId` | INT | No | FK → Lote | Lote al que se imputa el gasto. FK a Lote. |
| `Fecha` | DATETIME2(3) | No |  | Fecha y hora (local) del gasto. |
| `Categoria` | TINYINT | No | FK → CatCategoriaGasto | Tipo de gasto. FK a CatCategoriaGasto. |
| `Descripcion` | NVARCHAR(300) | Sí |  | Detalle libre del gasto. |
| `Monto` | DECIMAL(19,4) | No |  | Importe del gasto en la moneda indicada. |
| `Moneda` | CHAR(3) | No | FK → CatMoneda | Moneda del gasto (PEN o USD). FK a CatMoneda. |
| `TipoCambio` | DECIMAL(12,6) | No |  | Soles por dólar usado para convertir el gasto; congelado. |
| `MontoBase` | DECIMAL(19,4) | No |  | Monto convertido a moneda base (PEN). |
| `OrigenRegistro` | TINYINT | No | FK → CatOrigenRegistro | Cómo llegó el dato al sistema. FK a CatOrigenRegistro. |

#### `CajaMovimiento`

Libro de caja en moneda base. Toda operación que mueve dinero genera su movimiento en la misma transacción (R8).

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | INT | No | PK | Identificador interno autoincremental. Clave primaria; define el orden del libro. |
| `Fecha` | DATETIME2(3) | No |  | Fecha y hora (local) del movimiento. |
| `Tipo` | TINYINT | No | FK → CatTipoMovimientoCaja | Tipo de movimiento. FK a CatTipoMovimientoCaja. |
| `ReferenciaId` | INT | Sí |  | Id de la operación origen; la tabla depende de Tipo (Compra, Venta o Gasto). NULL en aportes y retiros. Referencia polimórfica: sin FK. |
| `Monto` | DECIMAL(19,4) | No |  | Importe con signo en moneda base (PEN): positivo entra a caja, negativo sale. Nunca 0. |
| `Saldo` | DECIMAL(19,4) | No |  | Saldo de caja acumulado después de este movimiento. Puede quedar negativo (R10: se advierte, no se bloquea). |
| `Glosa` | NVARCHAR(300) | Sí |  | Texto descriptivo del movimiento. |

#### `PaqueteImportado`

Registro de paquetes QR ya importados, para que importar dos veces el mismo no duplique nada (R9, idempotencia).

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | INT | No | PK | Identificador interno autoincremental. Clave primaria. |
| `Hash` | VARCHAR(64) | No |  | Huella SHA-256 del contenido del paquete (16 caracteres hexadecimales). Única. |
| `Tipo` | VARCHAR(10) | No |  | Tipo de paquete: LOTE_OUT (PC → celular) o LIQ_IN (celular → PC). |
| `CodigoLote` | NVARCHAR(30) | No |  | Código del lote al que corresponde el paquete. |
| `FechaImportacion` | DATETIME2(3) | No |  | Fecha y hora (local) en que se importó. |

#### `CotizacionTick`

Cada lectura del precio del oro (web o manual). Se guarda cada sondeo (por defecto 5 min) y se conserva 90 días; luego queda resumida en CotizacionAgregada.

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | INT | No | PK | Identificador interno autoincremental. Clave primaria. |
| `FechaHora` | DATETIME2(3) | No |  | Momento de la lectura, en UTC. |
| `OnzaUsd` | DECIMAL(14,6) | No |  | Precio de la onza troy de oro en dólares. |
| `Bid` | DECIMAL(14,6) | Sí |  | Precio de compra del mercado (si la fuente lo informa). |
| `Ask` | DECIMAL(14,6) | Sí |  | Precio de venta del mercado (si la fuente lo informa). |
| `TipoCambio` | DECIMAL(12,6) | Sí |  | Soles por dólar obtenido en la misma operación que la onza (C8). |
| `Fuente` | NVARCHAR(60) | No |  | Nombre de la fuente (gold-api.com, MetalCharts, Manual…). |
| `Origen` | TINYINT | No | FK → CatOrigenCotizacion | Origen del dato. FK a CatOrigenCotizacion (1 Api, 2 Manual, 3 Cache). Un manual nunca se presenta como dato de mercado (C5). |

#### `CotizacionAgregada`

Velas OHLC (apertura, máximo, mínimo, cierre) calculadas a partir de los ticks, por resolución. Sin ticks en un período no hay vela: no se interpola (C6).

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | INT | No | PK | Identificador interno autoincremental. Clave primaria. |
| `Resolucion` | TINYINT | No | FK → CatResolucion | Temporalidad de la vela. FK a CatResolucion. Única junto con FechaHora. |
| `FechaHora` | DATETIME2(3) | No |  | Inicio del período de la vela, en UTC. |
| `Apertura` | DECIMAL(14,6) | No |  | Primer precio de la onza (USD) del período. |
| `Maximo` | DECIMAL(14,6) | No |  | Precio más alto de la onza (USD) del período. |
| `Minimo` | DECIMAL(14,6) | No |  | Precio más bajo de la onza (USD) del período. |
| `Cierre` | DECIMAL(14,6) | No |  | Último precio de la onza (USD) del período. |
| `Muestras` | INT | No |  | Cantidad de ticks que formaron la vela (> 0). |

#### `CotizacionDiaria`

Cierre del día para cálculos contables y "variación del día". Una fila por fecha; un dato manual no reemplaza a uno de la web.

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Fecha` | DATE | No | PK | Día calendario (hora local). Clave primaria. |
| `OnzaUsd` | DECIMAL(14,6) | No |  | Precio de la onza troy (USD) al cierre del día. |
| `TipoCambio` | DECIMAL(12,6) | No |  | Soles por dólar al cierre del día. |
| `Origen` | TINYINT | No | FK → CatOrigenCotizacion | Origen del dato de cierre. FK a CatOrigenCotizacion. |

#### `Parametro`

Configuración editable desde la pantalla Configuración, en formato clave-valor (margen, descuento, umbrales, fuentes de cotización…).

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Clave` | NVARCHAR(100) | No | PK | Nombre del parámetro; coincide con la propiedad de ConfiguracionDto. Clave primaria. |
| `Valor` | NVARCHAR(1000) | No |  | Valor como texto en cultura invariante (punto decimal; booleanos 1/0; vacío = sin valor). |
| `Descripcion` | NVARCHAR(300) | Sí |  | Para qué sirve el parámetro y en qué unidad se expresa. Solo documentación: la aplicación no lo lee. |

### Catálogos

#### `CatMoneda`

Monedas admitidas. La contabilidad (caja, lotes, liquidación) se lleva en la moneda base (PEN).

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Codigo` | CHAR(3) | No | PK | Código ISO 4217 de la moneda (PEN, USD). Clave primaria. |
| `Nombre` | NVARCHAR(40) | No |  | Nombre de la moneda. |
| `Simbolo` | NVARCHAR(5) | No |  | Símbolo que se muestra en pantalla (S/, US$). |
| `EsBase` | BIT | No |  | 1 = moneda base de la contabilidad. Solo una fila puede tener 1. |

#### `CatEstadoLote`

Estados del ciclo de vida de un lote: Abierto → Cerrado → EnViaje → Liquidado. Id = enum EstadoLote.

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | TINYINT | No | PK | Valor del enum EstadoLote en la aplicación. Clave primaria. |
| `Nombre` | NVARCHAR(30) | No |  | Nombre del estado. |
| `Descripcion` | NVARCHAR(200) | No |  | Qué significa el estado y qué regla lo gobierna. |

#### `CatMetodoLey`

Métodos con que se estima la ley (pureza) del oro al comprar. Id = enum MetodoLey.

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | TINYINT | No | PK | Valor del enum MetodoLey en la aplicación. Clave primaria. |
| `Nombre` | NVARCHAR(30) | No |  | Nombre del método. |
| `Descripcion` | NVARCHAR(200) | No |  | En qué consiste el método. |

#### `CatCategoriaGasto`

Categorías de gasto de un lote (viaje, ensaye, fundición…). Id = enum CategoriaGasto.

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | TINYINT | No | PK | Valor del enum CategoriaGasto en la aplicación. Clave primaria. |
| `Nombre` | NVARCHAR(30) | No |  | Nombre de la categoría. |
| `Descripcion` | NVARCHAR(200) | No |  | Qué gastos agrupa. |

#### `CatOrigenRegistro`

Desde dónde se registró una venta o un gasto. Id = enum OrigenRegistro.

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | TINYINT | No | PK | Valor del enum OrigenRegistro en la aplicación. Clave primaria. |
| `Nombre` | NVARCHAR(30) | No |  | Nombre del origen. |
| `Descripcion` | NVARCHAR(200) | No |  | Explicación del origen. |

#### `CatTipoMovimientoCaja`

Tipos de movimiento de caja. Id = enum TipoMovimientoCaja.

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | TINYINT | No | PK | Valor del enum TipoMovimientoCaja en la aplicación. Clave primaria. |
| `Nombre` | NVARCHAR(30) | No |  | Nombre del tipo de movimiento. |
| `Signo` | SMALLINT | No |  | Sentido esperado del dinero: 1 = entra a caja, -1 = sale de caja. |
| `Descripcion` | NVARCHAR(200) | No |  | Qué operación lo genera y a qué tabla apunta CajaMovimiento.ReferenciaId. |

#### `CatResolucion`

Resoluciones (temporalidades) de las velas del gráfico de cotización. Id = enum Resolucion.

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | TINYINT | No | PK | Valor del enum Resolucion en la aplicación. Clave primaria. |
| `Codigo` | VARCHAR(5) | No |  | Código corto de la resolución (M1, M5, M15, H1, H4, D1, S1, MES1). |
| `Minutos` | INT | Sí |  | Duración de la vela en minutos. NULL para la mensual (duración variable). |
| `Descripcion` | NVARCHAR(200) | No |  | Descripción de la resolución. |

#### `CatOrigenCotizacion`

De dónde proviene un precio del oro. Id = enum OrigenCotizacion.

| Campo | Tipo | Nulo | Clave | Descripción |
|---|---|---|---|---|
| `Id` | TINYINT | No | PK | Valor del enum OrigenCotizacion en la aplicación. Clave primaria. |
| `Nombre` | NVARCHAR(30) | No |  | Nombre del origen. |
| `Descripcion` | NVARCHAR(200) | No |  | Explicación del origen y cómo se presenta en pantalla. |

---

## 7. Conexión de la aplicación

La app de escritorio **ya usa esta base**. Los datos que había en SQLite se migraron el 18/11/2026: 1 lote, 2 movimientos de caja, 89 precios, 126 velas y 2 cierres diarios. Se conservaron los mismos `Id`.

### Dónde se configura

En `appsettings.json`, junto a `OroControl.exe` (en el código: `01-Presentacion/OroControl.Escritorio/appsettings.json`):

```json
{
  "ConnectionStrings": {
    "OroControl": "Server=GUIDO\\GUIDO;Database=BD_RegistroCompraVenta_Gold;Trusted_Connection=True;TrustServerCertificate=True;Application Name=OroControl"
  }
}
```

Para cambiar de servidor o de base, se edita ese archivo y se vuelve a abrir la app; no hace falta recompilar. Al arrancar, la app elige la base en este orden:

| Prioridad | Origen | Motor |
|---|---|---|
| 1 | `OroControl.exe --demo` | SQLite en `%TEMP%\OroControl-demo` con datos simulados. Nunca toca la base real |
| 2 | Variable `OROCONTROL_DB=<ruta>` | SQLite en ese archivo |
| 3 | Variable `OROCONTROL_CONEXION=<cadena>` | SQL Server con esa cadena |
| 4 | `appsettings.json` → `ConnectionStrings:OroControl` | **SQL Server (lo normal)** |
| 5 | Nada de lo anterior | SQLite en `%LOCALAPPDATA%\OroControl\orocontrol.db` (comportamiento anterior) |

El pie del menú lateral muestra qué motor se está usando.

### Cómo quedó conectada

- **El esquema lo manda el script, no EF Core.** Con SQL Server, la app no ejecuta migraciones. Al arrancar comprueba que el servidor responde y que existen las 20 tablas. Si algo falla, avisa con el servidor, la base y qué falta.
- **Mapeo exacto** (`MapeoSqlServer.cs`): cada decimal con su precisión del script. Por ejemplo, la onza va como `DECIMAL(14,6)`, para que no se redondee a 4 decimales al enviarla. Los enums van como `TINYINT`, las fechas como `DATETIME2(3)`, la moneda como `CHAR(3)` y cada texto con su largo.
- **Mensajes claros.** Antes de guardar, la app valida el largo de los textos. Si SQL Server rechaza un dato, `TraductorErrores` convierte el error en un aviso en español. Por ejemplo: "Ya hay un lote abierto (R1)", "La ley debe ser mayor que 0 y como máximo 1 (R4)", "Moneda no válida", "El documento del proveedor admite hasta 20 caracteres".
- **Transacciones.** Cada operación que mueve dinero se guarda junto con su movimiento de caja en una sola transacción (R8). No se usa `EnableRetryOnFailure`, porque es incompatible con esas transacciones.
- **SQLite sigue disponible** para el modo demo y las pruebas. Su modelo y sus migraciones no cambiaron.

### Respaldo automático

La app respalda al cerrarse y una vez al día con `BACKUP DATABASE … WITH COPY_ONLY, CHECKSUM`.

- **Ubicación:** `%LOCALAPPDATA%\OroControl\Respaldos\orocontrol_sql_AAAAMMDD_HHMMSS.bak`.
- **Conservación:** los últimos 30. Si hay una carpeta de nube configurada, se copia ahí.
- **`COPY_ONLY`:** no interfiere con respaldos que hagas tú desde SSMS.
- **Sin compresión:** SQL Server Express no la admite.
- **Permiso de la carpeta:** el `.bak` lo escribe el servicio de SQL Server (`NT Service\MSSQL$GUIDO`), no tu usuario. Por eso la app le da a ese servicio permiso de escritura **solo sobre esa carpeta**, la primera vez que lo necesita.
- **Servidor remoto:** si la base estuviera en otra PC, el respaldo queda en la carpeta de respaldos del propio servidor.

### Pruebas contra SQL Server

Las 113 pruebas automáticas corren por defecto con SQLite en memoria. Para correrlas contra SQL Server, necesitas una base **de prueba** creada con el script, **nunca la real**, porque se vacía antes de cada prueba:

```powershell
$env:OROCONTROL_PRUEBAS_SQLSERVER = "Server=(localdb)\MiInstancia;Database=BD_Prueba;Trusted_Connection=True;TrustServerCertificate=True"
dotnet test src/05-Pruebas/OroControl.Negocio.Pruebas -c Release
dotnet test src/05-Pruebas/OroControl.AccesoDatos.Pruebas -c Release
```

Corre los dos proyectos por separado, porque comparten la base. Se probaron así contra SQL Server y pasaron las 113.

---

## 8. Mantenimiento

```sql
-- Respaldo completo (diario)
BACKUP DATABASE BD_RegistroCompraVenta_Gold TO DISK = N'D:\Respaldos\OroControl_full.bak' WITH INIT, CHECKSUM;   -- Express no admite COMPRESSION

-- Retención de cotizaciones: lo que hoy hace ServicioSerieCotizacion (90 días)
DELETE FROM dbo.CotizacionTick WHERE FechaHora < DATEADD(DAY, -90, SYSUTCDATETIME());
```

- **Respaldos:** la app ya los hace sola (§7). Este comando sirve para un respaldo manual desde SSMS.
- **Modelo de recuperación `SIMPLE`.** Con `FULL` habría que respaldar el log de transacciones cada hora, o el archivo de log crecería sin límite. SQL Server Express no trae el Agente SQL para programarlo.
  - Si más adelante necesitas restaurar a un minuto exacto, cambia a `FULL` y programa `BACKUP LOG` con el *Programador de tareas* de Windows.

### Consultas útiles

```sql
-- Lote abierto con sus totales
SELECT l.Codigo, COUNT(c.Id) AS Compras, SUM(c.GramosFinos) AS GramosFinos, SUM(c.MontoPagadoBase) AS Invertido
FROM dbo.Lote l
LEFT JOIN dbo.Compra c ON c.LoteId = l.Id AND c.Anulada = 0
WHERE l.Estado = 1
GROUP BY l.Codigo;

-- Saldo de caja actual
SELECT TOP (1) Saldo FROM dbo.CajaMovimiento ORDER BY Id DESC;

-- Último precio del oro y precio por gramo con el descuento configurado (ley 0.95)
DECLARE @desc DECIMAL(9,4) = (SELECT CAST(Valor AS DECIMAL(9,4)) FROM dbo.Parametro WHERE Clave = N'DescuentoPorcentaje');
SELECT TOP (1) FechaHora, OnzaUsd, TipoCambio,
       CAST(OnzaUsd / 31.1035 * 0.95 * (1 - @desc / 100) * TipoCambio AS DECIMAL(14,2)) AS PrecioGramo
FROM dbo.CotizacionTick
ORDER BY FechaHora DESC;

-- Gramos finos comprados por proveedor (compras vigentes)
SELECT p.Nombre, SUM(c.GramosFinos) AS GfComprados
FROM dbo.Proveedor p
JOIN dbo.Compra c ON c.ProveedorId = p.Id AND c.Anulada = 0
GROUP BY p.Nombre
ORDER BY GfComprados DESC;
```
