# Actividad 7.3.5 — Despliegue completo en 3 equipos

Entregable: sistema completo desplegado en 3 equipos (URL y evidencia).

Rúbrica, criterio "Uso de servidores" (15 puntos): la aplicación corre distribuida en al menos 3 equipos (frontend, backend y base de datos) mediante red local o VPN. La guía paso a paso está en `docs/DESPLIEGUE.md`; este documento resume lo que cambió para el despliegue completo y trae la lista de recorrido para la evidencia.

## Qué cambió respecto al despliegue temprano (7.1.7)

| Pieza | Cambio |
| --- | --- |
| `deploy/bd/preparar_bd.ps1` | Aplica también `LoyOrderEstaciones.sql` (7.2.21) y `LoyOrderAdministracion.sql` (configuración del restaurante y dashboard), que faltaban. Corre todas las migraciones en el mismo orden que las pruebas de PostgreSQL. |
| `deploy/api/iniciar_api.ps1` | **Primera vez:** pregunta y guarda la configuración en `%APPDATA%\LoyOrder\api_despliegue.xml` (fuera del repo, con los secretos cifrados por DPAPI): contraseña de la BD, token de la cuenta de prueba de Loyverse, correo SMTP (opcional), registro de ventas (opcional), datos del ticket y página de códigos. **Clave de firma:** queda fija, así que reiniciar la API ya no cierra las sesiones. **Parámetros nuevos:** `-IpFront` (enlaces de los correos y proxy confiable) y `-Reconfigurar`. |
| API (`Proxy.cs` y 2 líneas en `ApiHost.cs`) | Con `Proxy:RedesConfiables=100.64.0.0/10` la API toma la IP real del navegador que Nginx manda en `X-Forwarded-For`: el límite de 20 intentos de acceso por minuto es por navegador y ya no se comparte. Solo confía en el encabezado si la petición viene de esa red. Sin la configuración el middleware no se agrega: ASP.NET Core confía en cualquiera si las listas quedan vacías, y eso permitiría saltarse el límite. |
| `deploy/verificar.ps1` | 9 comprobaciones (antes 7): suma el catálogo y la operación de pedidos sin sesión (401). Con `-IpImpresora` y `-IpCocina`, revisa el puerto 9100 de las impresoras desde el equipo de la API. Imprime fecha y equipo para la evidencia. |
| `docs/DESPLIEGUE.md` | Actualizado: la API va junto a las impresoras, configuración nueva, paso 6 de impresoras y limitaciones resueltas y abiertas. |

## Reparto recomendado de equipos

| Equipo | Capa | Responsable | Motivo |
| --- | --- | --- | --- |
| 1 | Frontend (React + Nginx, puerto 8080) | Madeline | — |
| 2 | API (ASP.NET Core, puerto 5080) | Carlos | Las impresoras térmicas (ticket y comandas) solo se alcanzan desde su misma red física. |
| 3 | Base de datos (PostgreSQL, puerto 5432) | Brayan Gabriel | — |

URL del sistema desplegado: `http://[IP de Tailscale del equipo de Madeline]:8080` (en la VPN Tailscale del equipo). El 7 de diciembre las capturas se tomaron desde la laptop de Carlos y desde un celular Android conectado a la misma VPN (cuarto dispositivo).

## Resultado del despliegue (7 de diciembre de 2026)

**Equipos:**
- Base de datos: equipo de Brayan Gabriel.
- API: laptop de Carlos, con la impresora térmica Easytime POS891 conectada por cable de red (adaptador USB-Ethernet con IP fija, sin router).
- Frontend: equipo de Madeline.
- Cada quien estuvo en su casa, unidos por la VPN Tailscale (plan gratuito, 3 usuarios).

