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
| 1 | Frontend (React + Nginx, puerto 8080) | [nombre] | — |
| 2 | API (ASP.NET Core, puerto 5080) | Carlos | Las impresoras térmicas (ticket y comandas) solo se alcanzan desde su misma red física. |
| 3 | Base de datos (PostgreSQL, puerto 5432) | [nombre] | — |

URL del sistema desplegado: `http://[IP de Tailscale del frontend]:8080`

## Lista de recorrido (evidencia de los 20 requisitos)

Hacerla con el sistema desplegado, entrando desde un **cuarto equipo o celular** conectado a la VPN. Tomar una captura por renglón y tapar correos, teléfonos, direcciones, contraseñas y tokens.

| # | Requisito | Cómo se demuestra | Cuenta | Evidencia |
| ---: | --- | --- | --- | --- |
| 1 | Inicio y cierre de sesión de clientes | Registrarse, entrar a `/menu` y cerrar sesión. | Cliente | ☐ |
| 2 | Recuperación de contraseña | "¿Olvidaste tu contraseña?", correo recibido y nueva contraseña (requiere correo activo). | Cliente | ☐ |
| 3 | Inicio de sesión del personal | Operador entra a `/operacion` y administrador a `/admin`. | Operador y admin | ☐ |
| 4 | Roles y permisos | Un cliente intenta abrir `/admin` y se queda en su vista. El administrador cambia el rol de un empleado. | Todas | ☐ |
| 5 | Sincronización del catálogo desde Loyverse | Ventana de la API con "Sincronización con Loyverse correcta". El historial de sincronización está en Swagger. | Admin | ☐ |
| 6 | Actualización periódica del inventario | Poner 0 existencias a un artículo en el Back Office de **prueba**, esperar 2 min y verlo "Agotado" en el menú. | Cliente | ☐ |
| 7 | Registro del pedido en Loyverse | Marcar un pedido como Entregado y ver "Venta en Loyverse: Confirmado" con número de recibo (requiere ventas activas). | Operador | ☐ |
| 8 | Catálogo por categorías | `/menu` con las categorías y un filtro aplicado. | Cliente | ☐ |
| 9 | Carrito | Agregar 2 artículos con variante y cambiar la cantidad. | Cliente | ☐ |
| 10 | Entrega a domicilio o recolección | Checkout con cada modalidad (recolección sin costo de envío). | Cliente | ☐ |
| 11 | Direcciones con mapa | Elegir la dirección en el mapa de Mapbox. | Cliente | ☐ |
| 12 | Método de pago preferido | Elegir efectivo o tarjeta y verlo en el ticket. | Cliente | ☐ |
| 13 | Folio y seguimiento | Folio del pedido y su estado en la pantalla de seguimiento. | Cliente | ☐ |
| 14 | Historial y repetir pedido | Historial con "Repetir pedido" (y aviso si algo ya no está disponible). | Cliente | ☐ |
| 15 | Notificaciones por correo | Correo recibido al cambiar el estado del pedido (requiere correo activo). | Cliente | ☐ |
| 16 | Gestión de pedidos entrantes | Aceptar (sale la comanda por estación), modificar (comanda adicional o de anulación), adelantar (prioritaria), despachar (sale el ticket), entregar, rechazar y cancelar. **Foto de las comandas y del ticket impresos.** | Operador | ☐ |
| 17 | Edición o complemento del menú | Cambiar el nombre o la imagen de un producto y verlo en el menú del cliente. | Admin | ☐ |
| 18 | Reportes PDF y Excel | Descargar ambos reportes. | Admin | ☐ |
| 19 | Dashboard | Indicadores del día en `/admin`. | Admin | ☐ |
| 20 | Calificación y comentarios | Calificar un pedido entregado. | Cliente | ☐ |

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
- **El despliegue real en los 3 equipos y su evidencia los hace el equipo:** los scripts no se pueden probar de punta a punta sin las 3 máquinas en la VPN.

## Límites

- Sin HTTPS: el tráfico va cifrado dentro de la VPN, pero el sitio es `http://` (se puede usar `tailscale cert`).
- La API corre en una ventana, no como servicio de Windows.
- Las sesiones viven en memoria: si se detiene la API hay que volver a entrar, aunque la clave de firma ya no cambie.
- La configuración guardada solo sirve en el equipo y la cuenta de Windows donde se creó (DPAPI). Si la API cambia de equipo, se vuelve a configurar.
