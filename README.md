# OroControl

Sistema de gestión para un negocio de acopio de oro en Perú. El negocio compra oro a mineros por peso y ley (pureza), junta las compras en lotes y viaja a venderlos a una planta. OroControl registra cada compra con su costo real por gramo de oro fino, controla la caja diaria del local y calcula el margen real de cada lote cuando se liquida.

![Panel de control: caja, lote abierto, gramos finos, utilidad estimada y cotización del oro](docs/capturas/inicio.png)

<sub>Todas las capturas son del modo demo, con datos ficticios.</sub>

---

## Qué hace

- **Compras:** peso bruto, ley (en fracción, porcentaje o quilates) y precio. Al registrarla se calculan y congelan los gramos finos y el costo por gramo fino. Un semáforo indica qué porcentaje del precio spot se está pagando frente al margen objetivo.
- **Lotes:** las compras se agrupan en un lote que pasa por los estados `Abierto → Cerrado → EnViaje → Liquidado`.
- **Viaje de venta sin internet:** la PC exporta el lote a una app Android mediante códigos QR. En la planta, el celular registra la venta y los gastos del viaje. Al volver, la PC importa la liquidación leyendo los QR del celular con la webcam.
- **Liquidación:** utilidad, margen, ROI anualizado, diferencia entre la ley estimada y la ley real, y punto de equilibrio por gramo fino.
- **Caja diaria:** apertura con el efectivo contado y cierre con arqueo (sobrante o faltante). Cada compra y cada gasto del local exige una caja abierta y genera su movimiento de caja.
- **Cotización del oro:** se consulta a una API pública, guarda las lecturas, arma velas (1 min a 1 mes) y avisa cuando el dato no está fresco. Si no hay conexión, se puede ingresar a mano.
- **Usuarios y auditoría:** inicio de sesión con roles (Administrador / Operador). Cada registro queda a nombre de quien lo creó.
- **Reportes:** exportación a Excel.

| Nueva compra | Lotes |
|---|---|
| ![Registro de compra con cálculo de gramos finos y comparación con el spot](docs/capturas/compra.png) | ![Detalle del lote abierto con sus compras](docs/capturas/lotes.png) |
| **Liquidación** | **Caja diaria** |
| ![Liquidación de un lote: utilidad, margen, ROI y diferencia de ley](docs/capturas/liquidacion.png) | ![Caja diaria con movimientos y cierres anteriores](docs/capturas/caja.png) |

---

## Stack

| Componente | Tecnología |
|---|---|
| Runtime | .NET 10 (`net10.0`), C# con `Nullable` habilitado |
| Escritorio | WPF (`net10.0-windows10.0.19041.0`) + MVVM con CommunityToolkit.Mvvm 8.4.2 |
| Móvil | .NET MAUI 10.0.130 (Android, API 24+), ZXing.Net.Maui 0.10.4 |
| Acceso a datos | Entity Framework Core 10.0.15 (proveedores SQL Server y SQLite) |
| Base de datos | SQL Server 2022 / Azure SQL Database (producción) · SQLite (modo demo y pruebas) |
| Inyección de dependencias | Microsoft.Extensions.DependencyInjection / Http 10.0.15 |
| QR | QRCoder 1.8.1 (generación) · ZXing.Net 0.16.11 (lectura) |
| Excel | ClosedXML 0.105.1 |
| Pruebas | xUnit 2.9.3 · coverlet 6.0.4 |

---

## Arquitectura

Arquitectura en tres capas, más una capa transversal. Cada capa es un proyecto aparte:

```
src/
├── 01-Presentacion/
│   ├── OroControl.Escritorio      WPF + MVVM: vistas, ViewModels, gráficos y lector QR con webcam
│   ├── OroControl.Movil.Nucleo    Lógica y ViewModel de la app de viaje (sin dependencias de MAUI)
│   └── OroControl.Movil           Páginas MAUI sobre el núcleo (solo UI)
├── 02-Negocio/
│   └── OroControl.Negocio         Servicios, reglas de negocio, CalculadoraOro, codificación de paquetes QR
├── 03-AccesoDatos/
│   └── OroControl.AccesoDatos     DbContext, repositorios, unidad de trabajo, auditoría, respaldo
├── 04-Transversal/
│   ├── OroControl.Entidades       Entidades, DTOs, enums, formato de paquetes
│   └── OroControl.Comun           QR, compresión GZip, hash, clientes HTTP de cotización
└── 05-Pruebas/
    ├── OroControl.Negocio.Pruebas
    └── OroControl.AccesoDatos.Pruebas
database/                          Script DDL de SQL Server, scripts de cambio y diccionario de datos
```

**Dependencias:** `Presentación → Negocio → AccesoDatos`, y todas las capas usan las transversales.

- **La presentación no puede llegar a la base de datos.** `OroControl.Escritorio.csproj` tiene `DisableTransitiveProjectReferences=true`. Sin eso, la referencia transitiva a través de Negocio dejaría usar el `DbContext` desde una vista y el compilador no lo impediría.
- **El cálculo de dinero está aislado.** `CalculadoraOro` es una clase estática de funciones puras: sin base de datos, sin interfaz y sin leer la fecha del sistema. Por eso se prueba de forma unitaria y sin preparación.
- **La lógica del móvil está fuera de MAUI.** `OroControl.Movil.Nucleo` es una biblioteca `net10.0` común. Así se prueba en el mismo proyecto de pruebas que el escritorio y la solución principal compila sin el workload de Android.
- **Un modelo, dos motores.** `ContextoOro` detecta el proveedor. En SQL Server mapea tipos exactos (`DECIMAL(19,4)`, `DATETIME2(3)`, enums como `TINYINT` con FK a su catálogo). En SQLite guarda los decimales como `TEXT`, nunca como `REAL`.

---

## Modelo de datos

```
Proveedor 1──N Compra N──1 Lote 1──N Venta N──1 Comprador
                            │
                            └──1──N Gasto

CajaDia 1──N CajaMovimiento          (compras, ventas, gastos, aportes, retiros y arqueos)
Usuario 1──N (casi todas las tablas, vía UsuarioId: quién creó el registro)

CotizacionTick → CotizacionAgregada (velas OHLC) · CotizacionDiaria
PaqueteImportado   (hash de cada paquete QR importado: evita duplicados)
Parametro          (configuración editable: margen objetivo, descuento, fuentes de cotización)
Cat*               (10 catálogos que respaldan los enums con FK)
```

| Entidad | Rol |
|---|---|
| `Lote` | Unidad de negocio. Agrupa compras, gastos y ventas. Guarda el spot y el tipo de cambio congelados al salir de viaje. |
| `Compra` | Peso, ley, precio y moneda, más los valores calculados y congelados: gramos finos, monto en moneda base y costo por gramo fino. No se edita: se anula con motivo. |
| `Venta` | Peso entregado, ley real según la planta, precio e ingreso. Puede venir de un QR o registrarse a mano. |
| `Gasto` | Del viaje (pasaje, ensaye, fundición…) o del local (alquiler, servicios…). Ambos se cargan al lote y bajan su margen. |
| `CajaDia` / `CajaMovimiento` | Libro de caja con saldo acumulado y arqueo diario. |

Todos los montos son `decimal`. Cada operación guarda su moneda (PEN/USD) y su tipo de cambio, y además el monto convertido a la moneda base.

El esquema de SQL Server lo define `database/OroControl_SqlServer2022.sql`, que incluye `CHECK`, índices filtrados y descripciones de cada columna. El diccionario de datos está en [`database/README.md`](database/README.md).

---

## Decisiones de diseño

**1. Las reglas críticas se aplican dos veces: en el servicio y en la base de datos.**
Por ejemplo, "solo un lote abierto a la vez" se valida en `ServicioLote` y además existe como índice único filtrado (`UX_Lote_UnSoloAbierto ... WHERE Estado = 1`). La ley entre 0 y 1 es un `CHECK`. `TraductorErrores` convierte esos rechazos de SQL Server en mensajes en español que nombran la regla, en vez de mostrar el `DbUpdateException` genérico.

