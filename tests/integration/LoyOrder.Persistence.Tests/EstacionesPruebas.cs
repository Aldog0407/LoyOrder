using LoyOrder.Application;
using LoyOrder.Infrastructure.Persistence;
using Npgsql;

static class EstacionesPostgres
{
    public static async Task<int> ComprobarAsync(NpgsqlDataSource admin, string cadena)
    {
        await using var preparar = admin.CreateCommand("""
            WITH restaurante_nuevo AS (
                INSERT INTO public.restaurante(nombre,horario_apertura,horario_cierre,costo_envio)
                VALUES ('Prueba estaciones','09:00','22:00',0) RETURNING id_restaurante
            ), usuario_nuevo AS (
                INSERT INTO public.usuario(nombre,correo,contrasena_hash)
                VALUES ('Admin estaciones','estaciones-admin@prueba.test','solo-pruebas') RETURNING id_usuario
            ), categoria_nueva AS (
                INSERT INTO public.categoria(id_restaurante,nombre)
                SELECT id_restaurante,'Entradas' FROM restaurante_nuevo RETURNING id_categoria
            ), empleado_nuevo AS (
                INSERT INTO public.empleado(id_empleado,id_restaurante,rol)
                SELECT u.id_usuario,r.id_restaurante,'ADMINISTRADOR' FROM usuario_nuevo u CROSS JOIN restaurante_nuevo r
                RETURNING id_empleado
            )
            SELECT id_empleado,id_categoria FROM empleado_nuevo CROSS JOIN categoria_nueva
            """);
        long operador, categoria;
        await using (var datos = await preparar.ExecuteReaderAsync())
        {
            if (!await datos.ReadAsync()) throw new Exception("No se prepararon los datos de estaciones.");
            operador = datos.GetInt64(0);
            categoria = datos.GetInt64(1);
        }

        var conexion = new NpgsqlConnectionStringBuilder(cadena) { Options = "-c role=loyorder_api" };
        await using var fuente = NpgsqlDataSource.Create(conexion.ConnectionString);
        var servicio = new Estaciones(new EstacionRepository(fuente));
        var primera = await servicio.GuardarImpresoraAsync(operador, null, new("Impresora A", "192.0.2.40", true), default);
        var segunda = await servicio.GuardarImpresoraAsync(operador, null, new("Impresora B", "192.0.2.41", true), default);
        var estacionA = await servicio.GuardarEstacionAsync(operador, null, new("Plancha", primera, true), default);
        var estacionB = await servicio.GuardarEstacionAsync(operador, null, new("Mesa fría", segunda, true), default);
        var asignacion = await servicio.AsignarAsync(operador, estacionA, new(categoria, null), default);

        try
        {
            await servicio.AsignarAsync(operador, estacionB, new(categoria, null), default);
            throw new Exception("Se reasignó una categoría sin confirmación.");
        }
        catch (ConflictoEstacionException) { }

        var reasignada = await servicio.AsignarAsync(operador, estacionB, new(categoria, null, true), default);
        var configuracion = await servicio.ConsultarAsync(operador, default);
        if (reasignada != asignacion || configuracion.Asignaciones.Single().IdEstacion != estacionB)
            throw new Exception("La reasignación debe actualizar la fila existente.");
        await servicio.RetirarAsync(operador, estacionB, asignacion, default);
        configuracion = await servicio.ConsultarAsync(operador, default);
        if (configuracion.Asignaciones.Count != 0 || configuracion.Categorias.Single().IdCategoria != categoria)
            throw new Exception("Retirar la asignación debe conservar la categoría.");

        Console.WriteLine("  OK estaciones: alta, reasignación y retiro con el rol restringido de la API");
        return 1;
    }
}
