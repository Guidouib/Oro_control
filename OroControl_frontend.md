# OROCONTROL — BRIEF Y PROMPT MAESTRO DE FRONTEND
## Propuesta seleccionada: 3 — Tecnológica Avanzada

Este documento debe utilizarse como contexto y especificación principal para Claude al diseñar o implementar el frontend de OroControl.

---

# 1. INSTRUCCIÓN PRINCIPAL PARA CLAUDE

Actúa como un **Senior Product Designer, UX/UI Designer y Frontend Architect especializado en sistemas financieros, dashboards y aplicaciones empresariales de alta precisión**.

Debes diseñar e implementar el frontend completo de **OroControl**, un sistema profesional para el **control de compra, venta y liquidación de oro**.

La propuesta visual seleccionada oficialmente por el usuario es:

> **PROPUESTA 3 — TECNOLÓGICA AVANZADA**

El sistema debe transmitir:

- Tecnología avanzada
- Precisión financiera
- Seguridad y control
- Información en tiempo real
- Profesionalismo
- Alto valor económico
- Una plataforma especializada en el negocio del oro

NO debes convertirlo en un diseño genérico de e-commerce, banco tradicional o landing page.

---

# 2. CONCEPTO VISUAL SELECCIONADO

## Nombre conceptual
**OroControl — Tecnología y Control Inteligente**

## Estilo visual

La interfaz debe seguir estas características:

- Fondo principal oscuro
- Azul tecnológico profundo
- Paneles tipo dashboard
- Brillos sutiles tipo neón
- Bordes modernos y discretos
- Tarjetas con profundidad visual
- Iconografía clara
- Datos financieros destacados
- Oro/dorado utilizado estratégicamente como color de valor
- Verde para resultados positivos
- Ámbar para advertencias
- Rojo para riesgos o resultados negativos

La sensación general debe ser:

> **Una plataforma financiera y tecnológica avanzada especializada en la gestión profesional de oro.**

---

# 3. SISTEMA DE COLORES

Usa esta paleta como base. No cambies el concepto visual hacia un diseño claro o corporativo verde.

## Fondos

- Fondo principal: `#071525`
- Fondo secundario: `#0B1E33`
- Panel oscuro: `#0E263F`
- Superficie elevada: `#102D4A`

## Azul tecnológico

- Azul principal: `#009DFF`
- Azul brillante: `#00B8FF`
- Azul secundario: `#006CBE`

## Oro

- Dorado principal: `#D4A72C`
- Dorado brillante: `#F4C542`
- Dorado suave: `#FFE08A`

El dorado debe representar principalmente:

- Oro
- Valor económico
- Información estratégica
- Elementos importantes

## Estados

- Éxito: `#22C55E`
- Advertencia: `#F59E0B`
- Error: `#EF4444`
- Información: `#00B8FF`

## Texto

- Principal: `#F8FAFC`
- Secundario: `#A8B8C8`
- Terciario: `#6E849A`

---

# 4. PRINCIPIOS DE DISEÑO

## 4.1 Claridad antes que decoración

El sistema maneja dinero, pesos, gramos finos, leyes, compras, ventas y utilidades.

Por lo tanto:

- Los números importantes deben ser fáciles de identificar.
- No esconder información importante detrás de demasiados clics.
- Evitar saturación visual.
- Mantener jerarquía clara.
- Usar espacios y agrupaciones.

## 4.2 Dashboard orientado a decisiones

El usuario debe poder abrir el sistema y entender rápidamente:

- Cuánto dinero tiene en caja.
- Cuánto capital está invertido.
- Cuántos gramos finos posee.
- Qué lote está activo.
- Cuál es la utilidad estimada.
- Cómo está la exposición del lote.
- Cuál es la cotización actual.

## 4.3 Tecnología sin exageración

Se permite:

- Glow sutil.
- Gradientes discretos.
- Bordes luminosos suaves.
- Gráficos modernos.

No se permite:

- Neón excesivo.
- Animaciones innecesarias.
- Interfaces tipo videojuego.
- Efectos que reduzcan legibilidad.

