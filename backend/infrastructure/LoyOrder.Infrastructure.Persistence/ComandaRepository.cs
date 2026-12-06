using System.Data;
using System.Text.Json;
using LoyOrder.Application;
using Npgsql;
using NpgsqlTypes;
namespace LoyOrder.Infrastructure.Persistence;

/// <summary>
/// Comandas por estación (7.2.20, CU-18). Lee el pedido, las estaciones e impresoras de la 7.2.21 y las modificaciones
/// de la 7.2.12; guarda cada comanda en la tabla comanda. No borra nada.
/// </summary>
public sealed class ComandaRepository(NpgsqlDataSource source) : IComandaRepository
{
    public const string EstacionGeneral = "General";

    public Task<DatosComandas?> ObtenerAsync(long idOperador, string folio, CancellationToken ct) => Ejecutar(async () =>
    {
        await using var con = await source.OpenConnectionAsync(ct);
        await using var tx = await con.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        // Mismo alcance que la operación de pedidos: empleado activo con rol OPERADOR del restaurante del pedido.
        await using var cmd = new NpgsqlCommand("""
            SELECT p.id_pedido, mp.id_restaurante, p.folio, p.estado, p.tipo_entrega, p.fecha_creacion
              FROM public.pedido p
              JOIN public.metodo_pago mp ON mp.id_metodo_pago = p.id_metodo_pago
              JOIN public.empleado e ON e.id_restaurante = mp.id_restaurante
              JOIN public.usuario u ON u.id_usuario = e.id_empleado
             WHERE p.folio = $1 AND e.id_empleado = $2 AND e.rol = 'OPERADOR' AND u.activo
            """, con, tx);
        cmd.Parameters.AddWithValue(folio);
        cmd.Parameters.AddWithValue(idOperador);
        long idPedido, restaurante;
        string folioPedido, estado, entrega;
        DateTimeOffset fecha;
        await using (var r = await cmd.ExecuteReaderAsync(ct))
        {
            if (!await r.ReadAsync(ct)) return null;
            (idPedido, restaurante, folioPedido, estado, entrega) = (r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetString(3), r.GetString(4));
            fecha = new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(5), DateTimeKind.Utc));
        }
        await using var detalle = new NpgsqlCommand("""
            SELECT d.id_variante, d.nombre_producto, v.nombre, d.cantidad, d.indicaciones
              FROM public.detalle_pedido d JOIN public.variante_producto v ON v.id_variante = d.id_variante
             WHERE d.id_pedido = $1 ORDER BY d.id_detalle
            """, con, tx);
        detalle.Parameters.AddWithValue(idPedido);
        var articulos = new List<ArticuloComanda>();
        await using (var r = await detalle.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct))
                articulos.Add(new(r.GetInt64(0), r.GetString(1), Texto(r, 2), r.GetInt32(3), Texto(r, 4)));
        var estaciones = await EstacionesAsync(con, tx, restaurante, articulos.Select(a => a.IdVariante).Distinct().ToArray(), ct);
        await tx.CommitAsync(ct);
        return new DatosComandas(idPedido, restaurante, folioPedido, estado, entrega, fecha,
            articulos.Select(a => new ArticuloConEstacion(a, estaciones[a.IdVariante])).ToList());
    });

    public Task<ModificacionComanda?> UltimaModificacionAsync(long idPedido, long idRestaurante, CancellationToken ct) => Ejecutar(async () =>
    {
        await using var con = await source.OpenConnectionAsync(ct);
        // La 7.2.12 guarda el renglón agregado en datos_nuevos y el anulado en datos_anteriores (JSON de LineaEdicionPedido).
        await using var cmd = new NpgsqlCommand("""
            SELECT m.fecha, u.nombre, m.tipo_cambio, COALESCE(m.datos_nuevos, m.datos_anteriores)::text,
                   (SELECT count(*) FROM public.modificacion_pedido x
                     WHERE x.id_pedido = $1 AND x.tipo_cambio IN ('Agregar artículo', 'Anular artículo'))
              FROM public.modificacion_pedido m JOIN public.usuario u ON u.id_usuario = m.id_empleado
             WHERE m.id_pedido = $1 AND m.tipo_cambio IN ('Agregar artículo', 'Anular artículo')
             ORDER BY m.id_modificacion DESC LIMIT 1
            """, con);
        cmd.Parameters.AddWithValue(idPedido);
        DateTimeOffset fecha; string operador, tipo; ArticuloComanda? articulo; int numero;
        await using (var r = await cmd.ExecuteReaderAsync(ct))
        {
            if (!await r.ReadAsync(ct) || r.IsDBNull(3)) return null;
            fecha = new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(0), DateTimeKind.Utc));
            (operador, tipo, numero) = (r.GetString(1), r.GetString(2), (int)r.GetInt64(4));
            articulo = LeerLinea(r.GetString(3));
        }
        if (articulo is null) return null;
        var estacion = (await EstacionesAsync(con, null, idRestaurante, [articulo.IdVariante], ct))[articulo.IdVariante];
        return new ModificacionComanda(numero, fecha, operador, tipo, articulo, estacion);
    });

    public Task<bool> TieneComandasAsync(long idPedido, string tipo, CancellationToken ct) => Ejecutar(async () =>
    {
        await using var cmd = source.CreateCommand("SELECT EXISTS (SELECT 1 FROM public.comanda WHERE id_pedido = $1 AND tipo_comanda = $2)");
        cmd.Parameters.AddWithValue(idPedido);
        cmd.Parameters.AddWithValue(tipo);
        return (bool)(await cmd.ExecuteScalarAsync(ct))!;
    });

    public Task<long> RegistrarAsync(long idPedido, EstacionComanda estacion, string tipo, DocumentoImpresion documento, CancellationToken ct) => Ejecutar(async () =>
    {
        await using var cmd = source.CreateCommand("""
            INSERT INTO public.comanda (id_pedido, id_estacion, id_impresora, tipo_comanda, contenido)
            VALUES ($1, $2, $3, $4, $5) RETURNING id_comanda
            """);
        cmd.Parameters.AddWithValue(idPedido);
        cmd.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = (object?)estacion.IdEstacion ?? DBNull.Value });
        cmd.Parameters.AddWithValue(estacion.Impresora.IdImpresora);
        cmd.Parameters.AddWithValue(tipo);
        cmd.Parameters.AddWithValue(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(documento));
        return (long)(await cmd.ExecuteScalarAsync(ct))!;
    });

    public Task RegistrarResultadoAsync(long idComanda, bool exito, CancellationToken ct) => Ejecutar(async () =>
    {
        await using var cmd = source.CreateCommand("CALL public.sp_registrar_resultado_impresion($1, $2)");
        cmd.Parameters.AddWithValue(idComanda);
        cmd.Parameters.AddWithValue(exito);
        return await cmd.ExecuteNonQueryAsync(ct);
    });

    public Task<IReadOnlyList<ComandaPendiente>> PorReintentarAsync(long idPedido, CancellationToken ct) => Ejecutar(async () =>
    {
        // La impresora se toma con su IP actual: si el administrador la corrigió, el reintento ya va a la nueva.
        await using var cmd = source.CreateCommand("""
            SELECT c.id_comanda, c.id_estacion, COALESCE(e.nombre, $2), i.id_impresora, i.nombre, i.direccion_ip, c.tipo_comanda, c.contenido::text
              FROM public.comanda c
              JOIN public.impresora i ON i.id_impresora = c.id_impresora
              LEFT JOIN public.estacion_preparacion e ON e.id_estacion = c.id_estacion
             WHERE c.id_pedido = $1 AND c.estado_impresion IN ('Pendiente', 'Fallida')
             ORDER BY c.id_comanda
            """);
        cmd.Parameters.AddWithValue(idPedido);
        cmd.Parameters.AddWithValue(EstacionGeneral);
        var lista = new List<ComandaPendiente>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var documento = JsonSerializer.Deserialize<DocumentoImpresion>(r.GetString(7));
            if (documento is null) continue;
            lista.Add(new(r.GetInt64(0), new EstacionComanda(r.IsDBNull(1) ? null : r.GetInt64(1), r.GetString(2),
                new ImpresoraDestino(r.GetInt64(3), r.GetString(4), r.GetString(5).Trim())), r.GetString(6), documento));
        }
        return (IReadOnlyList<ComandaPendiente>)lista;
    });

    public Task<IReadOnlyList<ComandaRegistrada>> ListarAsync(long idPedido, CancellationToken ct) => Ejecutar(async () =>
    {
        await using var cmd = source.CreateCommand("""
            SELECT c.id_comanda, COALESCE(e.nombre, $2), c.tipo_comanda, c.estado_impresion, c.intentos, c.fecha_emision
              FROM public.comanda c LEFT JOIN public.estacion_preparacion e ON e.id_estacion = c.id_estacion
             WHERE c.id_pedido = $1 ORDER BY c.id_comanda
            """);
        cmd.Parameters.AddWithValue(idPedido);
        cmd.Parameters.AddWithValue(EstacionGeneral);
        var lista = new List<ComandaRegistrada>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            lista.Add(new(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4),
                new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(5), DateTimeKind.Utc))));
        return (IReadOnlyList<ComandaRegistrada>)lista;
    });

    /// <summary>
    /// Estación de cada variante: primero su asignación por variante, luego la de su categoría (solo estaciones e
    /// impresoras de cocina activas). Sin estación, la estación general en la impresora de caja activa; si tampoco hay, null.
    /// </summary>
    private static async Task<Dictionary<long, EstacionComanda?>> EstacionesAsync(NpgsqlConnection con, NpgsqlTransaction? tx,
        long restaurante, long[] variantes, CancellationToken ct)
    {
        var resultado = variantes.ToDictionary(v => v, _ => (EstacionComanda?)null);
        if (variantes.Length == 0) return resultado;
        await using (var cmd = new NpgsqlCommand("""
            SELECT v.id_variante, est.id_estacion, est.nombre, est.id_impresora, est.impresora, est.direccion_ip
              FROM unnest($2::bigint[]) AS v(id_variante)
              JOIN public.variante_producto vp ON vp.id_variante = v.id_variante
              JOIN public.producto p ON p.id_producto = vp.id_producto
              JOIN LATERAL (
                   SELECT e.id_estacion, e.nombre, i.id_impresora, i.nombre AS impresora, i.direccion_ip
                     FROM public.asignacion_estacion a
                     JOIN public.estacion_preparacion e ON e.id_estacion = a.id_estacion AND e.activa AND e.id_restaurante = $1
                     JOIN public.impresora i ON i.id_impresora = e.id_impresora AND i.activa
                    WHERE a.id_variante = v.id_variante OR a.id_categoria = p.id_categoria
                    ORDER BY (a.id_variante IS NULL), a.id_asignacion
                    LIMIT 1) est ON true
            """, con, tx))
        {
            cmd.Parameters.AddWithValue(restaurante);
            cmd.Parameters.AddWithValue(variantes);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
                resultado[r.GetInt64(0)] = new EstacionComanda(r.GetInt64(1), r.GetString(2),
                    new ImpresoraDestino(r.GetInt64(3), r.GetString(4), r.GetString(5).Trim()));
        }
        if (resultado.Values.All(e => e is not null)) return resultado;

        await using var caja = new NpgsqlCommand(
            "SELECT id_impresora, nombre, direccion_ip FROM public.impresora WHERE id_restaurante = $1 AND tipo = 'Caja' AND activa ORDER BY id_impresora LIMIT 1",
            con, tx);
        caja.Parameters.AddWithValue(restaurante);
        EstacionComanda? general = null;
        await using (var r = await caja.ExecuteReaderAsync(ct))
            if (await r.ReadAsync(ct))
                general = new EstacionComanda(null, EstacionGeneral, new ImpresoraDestino(r.GetInt64(0), r.GetString(1), r.GetString(2).Trim()));
        foreach (var v in resultado.Where(x => x.Value is null).Select(x => x.Key).ToList()) resultado[v] = general;
        return resultado;
    }

    /// <summary>Renglón guardado por la 7.2.12 (LineaEdicionPedido serializado con System.Text.Json).</summary>
    internal static ArticuloComanda? LeerLinea(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;
        JsonElement? Campo(string nombre) =>
            raiz.EnumerateObject().Where(p => p.Name.Equals(nombre, StringComparison.OrdinalIgnoreCase)).Select(p => (JsonElement?)p.Value).FirstOrDefault();
        if (Campo("IdVariante") is not { ValueKind: JsonValueKind.Number } id || Campo("Nombre") is not { ValueKind: JsonValueKind.String } nombre)
            return null;
        string? TextoDe(string n) => Campo(n) is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;
        var cantidad = Campo("Cantidad") is { ValueKind: JsonValueKind.Number } c ? c.GetInt32() : 1;
        return new ArticuloComanda(id.GetInt64(), nombre.GetString()!, TextoDe("Variante"), cantidad, TextoDe("Indicaciones"));
    }

    private static string? Texto(NpgsqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);

    private static async Task<T> Ejecutar<T>(Func<Task<T>> accion)
    {
        try { return await accion(); }
        catch (NpgsqlException) { throw new DependenciaNoDisponibleException(); }
        catch (TimeoutException) { throw new DependenciaNoDisponibleException(); }
    }
}
