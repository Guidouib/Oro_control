# Sistema de Control de Compra–Venta de Oro
## Documento de Arquitectura

**Autor:** Guido Quispe Quispe
**Fecha:** 15/11/2026 · **Versión:** 2.1
**Arquitectura:** Tres capas (Presentación · Negocio · Acceso a Datos)

---

## 1. Alcance de la solución

El sistema se compone de **dos aplicaciones** que comparten las mismas capas de negocio y acceso a datos:

| Aplicación | Dónde corre | Qué hace |
|---|---|---|
| **Escritorio** | PC del local de compra | Sistema principal: compras, proveedores, lotes, caja, liquidación, reportes |
| **Móvil (viaje)** | Celular, sin internet | Solo dos funciones: registro de **gastos** del viaje y registro de la **venta** |

La comunicación entre ambas es un **traspaso de paquetes** mediante código QR, con **modo manual** como alternativa siempre disponible.

```
┌────────────────────────┐                    ┌────────────────────────┐
│   APP ESCRITORIO       │                    │   APP MÓVIL (VIAJE)    │
│   (PC del local)       │                    │   (celular)            │
│                        │   ① QR salida      │                        │
│  • Compras             │ ─────────────────► │  • Gastos del viaje    │
│  • Proveedores         │   LOTE_OUT         │  • Venta realizada     │
│  • Lotes               │                    │  • Utilidad estimada   │
│  • Caja                │   ② QR retorno     │                        │
│  • Liquidación         │ ◄───────────────── │                        │
│  • Reportes            │   LIQ_IN           │                        │
│                        │                    │                        │
│  BD local SQLite       │                    │  BD local SQLite       │
│  (maestra)             │                    │  (solo lote en viaje)  │
└────────────────────────┘                    └────────────────────────┘
```

> **Regla de oro del diseño:** la PC es la **dueña** de todos los datos. El celular es un recolector temporal. Nunca hay conflicto porque nunca editan el mismo registro.

---

## 2. Arquitectura en tres capas

### 2.1 Diagrama de capas

```
╔══════════════════════════════════════════════════════════════════╗
║                    CAPA DE PRESENTACIÓN                          ║
║  ┌────────────────────────┐    ┌────────────────────────┐        ║
║  │  OroControl.Escritorio │    │  OroControl.Movil      │        ║
║  │  (WPF / MVVM)          │    │  (.NET MAUI)           │        ║
║  │  Vistas · ViewModels   │    │  Vistas · ViewModels   │        ║
║  └────────────────────────┘    └────────────────────────┘        ║
╚══════════════════════════════════════════════════════════════════╝
                              │ (solo hacia abajo)
                              ▼
╔══════════════════════════════════════════════════════════════════╗
║                       CAPA DE NEGOCIO                            ║
║  OroControl.Negocio                                              ║
║  ┌──────────────────┐  ┌──────────────────┐  ┌────────────────┐  ║
║  │ Servicios        │  │ CalculadoraOro   │  │ Validadores    │  ║
║  │ (orquestación)   │  │ (fórmulas puras) │  │ (reglas)       │  ║
║  └──────────────────┘  └──────────────────┘  └────────────────┘  ║
║  ┌────────────────────────────────────────────────────────────┐  ║
║  │ ServicioPaquete — generación y lectura de paquetes QR      │  ║
║  └────────────────────────────────────────────────────────────┘  ║
╚══════════════════════════════════════════════════════════════════╝
                              │ (vía interfaces)
                              ▼
╔══════════════════════════════════════════════════════════════════╗
║                    CAPA DE ACCESO A DATOS                        ║
║  OroControl.AccesoDatos                                          ║
║  ┌──────────────────┐  ┌──────────────────┐  ┌────────────────┐  ║
║  │ ContextoOro      │  │ Repositorios     │  │ UnidadTrabajo  │  ║
║  │ (EF Core/SQLite) │  │ (IRepositorio<T>)│  │ (transacciones)│  ║
║  └──────────────────┘  └──────────────────┘  └────────────────┘  ║
╚══════════════════════════════════════════════════════════════════╝
                              │
                              ▼
╔══════════════════════════════════════════════════════════════════╗
║            ENTIDADES / COMÚN  (transversal, sin lógica)          ║
║  OroControl.Entidades · OroControl.Comun                         ║
╚══════════════════════════════════════════════════════════════════╝
```

### 2.2 Reglas de dependencia (no negociables)

| Regla | Por qué |
|---|---|
| Presentación **solo** conoce a Negocio | Si una vista usa el `DbContext` directamente, la capa de negocio deja de ser la única verdad y las reglas se duplican |
| Presentación **nunca** referencia AccesoDatos | Cambiar de SQLite a SQL Server no debe tocar ni una pantalla |
| Negocio habla con AccesoDatos **vía interfaces** (`IRepositorio<T>`) | Permite pruebas unitarias sin base de datos |
| AccesoDatos **no conoce** a Negocio ni a Presentación | Dependencia en un solo sentido, siempre hacia abajo |
| **Ningún cálculo** de dinero vive en Presentación | Si el margen se calcula en el code-behind, el móvil tendría que reimplementarlo y van a divergir |
| Entidades **sin lógica** y sin atributos de UI | Las comparten las tres capas y las dos aplicaciones |

### 2.3 Responsabilidad de cada capa

**Capa de Presentación.** Mostrar, capturar y validar formato (que el peso sea numérico, que la fecha exista). Nada más. No calcula gramos finos, no decide si un lote puede cerrarse, no arma consultas.

**Capa de Negocio.** Todas las fórmulas, todas las reglas, todas las transiciones de estado. Es la única capa que puede decir "este lote no se puede liquidar porque no tiene venta registrada". Es la capa que vale el proyecto.

**Capa de Acceso a Datos.** Guardar y traer. No valida reglas de negocio, no calcula. Solo persistencia y transacciones.

---

## 3. Estructura de la solución

