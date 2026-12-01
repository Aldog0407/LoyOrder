using LoyOrder.Application;
using Npgsql;

namespace LoyOrder.Infrastructure.Persistence;

public sealed class DashboardRepository(NpgsqlDataSource source) : IDashboardRepository
{
    public async Task<ResumenDashboard> ConsultarAsync(long admin, DateOnly fecha, DateTimeOffset inicio, DateTimeOffset fin, CancellationToken ct)
    {
        try
        {
            await using var con = await source.OpenConnectionAsync(ct);
            await using var tx = await con.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
            await using var scope = new NpgsqlCommand("SELECT e.id_restaurante FROM empleado e JOIN usuario u ON u.id_usuario=e.id_empleado WHERE e.id_empleado=$1 AND e.rol='ADMINISTRADOR' AND u.activo", con, tx);
            scope.Parameters.AddWithValue(admin);
            if (await scope.ExecuteScalarAsync(ct) is not long restaurante) throw new AccesoReporteException();
            await using var kpi = new NpgsqlCommand("""
                SELECT COALESCE(SUM(p.total) FILTER (WHERE p.estado='Entregado' AND p.fecha_entrega >= $2 AND p.fecha_entrega < $3),0),
                  COUNT(*) FILTER (WHERE p.estado IN ('Recibido','En preparación','Enviado','Listo para recoger')),
                  COUNT(*) FILTER (WHERE p.estado='Entregado' AND p.fecha_entrega >= $2 AND p.fecha_entrega < $3)
                FROM pedido p JOIN metodo_pago m ON m.id_metodo_pago=p.id_metodo_pago
                WHERE m.id_restaurante=$1
                """, con, tx);
            kpi.Parameters.AddWithValue(restaurante); kpi.Parameters.AddWithValue(inicio); kpi.Parameters.AddWithValue(fin);
            decimal ventas; long pendientes, entregados;
            await using (var r=await kpi.ExecuteReaderAsync(ct))
            {
                await r.ReadAsync(ct); ventas=r.GetDecimal(0); pendientes=r.GetInt64(1); entregados=r.GetInt64(2);
            }
            await using var top = new NpgsqlCommand("""
                SELECT d.id_variante, d.nombre_producto, COALESCE(v.nombre,''), SUM(d.cantidad)::bigint, SUM(d.subtotal)
                FROM detalle_pedido d JOIN pedido p ON p.id_pedido=d.id_pedido
                  JOIN metodo_pago m ON m.id_metodo_pago=p.id_metodo_pago
                  JOIN variante_producto v ON v.id_variante=d.id_variante
                WHERE m.id_restaurante=$1 AND p.estado='Entregado' AND p.fecha_entrega >= $2 AND p.fecha_entrega < $3
                GROUP BY d.id_variante,d.nombre_producto,v.nombre ORDER BY SUM(d.cantidad) DESC,d.nombre_producto LIMIT 10
                """,con,tx);
            top.Parameters.AddWithValue(restaurante); top.Parameters.AddWithValue(inicio); top.Parameters.AddWithValue(fin);
            var lista = new List<IndicadorProducto>();
            await using(var reader=await top.ExecuteReaderAsync(ct))
                while(await reader.ReadAsync(ct)) lista.Add(new(reader.GetInt64(0),reader.GetString(1),reader.GetString(2),reader.GetInt64(3),reader.GetDecimal(4)));
            await tx.CommitAsync(ct);
            return new(fecha,ventas,pendientes,entregados,lista);
        }
        catch(NpgsqlException) { throw new DependenciaNoDisponibleException(); }
        catch(TimeoutException) { throw new DependenciaNoDisponibleException(); }
    }
}

