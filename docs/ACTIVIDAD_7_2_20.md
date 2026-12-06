# Actividad 7.2.20 — Comandas por estación ESC/POS (req. 16, CU-18)

Entregable: impresión de comandas por estación (normal, adicional, anulación y prioritario).

## Qué hace

La cocina no tiene pantallas: cada estación de preparación (7.2.21) recibe en su impresora de red solo sus artículos, sin precios, con el diseño 5.4 (PNG 1 a 4). Reutiliza el módulo ESC/POS de la 7.2.11.

| Comanda | Cuándo sale | Dónde |
| --- | --- | --- |
| **NORMAL** | Al aceptar el pedido (Recibido → En preparación) desde el panel del operador. | Una por cada estación del pedido. |
| **ADICIONAL** | Al agregar un artículo (7.2.12) con el pedido en preparación. | Solo en la estación de ese artículo (FA 3.a, RN-02). |
| **ANULACIÓN** | Al anular un artículo con el pedido en preparación. | Solo en la estación de ese artículo (FA 3.a). |
| **PRIORITARIO** | Botón **"Adelantar pedido"** del operador (pedido en preparación). | En todas las estaciones del pedido (FA 3.b). |

- **Pedido en Recibido.** Agregar o anular artículos no imprime: el cambio ya va incluido en la comanda normal al aceptar.
- **Aceptar dos veces** no repite las comandas normales.
- **Estación de cada artículo:**
  1. Su asignación por variante.
  2. Si no tiene, la de su categoría.
  3. Solo cuentan estaciones e impresoras de cocina activas.
  4. Sin estación, el artículo sale en la **estación general**, impresa en la impresora de caja activa (CU-10 FA 4.a). Si tampoco hay caja, se avisa.
- **Registro:** cada comanda queda en la tabla `comanda` con tipo, contenido (el documento impreso, en JSON), estado `Pendiente`, `Enviada` o `Fallida` e intentos (`sp_registrar_resultado_impresion`).
- **Reintento:** el botón **"Reintentar comandas"** vuelve a mandar las pendientes o fallidas a la IP actual de su impresora.
- **Una impresora caída no deshace nada.** El cambio de estado o la modificación del pedido ya quedó guardado; la respuesta y el panel muestran un aviso ("La comanda de Alitas no se imprimió… Usa Reintentar comandas").

### Formato (diseño 5.4)

- **Encabezado:** estación a doble tamaño. Debajo, "COMANDA" en la normal, o la banda blanco sobre negro "+ ADICIONAL +", "- ANULACIÓN -" o "*** PRIORITARIO ***" (con "PREPARAR PRIMERO") en las demás.
- **Pedido:**
  - "FOLIO …" a doble tamaño.
  - `Pedido: HH:mm` e `Impresa: HH:mm` (`Adelantado: HH:mm` en la prioritaria).
  - `Entrega: A DOMICILIO` o `RECOGER EN EL LOCAL`.
- **Artículos:**
  - Van a doble alto (`GS ! 1`), con sus indicaciones como `> …`.
  - En la adicional van con `+ ` y el título "AGREGAR AL PEDIDO:". En la anulación, con `- ` y el título "YA NO PREPARAR:".
- **Pie:**
  - "Artículos de esta estación: N" (normal).
  - "Lo demás de la comanda anterior sigue igual." (anulación).
  - "Modificación N a las HH:mm (nombre del operador)" (adicional y anulación).
  - "Reemplaza a la comanda anterior de este folio." (prioritaria).
  - "Estaciones del pedido: …" y "Pedido en línea - LoyOrder".
- **Sin precios** (RN-01 del CU-18).

## Endpoints (solo OPERADOR, matriz 4.2: "Reintentar/reimprimir comandas y ticket")

| Método y ruta | Respuesta |
| --- | --- |
| `POST /api/v1/operacion/pedidos/{folio}/estado` (de Aldo) | Al pasar a En preparación: `{ folio, estado, comandas: { enviadas, fallidas, avisos } }`. Los demás estados no cambian. |
| `POST .../{folio}/articulos` y `.../articulos/anular` (de Gabriel) | Con el pedido en preparación: 200 `{ enviadas, fallidas, avisos }`. En Recibido: 204, como antes. |
| `POST /api/v1/operacion/pedidos/{folio}/prioritario` | 200 `{ enviadas, fallidas, avisos }`. 409 si el pedido no está en preparación. |
| `POST /api/v1/operacion/pedidos/{folio}/comandas/reintentar` | 200 `{ enviadas, fallidas, avisos }`. |
| `GET /api/v1/operacion/pedidos/{folio}/comandas` | 200 con `[{ idComanda, estacion, tipo, estado, intentos, fecha }]`. |