```
OroControl.sln
│
├── 01-Presentacion/
│   ├── OroControl.Escritorio/          ← WPF (MVVM)
│   │   ├── Vistas/
│   │   │   ├── CompraView.xaml
│   │   │   ├── LoteView.xaml
│   │   │   ├── LiquidacionView.xaml
│   │   │   ├── CajaView.xaml
│   │   │   ├── ProveedorView.xaml
│   │   │   ├── ExportarQrView.xaml     ← genera QR salida
│   │   │   ├── ImportarQrView.xaml     ← lee QR retorno / modo manual
│   │   │   ├── CotizacionView.xaml     ← panel de la onza
│   │   │   ├── CotizacionPanel.xaml    ← control embebido en Nueva compra
│   │   │   └── GraficoCotizacionView.xaml  ← gráfico con zoom
│   │   ├── ViewModels/
│   │   ├── Controles/
│   │   └── App.xaml.cs                 ← registro de dependencias
│   │
│   └── OroControl.Movil/               ← .NET MAUI
│       ├── Vistas/
│       │   ├── EscanearLotePage.xaml   ← lee QR salida / modo manual
│       │   ├── GastoPage.xaml
│       │   ├── VentaPage.xaml
│       │   ├── ResumenPage.xaml        ← utilidad estimada
│       │   └── GenerarQrPage.xaml      ← muestra QR retorno
│       ├── ViewModels/
│       └── MauiProgram.cs
│
├── 02-Negocio/
│   └── OroControl.Negocio/
│       ├── Contratos/                  ← interfaces de servicios
│       │   ├── IServicioCompra.cs
│       │   ├── IServicioLote.cs
│       │   ├── IServicioVenta.cs
│       │   ├── IServicioGasto.cs
│       │   ├── IServicioLiquidacion.cs
│       │   ├── IServicioCaja.cs
│       │   ├── IServicioPaquete.cs
│       │   ├── IProveedorCotizacion.cs      ← fuente de precio (intercambiable)
│       │   ├── IServicioCotizacion.cs
│       │   └── IServicioSerieCotizacion.cs  ← datos del gráfico
│       ├── Servicios/
│       │   ├── ServicioCompra.cs
│       │   ├── ServicioLote.cs
│       │   ├── ServicioVenta.cs
│       │   ├── ServicioGasto.cs
│       │   ├── ServicioLiquidacion.cs
│       │   ├── ServicioCaja.cs
│       │   ├── ServicioPaquete.cs
│       │   ├── ServicioCotizacion.cs        ← cadena de respaldo y caché
│       │   ├── ServicioSerieCotizacion.cs   ← resolución según rango visible
│       │   ├── ServicioAgregacion.cs        ← ticks → velas
│       │   └── ServicioExposicion.cs        ← alertas de riesgo del lote
│       ├── Calculo/
│       │   └── CalculadoraOro.cs       ← ❤ corazón del sistema
│       ├── Validadores/
│       └── Excepciones/
│           └── ReglaNegocioException.cs
│
├── 03-AccesoDatos/
│   └── OroControl.AccesoDatos/
│       ├── Contexto/
│       │   ├── ContextoOro.cs          ← DbContext
│       │   └── Configuraciones/        ← Fluent API por entidad
│       ├── Contratos/
│       │   ├── IRepositorio.cs
│       │   ├── IRepositorioCompra.cs
│       │   ├── IRepositorioLote.cs
│       │   └── IUnidadDeTrabajo.cs
│       ├── Repositorios/
│       │   ├── RepositorioBase.cs
│       │   ├── RepositorioCompra.cs
│       │   └── RepositorioLote.cs
│       ├── UnidadDeTrabajo.cs
│       ├── Migraciones/
│       └── Respaldo/
│           └── ServicioRespaldo.cs     ← copia automática de la BD
│
├── 04-Transversal/
│   ├── OroControl.Entidades/
│   │   ├── Modelos/                    ← Compra, Lote, Venta, Gasto...
│   │   ├── Dtos/                       ← ResumenLoteDto, LiquidacionDto...
│   │   ├── Paquetes/                   ← PaqueteLoteSalida, PaqueteLiquidacion
│   │   └── Enums/                      ← EstadoLote, CategoriaGasto, MetodoLey
│   │
│   └── OroControl.Comun/
│       ├── Qr/
│       │   ├── GeneradorQr.cs
│       │   ├── LectorQr.cs
│       │   └── FragmentadorQr.cs       ← parte el paquete en varios QR
│       ├── Serializacion/
│       │   └── CompresorPaquete.cs     ← JSON → GZip → Base64
│       ├── Cotizaciones/
│       │   ├── ProveedorMetalCharts.cs ← implementación de API
│       │   ├── ProveedorRespaldo.cs    ← segunda API
│       │   ├── ProveedorManual.cs      ← ingreso a mano
│       │   └── ProveedorTipoCambio.cs  ← SUNAT / SBS
│       └── Seguridad/
│           └── CalculadorHash.cs
│
└── 05-Pruebas/
    ├── OroControl.Negocio.Pruebas/     ← ⚠ prioridad: CalculadoraOro
    └── OroControl.AccesoDatos.Pruebas/
```

### Referencias entre proyectos

```
Escritorio  ──► Negocio ──► AccesoDatos ──► Entidades
     │             │              │              ▲
     │             └──► Comun ────┴──────────────┘
     └──► Entidades (solo para DTOs de las vistas)

Movil       ──► Negocio ──► AccesoDatos ──► Entidades
     └──► Comun
```

> Ambas presentaciones **reutilizan las mismas capas**. La fórmula del margen se escribe una sola vez y las dos aplicaciones calculan idéntico. Esta es la razón principal para que la app de viaje sea MAUI y no una web.

---

## 4. Capa de Negocio en detalle

### 4.1 CalculadoraOro — funciones puras

Clase estática, sin base de datos, sin interfaz, sin fechas del sistema. Entra un número, sale un número. **Aquí se gana o se pierde el dinero, así que aquí van las pruebas unitarias.**

```csharp
namespace OroControl.Negocio.Calculo;

public static class CalculadoraOro
{
    public const decimal GRAMOS_POR_ONZA_TROY = 31.1035m;

    /// <summary>Convierte quilates a ley en milésimas (18K → 0.7500)</summary>
    public static decimal LeyDesdeQuilates(int quilates)
        => Math.Round(quilates / 24m, 4);

    /// <summary>Oro puro contenido en el material</summary>
    public static decimal GramosFinos(decimal pesoBruto, decimal ley)
        => Math.Round(pesoBruto * ley, 4);

    /// <summary>Lo que realmente pagaste por cada gramo de oro puro</summary>
    public static decimal CostoPorGramoFino(decimal montoPagado, decimal gramosFinos)
        => gramosFinos == 0 ? 0 : Math.Round(montoPagado / gramosFinos, 4);

    /// <summary>Precio internacional por gramo a partir de la onza troy</summary>
    public static decimal SpotPorGramo(decimal cotizacionOnzaUsd)
        => Math.Round(cotizacionOnzaUsd / GRAMOS_POR_ONZA_TROY, 4);

    /// <summary>Semáforo de compra: qué porcentaje del precio spot estás pagando</summary>
    public static decimal PorcentajeDelSpot(
        decimal costoPorGramoFino, decimal tipoCambio, decimal cotizacionOnzaUsd)
    {
        var spot = SpotPorGramo(cotizacionOnzaUsd);
        if (spot == 0 || tipoCambio == 0) return 0;
        return Math.Round((costoPorGramoFino / tipoCambio) / spot * 100m, 2);
    }

    /// <summary>Diferencia entre la ley que estimaste y la ley real del ensaye</summary>
    public static decimal DiferenciaLey(decimal gfEstimados, decimal gfReales)
        => Math.Round(gfReales - gfEstimados, 4);

    public static decimal Utilidad(decimal ingresoBruto, decimal gastos, decimal costoLote)
        => Math.Round(ingresoBruto - gastos - costoLote, 2);

    public static decimal MargenPorcentaje(decimal utilidad, decimal costoLote)
        => costoLote == 0 ? 0 : Math.Round(utilidad / costoLote * 100m, 2);

    /// <summary>Rentabilidad anualizada del ciclo — permite comparar contra otra inversión</summary>
    public static decimal RoiAnualizado(decimal margenPorcentaje, int diasCiclo)
    {
        if (diasCiclo <= 0) return 0;
        var m = (double)(margenPorcentaje / 100m);
        var roi = (Math.Pow(1 + m, 365.0 / diasCiclo) - 1) * 100;
        return Math.Round((decimal)roi, 2);
    }

    public static decimal GastoPorGramoFino(decimal gastos, decimal gramosFinosReales)
        => gramosFinosReales == 0 ? 0 : Math.Round(gastos / gramosFinosReales, 4);

    // ───── Conversiones de cotización (módulo de la onza) ─────

    /// <summary>Precio de un gramo fino en USD a partir de la onza troy</summary>
    public static decimal PrecioGramoFinoUsd(decimal precioOnzaUsd)
        => Math.Round(precioOnzaUsd / GRAMOS_POR_ONZA_TROY, 4);

    /// <summary>Precio de un gramo fino en moneda local</summary>
    public static decimal PrecioGramoFinoLocal(decimal precioOnzaUsd, decimal tipoCambio)
        => Math.Round(PrecioGramoFinoUsd(precioOnzaUsd) * tipoCambio, 4);

    /// <summary>Valor teórico a precio spot de un material con cierta ley</summary>
    public static decimal ValorSpotMaterial(
        decimal pesoBruto, decimal ley, decimal precioOnzaUsd, decimal tipoCambio)
        => Math.Round(GramosFinos(pesoBruto, ley)
                    * PrecioGramoFinoLocal(precioOnzaUsd, tipoCambio), 2);

    /// <summary>
    /// Precio máximo a pagar por GRAMO BRUTO para conservar un margen objetivo.
    /// margenObjetivo se expresa como fracción: 0.12 = 12 %.
    /// Esta es la cifra que se usa frente al proveedor.
    /// </summary>
    public static decimal PrecioMaximoPorGramoBruto(
        decimal ley, decimal precioOnzaUsd, decimal tipoCambio, decimal margenObjetivo)
        => Math.Round(ley
                    * PrecioGramoFinoLocal(precioOnzaUsd, tipoCambio)
                    * (1 - margenObjetivo), 4);

    /// <summary>Variación porcentual del spot entre dos momentos</summary>
    public static decimal VariacionSpot(decimal spotInicial, decimal spotActual)
        => spotInicial == 0 ? 0
         : Math.Round((spotActual - spotInicial) / spotInicial * 100m, 2);
}
```

