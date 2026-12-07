# Revisión de `arquitectura-sistema-oro.md` (v2.1) y `OroControl_frontend.md`

Revisión hecha antes de implementar. Cada hallazgo indica qué se decidió en el código.

## 1. Errores numéricos en los ejemplos

| Dónde | Documento | Valor correcto | Nota |
|---|---|---|---|
| §10, prueba `PrecioGramoFino` | 124,9215 | **124,9184** | 3 885,40 / 31,1035. La prueba del documento falla; la pantalla de §7.2 (124,92) sí es coherente |
| §7.2 Valor spot (152,43 g × 0,900) | S/ 64 254,16 | **S/ 64 264,44** | |
| §7.2 Máx. a pagar / g bruto (12 %) | S/ 370,86 | **S/ 371,0077** | 0,9 × 468,444 × 0,88 |
| §7.3 "S/ 352,65 / g fino → 94,1 % del spot" | 94,1 % | **75,2 %** | con TC 3,752 y spot 3 885,40 del mismo documento |
| Brief §9 "S/ 206,50 por gr. fino / S/ 6 450 por onza" | — | — | inconsistente consigo mismo (6 450 / 31,1035 = 207,37) y con la arquitectura (~S/ 468/gf). Es un relleno visual |

Las pruebas de `05-Pruebas` usan los valores correctos y documentan el error.

## 2. Defectos de diseño en `CalculadoraOro` (§4.1)

1. **`RoiAnualizado` lanza `OverflowException`** con márgenes altos en ciclos cortos (1,5^365 ≈ 1,9 × 10⁶⁴ no cabe en `decimal`) y devuelve `NaN` → excepción con pérdidas ≥ 100 %. El propio §10 exige probar "ROI con ciclo de un día". → Se topa en ±999 999,99 % y pérdida total = −100 %.
2. **`LeyDesdeQuilates(int)`** no admite 21,6 K, que el mismo documento usa en §7.2, y no valida rango. → `decimal` y 0 < K ≤ 24.
3. "ley en milésimas (18K → 0.7500)": 0,7500 es una **fracción**; en milésimas sería 750. → Comentario corregido.
4. `SpotPorGramo` y `PrecioGramoFinoUsd` son la misma fórmula. → Alias.
5. Las conversiones encadenadas redondeaban en cada paso (`PrecioGramoFinoLocal` redondeaba el USD/g a 4 decimales antes de multiplicar por el TC). → Se redondea solo al final.
6. `Utilidad`, `PorcentajeDelSpot` y la caja asumen una sola moneda, pero el modelo admite compras/gastos/ventas en USD (§13.1 pendiente). → Se agregó `MontoPagadoBase`, `IngresoBrutoBase`, `MontoBase` (congelados en PEN al registrar) y `CalculadoraOro.AMonedaBase`.

## 3. Huecos en el modelo de datos (§8)

1. **Falta la tabla `Comprador`**: `Venta.CompradorId` la referencia pero no hay DDL. El paquete LIQ_IN solo trae un código (`"cp": "PLANTA-01"`). → Tabla `Comprador(Codigo único, Nombre)`; se crea al importar si no existe.
2. **El spot de salida (`"sp"`) no se guarda en ningún lado**: si se regenera el QR otro día, el paquete cambia y el hash también. → `Lote.SpotSalidaUsd` y `Lote.TipoCambioSalida`, congelados en la primera exportación.
3. No hay fechas de cada transición del lote (solo `FechaCierre`). → `FechaEnViaje`, `FechaLiquidacion` (el ROI necesita los días de ciclo).
4. Anulación (R6) sin campos de auditoría. → `FechaAnulacion`, `MotivoAnulacion`; y movimiento de caja `AnulacionCompra` (R8).
5. Se agregó `MetodoLey.Declarada` (pendiente §13.2: "la declara el proveedor").
6. Se agregó la tabla `Parametro` para margen objetivo, umbrales, URLs de fuentes, carpeta de respaldo.
7. Contradicción: §7.8 dice que `CotizacionDiaria` "congela cada compra", pero `Compra.CotizacionOnzaUsd` ya la congela. → La compra guarda su propio valor (C1); `CotizacionDiaria` sirve para el spot de salida y la variación del día.

## 4. Arquitectura

