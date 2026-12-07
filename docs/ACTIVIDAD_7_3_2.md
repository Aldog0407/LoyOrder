# Actividad 7.3.2 — Pruebas unitarias de Carlos (sincronización, catálogo, ticket y comandas)

Entregable: pruebas unitarias de sincronización, catálogo, ticket y comandas.

Todas están en el repositorio y corren sin la cuenta real de Loyverse, sin token y sin impresora: usan dobles en memoria, un servidor TCP local que hace de impresora y, en el caso de PostgreSQL, una base temporal que se crea y se borra. Siguen el estilo del proyecto: ejecutables de consola con métodos `Prueba_*` (sin xUnit) y `node --test` en el frontend.

## Resumen

| Área | Actividad | Unitarias (Application, Loyverse, ESC/POS) | API (HTTP) | PostgreSQL real | Frontend | Total |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Sincronización con Loyverse | 7.2.3, 7.1.5 | 21 + 25 | 11 | 6 grupos | — | 63 |
| Catálogo por categorías | 7.2.4 | 7 | 10 | 1 grupo | 8 | 26 |
| Ticket de venta ESC/POS | 7.2.11 | 9 + 10 | 27 | 1 grupo | 2 | 49 |
| Comandas por estación ESC/POS | 7.2.20 | 6 + 1 | 20 | 1 grupo | 2 | 30 |
| **Total** | | **79** | **68** | **9 grupos** | **12** | **168** |

Al 7 de diciembre de 2026 todas pasan en la laptop de Carlos, junto con las del resto del equipo:

| Proyecto | Pruebas |
| --- | ---: |
| `LoyOrder.Application.Tests` | 67 de 67 |
| `LoyOrder.Infrastructure.Loyverse.Tests` | 33 de 33 |
| `LoyOrder.Infrastructure.Impresion.Tests` | 11 de 11 |
| `LoyOrder.Api.Tests` | 178 |
| `LoyOrder.Persistence.Tests` | 24 de 24 |
| Frontend (`npm test`) | 89 de 89 |

## Qué cubre cada área

### Sincronización con Loyverse (7.2.3 y cliente 7.1.5)

| Proyecto y archivo | Qué prueba |
| --- | --- |
| `tests/unit/LoyOrder.Application.Tests/Program.cs` (21) | Métodos de pago importados (nombres en español, renombrados conservados, eliminados marcados, falla registrada); primera sincronización completa e incrementales con `updated_at_min`; vinculación automática de la tienda; artículos sin categoría; precio variable o no disponible; eliminados sin borrar filas; HTML limpio; existencias de variantes desconocidas; categorías sin estación; registro de corridas correctas y fallidas; candado contra dos corridas a la vez. |
| `tests/unit/LoyOrder.Infrastructure.Loyverse.Tests/Program.cs` (25) | Tipos de pago con eliminados; cliente de la API de Loyverse: paginación con cursor y detección de cursores repetidos; limitador de 290 peticiones por ventana con reloj inyectable; reintentos ante 429 (con `Retry-After`), 5xx y fallas de red solo en consultas; `CrearRecibo` sin reintentos para no duplicar la venta; 401; adaptador del catálogo (precio y disponibilidad de la tienda vinculada, existencias de esa tienda, traducción de errores). |
| `tests/integration/LoyOrder.Api.Tests` (11) | `POST` y `GET /api/v1/sincronizacion`: 401, 403 para cliente y operador, 200 para administrador, 502 token inválido, 503 sin conexión y 409 sin tienda o en curso. |
| `tests/integration/LoyOrder.Persistence.Tests` (grupos 1 a 5 y `MetodosPagoPruebas.cs`) | Con PostgreSQL y los scripts del repo: primera corrida, segunda incremental sin duplicados, historial, falla registrada y permisos mínimos de `loyorder_api` (sin DELETE en el catálogo); métodos de pago: alta, respeto a lo que desactivó el administrador, renombre, eliminados y aislamiento por restaurante. |

### Catálogo por categorías (7.2.4)

| Proyecto y archivo | Qué prueba |
| --- | --- |
| `tests/unit/LoyOrder.Application.Tests/MenuPruebas.cs` (7) | Agrupación y orden; restaurante configurado o el primero (409 sin restaurante); variante agotada; producto agotado; existencias desconocidas; variante sin nombre y precio 0; fecha de actualización. |
| `tests/integration/LoyOrder.Api.Tests` (10) | `GET /api/v1/catalogo`: 200 con agotados, ignora `idRestaurante` de la URL, 503, 500 sin detalles internos, 409, 401 y 403. |
| `tests/integration/LoyOrder.Persistence.Tests` (grupo 6) | Orden con "Sin categoría" al final; ocultos la categoría inactiva, el producto no disponible (hawaiana) y el precio 0; lima-limón agotada; aislamiento entre restaurantes. |
| `frontend/tests/catalogo.test.js` (5) y `carrito.test.js` (3) | Normalización de la respuesta, datos inválidos y URL de imagen insegura, errores 403, 409 y 503, hora de actualización; líneas del carrito, agotados, cantidades y formato de demostración rechazado. |

### Ticket de venta ESC/POS (7.2.11)