### 4.2 Servicios — orquestación y reglas

```csharp
public interface IServicioCompra
{
    Task<ResultadoCompraDto> RegistrarAsync(NuevaCompraDto dto);
    Task<EvaluacionPrecioDto> EvaluarPrecioAsync(decimal costoGf, decimal tc, decimal spot);
    Task<IEnumerable<CompraDto>> ListarPorLoteAsync(int loteId);
}

public interface IServicioLote
{
    Task<Lote> ObtenerAbiertoAsync();
    Task<Lote> AbrirAsync();
    Task CerrarAsync(int loteId);          // Abierto → Cerrado
    Task MarcarEnViajeAsync(int loteId);   // Cerrado → EnViaje
    Task<ResumenLoteDto> ResumenAsync(int loteId);
}

public interface IServicioLiquidacion
{
    Task<LiquidacionDto> CalcularAsync(int loteId);
    Task<LiquidacionDto> ConfirmarAsync(int loteId);  // EnViaje → Liquidado
}

public interface IServicioPaquete
{
    Task<PaqueteLoteSalida> GenerarSalidaAsync(int loteId);
    Task<ResultadoImportacion> ImportarRetornoAsync(PaqueteLiquidacion paquete);
    Task<ResultadoImportacion> ImportarRetornoManualAsync(LiquidacionManualDto dto);
}
```

### 4.3 Reglas de negocio que la capa debe hacer cumplir

| # | Regla |
|---|---|
| R1 | Solo puede existir **un lote en estado Abierto** a la vez |
| R2 | Una compra siempre se asigna al lote abierto; si no hay, se crea uno |
| R3 | No se cierra un lote sin al menos una compra |
| R4 | `0 < ley ≤ 1`. Si viene en quilates, se convierte antes de persistir |
| R5 | `GramosFinos`, `MontoPagado` y `TipoCambio` se **congelan** al registrar. Jamás se recalculan con valores de hoy |
| R6 | Una compra registrada no se edita: se **anula** y se registra de nuevo (trazabilidad) |
| R7 | No se liquida un lote sin venta registrada |
| R8 | Toda operación que mueve dinero genera su `CajaMovimiento` en la **misma transacción** |
| R9 | Importar dos veces el mismo paquete **no duplica** nada (idempotencia por código de lote + hash) |
| R10 | Si el saldo de caja no alcanza para una compra, se advierte pero no se bloquea (puede haber efectivo fuera del sistema) |

### 4.4 Ciclo de vida del lote

```
  ┌─────────┐  Cerrar   ┌─────────┐  Generar QR  ┌──────────┐
  │ ABIERTO │──────────►│ CERRADO │─────────────►│ EN VIAJE │
  └─────────┘           └─────────┘              └──────────┘
       ▲                                               │
       │                                               │ Importar
       │                                               │ retorno
  Nueva compra                                         ▼
  sin lote abierto                              ┌─────────────┐
                                                │  LIQUIDADO  │
                                                └─────────────┘
```

Las transiciones viven **solo** en `ServicioLote`. Ninguna vista cambia un estado directamente.

---

## 5. Capa de Acceso a Datos

### 5.1 Patrón

**Repositorio + Unidad de Trabajo** sobre EF Core con proveedor SQLite.

```csharp
public interface IRepositorio<T> where T : class
{
    Task<T?> ObtenerPorIdAsync(int id);
    Task<IEnumerable<T>> ListarAsync(Expression<Func<T, bool>>? filtro = null);
    Task AgregarAsync(T entidad);
    void Actualizar(T entidad);
    void Eliminar(T entidad);
}

public interface IUnidadDeTrabajo : IDisposable
{
    IRepositorioCompra Compras { get; }
    IRepositorioLote Lotes { get; }
    IRepositorio<Venta> Ventas { get; }
    IRepositorio<Gasto> Gastos { get; }
    IRepositorio<Proveedor> Proveedores { get; }
    IRepositorio<CajaMovimiento> Caja { get; }

    Task<int> GuardarCambiosAsync();
    Task EjecutarEnTransaccionAsync(Func<Task> operacion);
}
```

`EjecutarEnTransaccionAsync` es la que garantiza R8: compra y movimiento de caja se guardan juntos o no se guarda ninguno.

### 5.2 Base de datos

| Aspecto | Decisión |
|---|---|
| Motor | **SQLite** — archivo único, cero instalación, respaldo = copiar un archivo |
| Ubicación | `%LOCALAPPDATA%\OroControl\orocontrol.db` (nunca en carpeta sincronizada de Drive) |
| Migraciones | EF Core Migrations, aplicadas al iniciar la app |
| Decimales | SQLite no tiene `DECIMAL` nativo. Configurar conversión explícita y **redondear siempre en la capa de negocio** |
| Concurrencia | Un solo usuario — no hace falta bloqueo optimista por ahora |

### 5.3 Respaldo automático — requisito, no mejora

`ServicioRespaldo` se ejecuta al cerrar la aplicación y una vez al día:

1. Copia `orocontrol.db` a `...\Respaldos\orocontrol_yyyyMMdd_HHmm.db`
2. Conserva los últimos 30 respaldos, borra los anteriores
3. Copia adicional a una carpeta de Google Drive / OneDrive

> ⚠️ **Nunca** pongas el archivo `.db` activo dentro de una carpeta sincronizada en la nube. La sincronización no entiende transacciones y corrompe la base. Lo que se copia a la nube es el **respaldo cerrado**, no la base en uso.

