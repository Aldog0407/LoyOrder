using LoyOrder.Application;
using LoyOrder.Infrastructure.Persistence;
using Npgsql;

// 7.2.20 · CU-18 comandas por estación con PostgreSQL real. Corre después de TicketPostgres: reutiliza su cliente,
// su método de pago y su impresora de caja (192.168.123.100), y crea sus propias estaciones e impresoras de cocina.
static class ComandaPostgres
{
    public static async Task<int> ComprobarAsync(NpgsqlDataSource fuente)
    {
        await Ejecutar(fuente, """
            INSERT INTO impresora (id_restaurante, nombre, direccion_ip, tipo, activa) VALUES
                (1, 'Cocina A', '10.0.1.1', 'Cocina', true), (1, 'Cocina B', '10.0.1.2', 'Cocina', true);
            INSERT INTO estacion_preparacion (id_restaurante, id_impresora, nombre)
                SELECT 1, id_impresora, CASE nombre WHEN 'Cocina A' THEN 'Alitas' ELSE 'Bebidas' END FROM impresora WHERE nombre IN ('Cocina A', 'Cocina B');
            -- Alitas y Hamburguesas por categoría a la estación Alitas; la variante Sencilla, a Bebidas (la variante manda).
            INSERT INTO asignacion_estacion (id_estacion, id_categoria)
                SELECT e.id_estacion, c.id_categoria FROM estacion_preparacion e, categoria c WHERE e.nombre = 'Alitas' AND c.id_loyverse IN ('c-alitas', 'c-hamb');
            INSERT INTO asignacion_estacion (id_estacion, id_variante)
                SELECT e.id_estacion, v.id_variante FROM estacion_preparacion e, variante_producto v WHERE e.nombre = 'Bebidas' AND v.id_loyverse = 'v-sencilla';
            WITH p AS (
                INSERT INTO pedido (folio, id_cliente, id_metodo_pago, estado, tipo_entrega, subtotal, costo_envio, total)
                SELECT 'COMANDA-1', u.id_usuario, mp.id_metodo_pago, 'En preparación', 'Recolección', 300, 0, 300
                  FROM usuario u, metodo_pago mp WHERE u.correo = 'ticket-cliente@prueba.test' AND mp.id_loyverse = 'mp-ticket'
                RETURNING id_pedido)
            INSERT INTO detalle_pedido (id_pedido, id_variante, nombre_producto, cantidad, precio_unitario, subtotal, indicaciones)
            SELECT p.id_pedido, v.id_variante, x.nombre, x.cantidad, 50, 50 * x.cantidad, x.indicaciones
              FROM p, (VALUES ('v-6', 'Alitas BBQ', 1, 'Salsa BBQ'), ('v-sencilla', 'Clásica', 1, NULL), ('v-pay', 'Pay de queso', 2, NULL))
                      AS x(variante, nombre, cantidad, indicaciones)
              JOIN variante_producto v ON v.id_loyverse = x.variante;
            """);
        var operador = await Empleado(fuente, "comanda-op@prueba.test", 1);
        var otro = await Empleado(fuente, "comanda-op-otro@prueba.test", 2);
        var repo = new ComandaRepository(fuente);

        // 1. Estación de cada artículo
        var pedido = await repo.ObtenerAsync(operador, "COMANDA-1", default) ?? throw new Exception("Comandas: el operador no encontró su pedido");
        string Estacion(string nombre) => pedido.Articulos.Single(a => a.Articulo.Nombre == nombre).Estacion?.Nombre ?? "(ninguna)";
        Exigir((Estacion("Alitas BBQ"), Estacion("Clásica"), Estacion("Pay de queso")) == ("Alitas", "Bebidas", "General"),
            "por categoría, por variante (manda sobre la categoría) y general");
        Exigir(pedido.Articulos.Single(a => a.Articulo.Nombre == "Pay de queso").Estacion!.Impresora.Direccion == "192.168.123.100", "la general sale en la caja activa");
        Exigir(pedido.Articulos.Single(a => a.Articulo.Nombre == "Alitas BBQ").Articulo.Indicaciones == "Salsa BBQ", "indicaciones");
        Exigir(await repo.ObtenerAsync(otro, "COMANDA-1", default) is null, "un operador de otro restaurante no ve el pedido");
        await Ejecutar(fuente, "UPDATE estacion_preparacion SET activa = false WHERE nombre = 'Bebidas'");
        pedido = (await repo.ObtenerAsync(operador, "COMANDA-1", default))!;
        Exigir(Estacion("Clásica") == "Alitas", "con su estación inactiva, la variante usa la de su categoría");

        // 2. Imprimir, registrar resultado y reintentar con el servicio real
        var impresora = new Impresora();
        var servicio = new ServicioComandas(repo, impresora, new ConfiguracionTicket(null, null, TimeZoneInfo.Utc), TimeProvider.System);
        impresora.Caida = true;
        var r = await servicio.ImprimirNormalesAsync(operador, "COMANDA-1", default);
        Exigir((r.Enviadas, r.Fallidas) == (0, 2), "dos comandas (Alitas y General) fallidas");
        Exigir(await Escalar(fuente, "SELECT count(*) FROM comanda c JOIN pedido p USING (id_pedido) WHERE p.folio = 'COMANDA-1' AND estado_impresion = 'Fallida' AND intentos = 1") == 2,
            "quedan Fallidas con 1 intento");
        Exigir(await repo.TieneComandasAsync(pedido.IdPedido, TiposComanda.Normal, default), "ya tiene comandas normales");
        impresora.Caida = false;
        var reintento = await servicio.ReintentarAsync(operador, "COMANDA-1", default);
        Exigir((reintento.Enviadas, reintento.Fallidas) == (2, 0), "el reintento las manda");
        Exigir(impresora.Enviados.Select(d => d.Lineas.Count).All(n => n > 10), "el contenido guardado se recupera completo");
        var lista = await repo.ListarAsync(pedido.IdPedido, default);
        Exigir(lista.Count == 2 && lista.All(c => c is { Estado: "Enviada", Intentos: 2 }) && lista.Any(c => c.Estacion == "General"), "historial de comandas");
        Exigir((await repo.PorReintentarAsync(pedido.IdPedido, default)).Count == 0, "nada por reintentar");

        // 3. Última modificación de la 7.2.12 (JSON de LineaEdicionPedido en datos_nuevos)
        await Ejecutar(fuente, $"""
            INSERT INTO modificacion_pedido (id_pedido, id_empleado, tipo_cambio, descripcion, datos_nuevos)
            SELECT {pedido.IdPedido}, {operador}, 'Agregar artículo', 'Agregó 1 × Clásica',
                   jsonb_build_object('Id', 99, 'IdVariante', v.id_variante, 'Nombre', 'Clásica', 'Variante', 'Sencilla', 'Cantidad', 1,
                                      'PrecioUnitario', 50, 'Subtotal', 50, 'Indicaciones', null)
              FROM variante_producto v WHERE v.id_loyverse = 'v-sencilla'
            """);
        var m = await repo.UltimaModificacionAsync(pedido.IdPedido, 1, default) ?? throw new Exception("Comandas: no leyó la modificación");
        Exigir(m is { Numero: 1, Operador: "comanda-op@prueba.test", Tipo: "Agregar artículo" } && m.Articulo is { Nombre: "Clásica", Variante: "Sencilla", Cantidad: 1 }
            && m.Estacion?.Nombre == "Alitas", "modificación con su artículo y estación");
        Exigir(await Escalar(fuente, "SELECT count(*) FROM information_schema.role_table_grants WHERE grantee = 'loyorder_api' AND table_name = 'comanda' AND privilege_type IN ('INSERT', 'UPDATE')") == 2,
            "la API puede registrar comandas");
        Console.WriteLine("  OK   comandas por estación: estaciones, general en caja, registro, reintento y modificación");
        return 1;
    }

