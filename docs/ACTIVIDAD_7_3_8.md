# Actividad 7.3.8 — Revisión de seguridad de LoyOrder

**Responsable:** Brayan Gabriel Fernández Tlapa  
**Fecha:** 7 de diciembre de 2026  
**Versión revisada:** `710ad74` de `main`

## Controles revisados

| Área | Resultado y evidencia |
|---|---|
| Validación de entradas | La aplicación valida en el servidor los importes y las cantidades de checkout, el precio y la revisión al editar un pedido, los datos de edición del menú y las direcciones IP y asignaciones de estaciones. Las pruebas unitarias incluyen casos de rechazo. Se revisaron consultas parametrizadas en los repositorios de pedidos y reportes. |
| Contraseñas y cifrado | `Autenticacion.cs` utiliza `PasswordHasher` de ASP.NET Core para generar y verificar hashes de contraseñas. Para SMTP, el código exige STARTTLS o TLS al conectar fuera de la excepción de desarrollo local. El despliegue documentado sirve el sitio por HTTP dentro de Tailscale y Nginx reenvía la API por HTTP. La cadena de PostgreSQL del script no exige TLS con validación de identidad del servidor. |
| Privilegios y alcance | Los scripts crean `loyorder_app_user` sin privilegios de superusuario, creación de bases ni creación de roles, y le asignan `loyorder_api`. Ese rol tiene lectura sobre las tablas de `public` y permisos de escritura específicos. Dos migraciones agregan DELETE a las tablas de asignaciones y detalle de pedidos. La API restringe por rol y los repositorios revisados limitan el acceso al restaurante. La evidencia previa de PostgreSQL cubre el uso del rol restringido para estaciones y el aislamiento de reportes. |
| Tokens y secretos | La API verifica firma, emisor, audiencia, vencimiento y vigencia de la sesión. Al validar la sesión también consulta el estado y rol de la cuenta. El frontend mantiene la sesión en memoria. La configuración prevista para Loyverse usa secretos de desarrollo o variables de entorno, y el script de Windows guarda su configuración mediante DPAPI. Git ignora `.env` y `frontend/.env.local`. Esto describe la configuración y los archivos actuales, sin una revisión de todo el historial de secretos. |
| CORS | La política base enumera los dos orígenes locales de Vite y los métodos GET y POST. Si se habilita correo, se registra una política del mismo nombre con el origen del frontend configurado. En el despliegue, Nginx publica `/api/` bajo el mismo origen del sitio. La autorización por usuario y rol se verifica en la API. |

## Evidencia de ejecución

- `dotnet build LoyOrder.sln` compiló sin errores ni advertencias. Pasaron 67/67 pruebas unitarias de aplicación, 33/33 de Loyverse y 89/89 del frontend.
- Una comprobación en memoria con datos ficticios confirmó que se generan hashes distintos para la misma contraseña y que la verificación acepta la contraseña correcta y rechaza otra. También confirmó los orígenes efectivos de CORS con correo deshabilitado y habilitado, y el rechazo de la configuración HTTP de correo en producción. La comprobación usó los mismos métodos de registro de servicios de la API.
- La evidencia del equipo documenta respuestas 401 sin sesión y 10 verificaciones satisfactorias en el despliegue de tres equipos. La ejecución anterior aportada por Gabriel registró 22 comprobaciones aprobadas de PostgreSQL, incluidas estaciones con el rol restringido. El documento de despliegue reporta 23 para la suite ampliada. [Evidencia 7.3.5](ACTIVIDAD_7_3_5.md)

### Pruebas manuales con Swagger y PostgreSQL

| Verificación | Resultado y evidencia |
|---|---|
| Disponibilidad y autenticación | `/health/ready` devolvió HTTP 200. Se comprobó el inicio de sesión y el rechazo de solicitudes sin autenticación con HTTP 401. |
| Control de acceso | Una cuenta de cliente recibió HTTP 403 al solicitar el menú administrativo. |
| Sesiones | Se comprobó la expiración de tokens y que el cierre de sesión invalida tanto el `accessToken` como el `refreshToken`. |
| Pedidos | Las cantidades de −1, 0 y 21 unidades devolvieron HTTP 400. PostgreSQL confirmó que no se crearon pedidos. |
| Productos | Un nombre de 151 caracteres devolvió HTTP 400. Los datos del producto permanecieron sin cambios. |
| Impresoras | Una dirección IP inválida devolvió HTTP 400. Se comprobó que no se creó ningún registro. |
| Estaciones | Asignar una categoría y una variante en la misma solicitud devolvió HTTP 400. Las ocho asignaciones originales permanecieron sin cambios. |
| Aislamiento entre clientes | El historial mostró únicamente los cuatro pedidos del cliente autenticado. Consultar un pedido propio devolvió HTTP 200 y consultar uno ajeno devolvió HTTP 404. |
| CORS | Los orígenes `http://localhost:5173` y `http://127.0.0.1:5173` recibieron `Access-Control-Allow-Origin`. Un origen ajeno no recibió ese encabezado. |