---

## 6. Módulo de traspaso: QR + modo manual

### 6.1 Principio de diseño

> **El QR es el camino rápido. El modo manual es el camino garantizado.**
> Toda pantalla que lee un QR tiene, debajo, un botón "Ingresar manualmente". Sin excepción.

Si la cámara falla, si el QR no enfoca, si saliste de viaje antes de exportar: el sistema sigue funcionando. Un sistema que se bloquea por un paso previo se abandona al tercer viaje.

### 6.2 Flujo completo

```
 ┌────────────────────── ANTES DEL VIAJE ──────────────────────┐
 │                                                              │
 │  PC: cerrar lote → "Exportar para viaje"                     │
 │       ↓                                                      │
 │  Genera PaqueteLoteSalida → JSON → GZip → Base64 → QR        │
 │       ↓                                                      │
 │  Pantalla muestra:  [QR]  +  datos legibles para modo manual │
 │       ↓                                                      │
 │  Celular: escanear QR   ──o──   escribir código de lote,     │
 │                                  costo y gramos finos a mano │
 │       ↓                                                      │
 │  PC marca el lote EN VIAJE                                   │
 └──────────────────────────────────────────────────────────────┘

 ┌──────────────────── DURANTE EL VIAJE ───────────────────────┐
 │  Celular, sin internet:                                      │
 │   • Registrar gastos a medida que ocurren                    │
 │   • Registrar venta: ley real, precio/gf, comprobante        │
 │   • Ver utilidad estimada EN EL MOMENTO  ← sirve al negociar │
 └──────────────────────────────────────────────────────────────┘

 ┌───────────────────── AL REGRESAR ───────────────────────────┐
 │  Celular: "Generar QR de retorno" → muestra QR               │
 │       ↓                                                      │
 │  PC: leer con webcam  ──o──  "Ingresar liquidación manual"   │
 │                                (formulario con los mismos    │
 │                                 campos, leídos de la pantalla)│
 │       ↓                                                      │
 │  Valida hash + idempotencia → importa gastos y venta         │
 │       ↓                                                      │
 │  Calcula liquidación → lote LIQUIDADO → actualiza caja       │
 └──────────────────────────────────────────────────────────────┘
```

### 6.3 Formato de los paquetes

Claves cortas para que el payload entre en un solo QR.

**Paquete de salida (PC → Celular)**

```json
{
  "t": "LOTE_OUT",
  "v": 1,
  "l": "LT-2026-014",
  "f": "2026-11-15",
  "pb": 152.4300,
  "gfe": 138.2100,
  "ct": 48750.00,
  "m": "PEN",
  "tc": 3.7520,
  "cgf": 352.6500,
  "sp": 3885.40,
  "h": "a1b2c3d4"
}
```

**Paquete de retorno (Celular → PC)**

```json
{
  "t": "LIQ_IN",
  "v": 1,
  "l": "LT-2026-014",
  "vt": {
    "f": "2026-11-22",
    "cp": "PLANTA-01",
    "pe": 152.1000,
    "lr": 0.9035,
    "pgf": 398.5000,
    "m": "PEN",
    "tc": 3.7610,
    "cmp": "F001-1234"
  },
  "gs": [
    { "c": 1, "mo": 120.00, "d": "Pasaje ida" },
    { "c": 2, "mo": 90.00,  "d": "Viaticos" },
    { "c": 4, "mo": 80.00,  "d": "Ensaye" }
  ],
  "h": "e5f6g7h8"
}
```

### 6.4 Tubería de codificación

```
Objeto  →  JSON compacto  →  GZip  →  Base64  →  QR (ECC nivel M)
```

Un QR admite alrededor de 2–3 KB. Con compresión, un lote con diez gastos entra holgado en uno solo.

**Si el paquete excede la capacidad**, `FragmentadorQr` lo parte y antepone una cabecera a cada fragmento:

```
OC|1|3|LIQ_IN|LT-2026-014|<fragmento base64>
   │ │
   │ └── total de fragmentos
   └──── número de este fragmento
```

El lector acumula fragmentos hasta completar el total, los ordena, los concatena y recién ahí descomprime. Muestra en pantalla "2 de 3 leídos" para que sepas si falta alguno.

### 6.5 Validación e idempotencia

| Control | Implementación |
|---|---|
| Integridad | Hash SHA-256 truncado (`h`) calculado sobre el JSON sin ese campo. Si no coincide, se rechaza |
| Versión | Campo `v`. Si la PC tiene una versión de formato mayor que la app, avisa en vez de fallar raro |
| Idempotencia | Tabla `PaqueteImportado (Hash, Tipo, Lote, FechaImportacion)`. Si el hash ya existe, informa "ya importado" y no duplica |
| Estado | Solo se acepta `LIQ_IN` para un lote en estado `EnViaje` |
| Coherencia | Si el peso entregado difiere del peso bruto del lote en más de un umbral configurable, advierte antes de confirmar |

### 6.6 Modo manual — cómo se ve

**En el celular (recibir el lote):** tres campos nada más — código de lote, costo total, gramos finos estimados. Los lees de la pantalla de la PC o de una hoja impresa. Con eso el celular ya puede calcular la utilidad estimada durante el viaje.

**En la PC (recibir la liquidación):** un formulario idéntico al de la app — fecha, comprador, peso entregado, ley real, precio por gramo fino, comprobante, y la grilla de gastos. Tipeas lo que ves en la pantalla del celular. Son dos minutos.

**Degradación extrema:** si ni siquiera recibiste el lote en el celular, la app permite registrar gastos escribiendo el código de lote a mano. Al volver, la PC los asocia igual.

### 6.7 Bibliotecas sugeridas

| Función | Biblioteca |
|---|---|
| Generar QR (escritorio y móvil) | **QRCoder** |
| Leer QR con cámara (MAUI) | **ZXing.Net.MAUI** |
| Leer QR con webcam (WPF) | **ZXing.Net** + captura de video |
| Compresión | `System.IO.Compression.GZipStream` (nativo) |
| Serialización | `System.Text.Json` (nativo) |

---

## 7. Módulo de Cotización

### 7.1 Qué resuelve y qué no

| Sí hace | No hace |
|---|---|
| Mostrar el precio de la onza troy en tiempo casi real | **Predecir** si el oro va a subir o bajar |
| Convertir onza → gramo fino → moneda local | Recomendar cuándo comprar o vender |
| Calcular el precio máximo a pagar para un margen objetivo | Sustituir tu criterio |
| Medir qué porcentaje del spot estás pagando | |
| Avisar cuánto se movió el spot desde que abriste el lote | |
| Graficar el histórico con zoom | |

> ⚠️ **Advertencia de diseño.** El módulo **informa, no pronostica**. No existe ningún indicador —ni en este sistema ni en ninguna plataforma— que diga si el oro va a subir o bajar. Lo que publican las casas de análisis son opiniones y objetivos de precio, y las encuestas de sentimiento son votaciones, no modelos. Ninguna pantalla de este sistema debe sugerir una dirección futura del precio.

### 7.2 Pantalla: Cotización de la onza

Pantalla principal del módulo, y además control embebido en *Nueva compra*.

