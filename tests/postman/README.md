# Colección de Postman de la API de LoyOrder

Colección de servicios web y pruebas de la API REST de LoyOrder para la entrega final.

| Archivo | Para qué |
| --- | --- |
| `LoyOrder_API.postman_collection.json` | 68 peticiones en 7 carpetas, cada una con sus validaciones (pestaña **Tests**). |
| `LoyOrder_local.postman_environment.json` | Entorno para la API local (`http://localhost:5080`). |
| `LoyOrder_despliegue.postman_environment.json` | Entorno para el despliegue en 3 equipos por Tailscale (entra por Nginx, puerto 8080). |
| `../../docs/evidencias/postman_api_2026_12_09.html` | Reporte de la última corrida: 68 de 68 peticiones y 197 de 197 validaciones aprobadas. |

## Qué recorre

La colección sigue el orden de uso del sistema: cada carpeta usa lo que guardó la anterior (tokens, folio, variante elegida). Por eso se corre completa y en orden.

| Carpeta | Requisitos | Peticiones | Validaciones | Qué prueba |
| --- | --- | ---: | ---: | --- |
| 00 Salud | — | 2 | 4 | `/health/live` y `/health/ready` (API y base de datos). |
| 01 Acceso del cliente | 1, 4 | 10 | 20 | Registro (con un correo nuevo en cada corrida), contraseña débil y correo inválido (400), correo repetido (409), contraseña incorrecta (401), rol en el token, `me` sin sesión (401), renovación y renovación con token falso (401). |
| 02 Cliente: catálogo y pedido | 8 a 13 | 15 | 30 | Catálogo por categorías sin precios en 0, opciones de compra, total que no cuadra (409), domicilio sin dirección (400), pedido a domicilio con envío, reenvío con el mismo `idOperacion` sin duplicar, pedido para recoger sin envío, seguimiento, folio inexistente (404), historial y acceso a la operación y al dashboard (403). |
| 03 Operador | 16 | 20 | 41 | Aceptar (comanda normal), estado no permitido (400), agregar artículo (comanda adicional), revisión vieja (409), anular (comanda de anulación), adelantar (prioritario), comandas registradas y reintento, despachar (ticket), vista previa del ticket en 48 columnas, entregar, adelantar un entregado (409), cancelar sin motivo (400), cancelar, ticket de un cancelado (409) y reportes (403). |
| 04 Cliente: seguimiento y calificación | 13, 14, 20 | 5 | 10 | Historial de estados del pedido entregado, calificación fuera de rango (400), calificar, calificar dos veces (409) y calificar un cancelado (409). |
| 05 Administrador | 4, 5, 17, 18, 19 | 14 | 22 | Dashboard, personal y roles, configuración, menú, estaciones, impresora con IP inválida (400), reportes de ventas y pedidos, descarga en PDF y Excel, formato no permitido (400), historial de sincronización y operación de pedidos (403). |
| 06 Cierre de sesión | 1 | 2 | 2 | Cerrar sesión y comprobar que el token cerrado ya no sirve (401). |

Además, a nivel colección, cada respuesta debe llegar en menos de 3 s (20 s en las que imprimen, porque esperan a la impresora) y nunca debe ser un 5xx. Los errores se revisan en formato ProblemDetails y sin detalles internos.

Los requisitos 2 y 15 (correo), 6 (actualización periódica) y 7 (venta en Loyverse) dependen de servicios externos o del tiempo, y están cubiertos por las pruebas automáticas del repositorio y el reporte de pruebas de sistema (`docs/ACTIVIDAD_7_3_11.md`).

## Antes de correrla

1. **API arriba** con la base de datos, local o desplegada.
2. **Catálogo sincronizado** desde la cuenta de **prueba** de Loyverse (como administrador, "Sincronizar" o `POST /api/v1/sincronizacion`). El pedido consulta las existencias en Loyverse al confirmar.
3. **Restaurante abierto:** la hora actual debe estar dentro del horario de la configuración del restaurante.
4. **Una cuenta de operador y otra de administrador** del restaurante. Se registran en `/registro` y el administrador les da el rol (o, la primera vez, con SQL: ver `docs/ACTIVIDAD_7_2_1.md`).
5. **Impresora de caja** dada de alta. Si no está encendida o no se alcanza, los pedidos avanzan igual y la respuesta trae el aviso; las comandas quedan registradas como fallidas.

La contraseña del cliente de prueba se genera en cada corrida. Las del operador y el administrador **no se guardan en los archivos**: se escriben en el entorno de Postman (tipo *secret*) o se pasan a newman con `--env-var`.

## Correrla en Postman

1. **Import** → elegir los 3 archivos `.json` de esta carpeta.
2. Arriba a la derecha, elegir el entorno **LoyOrder local** (o el del despliegue y cambiar `baseUrl` por la IP de Tailscale del equipo del frontend).
3. En el entorno, llenar `operadorCorreo`, `operadorPassword`, `adminCorreo` y `adminPassword` en la columna *Current value*.
4. Clic derecho en la colección → **Run collection** → **Run LoyOrder API**, sin cambiar el orden.
5. Al terminar, el resumen debe decir **Passed 197, Failed 0**. Esa pantalla es la captura para el documento (tapen correos).

## Correrla con newman (línea de comandos)

newman es el ejecutor de línea de comandos de Postman: usa el mismo archivo y las mismas validaciones.

```powershell
npx newman run tests\postman\LoyOrder_API.postman_collection.json `
  -e tests\postman\LoyOrder_local.postman_environment.json `
  --env-var operadorCorreo=<correo del operador> --env-var operadorPassword=<contraseña> `
  --env-var adminCorreo=<correo del administrador> --env-var adminPassword=<contraseña>
```

Para el reporte HTML: `npx -p newman -p newman-reporter-htmlextra newman run … --reporters cli,htmlextra --reporter-htmlextra-export reporte.html --reporter-htmlextra-skipHeaders Authorization`.

## Corrida del 9 de diciembre de 2026

- **Entorno:** API local en Development con la versión `2f6cfed` de `main`, PostgreSQL 18 en un clúster temporal creado con `database/scripts/` y los datos de demostración de Gabriel, catálogo sincronizado de la cuenta de prueba de Loyverse (18 productos y 23 variantes) e impresora de caja dada de alta con una IP de documentación (192.0.2.10) que no responde.
- **Resultado:** 68 de 68 peticiones y 197 de 197 validaciones aprobadas en 16.2 s; respuesta promedio de 154 ms. Las comandas y el ticket quedaron como fallidos con su aviso, porque no había impresora física; la impresión real se comprobó en el despliegue del 7 de diciembre (`docs/ACTIVIDAD_7_3_5.md`).
- **Reporte:** `docs/evidencias/postman_api_2026_12_09.html`. Oculta el encabezado `Authorization`, las contraseñas y los cuerpos de registro, inicio de sesión y renovación.