---

# 5. ESTRUCTURA GENERAL DEL SISTEMA DE ESCRITORIO

El sistema principal funciona en PC y debe tener una estructura tipo aplicación empresarial.

## Sidebar izquierda

Debe contener:

### Principal
- Inicio
- Nueva compra
- Lotes

### Mercado
- Cotización
- Gráfico de cotización

### Gestión
- Proveedores
- Caja

### Operaciones
- Liquidación
- Reportes

### Transferencia
- QR / Transferencia de viaje

### Sistema
- Configuración

La opción activa debe destacarse mediante:

- Fondo azul tecnológico.
- Icono resaltado.
- Indicador lateral.
- Texto más visible.

---

# 6. TOPBAR

La barra superior debe mostrar:

- Logo OroControl
- Fecha
- Hora
- Estado de conexión
- Usuario activo
- Menú de usuario

Ejemplo:

`OroControl        15/11/2026 · 10:24        ● En línea        Admin`

El estado de conexión debe ser visualmente claro:

- Verde: En línea
- Ámbar: Datos desactualizados
- Rojo: Sin conexión

---

# 7. DISEÑO DEL DASHBOARD PRINCIPAL

## Título

**Panel de Control**

Subtítulo:

> Vista general de la operación y situación actual.

## Fila superior de indicadores

Crear cuatro tarjetas principales:

### 1. Caja
Icono: monedas o billetera.

Ejemplo:

`S/ 18,750.00`

### 2. Lote actual
Icono: caja o lote.

Ejemplo:

`1.250 kg`

### 3. Gramos finos
Icono: lingote.

Ejemplo:

`1,187.50 g`

### 4. Utilidad estimada
Icono: tendencia ascendente.

Ejemplo:

`S/ 3,245.80`
`12.8 %`

Las tarjetas deben:

- Tener fondo oscuro.
- Borde azul sutil.
- Icono destacado.
- Número grande.
- Etiqueta secundaria.
- Cambio porcentual cuando corresponda.

---

# 8. GRÁFICO PRINCIPAL

Incluir una tarjeta amplia:

## Evolución de utilidad

Debe mostrar:

- Línea moderna.
- Área con degradado sutil.
- Meses o periodos.
- Valor actual destacado.
- Tooltip al pasar el cursor.

No presentar pronósticos falsos.

Solo mostrar:

- Datos históricos.
- Evolución registrada.
- Situación actual.

---

# 9. PANEL DE COTIZACIÓN DEL ORO

Debe ser uno de los elementos visualmente más importantes.

Mostrar:

## Cotización actual

- Precio por onza troy.
- Precio por gramo fino.
- Conversión a moneda local.
- Variación.
- Fuente.
- Hora de actualización.

Ejemplo:

`S/ 206.50`
`por gr. fino`

`S/ 6,450.00`
`por onza`

Estado:

`● Actualizada: 10:20`

También incluir visualmente:

- Imagen o icono de lingotes de oro.
- Detalle de frescura del dato.
- Acción para actualizar.
- Opción de ingreso manual.

---

# 10. MÓDULO NUEVA COMPRA

Esta pantalla es crítica para la operación.

Diseñar una interfaz dividida en dos áreas.

## Columna izquierda: formulario de compra

Campos:

- Proveedor
- Fecha
- Peso bruto
- Ley
- Método de ley
- Precio por gramo
- Moneda
- Tipo de cambio
- Monto pagado
- Observación

## Columna derecha: inteligencia de compra

Mostrar cálculos en tiempo real:

- Gramos finos
- Costo por gramo fino
- Precio spot
- Porcentaje del spot
- Valor teórico
- Precio máximo recomendado según margen objetivo

Ejemplo visual:

`Pagas: S/ 352.65 / g fino`

`94.1 % del spot`

El resultado debe actualizarse visualmente mientras se completan los datos.

---

# 11. SEMÁFORO DE COMPRA

Implementar una evaluación visual del precio:

## Verde
Compra favorable respecto a los parámetros configurados.