1. **Referencia circular**: `IProveedorCotizacion` está en `Negocio/Contratos` (§3) pero sus implementaciones están en `Comun`, y `Negocio` referencia a `Comun`. No compila así. → La interfaz vive en `Comun.Cotizaciones`.
2. "Presentación nunca referencia AccesoDatos", pero `App.xaml.cs` es el "registro de dependencias" y necesita los tipos concretos. → `Negocio.RegistroNegocio.AgregarOroControl()` registra ambas capas; `Escritorio.csproj` tiene `DisableTransitiveProjectReferences=true`, así que **el compilador** impide usar el `DbContext` desde una vista.
3. `ProveedorManual` en `Comun` no tiene sentido como fuente: el ingreso manual es una acción del usuario. → Se implementa como `ServicioCotizacion.RegistrarManualAsync` (tick con `Origen = Manual`).
4. Un `DbContext` de vida larga en una app de escritorio acumula entidades rastreadas. → `IFabricaUnidadDeTrabajo`: cada operación abre su unidad de trabajo.

## 5. Fuentes de cotización (verificado el 15/11/2026)

| Fuente | Documento | Realidad |
|---|---|---|
| MetalCharts `/v1/prices` | "Gratuito" | **Exige API key** (`{"error":"API access requires an API key"}`) |
| gold-api.com `/price/XAU` | no mencionada | Responde sin clave; es la fuente principal por defecto |
| open.er-api.com | no mencionada | Tipo de cambio USD→PEN diario sin clave |
| SUNAT / SBS | "Público" | No publican un JSON abierto estable |

→ Las fuentes son configurables (URL + ruta JSON) desde Configuración; MetalCharts queda como respaldo deshabilitado hasta tener clave.

## 6. Reglas ambiguas o incompletas

1. **Variación "del día"** contra `CotizacionDiaria` anterior: si la app no se abrió en una semana, compara contra un cierre viejo y muestra un número falso. → Solo se usa un cierre de hasta 4 días (cubre fines de semana); si no, no se muestra.
2. **Tabla de resolución vs. regla de 300–1 000 puntos** (§7.10): se contradicen (6 h en M15 = 24 puntos). M5 y H4 están en el enum pero no en la tabla. → Se respeta la tabla, que es la regla explícita, y se documenta.
3. `MES1 = 30 días` en `Duracion()`: las velas mensuales y semanales deben seguir el calendario. → Lunes y día 1 del mes.
4. **Diferencia de ley por proveedor** (§9 y brief §18): la ley real llega por lote (una venta), no por compra. → Se prorratea por gramos finos estimados; la pantalla lo dice. Es exacta solo si se ensaya cada compra.
5. "Utilidad estimada" del dashboard no está definida para un lote abierto. → Valor a spot de hoy − capital, rotulado "a precio spot de hoy" (techo teórico, no predicción).
6. Estado al importar: §6.5 exige `EnViaje`, pero §6.6 permite salir de viaje sin exportar. → Un lote `Cerrado` se marca `EnViaje` automáticamente con advertencia; uno `Abierto` se rechaza.
7. Importación manual sin hash → no habría idempotencia (R9). → Se calcula el hash de lo tipeado: tipear dos veces lo mismo no duplica.
8. Hash de 8 caracteres hex (32 bits) para idempotencia es corto. → 16 caracteres (64 bits).
9. Hash "sobre el JSON sin ese campo": depende de cómo se serialice. → Se normaliza el JSON (mismo orden de claves) en PC y móvil con el mismo código.
10. QR "≈ 2–3 KB": un QR versión 40 es difícil de leer desde la pantalla de un celular. → Fragmentos de 900 caracteres; un lote típico entra en uno.
11. Brief §24: categorías del móvil (Transporte, Alimentación, Hospedaje, Ensaye, Otros) ≠ las 9 de §8. → Se mapean (Transporte→Pasaje, Alimentación→Viático, Otros→Otro).

## 7. Riesgos técnicos señalados por el documento y cómo quedaron

- **Respaldo**: copiar el `.db` abierto puede dar una copia inconsistente (el mismo problema que la nube). → API de backup en línea de SQLite + modo WAL.
- **Decimales como TEXT**: `SUM`/`ORDER BY` en SQL operan como texto o REAL. → Las sumas se hacen en memoria, en la capa de negocio.
- La app móvil usa un archivo JSON con escritura atómica en lugar de SQLite (§1 dice SQLite). Para un solo lote es más simple e igual de seguro; queda en `IAlmacenViaje` por si se cambia.

## 8. Pendientes del §13 que siguen abiertos

Se implementó con valores por defecto configurables; conviene confirmarlos:
- Margen objetivo por defecto **12 %** (§13.8) y tolerancia del semáforo 2 puntos.
- Sondeo cada **5 minutos** (§13.9).
- Referencia del % del spot: spot internacional (§13.10).
- Varias plantas compradoras y moneda USD: soportadas (§13.1, §13.3).
- Ventas al crédito (§13.4): **no** modeladas; la venta entra a caja al registrarse.
- Un solo usuario (§13.6): sin login ni bloqueo optimista.