```
┌────────────────────────────────────────────────────────────┐
│  COTIZACIÓN DEL ORO                   15/11/2026  17:35:02 │
│                                                            │
│        3 885,40 USD / oz troy          ▲ +7,00   +0,18 %   │
│        BID 3 883,40      ASK 3 885,40                      │
│  ────────────────────────────────────────────────────────  │
│        124,92  USD / gramo fino                            │
│        S/ 468,45  / gramo fino          TC  3,750          │
│  ────────────────────────────────────────────────────────  │
│   CALCULADORA RÁPIDA                                       │
│     Peso bruto  [   152,43 ] g      Ley [ 0,900 ] (21,6 K) │
│     ───────────────────────────────────────────────        │
│     Gramos finos            137,1870 g                     │
│     Valor spot              S/ 64 254,16                   │
│     Máx. a pagar / g bruto  S/ 370,86    (margen 12 %)     │
│  ────────────────────────────────────────────────────────  │
│  Fuente: MetalCharts · hace 2 min      ● En línea          │
│  [ Actualizar ]   [ Ingresar a mano ]   [ Ver gráfico ]    │
└────────────────────────────────────────────────────────────┘
```

**El campo que más vas a usar es "Máx. a pagar / g bruto".** Ingresas la ley que estimaste y el margen que quieres, y la pantalla te dice el precio tope que puedes ofrecer por gramo bruto. Es la cifra que necesitas frente al proveedor, no el precio de la onza.

**Indicador de frescura.** Junto a la fuente va un semáforo:

| Estado | Condición |
|---|---|
| ● Verde — En línea | Dato de menos de 15 minutos |
| ● Ámbar — Desactualizado | Entre 15 minutos y 6 horas |
| ● Rojo — Sin conexión | Más de 6 horas, o ingreso manual |

Nunca se oculta un dato viejo haciéndolo pasar por actual.

### 7.3 Integración con la pantalla de compra

El panel va **embebido**, no en ventana aparte. Mientras escribes peso, ley y precio ofrecido, al costado se actualiza:

```
  Pagas:  S/ 352,65 / g fino   →   94,1 % del spot
  Tu promedio últimos 30 días: 90,3 %        ⚠ por encima
```

Esa comparación contra tu propio promedio histórico es el semáforo de compra. No te dice si el oro va a subir: te dice si **hoy estás pagando más caro que de costumbre**, que es información verificable y accionable.

### 7.4 Arquitectura del módulo

```
PRESENTACIÓN   CotizacionPanel · CotizacionView · GraficoCotizacionView
                     │
NEGOCIO        IServicioCotizacion ─── ServicioCotizacion
               IServicioSerieCotizacion ─ ServicioSerieCotizacion
               ServicioAgregacion · ServicioExposicion
               CalculadoraOro (conversiones puras)
                     │                           │
               IProveedorCotizacion        IRepositorio<CotizacionTick>
                     │                           │
COMÚN          ProveedorMetalCharts        ACCESO A DATOS
               ProveedorRespaldo           CotizacionTick
               ProveedorManual             CotizacionAgregada
               ProveedorTipoCambio         CotizacionDiaria
```

La presentación **nunca** llama a la API. Pide a `IServicioCotizacion` y éste decide de dónde sale el dato.

### 7.5 Contratos

```csharp
public interface IProveedorCotizacion
{
    string Nombre { get; }
    int Prioridad { get; }                       // 1 = primera opción
    Task<CotizacionDto?> ObtenerActualAsync(CancellationToken ct = default);
}

public interface IServicioCotizacion
{
    /// <summary>Precio vigente con su origen y antigüedad. Nunca lanza por falta de red.</summary>
    Task<CotizacionVigenteDto> ObtenerVigenteAsync();

    /// <summary>Fuerza consulta a la fuente, ignorando caché.</summary>
    Task<CotizacionVigenteDto> RefrescarAsync();

    /// <summary>Registra un precio ingresado a mano por el usuario.</summary>
    Task<CotizacionVigenteDto> RegistrarManualAsync(decimal onzaUsd, decimal tipoCambio);

    /// <summary>Cotización usada el día de una compra, para cálculos históricos.</summary>
    Task<CotizacionDiaria?> ObtenerDeFechaAsync(DateTime fecha);
}

public interface IServicioSerieCotizacion
{
    Task<IReadOnlyList<VelaDto>> ObtenerAsync(
        DateTime desde, DateTime hasta, Resolucion resolucion);

    Resolucion ResolucionRecomendada(TimeSpan rangoVisible);
}
```

```csharp
public record CotizacionVigenteDto(
    decimal OnzaUsd,
    decimal? Bid,
    decimal? Ask,
    decimal VariacionDia,
    decimal VariacionDiaPorcentaje,
    decimal TipoCambio,
    DateTime FechaHora,
    string Fuente,
    EstadoFrescura Frescura);

public record VelaDto(
    DateTime FechaHora,
    decimal Apertura, decimal Maximo, decimal Minimo, decimal Cierre);

public enum Resolucion { M1, M5, M15, H1, H4, D1, S1, MES1 }
public enum EstadoFrescura { EnLinea, Desactualizado, SinConexion }
public enum OrigenCotizacion { Api = 1, Manual = 2, Cache = 3 }
```

### 7.6 Cadena de respaldo

`ServicioCotizacion` intenta en orden y se queda con el primero que responda:

```
1. Caché en memoria        (si tiene menos de 5 min)
2. Proveedor principal     (API, timeout 5 s)
3. Proveedor de respaldo   (segunda API, timeout 5 s)
4. Último tick guardado    (marcado como Desactualizado)
5. Ingreso manual          (el usuario escribe lo que ve en kitco.com)
```

**El sistema nunca se bloquea por falta de cotización.** Una compra puede registrarse sin precio spot; el campo queda nulo y el `% del spot` simplemente no se calcula para esa operación. Mismo principio que el modo manual del QR.

### 7.7 Fuentes de datos

| Fuente | Qué entrega | Plan |
|---|---|---|
| **MetalCharts** `/v1/prices` | Spot, bid, ask, variación 24 h, máximo y mínimo | Gratuito |
| **MetalCharts** `/v1/currency` | Tipos de cambio en vivo | Gratuito |
| **Metals-API** | Actual, histórico, series de tiempo, OHLC, bid/ask | Gratuito limitado |
| **Eulerpool** | Clave gratuita, 100 000 peticiones al mes | Gratuito |
| **SUNAT / SBS** | Tipo de cambio oficial en soles | Público |

**Kitco queda descartado como fuente programática.** No ofrece API pública gratuita y el acceso automatizado a su sitio está sujeto a sus Términos de Uso. Sus widgets gratuitos son para páginas web, no para una aplicación WPF. Kitco sirve como **referencia visual para el ingreso manual**: el usuario mira la página y escribe el número.

### 7.8 Captura y almacenamiento de ticks

> **Implementar desde la Fase 1, aunque el gráfico llegue mucho después.** Los datos históricos por minuto son de pago casi en todas partes. Si empiezas a guardar los tuyos desde el primer día, cuando construyas el gráfico ya tendrás serie propia y gratuita.

Un sondeo cada 5 minutos con la aplicación abierta son unos 100 a 120 registros diarios. Es despreciable para SQLite.