## Ámbar
Precio elevado o cercano al límite.

## Rojo
Precio significativamente superior al límite.

IMPORTANTE:

No mostrar recomendaciones falsas sobre el futuro del precio del oro.

El sistema informa la situación actual, no predice si el oro subirá o bajará.

---

# 12. PANTALLA LOTE ACTUAL

Mostrar:

## Encabezado

`Lote LT-2026-014`

Estado:

`● ABIERTO`

o

`● EN VIAJE`

## Métricas principales

- Número de compras
- Peso bruto acumulado
- Gramos finos
- Capital invertido
- Promedio de costo/gf

## Tabla de compras

Columnas:

- Fecha
- Proveedor
- Peso
- Ley
- Gramos finos
- Monto
- Costo/gf
- Estado

## Acciones

- Nueva compra
- Cerrar lote
- Exportar para viaje

---

# 13. PANTALLA EXPORTAR PARA VIAJE

Debe tener una experiencia visual muy clara.

Mostrar:

## QR grande

En el centro o panel principal.

## Información del lote

- Código
- Peso bruto
- Gramos finos estimados
- Costo total
- Tipo de cambio
- Spot registrado

## Acciones

- Generar QR
- Imprimir
- Mostrar datos manuales

IMPORTANTE:

Siempre incluir una alternativa visible:

> **Ingresar manualmente**

El sistema nunca debe depender exclusivamente del QR.

---

# 14. PANTALLA IMPORTAR LIQUIDACIÓN

Diseñar dos opciones claramente diferenciadas:

### Opción 1
`Escanear QR`

### Opción 2
`Ingresar liquidación manual`

La interfaz debe mostrar un área de cámara o escaneo y un formulario alternativo.

---

# 15. PANTALLA LIQUIDACIÓN

Esta pantalla debe tener un diseño financiero de alto impacto.

Mostrar:

## Costo total del lote

## Ingreso por venta

## Gastos del viaje

## UTILIDAD

La utilidad debe ser el dato visual más importante.

Mostrar también:

- Margen %
- ROI
- Días del ciclo
- Diferencia entre ley estimada y ley real
- Gasto por gramo fino

Ejemplo:

`UTILIDAD`
`S/ 8,450.00`

`Margen: 14.2 %`

Usar:

- Verde para utilidad positiva.
- Rojo para pérdida.
- Ámbar para advertencias.

---

# 16. PANTALLA DE COTIZACIÓN

Crear una pantalla tecnológica dedicada al mercado del oro.

Debe mostrar:

- Onza troy
- Bid
- Ask
- Variación
- Precio por gramo fino USD
- Precio por gramo fino PEN
- Tipo de cambio
- Fuente
- Fecha y hora
- Estado de frescura

Agregar una:

## Calculadora rápida

Campos:

- Peso bruto
- Ley
- Margen objetivo

Resultados:

- Gramos finos
- Valor spot
- Precio máximo por gramo bruto

La información debe estar claramente jerarquizada.

---

# 17. GRÁFICO DE COTIZACIÓN

Diseño avanzado estilo plataforma financiera.

Características:

- Fondo oscuro.
- Líneas o velas.
- Zoom.
- Selector de rango.
- Tooltip.
- Máximo y mínimo.
- Línea de cierre anterior.

Opciones de rango:

- 1D
- 1S
- 1M
- 3M
- 6M
- 1A

IMPORTANTE:

No agregar indicadores que aparenten predecir el futuro.

---

# 18. PROVEEDORES

Diseñar una pantalla con:

## Tabla principal

- Nombre
- Documento
- Zona
- Compras
- Volumen
- Diferencia de ley
- Confiabilidad

## Panel lateral o modal

Mostrar:

- Datos completos.
- Historial de compras.
- Diferencia acumulada entre ley estimada y real.
- Observaciones.

---

# 19. CAJA

Diseño tipo ledger financiero.

Mostrar:

## Saldo actual

Tarjeta grande.

## Acciones

- Registrar aporte
- Registrar retiro