**2. Los valores históricos se congelan, no se recalculan.**
Una compra guarda sus gramos finos, su tipo de cambio y su costo por gramo fino al registrarse (regla R5). Si se recalcularan con la cotización de hoy, el margen de un lote cerrado cambiaría solo. Por el mismo motivo, una compra no se edita: se anula con motivo, fecha y usuario (R6).

**3. Cada movimiento de dinero se guarda en la misma transacción que su asiento de caja (R8).**
`UnidadDeTrabajo.EjecutarEnTransaccionAsync` envuelve la operación y el `CajaMovimiento` que genera. No se usa `EnableRetryOnFailure`, porque es incompatible con transacciones explícitas. Es una decisión consciente, con su costo: ver *Pendientes*.

**4. Transferencia por QR, sin red, verificable e idempotente.**
El paquete se serializa a JSON con claves cortas, se comprime con GZip, se pasa a Base64 y se parte en fragmentos de hasta 900 caracteres, uno por QR. Lleva un hash SHA-256 truncado del contenido. Al importar se verifican el tipo, la versión del formato y el hash, y el hash se registra en `PaqueteImportado` con restricción única: importar dos veces el mismo paquete no duplica nada (R9). La PC y el móvil usan el mismo `CodecPaquetes`, así que producen el mismo hash.

**5. Auditoría sin depender de cada servicio.**
`InterceptorAuditoria` (un `SaveChangesInterceptor` de EF Core) asigna el usuario con sesión a todo registro nuevo, al que anula una compra y al que cierra la caja. Ningún servicio tiene que acordarse de hacerlo.

**6. Contraseñas con PBKDF2-SHA256.**
100 000 iteraciones, sal aleatoria de 16 bytes y comparación en tiempo constante (`CryptographicOperations.FixedTimeEquals`). El formato guardado incluye el algoritmo y las iteraciones, así se pueden subir más adelante sin invalidar las claves existentes.

**7. La cotización nunca se presenta como más fresca de lo que es.**
Cada precio muestra su antigüedad y su fuente. Un precio ingresado a mano queda marcado como manual. Si en un período no hubo lecturas, no se genera vela ni se interpola.

---

## Cómo ejecutarlo

