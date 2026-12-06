using LoyOrder.Application;
using LoyOrder.Infrastructure.Persistence;
using Npgsql;

// 7.2.3 · Métodos de pago importados de Loyverse (req. 12) con PostgreSQL real. Usa el restaurante 2 de la base
// temporal para no tocar el método de pago que usan las pruebas del ticket y las comandas.
static class MetodosPagoPostgres
{
    public static async Task<int> ComprobarAsync(NpgsqlDataSource fuente)
    {
        var repo = new CatalogoRepository(fuente);
        async Task<string> Estado() => (string)(await Escalar(fuente,
            "SELECT string_agg(id_loyverse || ':' || nombre || ':' || activo, ',' ORDER BY id_loyverse) FROM metodo_pago WHERE id_restaurante = 2"))!;

        var nuevos = await repo.GuardarMetodosPagoAsync(2, [new("pt-card", "Tarjeta", false), new("pt-cash", "Efectivo", false), new("pt-old", "Vales", true)], default);
        Exigir(nuevos == 2, $"inserta los vigentes y no el eliminado ({nuevos})");
        Exigir(await Estado() == "pt-card:Tarjeta:True,pt-cash:Efectivo:True", "nuevos activos");

        await Ejecutar(fuente, "UPDATE metodo_pago SET activo = false WHERE id_restaurante = 2 AND id_loyverse = 'pt-card'");   // el administrador la desactiva
        var iguales = await repo.GuardarMetodosPagoAsync(2, [new("pt-card", "Tarjeta", false), new("pt-cash", "Efectivo", false)], default);
        Exigir(iguales == 0, "sin cambios no actualiza nada");
        Exigir(await Estado() == "pt-card:Tarjeta:False,pt-cash:Efectivo:True", "respeta lo que desactivó el administrador");

        var cambios = await repo.GuardarMetodosPagoAsync(2, [new("pt-cash", "Efectivo MXN", false), new("pt-card", "Tarjeta", true)], default);
        Exigir(cambios == 1, $"solo cambia el renombrado ({cambios})");
        await repo.GuardarMetodosPagoAsync(2, [new("pt-cash", "Efectivo MXN", true)], default);
        Exigir(await Estado() == "pt-card:Tarjeta:False,pt-cash:Efectivo MXN:False", "renombrado y eliminados desactivados, sin duplicados");

        await repo.GuardarMetodosPagoAsync(2, [new("pt-cash", "Efectivo MXN", false)], default);
        Exigir(await Estado() == "pt-card:Tarjeta:False,pt-cash:Efectivo MXN:False", "un método que reaparece no se reactiva solo: lo decide el administrador");
        Exigir((long)(await Escalar(fuente, "SELECT count(*) FROM metodo_pago WHERE id_restaurante = 1 AND id_loyverse LIKE 'pt-%'"))! == 0, "no toca otros restaurantes");
        Console.WriteLine("  OK   métodos de pago de Loyverse: alta, respeto al administrador, renombre, eliminados y aislamiento");
        return 1;
    }

    private static async Task Ejecutar(NpgsqlDataSource fuente, string sql)
    {
        await using var cmd = fuente.CreateCommand(sql);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<object?> Escalar(NpgsqlDataSource fuente, string sql)
    {
        await using var cmd = fuente.CreateCommand(sql);
        return await cmd.ExecuteScalarAsync();
    }

    private static void Exigir(bool condicion, string que) { if (!condicion) throw new Exception($"Métodos de pago: {que}"); }
}