## Tabla

- Fecha
- Tipo
- Referencia
- Monto
- Saldo
- Descripción

Los movimientos deben diferenciarse visualmente:

- Entrada
- Salida
- Compra
- Venta
- Gasto

---

# 20. REPORTES

Diseñar un dashboard de análisis.

Módulos:

- Lotes cerrados
- Evolución del margen
- Utilidad por periodo
- Ranking de proveedores
- Diferencia de ley
- Exportación a Excel

Usar gráficos modernos, pero siempre priorizando legibilidad.

---

# 21. DISEÑO DE LA APP MÓVIL

La app móvil es complementaria al sistema de escritorio.

NO debe intentar replicar todas las funcionalidades del sistema principal.

Su objetivo es funcionar durante el viaje, incluso sin internet.

## Funciones principales

- Recibir lote.
- Registrar gastos.
- Registrar venta.
- Ver utilidad estimada.
- Generar QR de retorno.

---

# 22. ESTILO VISUAL DE LA APP MÓVIL

Mantener la identidad de la Propuesta 3:

- Fondo azul oscuro.
- Azul tecnológico.
- Dorado para datos relacionados con el oro.
- Verde para confirmaciones.
- Botones claros y grandes.
- Alta legibilidad en exteriores.
- Navegación simple.

---

# 23. APP — RESUMEN DE VIAJE

Pantalla principal durante el viaje.

Mostrar:

`Viaje Seguro`

Icono central relacionado con oro.

Información:

- Lote actual.
- Estado del viaje.
- Utilidad estimada.
- Total de gastos.

Acciones principales:

- Ver detalle.
- Registrar gasto.
- Registrar venta.

La utilidad estimada debe actualizarse inmediatamente.

---

# 24. APP — GASTOS

Diseño extremadamente rápido.

Mostrar lista de gastos:

- Transporte
- Alimentación
- Hospedaje
- Ensaye
- Otros

Cada gasto debe mostrar:

- Icono.
- Categoría.
- Monto.

Botón principal:

`+ Registrar gasto`

Registrar un gasto debe requerir el mínimo número posible de pasos.

---

# 25. APP — VENTA

Formulario para registrar:

- Fecha
- Comprador
- Peso entregado
- Ley real
- Precio por gramo fino
- Moneda
- Tipo de cambio
- Número de comprobante

Después de guardar:

Mostrar pantalla de confirmación:

`✓ Venta registrada`

Monto principal destacado.

Luego permitir:

`Generar QR de retorno`

---

# 26. APP — GENERAR QR DE RETORNO

Esta pantalla debe ser visualmente muy clara.

Mostrar:

- QR grande.
- Estado: Listo para enviar.
- Código del lote.
- Resumen de gastos.
- Resumen de venta.

Botón:

`Generar QR de retorno`

Agregar opción alternativa:

`Ver datos para ingreso manual`

---

# 27. COMPONENTES DE UI

Crear un sistema reutilizable de componentes.

## Componentes necesarios

- AppSidebar
- TopBar
- DashboardCard
- MetricCard
- GoldPriceCard
- StatusBadge
- ExposureAlert
- FinancialTable
- PrimaryButton
- SecondaryButton
- DangerButton
- FormInput
- CurrencyInput
- WeightInput
- PercentageInput
- Modal
- ConfirmationDialog
- EmptyState
- LoadingState
- QRDisplay
- QRScanner
- ChartCard

Los componentes deben ser reutilizables y consistentes.

---

# 28. ICONOGRAFÍA

Usar una biblioteca de iconos profesional y consistente.

Ejemplos conceptuales:

- Inicio: Home
- Compra: ShoppingCart o PlusCircle
- Lotes: Package
- Oro: Coins o Gem
- Cotización: ChartLine
- Proveedores: Users
- Caja: Wallet
- Liquidación: Receipt
- Reportes: BarChart
- QR: QrCode
- Configuración: Settings

No usar emojis como iconografía principal dentro del producto final.

---

# 29. RESPONSIVE Y EXPERIENCIA