```sql
CREATE TABLE CotizacionTick (
    Id         INTEGER PRIMARY KEY AUTOINCREMENT,
    FechaHora  TEXT    NOT NULL,          -- ISO 8601 UTC
    OnzaUsd    TEXT    NOT NULL,
    Bid        TEXT,
    Ask        TEXT,
    TipoCambio TEXT,
    Fuente     TEXT    NOT NULL,
    Origen     INTEGER NOT NULL           -- 1 Api  2 Manual  3 Cache
);
CREATE INDEX IX_Tick_Fecha ON CotizacionTick(FechaHora);

CREATE TABLE CotizacionAgregada (
    Id         INTEGER PRIMARY KEY AUTOINCREMENT,
    Resolucion INTEGER NOT NULL,          -- enum Resolucion
    FechaHora  TEXT    NOT NULL,          -- inicio del período
    Apertura   TEXT    NOT NULL,
    Maximo     TEXT    NOT NULL,
    Minimo     TEXT    NOT NULL,
    Cierre     TEXT    NOT NULL,
    Muestras   INTEGER NOT NULL           -- ticks que formaron la vela
);
CREATE UNIQUE INDEX IX_Agr_ResFecha
    ON CotizacionAgregada(Resolucion, FechaHora);

CREATE TABLE CotizacionDiaria (
    Fecha      TEXT PRIMARY KEY,          -- yyyy-MM-dd
    OnzaUsd    TEXT NOT NULL,             -- cierre del día
    TipoCambio TEXT NOT NULL,
    Origen     INTEGER NOT NULL
);
```

**Distinción importante entre las tres tablas:**

| Tabla | Para qué | Quién la usa |
|---|---|---|
| `CotizacionTick` | Dato crudo tal como llegó | Agregación |
| `CotizacionAgregada` | Velas para dibujar | Solo el gráfico |
| `CotizacionDiaria` | Cierre oficial del día | **Cálculos contables** — es la que congela cada compra |

Los cálculos históricos de un lote **nunca** dependen de la API ni de `CotizacionAgregada`. Si mañana cambias de proveedor de datos o se te acaba el plan gratuito, los lotes de hace seis meses siguen liquidando igual.

### 7.9 Agregación multi-resolución

`ServicioAgregacion` corre al iniciar la aplicación y luego cada hora. Toma los ticks nuevos y construye o actualiza velas en cada nivel.

```csharp
public static TimeSpan Duracion(Resolucion r) => r switch
{
    Resolucion.M1   => TimeSpan.FromMinutes(1),
    Resolucion.M5   => TimeSpan.FromMinutes(5),
    Resolucion.M15  => TimeSpan.FromMinutes(15),
    Resolucion.H1   => TimeSpan.FromHours(1),
    Resolucion.H4   => TimeSpan.FromHours(4),
    Resolucion.D1   => TimeSpan.FromDays(1),
    Resolucion.S1   => TimeSpan.FromDays(7),
    Resolucion.MES1 => TimeSpan.FromDays(30),
    _ => throw new ArgumentOutOfRangeException(nameof(r))
};
```

Cada vela se arma con: apertura = primer tick del período, máximo y mínimo = extremos, cierre = último tick, muestras = cantidad de ticks. Si un período no tiene ticks, **no se inventa la vela**: el gráfico muestra el hueco.

**Política de retención:** los ticks crudos se conservan 90 días y luego se eliminan, porque las velas ya los resumen. Las velas se conservan indefinidamente — ocupan muy poco.

### 7.10 Gráfico con zoom

**Librería recomendada:** ScottPlot (licencia MIT) por rendimiento con muchos puntos y zoom nativo con rueda. Alternativa estética: LiveCharts2.

**Selección de resolución según el rango visible:**

| Rango visible | Resolución | Puntos aprox. |
|---|---|---|
| menos de 6 h | M1 | ~360 |
| 6 h – 2 días | M15 | ~192 |
| 2 días – 2 semanas | H1 | ~336 |
| 2 semanas – 6 meses | D1 | ~180 |
| 6 meses – 5 años | S1 | ~260 |
| más de 5 años | MES1 | 60+ |

**Regla:** mantener entre 300 y 1 000 puntos visibles. Bajo 300 se sube de resolución; sobre 1 000 se baja.

```csharp
private void OnMouseWheel(object sender, MouseWheelEventArgs e)
{
    var factor = e.Delta > 0 ? 0.8 : 1.25;
    _rangoVisible = _rangoVisible.EscalarAlrededorDe(PosicionCursor(e), factor);

    var nueva = _servicioSerie.ResolucionRecomendada(_rangoVisible.Duracion);
    if (nueva != _resolucionActual)
    {
        _resolucionActual = nueva;
        _debounce.Reiniciar(150);   // evita 20 consultas por un giro rápido
    }
    Redibujar();
}
```

El *debounce* de 150 ms es obligatorio: sin él, un giro rápido de rueda dispara una consulta a la base por cada paso.

**Elementos visuales de la vista intradía**, siguiendo la convención de las plataformas del rubro:

- Línea punteada horizontal en el **cierre del día anterior**
- Serie en verde por encima de esa línea, en rojo por debajo
- Marcas de máximo y mínimo del período visible
- Eje de tiempo que cambia de formato según la resolución (`HH:mm` · `dd MMM` · `MMM yyyy`)

**Limitación honesta que debe constar:** "tiempo real" aquí significa el intervalo de sondeo, no tick a tick. Las fuentes gratuitas refrescan cada varios minutos. El gráfico de minutos solo tendrá datos **desde el día en que empieces a guardar ticks** — hacia atrás no hay nada, salvo que compres histórico intradía.

### 7.11 Alertas derivadas: exposición del lote

Esto es lo que convierte el módulo en algo que genera dinero y no solo en un adorno.

`ServicioExposicion` compara el spot actual contra el spot promedio ponderado de las compras del lote abierto:

```
Lote LT-2026-014 · 9 días abierto
Spot promedio de compra:  3 952,10 USD/oz
Spot actual:              3 885,40 USD/oz      ▼ −1,69 %
Margen teórico:           11,2 %  →  8,4 %
Punto de equilibrio:      S/ 389,20 / gramo fino
```

Tres alertas configurables:

| Alerta | Condición por defecto |
|---|---|
| Caída de exposición | El spot cae más de 2 % respecto al promedio de compra del lote |
| Lote añejo | El lote lleva más de N días abierto |
| Cerca del equilibrio | El precio de venta estimado se acerca al punto de equilibrio |

> Ninguna de estas alertas pronostica. Todas describen **dónde estás parado hoy**, que es exactamente lo que el cuaderno no puede decirte.

### 7.12 Reglas de negocio del módulo

| # | Regla |
|---|---|
| C1 | La cotización usada en una compra se **congela** en el registro. Jamás se recalcula con el precio de hoy |
| C2 | Una compra puede registrarse **sin** cotización. El `% del spot` queda sin calcular, no se bloquea la operación |
| C3 | Toda cotización mostrada lleva su antigüedad y su fuente visibles |
| C4 | El ingreso manual siempre está disponible, con cualquier estado de red |
| C5 | Un tick manual se marca con `Origen = Manual` y nunca se confunde con dato de API |
| C6 | Sin ticks en un período, no se genera vela. No se interpola |
| C7 | Ninguna pantalla muestra proyección, tendencia futura ni recomendación de compra o venta |
| C8 | El tipo de cambio se obtiene y se congela junto con la cotización, en la misma operación |

### 7.13 Trabajo futuro: modelo predictivo

Fuera del alcance de este sistema. Se registra aquí lo evaluado para que la decisión quede documentada.