**Requisitos:** Windows 10 (19041) o superior y [.NET SDK 10](https://dotnet.microsoft.com/download).

### Opción A — Modo demo (sin base de datos)

Usa un SQLite temporal en `%TEMP%\OroControl-demo` con seis meses de operación simulada. Entra sin contraseña.

```powershell
git clone https://github.com/Guidouib/Oro_control.git
cd Oro_control/src
dotnet test OroControl.sln
dotnet run --project 01-Presentacion/OroControl.Escritorio -- --demo
```

### Opción B — Con SQL Server

1. Crear la base. El script crea `BD_RegistroCompraVenta_Gold` (intercalación `Modern_Spanish_CI_AS`), sus tablas, los catálogos y los parámetros iniciales. Si las tablas ya existen, se detiene sin tocar nada.
   ```powershell
   sqlcmd -S localhost -E -C -f 65001 -i database/OroControl_SqlServer2022.sql
   ```
2. Configurar la cadena de conexión. La app la toma, en este orden, de:
   - la variable de entorno `OROCONTROL_CONEXION`:
     ```powershell
     $env:OROCONTROL_CONEXION = "Server=localhost;Database=BD_RegistroCompraVenta_Gold;Trusted_Connection=True;TrustServerCertificate=True"
     ```
   - `ConnectionStrings:OroControl` en `appsettings.json`, junto al ejecutable.

   Para Azure SQL se usa la misma variable, con usuario y contraseña. Nunca se guarda en `appsettings.json`.
3. Ejecutar:
   ```powershell
   cd src
   dotnet run --project 01-Presentacion/OroControl.Escritorio
   ```
   La primera vez pide crear el usuario administrador.

### Pruebas contra SQL Server real

Las pruebas corren con SQLite por defecto. Para validar además el mapeo contra SQL Server, apunta esta variable a una base **de prueba** creada con el mismo script. Cada prueba trabaja dentro de una transacción que se deshace al final, así que no deja datos.

```powershell
$env:OROCONTROL_PRUEBAS_SQLSERVER = "Server=localhost;Database=<base_de_prueba>;Trusted_Connection=True;TrustServerCertificate=True"
dotnet test src/OroControl.sln
```

### App móvil (Android)

```powershell
dotnet workload install maui-android
dotnet build src/OroControl.Movil.sln -f net10.0-android
```

`OroControl.Movil` está fuera de `OroControl.sln` a propósito, para que la solución principal compile sin el workload de MAUI.

### Instalador para Windows

```powershell
winget install JRSoftware.InnoSetup      # una sola vez
powershell -ExecutionPolicy Bypass -File instalador/crear-instalador.ps1
```

Genera `publish/instalador/OroControl-Setup-<versión>.exe`. La app va autocontenida, así que la PC de destino no necesita .NET. Se instala para el usuario actual, sin pedir permisos de administrador, con accesos en el menú Inicio y el escritorio, y aparece en *Aplicaciones instaladas* para desinstalarla.

---

## Pruebas

139 pruebas con xUnit: 130 en `OroControl.Negocio.Pruebas` y 9 en `OroControl.AccesoDatos.Pruebas`. Cubren:

- `CalculadoraOro`: conversiones de ley, costos, márgenes, ROI anualizado y casos límite (división por cero, desbordes).
- Las reglas de negocio R1–R11 a través de los servicios.
- El ciclo completo PC → celular → PC con paquetes QR reales: generación, fragmentación, lectura, verificación de hash e idempotencia.
- Caja diaria, usuarios y auditoría, y la serie de cotizaciones.
- El mapeo de EF Core contra SQL Server real (opcional, con la variable de entorno de arriba).

---

## Pendientes y mejoras

- **Integración continua:** no hay pipeline. El siguiente paso es un workflow de GitHub Actions que compile y corra las pruebas en cada push.
- **Esquema de SQL Server:** se mantiene a mano. Un cambio de modelo toca cuatro lugares: el script completo, un script de cambio en `database/cambios/`, `MapeoSqlServer.cs` y una migración de EF para SQLite. Usar migraciones de EF (o DbUp) también para SQL Server eliminaría esa duplicación.
- **Reintentos ante fallos transitorios:** no hay, por la decisión 3. Con Azure SQL conviene envolver cada transacción en la estrategia de ejecución de EF (`CreateExecutionStrategy().ExecuteAsync`), que sí es compatible con transacciones explícitas.
- **Concurrencia entre varias PCs:** el diseño asume un solo puesto de trabajo. No hay concurrencia optimista (`rowversion`), y el saldo acumulado de `CajaMovimiento` podría desfasarse si dos equipos registran a la vez.
- **Respaldo con Azure SQL:** la app detecta Azure y no genera `.bak`. Depende de la restauración a un punto en el tiempo de Azure. Falta una exportación propia (`.bacpac` o Excel completo) desde la app.
- **Secretos en la base:** la clave de la API de cotización de respaldo se guarda en texto plano en `Parametro`. Debería cifrarse (DPAPI en Windows) o salir de la base.
- **Fuente de cotización de respaldo:** la ruta del precio y la cabecera de la API secundaria son provisionales, a confirmar cuando se obtenga la clave.
- **Nombre de columna heredado:** `Venta.PrecioPorGramoFino` guarda en realidad el precio por gramo *entregado*. Está documentado en el código, pero conviene renombrarla.
- **App móvil:** la lógica tiene pruebas, pero las páginas MAUI no. Solo está probada en Android.

---

## Documentación adicional

- [`database/README.md`](database/README.md): diccionario de datos, índices, reglas en la base y procedimiento para cambios de esquema.
- [`arquitectura-sistema-oro.md`](arquitectura-sistema-oro.md): documento de arquitectura original, con las reglas R1–R10 y C1–C8.

---

## Licencia

[MIT](LICENSE) © 2026 Guido Quispe Quispe
