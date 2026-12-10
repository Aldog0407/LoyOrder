# Base de datos

PostgreSQL 18. No incluir información real de clientes.

## Script completo

`LoyOrder_BD.sql` junta en un solo archivo, y en el orden correcto, los 11 scripts de `scripts/`. Sirve para la entrega y para crear una base nueva de una vez:

```powershell
$psql = "C:\Program Files\PostgreSQL\18\bin\psql.exe"; $env:PGCLIENTENCODING = "UTF8"
& $psql -U postgres -c "CREATE DATABASE loyorder"
& $psql -U postgres -d loyorder -v ON_ERROR_STOP=1 -f database\LoyOrder_BD.sql
```

La base debe llamarse `loyorder`, porque los permisos dan CONNECT a esa base. Después se pone la contraseña de `loyorder_app_user` (ver `docs/DESPLIEGUE.md`). No trae datos: el catálogo y los métodos de pago llegan de la sincronización con Loyverse.

Resultado en una base vacía: 23 tablas, 4 vistas, 5 funciones y procedimientos, y 4 roles (`loyorder_api`, `loyorder_reportes`, `loyorder_app_user` y `loyorder_report_user`).

## Scripts individuales (`scripts/`)

Son la fuente. Si alguien cambia uno, hay que regenerar `LoyOrder_BD.sql`. Las migraciones se pueden repetir sobre una base que ya tiene datos; así la actualiza `deploy/bd/preparar_bd.ps1`.

| Orden | Script | Qué hace |
| ---: | --- | --- |
| 1 | `LoyOrderEsquema.sql` | Tablas del sistema (7.1.2). |
| 2 | `LoyOrderObjetos_y_Permisos.sql` | Vistas, funciones, procedimientos y roles con privilegios mínimos (7.1.6). |
| 3 | `LoyOrderAutenticacionCorreo.sql` | Verificación de correo y recuperación de contraseña (7.2.2). |
| 4 | `LoyOrderSincronizacion.sql` | Resumen de cada sincronización con Loyverse (7.2.3). |
| 5 | `LoyOrderNotificaciones.sql` | Reintentos de los correos (7.2.15). |
| 6 | `LoyOrderCheckout.sql` | Evita pedidos duplicados al reintentar el checkout (7.2.6). |
| 7 | `LoyOrderVentas.sql` | Reintentos del registro de venta en Loyverse (7.2.13). |
| 8 | `LoyOrderEdicionMenu.sql` | Nombre, descripción e imagen propios del menú (7.2.8). |
| 9 | `LoyOrderEdicionPedidos.sql` | Permiso para quitar artículos de un pedido (7.2.12). |
| 10 | `LoyOrderEstaciones.sql` | Permiso para quitar asignaciones de estaciones (7.2.21). |
| 11 | `LoyOrderAdministracion.sql` | Modalidades de entrega del restaurante e índices del dashboard (7.2.22 y 7.2.17). |