| Paso | Resultado |
| --- | --- |
| `preparar_bd.ps1` (Gabriel) | Aplicó todas las migraciones sobre su base existente (conservó sus datos y su restaurante). |
| `iniciar_api.ps1` (Carlos) | API en Production en el puerto 5080. La primera sincronización actualizó 18 productos y trajo los tipos de pago (Efectivo y Tarjeta). |
| `preparar_frontend.ps1` (Madeline) | Nginx en el puerto 8080 con la configuración válida. |
| `verificar.ps1` desde el equipo de la API | **10 de 10 en OK**: BD, API, `/health/live`, `/health/ready`, Nginx y `/health/ready` por Nginx; 401 sin sesión en categorías, catálogo y operación de pedidos; impresora de caja en el puerto 9100. |
| Hoja de prueba de la impresora | Impresa desde la configuración del administrador. Acentos y ñ correctos en PC850, PC858 y WPC1252; se dejó PC858. |
| Pedido a domicilio LY-00009010 | Comandas "COCINA" (alitas y hamburguesa) y "GENERAL" (refresco, categoría sin estación), sin precios. Ticket a domicilio con envío de $25, total de $320 y datos de entrega. El cliente vio en su celular cómo cambiaba el estado. |
| Venta en Loyverse | **Confirmada, recibo 0008** en la cuenta de prueba, con la línea "Envío de LoyOrder". |
| Pedido para recoger | Comandas con la impresora apagada (aviso sin perder el pedido) y "Reintentar comandas" al encenderla. Comandas ADICIONAL, de ANULACIÓN y PRIORITARIO. Ticket "RECOGER EN EL LOCAL". Venta confirmada. |
| Administrador | Estaciones e impresoras, configuración del restaurante, edición del menú, reportes PDF y Excel, dashboard y usuarios. |

**Configuración de las impresoras:**
- Con una sola impresora física se dio de alta la misma IP como impresora de cocina (estación "Cocina" con Alitas, Hamburguesas, Papas y complementos y Postres) y como impresora de caja.
- Primero se registra la de cocina, porque la pantalla de estaciones no acepta una IP que ya exista.
- Bebidas quedó sin estación a propósito, para demostrar la estación general.

**Defectos encontrados durante el despliegue y corregidos el mismo día:**

| Defecto | Causa | Corrección |
| --- | --- | --- |
| Una base nueva no tenía métodos de pago ni restaurante | Solo los traía la semilla, que no está en el repositorio | La sincronización importa los tipos de pago de Loyverse y `preparar_bd.ps1` crea el restaurante (commits `29e7ff0` y `187da69`, 6 dic). |
| "Hamburguesa cla?sica" en comandas y ticket | Loyverse guarda la "á" como "a" + acento combinante (U+0301), que la impresora no tiene | El texto se normaliza a NFC antes de imprimir (commit `60affb4`). Se volvió a imprimir correctamente. |
| "Venta en Loyverse: Fallido. Faltan vínculos… variante de envío" | Pedido con envío de $25 sin `Ventas:IdVarianteEnvio` configurado | Se reinició la API con `-Reconfigurar` y la variante del artículo "Envío de LoyOrder" de la cuenta de prueba; "Reintentar registro de venta" lo confirmó (recibo 0008). |
| La compilación falló al reiniciar ("being used by another process") | La API anterior seguía corriendo en otra ventana | Detener la API anterior (Ctrl+C) antes de volver a correr `iniciar_api.ps1`. Quedó en "Si algo falla" de `DESPLIEGUE.md`. |

## Lista de recorrido (evidencia de los 20 requisitos)

Hacerla con el sistema desplegado, entrando desde un **cuarto equipo o celular** conectado a la VPN. Tomar una captura por renglón y tapar correos, teléfonos, direcciones, contraseñas y tokens.