Durante las pruebas se observó que el mensaje para cantidades inválidas podía ser más específico y que el certificado HTTPS de desarrollo generaba una advertencia de confianza.

Las pruebas manuales no confirmaron vulnerabilidades dentro de su alcance. Se realizaron sin modificar el código fuente ni aplicar migraciones.

## Verificación complementaria sin acceso al despliegue

| Área | Revisión estática | Evidencia ejecutada y verificación local posible | Qué requiere el despliegue real |
|---|---|---|---|
| Aislamiento entre restaurantes | Los repositorios de operación de pedidos, menú y estaciones usan el restaurante del empleado para acotar las consultas. En los scripts revisados el aislamiento depende de los filtros de la aplicación. | La suite de persistencia crea restaurantes y cuentas ficticias. `CheckoutPruebas.cs` comprueba que un operador de otro restaurante no puede listar el pedido ni cambiarle el estado. `EdicionMenuPruebas.cs`, `ReportesPruebas.cs`, `TicketPruebas.cs` y `ComandaPruebas.cs` cubren otros flujos. La [actividad 7.3.2](ACTIVIDAD_7_3_2.md) documenta ejecuciones anteriores. La suite puede repetirse con un clúster PostgreSQL desechable. | Confirmar de extremo a extremo que la versión instalada, las cuentas y su afiliación permiten ver y modificar únicamente los datos del restaurante correspondiente. |
| Privilegios de PostgreSQL | Los scripts definen la membresía de `loyorder_app_user` en `loyorder_api` y conceden lectura general y escritura sobre tablas específicas. La creación condicional de roles no restablece los atributos de cuentas preexistentes. | En una BD desechable, la suite consulta permisos con `has_table_privilege`, comprueba que el rol carece de DELETE en tablas de catálogo y prueba el alta, la reasignación y el retiro de asignaciones con el rol efectivo `loyorder_api`. Esta última prueba cambia el rol efectivo de la conexión de prueba, por lo que la autenticación del usuario de servicio queda fuera de ese caso. | Leer los atributos, membresías y permisos efectivos del usuario de servicio en la base desplegada y comprobar qué rol usa la conexión de la API. |
| TLS entre API y PostgreSQL | `preparar_bd.ps1` añade una regla `host` con SCRAM-SHA-256. Esa regla admite conexiones con o sin TLS. `iniciar_api.ps1` omite `SSL Mode` en la cadena de Npgsql. Los scripts revisados no fuerzan TLS ni la validación del certificado del servidor. | Una instancia aislada permitiría probar la negociación y consultar la sesión con `pg_stat_ssl`. La ejecución previa de la suite de persistencia acredita sus casos funcionales y de permisos. En esta revisión no se midió TLS. | Consultar `pg_stat_ssl` para una conexión de la API desplegada y revisar el modo SSL efectivo del cliente. El estado TLS de la sesión y la validación de identidad del servidor se comprueban por separado. |
| Nginx y HTTPS | `nginx.conf.plantilla` sirve el frontend por HTTP y reenvía `/api/` y `/health/` a la API por HTTP. La plantilla carece de un listener TLS y de certificados. El script de API configura el rango de la VPN como red confiable para los encabezados reenviados. | La [actividad 7.3.5](ACTIVIDAD_7_3_5.md) documenta el acceso por HTTP y una respuesta satisfactoria de `/health/ready` a través de Nginx. En local se podría validar una copia renderizada con `nginx -t` y probar el reenvío a una API de prueba. La comprobación anterior en memoria verificó que Production rechaza un origen HTTP para el frontend cuando se habilita el correo. | Confirmar qué configuración está cargada, el esquema que sirve el sitio y, si ofrece HTTPS, la validez del certificado y el protocolo usado en el salto de Nginx a la API. |

En esta revisión se volvió a ejecutar el binario local de pruebas unitarias de aplicación y pasaron **67 de 67** casos. El entorno impidió iniciar el clúster temporal de PostgreSQL al bloquear la memoria compartida y también denegó la apertura de un puerto local. No se repitieron las pruebas de persistencia, TLS o Nginx. Se conservaron como evidencia previa las ejecuciones identificadas arriba.

## Referencias técnicas

- [Microsoft Learn — HTTPS en ASP.NET Core](https://learn.microsoft.com/aspnet/core/security/enforcing-ssl)
- [Microsoft Learn — CORS en ASP.NET Core](https://learn.microsoft.com/aspnet/core/security/cors)
- [OWASP — Gestión de secretos](https://cheatsheetseries.owasp.org/cheatsheets/Secrets_Management_Cheat_Sheet.html)
- [PostgreSQL — Reglas de conexión en pg_hba.conf](https://www.postgresql.org/docs/current/auth-pg-hba-conf.html)
- [Npgsql — Seguridad y cifrado](https://www.npgsql.org/doc/security.html)