**Enfoques técnicos posibles:** series de tiempo clásicas (ARIMA, y **GARCH** para volatilidad), ML tabular (XGBoost, LightGBM con variables rezagadas), deep learning (LSTM, GRU, N-BEATS, Temporal Fusion Transformer), y análisis de sentimiento sobre noticias y comunicados de la Fed con modelos tipo FinBERT, o *event study* sobre fechas del FOMC.

**Variables relevantes:** índice del dólar (DXY), tasa de interés real (rendimiento de TIPS), bono del Tesoro a 10 años, VIX, compras de bancos centrales, flujos de ETFs. El oro es en buena medida el espejo de la tasa real y del dólar.

**Condición de aceptación, no negociable:** todo modelo debe compararse contra el **pronóstico ingenuo** ("mañana vale lo mismo que hoy") fuera de muestra. Si no lo supera, se descarta. A corto plazo el precio del oro se comporta muy cerca de un paseo aleatorio y la mayoría de los modelos publicados no superan ese baseline.

**Planteamiento recomendado si se retoma:** no intentar predecir dirección, sino pronosticar **volatilidad a 7–10 días** (tu horizonte real de exposición), o estimar la **probabilidad de que el spot caiga más de X % antes de vender el lote**. Ambos son abordables, validables y sí sirven para decidir cuándo cerrar un lote. "¿Va a subir?" no lo es.

---

## 8. Modelo de datos

```
Proveedor ──< Compra >── Lote ──< Gasto
                          │
                          └──< Venta >── Comprador

CajaMovimiento · PaqueteImportado
CotizacionTick · CotizacionAgregada · CotizacionDiaria   → DDL en §7.8
```

```sql
-- SQLite

CREATE TABLE Proveedor (
    Id            INTEGER PRIMARY KEY AUTOINCREMENT,
    Nombre        TEXT    NOT NULL,
    Documento     TEXT,
    Telefono      TEXT,
    Zona          TEXT,
    CodigoReinfo  TEXT,
    Confiable     INTEGER NOT NULL DEFAULT 1,
    Observacion   TEXT
);

CREATE TABLE Lote (
    Id             INTEGER PRIMARY KEY AUTOINCREMENT,
    Codigo         TEXT    NOT NULL UNIQUE,
    FechaApertura  TEXT    NOT NULL,
    FechaCierre    TEXT,
    Estado         INTEGER NOT NULL,   -- 1 Abierto 2 Cerrado 3 EnViaje 4 Liquidado
    Observacion    TEXT
);

CREATE TABLE Compra (
    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
    LoteId            INTEGER NOT NULL REFERENCES Lote(Id),
    ProveedorId       INTEGER NOT NULL REFERENCES Proveedor(Id),
    Fecha             TEXT    NOT NULL,
    PesoBruto         TEXT    NOT NULL,   -- decimal como TEXT, convertido por EF
    Ley               TEXT    NOT NULL,
    MetodoLey         INTEGER NOT NULL,   -- 1 Toque 2 Acido 3 Densidad 4 Ensaye
    PrecioPorGramo    TEXT    NOT NULL,
    Moneda            TEXT    NOT NULL,
    TipoCambio        TEXT    NOT NULL,
    CotizacionOnzaUsd TEXT,
    MontoPagado       TEXT    NOT NULL,
    GramosFinos       TEXT    NOT NULL,   -- calculado y congelado al registrar
    CostoPorGramoFino TEXT    NOT NULL,
    Anulada           INTEGER NOT NULL DEFAULT 0,
    FotoRuta          TEXT,
    Observacion       TEXT
);

CREATE TABLE Venta (
    Id                 INTEGER PRIMARY KEY AUTOINCREMENT,
    LoteId             INTEGER NOT NULL REFERENCES Lote(Id),
    CompradorId        INTEGER NOT NULL REFERENCES Comprador(Id),
    Fecha              TEXT    NOT NULL,
    PesoEntregado      TEXT    NOT NULL,
    LeyReal            TEXT    NOT NULL,
    GramosFinosReales  TEXT    NOT NULL,
    PrecioPorGramoFino TEXT    NOT NULL,
    Moneda             TEXT    NOT NULL,
    TipoCambio         TEXT    NOT NULL,
    IngresoBruto       TEXT    NOT NULL,
    NumeroComprobante  TEXT,
    OrigenRegistro     INTEGER NOT NULL   -- 1 Escritorio 2 QR 3 Manual
);

CREATE TABLE Gasto (
    Id             INTEGER PRIMARY KEY AUTOINCREMENT,
    LoteId         INTEGER NOT NULL REFERENCES Lote(Id),
    Fecha          TEXT    NOT NULL,
    Categoria      INTEGER NOT NULL,  -- 1 Pasaje 2 Viatico 3 Hospedaje 4 Ensaye
                                      -- 5 Fundicion 6 Comision 7 Transferencia
                                      -- 8 Seguridad 9 Otro
    Descripcion    TEXT,
    Monto          TEXT    NOT NULL,
    Moneda         TEXT    NOT NULL,
    TipoCambio     TEXT    NOT NULL,
    OrigenRegistro INTEGER NOT NULL
);

CREATE TABLE CajaMovimiento (
    Id           INTEGER PRIMARY KEY AUTOINCREMENT,
    Fecha        TEXT    NOT NULL,
    Tipo         INTEGER NOT NULL,  -- 1 Aporte 2 Retiro 3 Compra 4 Venta 5 Gasto
    ReferenciaId INTEGER,
    Monto        TEXT    NOT NULL,
    Saldo        TEXT    NOT NULL,
    Glosa        TEXT
);

CREATE TABLE PaqueteImportado (
    Id               INTEGER PRIMARY KEY AUTOINCREMENT,
    Hash             TEXT NOT NULL UNIQUE,
    Tipo             TEXT NOT NULL,
    CodigoLote       TEXT NOT NULL,
    FechaImportacion TEXT NOT NULL
);
```

> **Nota sobre decimales:** SQLite no tiene tipo decimal exacto. Guardar como `TEXT` con conversión en EF Core evita el error de punto flotante. Nunca uses `REAL` para montos.

---

## 9. Pantallas

### Escritorio

| Pantalla | Contenido |
|---|---|
| **Inicio** | Saldo de caja, lote abierto (compras, gramos finos, capital invertido), alertas de exposición |
| **Cotización** | Panel de la onza, conversiones a gramo fino, calculadora rápida, precio máximo a pagar (§7.2) |
| **Gráfico de cotización** | Histórico con zoom de rueda y resolución automática (§7.10) |
| **Nueva compra** | 6 campos + panel de cotización embebido. Calcula gramos finos, costo/gf y % del spot mientras escribes |
| **Lote actual** | Grilla de compras, totales, botón Cerrar lote |
| **Exportar viaje** | QR grande + datos legibles para modo manual + opción de imprimir |
| **Importar liquidación** | Lector por webcam + botón "Ingresar manualmente" |
| **Liquidación** | Costo, ingreso, gastos, **utilidad, margen %, ROI**, diferencia de ley |
| **Proveedores** | Ficha con historial y diferencia de ley acumulada |
| **Caja** | Movimientos, aportes, retiros, saldo |
| **Reportes** | Lotes cerrados, evolución del margen, ranking de proveedores, exportar a Excel |

### Móvil