    private static async Task<long> Empleado(NpgsqlDataSource fuente, string correo, long restaurante)
    {
        await using var cmd = fuente.CreateCommand("""
            WITH u AS (INSERT INTO usuario(nombre, correo, contrasena_hash) VALUES ($1, $1, 'solo-pruebas') RETURNING id_usuario)
            INSERT INTO empleado(id_empleado, id_restaurante, rol) SELECT id_usuario, $2, 'OPERADOR' FROM u RETURNING id_empleado
            """);
        cmd.Parameters.AddWithValue(correo);
        cmd.Parameters.AddWithValue(restaurante);
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    private static async Task Ejecutar(NpgsqlDataSource fuente, string sql)
    {
        await using var cmd = fuente.CreateCommand(sql);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<long> Escalar(NpgsqlDataSource fuente, string sql)
    {
        await using var cmd = fuente.CreateCommand(sql);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    private static void Exigir(bool condicion, string que) { if (!condicion) throw new Exception($"Comandas: {que}"); }

    private sealed class Impresora : IImpresoraTermica
    {
        public bool Caida { get; set; }
        public List<DocumentoImpresion> Enviados { get; } = [];
        public Task ImprimirAsync(ImpresoraDestino destino, DocumentoImpresion documento, CancellationToken ct)
        {
            if (Caida) throw new ImpresoraNoDisponibleException(destino.Nombre);
            Enviados.Add(documento);
            return Task.CompletedTask;
        }
        public Task ImprimirPruebaAsync(ImpresoraDestino destino, DocumentoImpresion encabezado, CancellationToken ct) => Task.CompletedTask;
    }
}