public sealed class AdministrarUsuariosRepository(NpgsqlDataSource source) : IAdministrarUsuariosRepository
{
    public async Task<IReadOnlyList<UsuarioAdministrado>> ListarAsync(long administrador, CancellationToken ct)
    {
        try
        {
            await using var cmd=source.CreateCommand("""
                SELECT u.id_usuario,u.nombre,u.correo,e.rol,u.activo
                FROM empleado e JOIN usuario u ON u.id_usuario=e.id_empleado
                WHERE e.id_restaurante=(SELECT e2.id_restaurante FROM empleado e2 JOIN usuario a ON a.id_usuario=e2.id_empleado
                  WHERE e2.id_empleado=$1 AND e2.rol='ADMINISTRADOR' AND a.activo)
                ORDER BY u.nombre,u.id_usuario
                """);
            cmd.Parameters.AddWithValue(administrador);
            var lista=new List<UsuarioAdministrado>();
            await using var r=await cmd.ExecuteReaderAsync(ct);
            while(await r.ReadAsync(ct)) lista.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetBoolean(4)));
            return lista;
        }
        catch(NpgsqlException) { throw new DependenciaNoDisponibleException(); }
        catch(TimeoutException) { throw new DependenciaNoDisponibleException(); }
    }
    public async Task<bool> ActualizarAsync(long administrador,long id,ActualizarPermisos datos,CancellationToken ct)
    {
        try
        {
            await using var con=await source.OpenConnectionAsync(ct);
            await using var tx=await con.BeginTransactionAsync(ct);
            // Serializar modificaciones de permisos del restaurante para preservar al menos un administrador activo.
            await using var lockCmd=new NpgsqlCommand("""
                SELECT e.id_restaurante FROM empleado e JOIN usuario u ON u.id_usuario=e.id_empleado
                WHERE e.id_empleado=$1 AND e.rol='ADMINISTRADOR' AND u.activo FOR UPDATE OF e
                """,con,tx);
            lockCmd.Parameters.AddWithValue(administrador);
            if(await lockCmd.ExecuteScalarAsync(ct) is not long restaurante) return false;
            await using var restaurantLock=new NpgsqlCommand("SELECT id_restaurante FROM restaurante WHERE id_restaurante=$1 FOR UPDATE",con,tx);
            restaurantLock.Parameters.AddWithValue(restaurante);
            await restaurantLock.ExecuteNonQueryAsync(ct);
            await using var verify=new NpgsqlCommand("SELECT e.rol,u.activo FROM empleado e JOIN usuario u ON u.id_usuario=e.id_empleado WHERE e.id_restaurante=$1 AND e.id_empleado=$2 FOR UPDATE OF e,u",con,tx);
            verify.Parameters.AddWithValue(restaurante);verify.Parameters.AddWithValue(id);
            string rol; bool activo;
            await using(var r=await verify.ExecuteReaderAsync(ct)) { if(!await r.ReadAsync(ct)) return false; rol=r.GetString(0); activo=r.GetBoolean(1); }
            if(rol=="ADMINISTRADOR" && activo && (datos.Rol!="ADMINISTRADOR" || !datos.Activo))
            {
                await using var admins=new NpgsqlCommand("SELECT COUNT(*) FROM empleado e JOIN usuario u ON u.id_usuario=e.id_empleado WHERE e.id_restaurante=$1 AND e.rol='ADMINISTRADOR' AND u.activo",con,tx);
                admins.Parameters.AddWithValue(restaurante);
                if(Convert.ToInt64(await admins.ExecuteScalarAsync(ct)) <= 1) return false;
            }
            await using(var update=new NpgsqlCommand("UPDATE empleado SET rol=$2 WHERE id_empleado=$1",con,tx))
            {
                update.Parameters.AddWithValue(id);update.Parameters.AddWithValue(datos.Rol);
                await update.ExecuteNonQueryAsync(ct);
            }
            await using(var update=new NpgsqlCommand("UPDATE usuario SET activo=$2, version_sesion=version_sesion+1 WHERE id_usuario=$1",con,tx))
            {
                update.Parameters.AddWithValue(id);update.Parameters.AddWithValue(datos.Activo);
                await update.ExecuteNonQueryAsync(ct);
            }
            await tx.CommitAsync(ct);
            return true;
        }
        catch(NpgsqlException) { throw new DependenciaNoDisponibleException(); }
        catch(TimeoutException) { throw new DependenciaNoDisponibleException(); }
    }
}