Solo pedidos del restaurante del operador (empleado activo con rol OPERADOR), igual que el resto de la operación. Errores: 400 (folio de más de 30 caracteres), 401, 403 (cliente o administrador), 404 (pedido inexistente o de otro restaurante), 409 (adelantar fuera de En preparación) y 503 (base de datos).

## Configuración y base de datos

- **Configuración:** la misma de la 7.2.11 (`Impresion:Puerto`, `Impresion:PaginaCodigos`, `Impresion:TiempoEsperaSegundos`). La hora es la de `Pedidos:ZonaHoraria`.
- **Impresoras y estaciones:**
  - **De cocina:** se configuran en la pantalla de estaciones de Gabriel (7.2.21), con categorías o variantes asignadas.
  - **De caja (estación general):** en la configuración del restaurante de Madeline.
- **Sin migración:** `loyorder_api` ya tenía INSERT y UPDATE sobre `comanda` y EXECUTE sobre `sp_registrar_resultado_impresion`.

## Cómo probarlo en una laptop

1. Base con el catálogo sincronizado y la API y el frontend arrancados (ver `docs/ACTIVIDAD_7_2_3.md` y `docs/ACTIVIDAD_7_2_11.md`).
2. Como **administrador**:
   - Dar de alta una impresora de cocina y una estación en "Estaciones", y asignarle una categoría.
   - Dar de alta la impresora de caja en la configuración del restaurante. Puede ser la misma POS891 con la misma IP si solo hay una impresora.
3. Como **cliente**, hacer un pedido con artículos de la categoría asignada y de otra sin estación.
4. Como **operador**, "Aceptar y preparar":
   - Sale una comanda por estación más la general.
   - El panel dice "N comandas impresas".
5. "Modificar pedido" → agregar un artículo: sale la comanda ADICIONAL en su estación. Anular otro: sale la de ANULACIÓN.
6. "Adelantar pedido": salen las comandas PRIORITARIO.
7. Apagar la impresora y adelantar: el panel avisa. Encenderla y usar "Reintentar comandas".

Para las capturas de evidencia, tapen datos personales.

## Pruebas

| Proyecto | Pruebas | Qué se agregó |
| --- | ---: | --- |
| `LoyOrder.Application.Tests` | 64 | 6: formato de la normal igual al diseño (sin precios, doble alto, ancho máximo), adicional, anulación y prioritaria, una comanda por estación con la general en caja y sin reimprimir al aceptar dos veces, impresora caída y artículos sin impresora con reintento, modificación solo en preparación y en su estación, prioritario solo en preparación. |
| `LoyOrder.Infrastructure.Impresion.Tests` | 10 | 1: doble alto (`GS ! 1`) sin doble ancho. |
| `LoyOrder.Api.Tests` | 174 | 20: roles (cliente y administrador 403, sin sesión 401), comanda al aceptar y sin repetir, prioritario (200, 409, 404, 400), impresora caída sin error, consulta y reintento. |
| `LoyOrder.Persistence.Tests` | +1 grupo | Con PostgreSQL real: estación por categoría, por variante (manda sobre la categoría) y general en la caja; estación inactiva; operador de otro restaurante; comandas Fallidas con intentos, reintento que las deja Enviadas con su contenido completo; lectura de la modificación de la 7.2.12; permisos de `loyorder_api`. |
| Frontend (`npm test`) | 89 | 2: aviso de comandas y adelantar sin sesión. |

## Límites de esta entrega

- **"Adelantar" no queda marcado en el pedido.** Se registra como comandas de tipo Prioritario; el panel no muestra una etiqueta de prioritario en la lista.
- **El aviso de la modificación** (impresora caída al agregar o anular) va en la respuesta de los endpoints de Gabriel, pero su pantalla `EditarPedido.jsx` no lo muestra. Las fallidas se reintentan desde el panel.
- **Las comandas no se pueden reimprimir completas** (solo reintentar las fallidas o adelantar el pedido, que las reimprime como prioritarias).
- **La API debe estar en la misma red física que las impresoras.**