| Pantalla | Contenido |
|---|---|
| **Recibir lote** | Escanear QR · Ingresar manualmente. Trae el spot del día del cierre (campo `sp`) |
| **Gastos** | Lista + botón grande de agregar. Categoría y monto en dos toques |
| **Venta** | Peso entregado, ley real, precio/gf, TC, comprobante |
| **Resumen** | Utilidad estimada en tiempo real — la pantalla que miras al negociar. Usa el spot que viajó en el paquete |
| **Generar retorno** | QR de liquidación + vista legible para tipear en la PC |

---

## 10. Pruebas

La única capa que **debe** tener pruebas unitarias desde el día uno es `CalculadoraOro`. Son funciones puras, se prueban en minutos y protegen tu dinero.

```csharp
[Theory]
[InlineData(100.0000, 0.7500,  75.0000)]
[InlineData(152.4300, 0.9000, 137.1870)]
[InlineData(  0.5000, 0.9990,   0.4995)]
public void GramosFinos_CalculaCorrectamente(decimal peso, decimal ley, decimal esperado)
    => Assert.Equal(esperado, CalculadoraOro.GramosFinos(peso, ley));

[Fact]
public void CostoPorGramoFino_ConGramosFinosCero_NoLanzaExcepcion()
    => Assert.Equal(0m, CalculadoraOro.CostoPorGramoFino(1000m, 0m));
```

Casos obligatorios: división por cero, ley fuera de rango, redondeos, ROI con ciclo de un día, liquidación con utilidad negativa.

En segundo lugar: `ServicioPaquete`, con una prueba de ida y vuelta (generar → comprimir → QR → leer → descomprimir → comparar) y una de importación duplicada.

En tercer lugar, el módulo de cotización:

```csharp
[Fact]
public void PrecioGramoFino_ConvierteOnzaCorrectamente()
    => Assert.Equal(124.9215m, CalculadoraOro.PrecioGramoFinoUsd(3885.40m), 3);

[Fact]
public async Task ServicioCotizacion_SinRed_DevuelveUltimoTickComoDesactualizado()
{
    var servicio = CrearServicioConProveedoresCaidos();
    var r = await servicio.ObtenerVigenteAsync();
    Assert.Equal(EstadoFrescura.Desactualizado, r.Frescura);  // no lanza excepción
}

[Fact]
public void Agregacion_PeriodoSinTicks_NoGeneraVela()
{ /* C6: no se interpola */ }
```

Casos obligatorios del módulo: caída de todos los proveedores, cotización nula en una compra (regla C2), vela con un solo tick, cambio de resolución en los límites exactos de la tabla de §7.10.

---

## 11. Hoja de ruta

| Fase | Entregable | Estimado |
|---|---|---|
| **0** | Plantilla Excel con las fórmulas, para dejar el cuaderno **esta semana** | 1 día |
| **1** | Entidades + AccesoDatos + `CalculadoraOro` con pruebas. **Incluye crear `CotizacionTick` desde ya** | 3–4 días |
| **2** | Servicios de negocio (compra, lote, caja) | 3 días |
| **3** | Escritorio: compras, lote, proveedores, caja | 1 semana |
| **4** | **Módulo de cotización**: panel de la onza, conversiones, calculadora rápida, cadena de respaldo, ingreso manual y captura de ticks | 3–4 días |
| **5** | Módulo QR: generación, lectura, fragmentación, idempotencia | 4–5 días |
| **6** | App móvil MAUI: gastos, venta, resumen, QR | 1 semana |
| **7** | Liquidación, reportes, exportación a Excel | 4 días |
| **8** | Agregación multi-resolución + gráfico con zoom | 4–5 días |
| **9** | Alertas de exposición del lote | 2 días |
| **10** | Respaldo automático, instalador, pruebas en campo | 3 días |
| *Futuro* | *Modelo predictivo — ver §7.13. No antes de tener meses de serie propia* | — |

Dos notas sobre el orden:

**La tabla `CotizacionTick` se crea en la Fase 1**, aunque el panel llegue en la 4 y el gráfico en la 8. Guardar ticks desde el primer día es lo que hace posible el gráfico de minutos sin comprar datos históricos.

**El gráfico va deliberadamente tarde.** Para calcular el oro necesitas el número, no la curva. El panel de la Fase 4 ya resuelve el cálculo; el gráfico de la Fase 8 llega cuando además tengas datos propios que valga la pena graficar.

Orden deliberado: **de abajo hacia arriba**. Las capas inferiores se construyen y prueban primero; la interfaz se arma sobre algo que ya funciona. Si inviertes el orden, terminas moviendo lógica de negocio desde los formularios hacia los servicios, que es exactamente lo que esta arquitectura busca evitar.

---

## 12. Decisiones registradas

| # | Decisión | Motivo |
|---|---|---|
| D1 | Escritorio como sistema principal | Compra en local fijo; cero costo de infraestructura; offline sin ingeniería adicional |
| D2 | App móvil solo para gastos y venta | Es la única parte del ciclo que ocurre fuera del local |
| D3 | Tres capas con dependencia unidireccional | Permite que escritorio y móvil compartan negocio y datos sin duplicar fórmulas |
| D4 | .NET MAUI para el móvil, no PWA | Reutiliza la capa de negocio en C#. Con PWA habría que reescribir los cálculos en JavaScript y terminarían divergiendo |
| D5 | SQLite | Archivo único, respaldo trivial, cero instalación |
| D6 | QR con modo manual obligatorio | El QR es el camino rápido; el manual garantiza que el sistema nunca se bloquee |
| D7 | Respaldo automático desde la fase 1 | Neutraliza la desventaja principal del escritorio: el punto único de falla |
| D8 | Compras no editables, solo anulables | Trazabilidad |
| D9 | Kitco no se integra por API | No tiene API pública gratuita y el acceso automatizado está sujeto a sus Términos de Uso. Queda como referencia visual para el ingreso manual |
| D10 | Cotización con cadena de respaldo de 5 niveles y modo manual siempre disponible | Mismo principio que el QR: el sistema nunca se bloquea por una dependencia externa |
| D11 | Ticks propios almacenados desde la Fase 1 | El histórico intradía es de pago. Guardando desde el día uno, el gráfico sale gratis más adelante |
| D12 | Tres tablas separadas de cotización | Los cálculos contables usan `CotizacionDiaria` y nunca dependen de la API ni de las velas del gráfico |
| D13 | **El sistema no pronostica precios** | No existe tal indicador. Las pantallas describen la situación actual; cualquier proyección quedaría fuera del alcance y daría falsa confianza |

---

## 13. Pendientes por definir

1. ¿Compras siempre en soles o a veces en dólares?
2. ¿Cómo estimas la ley: piedra de toque, ácido, densidad o la declara el proveedor?
3. ¿Vendes a una sola planta o a varias según precio?
4. ¿Hay ventas al crédito o siempre al contado?
5. ¿Cuántas compras haces por día en promedio?
6. ¿Registras solo tú o también otra persona?
7. ¿La PC del local es Windows? (define WPF vs Avalonia)
8. ¿Qué margen objetivo usas normalmente? (valor por defecto de la calculadora de precio máximo)
9. ¿El local tiene internet permanente o intermitente? (define el intervalo de sondeo de ticks)
10. ¿Tu referencia de precio es el spot internacional o el precio que paga tu comprador habitual? (define contra qué se compara el % del spot)