| Proyecto y archivo | Qué prueba |
| --- | --- |
| `tests/unit/LoyOrder.Application.Tests/TicketPruebas.cs` (9) | 48 y 24 columnas con textos largos; acentos combinantes de Loyverse juntos sin mover el importe; ticket a domicilio igual al diseño 5.4; recoger con reimpresión y sin envío; caracteres de control; impresión en la caja del restaurante del operador; pedido cancelado, ajeno o sin impresora; despacho con impresora caída sin perder el estado; hoja de prueba del administrador. |
| `tests/unit/LoyOrder.Infrastructure.Impresion.Tests` (10) | Bytes ESC/POS (inicio, página de códigos, negrita, doble tamaño, banda invertida, alineación y corte); acentos y ñ en PC858 y WPC1252; acento combinante (U+0301) impreso como "á" y no como "?"; texto con `ESC p` bloqueado (no abre el cajón); hoja de prueba con las 3 páginas; configuración inválida; envío real por TCP a un servidor local; impresora apagada; impresora que no responde dentro del tiempo límite. |
| `tests/integration/LoyOrder.Api.Tests` (27) | Vista previa, impresión, reimpresión con marca, 400, 404, 409 (cancelado y sin impresora), 503, despacho con impresora caída (estado guardado) y con impresora, roles de la matriz 4.2 y 401. |
| `tests/integration/LoyOrder.Persistence.Tests/TicketPruebas.cs` (1 grupo) | Datos reales del pedido; operador de otro restaurante, administrador e inactivo sin acceso; impresora de caja activa; restaurante del administrador; vista previa. |
| `frontend/tests/ticket.test.js` (2) | Aviso del ticket al despachar y reimpresión sin sesión. |

### Comandas por estación ESC/POS (7.2.20)

| Proyecto y archivo | Qué prueba |
| --- | --- |
| `tests/unit/LoyOrder.Application.Tests/ComandaPruebas.cs` (6) | Comanda normal igual al diseño (sin precios, doble alto, ancho máximo); adicional, anulación y prioritaria; una comanda por estación con la general en caja y sin repetir al aceptar dos veces; impresora caída y artículos sin impresora, con reintento; modificación solo en preparación y en su estación; prioritario solo en preparación. |
| `tests/unit/LoyOrder.Infrastructure.Impresion.Tests` (1) | Doble alto (`GS ! 1`) sin doble ancho. |
| `tests/integration/LoyOrder.Api.Tests` (20) | Roles (cliente y administrador 403, sin sesión 401); comanda al aceptar y sin repetir; prioritario (200, 409, 404, 400); impresora caída sin error; consulta y reintento. |
| `tests/integration/LoyOrder.Persistence.Tests/ComandaPruebas.cs` (1 grupo) | Estación por categoría, por variante (manda sobre la categoría) y general en la caja; estación inactiva; operador de otro restaurante; comandas Fallidas con intentos y reintento que las deja Enviadas con su contenido completo; lectura de la modificación de la 7.2.12; permisos de `loyorder_api`. |
| `frontend/tests/comandas.test.js` (2) | Aviso de comandas y adelantar sin sesión. |

## Cómo correrlas

```powershell
dotnet build LoyOrder.sln
dotnet run --project tests\unit\LoyOrder.Application.Tests
dotnet run --project tests\unit\LoyOrder.Infrastructure.Loyverse.Tests
dotnet run --project tests\unit\LoyOrder.Infrastructure.Impresion.Tests
dotnet run --project tests\integration\LoyOrder.Api.Tests
cd frontend; npm test; cd ..
```

La de PostgreSQL necesita un usuario que pueda crear bases. Para no dejar la contraseña en el historial:

```powershell
$clave = Read-Host "Contraseña de postgres" -AsSecureString
$env:LOYORDER_PRUEBAS_ADMIN = "Host=localhost;Username=postgres;Password=" + [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($clave))
dotnet run --project tests\integration\LoyOrder.Persistence.Tests
```

Crea la base temporal `loyorder_pruebas_sync`, corre todos los scripts de `database/scripts/` y al final la borra. No toca la base `loyorder`.

## Defectos que encontraron las pruebas

Las pruebas atraparon estos errores antes de subir el código:

| Prueba | Defecto | Corrección |
| --- | --- | --- |
| PostgreSQL, grupos 1 a 6 | La prueba dependía de que existiera una base llamada `loyorder` (por el `GRANT CONNECT` del script de permisos) y del orden en que PostgreSQL asigna los id en un `INSERT … SELECT`. | Commit `3adb452`. |
| Application, ticket | La sangría de las indicaciones (`    > Extra queso`) se perdía al partir el texto. | Antes de `770c75a`. |
| API, ticket | El despacho pedía el servicio de impresión aunque no imprimiera; sin base de datos, los cambios de estado de otros módulos daban 503. | El servicio se pide solo al despachar. |
| API, proxy (7.3.5) | Con las listas de redes vacías, ASP.NET Core aceptaba `X-Forwarded-For` de cualquiera y se podía saltar el límite de intentos. | Commit `42e3806`. |
| Impresora real (7.3.5) | "Hamburguesa clásica" salía como "cla?sica": Loyverse guarda la "á" como "a" + acento combinante. Lo encontró la prueba con la POS891, no una prueba automática. | Commit `60affb4`, con 2 pruebas nuevas (ticket y ESC/POS). |

## Límites

- **Sin cobertura de componentes React:** no se prueban los componentes `.jsx`, porque el proyecto usa `node --test` sin un navegador simulado. Lo visual de las pantallas del menú y del panel se revisó a mano en el navegador.
- **Impresora física:** las pruebas automáticas usan un servidor TCP local en lugar de la impresora. La impresión real en la POS891 (hoja de prueba, tickets y los 4 tipos de comanda) se comprobó a mano en el despliegue del 7 de diciembre (`docs/ACTIVIDAD_7_3_5.md`) y se repetirá en la prueba con el restaurante piloto (7.3.12).
- **Porcentaje de cobertura:** el reporte de la 7.3.10 (Aldo, `docs/ACTIVIDAD_7_3_10.md`) se midió el 26 de noviembre, antes del ticket y las comandas.