| # | Requisito | Cómo se demuestra | Cuenta | Evidencia |
| ---: | --- | --- | --- | --- |
| 1 | Inicio y cierre de sesión de clientes | Registrarse, entrar a `/menu` y cerrar sesión. | Cliente | ✅ |
| 2 | Recuperación de contraseña | "¿Olvidaste tu contraseña?", correo recibido y nueva contraseña (requiere correo activo). | Cliente | ⬜ Correo desactivado en este despliegue; se usa la prueba de Aldo con Gmail del 26 nov |
| 3 | Inicio de sesión del personal | Operador entra a `/operacion` y administrador a `/admin`. | Operador y admin | ✅ |
| 4 | Roles y permisos | Un cliente intenta abrir `/admin` y se queda en su vista. El administrador cambia el rol de un empleado. | Todas | ✅ |
| 5 | Sincronización del catálogo desde Loyverse | Ventana de la API con "Sincronización con Loyverse correcta". El historial de sincronización está en Swagger. | Admin | ✅ |
| 6 | Actualización periódica del inventario | Poner 0 existencias a un artículo en el Back Office de **prueba**, esperar 2 min y verlo "Agotado" en el menú. | Cliente | ✅ Sincronización automática cada 2 min (ventana de la API); el agotado se comprobó el 25 nov |
| 7 | Registro del pedido en Loyverse | Marcar un pedido como Entregado y ver "Venta en Loyverse: Confirmado" con número de recibo (requiere ventas activas). | Operador | ✅ Recibo 0008 en la cuenta de prueba |
| 8 | Catálogo por categorías | `/menu` con las categorías y un filtro aplicado. | Cliente | ✅ |
| 9 | Carrito | Agregar 2 artículos con variante y cambiar la cantidad. | Cliente | ✅ |
| 10 | Entrega a domicilio o recolección | Checkout con cada modalidad (recolección sin costo de envío). | Cliente | ✅ |
| 11 | Direcciones con mapa | Elegir la dirección en el mapa de Mapbox. | Cliente | ✅ |
| 12 | Método de pago preferido | Elegir efectivo o tarjeta y verlo en el ticket. | Cliente | ✅ |
| 13 | Folio y seguimiento | Folio del pedido y su estado en la pantalla de seguimiento. | Cliente | ✅ |
| 14 | Historial y repetir pedido | Historial con "Repetir pedido" (y aviso si algo ya no está disponible). | Cliente | ✅ |
| 15 | Notificaciones por correo | Correo recibido al cambiar el estado del pedido (requiere correo activo). | Cliente | ⬜ Correo desactivado en este despliegue; se usa la prueba de Aldo con Gmail del 26 nov |
| 16 | Gestión de pedidos entrantes | Aceptar (sale la comanda por estación), modificar (comanda adicional o de anulación), adelantar (prioritaria), despachar (sale el ticket), entregar, rechazar y cancelar. **Foto de las comandas y del ticket impresos.** | Operador | ✅ Aceptar, modificar, adelantar, despachar, reimprimir, entregar y reintentar comandas con la POS891; rechazar y cancelar: [confirmar] |
| 17 | Edición o complemento del menú | Cambiar el nombre o la imagen de un producto y verlo en el menú del cliente. | Admin | ✅ |
| 18 | Reportes PDF y Excel | Descargar ambos reportes. | Admin | ✅ |
| 19 | Dashboard | Indicadores del día en `/admin`. | Admin | ✅ |
| 20 | Calificación y comentarios | Calificar un pedido entregado. | Cliente | ✅ |

Evidencia del despliegue, además de la lista:
- Consola de Tailscale con los 3 equipos conectados.
- Ventana de la API con `/health/ready` "Disponible".
- Tabla de `verificar.ps1` con todo en OK, corrida desde el equipo de la API con `-IpImpresora`.
- Reglas de firewall `LoyOrder ... (Tailscale)` limitadas a `100.64.0.0/10`.
- La URL abierta desde el cuarto equipo o el celular.

## Pruebas

| Proyecto | Pruebas | Qué se agregó |
| --- | ---: | --- |
| `LoyOrder.Api.Tests` | 178 | 4: detrás de un proxy confiable el límite es por navegador; sin redes configuradas se ignora `X-Forwarded-For`; un cliente fuera de la red confiable no puede cambiar su IP con el encabezado; una red mal escrita se rechaza al arrancar. |

- Los scripts de `deploy/` se revisaron con el analizador de PowerShell (sin errores de sintaxis) y conservan su BOM UTF-8, para que Windows PowerShell 5.1 muestre bien los acentos.
- El cifrado con DPAPI se comprobó: el secreto no aparece en el archivo y se recupera igual.
- La lista de migraciones de `preparar_bd.ps1` es la misma, y en el mismo orden, que corren las pruebas de PostgreSQL (23 de 23 aprobadas).
- **Prueba de punta a punta:** los scripts se probaron en el despliegue real del 7 de diciembre de 2026 con los 3 equipos en la VPN (ver "Resultado del despliegue").

## Límites

- Sin HTTPS: el tráfico va cifrado dentro de la VPN, pero el sitio es `http://` (se puede usar `tailscale cert`).
- La API corre en una ventana, no como servicio de Windows.
- Las sesiones viven en memoria: si se detiene la API hay que volver a entrar, aunque la clave de firma ya no cambie.
- La configuración guardada solo sirve en el equipo y la cuenta de Windows donde se creó (DPAPI). Si la API cambia de equipo, se vuelve a configurar.