## Escritorio

Optimizado para:

- 1366×768
- 1440×900
- 1920×1080

El dashboard debe aprovechar bien pantallas grandes.

## Móvil

Optimizado para:

- Android moderno.
- Interacción táctil.
- Botones grandes.
- Formularios rápidos.

---

# 30. ANIMACIONES

Usar animaciones pequeñas y funcionales:

- Hover en tarjetas.
- Transiciones de navegación.
- Actualización de métricas.
- Confirmación de acciones.

Evitar animaciones decorativas largas.

---

# 31. REGLAS IMPORTANTES DEL NEGOCIO QUE DEBEN REFLEJARSE EN LA UI

El diseño debe considerar:

1. La PC es el sistema principal.
2. El móvil es un recolector temporal durante el viaje.
3. Las compras pertenecen al lote abierto.
4. Solo puede existir un lote abierto.
5. Las compras registradas no se editan: se anulan para mantener trazabilidad.
6. Un lote pasa por los estados:
   - Abierto
   - Cerrado
   - En viaje
   - Liquidado
7. No se liquida un lote sin venta.
8. El QR es el camino rápido.
9. El ingreso manual siempre debe estar disponible.
10. La cotización siempre debe mostrar fuente y antigüedad.
11. Los datos históricos no deben cambiar al actualizar la cotización actual.
12. El sistema informa datos y exposición; no debe afirmar que puede predecir el precio futuro del oro.

---

# 32. FORMA DE TRABAJO SOLICITADA A CLAUDE

Antes de modificar código:

1. Analiza la estructura actual del proyecto.
2. Identifica el stack tecnológico existente.
3. Respeta las tecnologías y arquitectura ya implementadas.
4. No cambies la lógica de negocio innecesariamente.
5. No elimines funcionalidades existentes.
6. Primero crea o mejora la capa visual.
7. Reutiliza componentes.
8. Mantén consistencia entre todas las pantallas.

Si existen colores o componentes ya establecidos que sean compatibles con este nuevo diseño, reutilízalos.

---

# 33. ENTREGABLES ESPERADOS

Implementar el frontend progresivamente en este orden:

## Fase 1
- Design system.
- Layout principal.
- Sidebar.
- Topbar.
- Dashboard.

## Fase 2
- Nueva compra.
- Cotización.
- Lote actual.

## Fase 3
- Proveedores.
- Caja.
- Liquidación.

## Fase 4
- QR de salida.
- QR de retorno.
- Importación manual.

## Fase 5
- Reportes.
- Gráficos.

## Fase 6
- Aplicación móvil.
- Resumen de viaje.
- Gastos.
- Venta.
- Utilidad.
- QR de retorno.

---

# 34. INSTRUCCIÓN FINAL

El objetivo no es simplemente crear pantallas bonitas.

Debes construir una experiencia visual coherente que permita a una persona que compra y vende oro:

- Ver rápidamente su situación financiera.
- Registrar compras con precisión.
- Conocer el costo real del oro.
- Controlar lotes.
- Consultar la cotización.
- Gestionar el viaje.
- Registrar gastos.
- Registrar la venta.
- Liquidar el lote.
- Conocer la utilidad real.

La interfaz final debe verse como un **producto tecnológico profesional, moderno y especializado**, no como un conjunto de formularios administrativos tradicionales.

## Prioridad absoluta

**Precisión + claridad + velocidad operativa + estética tecnológica avanzada.**

---

# INICIO DEL TRABAJO

Analiza primero el proyecto actual.

Luego:

1. Identifica la estructura existente.
2. Propón cómo integrar el Design System de OroControl.
3. Implementa primero el layout principal y el Dashboard siguiendo exactamente la Propuesta 3.
4. No avances a modificar otras pantallas hasta que la estructura visual principal sea consistente.
5. Conserva la funcionalidad existente.
6. Si detectas una decisión visual que requiera criterio, prioriza siempre la identidad de:
   **azul tecnológico + fondo oscuro + dorado del oro + información financiera clara**.