public sealed class ConfiguracionRestauranteRepository(NpgsqlDataSource source) : IConfiguracionRestauranteRepository
{
    public async Task<ConfiguracionRestauranteAdmin?> ConsultarAsync(long admin,CancellationToken ct)
    {
        try
        {
            await using var con=await source.OpenConnectionAsync(ct);
            await using var scope=new NpgsqlCommand("""
                SELECT r.id_restaurante,r.horario_apertura,r.horario_cierre,r.costo_envio,r.permite_domicilio,r.permite_recoleccion
                FROM restaurante r JOIN empleado e ON e.id_restaurante=r.id_restaurante JOIN usuario u ON u.id_usuario=e.id_empleado
                WHERE e.id_empleado=$1 AND e.rol='ADMINISTRADOR' AND u.activo
                """,con);
            scope.Parameters.AddWithValue(admin);
            long restaurante;TimeOnly apertura,cierre;decimal costo;bool domicilio,recoleccion;
            await using(var reader=await scope.ExecuteReaderAsync(ct))
            {
                if(!await reader.ReadAsync(ct)) return null;
                restaurante=reader.GetInt64(0); apertura=reader.GetFieldValue<TimeOnly>(1);cierre=reader.GetFieldValue<TimeOnly>(2);
                costo=reader.GetDecimal(3);domicilio=reader.GetBoolean(4);recoleccion=reader.GetBoolean(5);
            }
            await using var pagos=new NpgsqlCommand("SELECT id_metodo_pago,nombre,activo,(btrim(id_loyverse)<>'') FROM metodo_pago WHERE id_restaurante=$1 ORDER BY nombre",con);
            pagos.Parameters.AddWithValue(restaurante);
            var metodos=new List<MetodoPagoAdmin>();
            await using(var r=await pagos.ExecuteReaderAsync(ct)) while(await r.ReadAsync(ct)) metodos.Add(new(r.GetInt64(0),r.GetString(1),r.GetBoolean(2),r.GetBoolean(3)));
            await using var impresora=new NpgsqlCommand("SELECT id_impresora,nombre,direccion_ip,activa FROM impresora WHERE id_restaurante=$1 AND tipo='Caja' ORDER BY id_impresora LIMIT 1",con);
            impresora.Parameters.AddWithValue(restaurante);
            ImpresoraCajaAdmin? caja=null;
            await using(var r=await impresora.ExecuteReaderAsync(ct)) if(await r.ReadAsync(ct)) caja=new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetBoolean(3));
            return new(apertura,cierre,costo,domicilio,recoleccion,metodos,caja);
        }
        catch(NpgsqlException) { throw new DependenciaNoDisponibleException(); }
        catch(TimeoutException) { throw new DependenciaNoDisponibleException(); }
    }
    public async Task<bool> GuardarCajaAsync(long admin,GuardarImpresoraCaja datos,CancellationToken ct)
    {
        try
        {
            await using var con=await source.OpenConnectionAsync(ct);
            await using var tx=await con.BeginTransactionAsync(ct);
            await using var scope=new NpgsqlCommand("""
                SELECT r.id_restaurante FROM restaurante r JOIN empleado e ON e.id_restaurante=r.id_restaurante
                JOIN usuario u ON u.id_usuario=e.id_empleado WHERE e.id_empleado=$1 AND e.rol='ADMINISTRADOR' AND u.activo FOR UPDATE OF r
                """,con,tx);
            scope.Parameters.AddWithValue(admin);
            if(await scope.ExecuteScalarAsync(ct) is not long restaurante) return false;
            // Se selecciona la primera caja para no modificar impresoras distintas.
            await using var target=new NpgsqlCommand("SELECT id_impresora FROM impresora WHERE id_restaurante=$1 AND tipo='Caja' ORDER BY id_impresora LIMIT 1 FOR UPDATE",con,tx);
            target.Parameters.AddWithValue(restaurante);
            var existente=await target.ExecuteScalarAsync(ct);
            await using var cmd=new NpgsqlCommand(existente is long ?
                "UPDATE impresora SET nombre=$2,direccion_ip=$3,activa=$4 WHERE id_restaurante=$1 AND id_impresora=$5" :
                "INSERT INTO impresora(id_restaurante,nombre,direccion_ip,tipo,activa) VALUES($1,$2,$3,'Caja',$4)",con,tx);
            cmd.Parameters.AddWithValue(restaurante);cmd.Parameters.AddWithValue(datos.Nombre);
            cmd.Parameters.AddWithValue(datos.DireccionIp);cmd.Parameters.AddWithValue(datos.Activa);
            if(existente is long id) cmd.Parameters.AddWithValue(id);
            await cmd.ExecuteNonQueryAsync(ct);await tx.CommitAsync(ct);return true;
        }
        catch(NpgsqlException) { throw new DependenciaNoDisponibleException(); }
        catch(TimeoutException) { throw new DependenciaNoDisponibleException(); }
    }
    public async Task<bool> GuardarAsync(long admin,ActualizarRestaurante datos,CancellationToken ct)
    {
        try
        {
            await using var con=await source.OpenConnectionAsync(ct);
            await using var tx=await con.BeginTransactionAsync(ct);
            await using var scope=new NpgsqlCommand("""
                SELECT r.id_restaurante FROM restaurante r JOIN empleado e ON e.id_restaurante=r.id_restaurante JOIN usuario u ON u.id_usuario=e.id_empleado
                WHERE e.id_empleado=$1 AND e.rol='ADMINISTRADOR' AND u.activo FOR UPDATE OF r
                """,con,tx);
            scope.Parameters.AddWithValue(admin);
            if(await scope.ExecuteScalarAsync(ct) is not long restaurante) return false;
            await using var count=new NpgsqlCommand("SELECT COUNT(*) FROM metodo_pago WHERE id_restaurante=$1 AND btrim(id_loyverse)<>''",con,tx);
            count.Parameters.AddWithValue(restaurante);
            var total=(long)(await count.ExecuteScalarAsync(ct))!;
            if(total==0) return false;
            await using var verify=new NpgsqlCommand("SELECT COUNT(*) FROM metodo_pago WHERE id_restaurante=$1 AND btrim(id_loyverse)<>'' AND id_metodo_pago=ANY($2)",con,tx);
            verify.Parameters.AddWithValue(restaurante);verify.Parameters.AddWithValue(datos.MetodosActivos.ToArray());
            if((long)(await verify.ExecuteScalarAsync(ct))! != datos.MetodosActivos.Count) return false;
            await using var update=new NpgsqlCommand("""
                UPDATE restaurante SET horario_apertura=$2,horario_cierre=$3,costo_envio=$4,permite_domicilio=$5,permite_recoleccion=$6 WHERE id_restaurante=$1;
                """,con,tx);
            update.Parameters.AddWithValue(restaurante);update.Parameters.AddWithValue(datos.Apertura);update.Parameters.AddWithValue(datos.Cierre);
            update.Parameters.AddWithValue(datos.CostoEnvio);update.Parameters.AddWithValue(datos.PermiteDomicilio);update.Parameters.AddWithValue(datos.PermiteRecoleccion);
            await update.ExecuteNonQueryAsync(ct);
            await using var methods=new NpgsqlCommand("UPDATE metodo_pago SET activo=(id_metodo_pago=ANY($2)) WHERE id_restaurante=$1",con,tx);
            methods.Parameters.AddWithValue(restaurante);methods.Parameters.AddWithValue(datos.MetodosActivos.ToArray());
            await methods.ExecuteNonQueryAsync(ct);
            await tx.CommitAsync(ct);return true;
        }
        catch(NpgsqlException) { throw new DependenciaNoDisponibleException(); }
        catch(TimeoutException) { throw new DependenciaNoDisponibleException(); }
    }
}
