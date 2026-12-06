using LoyOrder.Application;

// Pruebas de las comandas por estación (7.2.20, CU-18) con el diseño 5.4 (PNG 1 a 4) y dobles en memoria.
sealed class ComandaRepoFalso : IComandaRepository
{
    public static readonly EstacionComanda Alitas = new(1, "Alitas", new(11, "Cocina alitas", "10.0.0.11"));
    public static readonly EstacionComanda Papas = new(2, "Papas y complementos", new(12, "Cocina papas", "10.0.0.12"));
    public static readonly EstacionComanda General = new(null, "General", new(3, "Caja", "10.0.0.3"));

    public DatosComandas? Pedido { get; set; } = DatosComandaPrueba.Pedido("En preparación");
    public ModificacionComanda? Modificacion { get; set; }
    public List<(long Id, EstacionComanda Estacion, string Tipo, DocumentoImpresion Doc, bool? Exito)> Comandas { get; } = [];

    public Task<DatosComandas?> ObtenerAsync(long idOperador, string folio, CancellationToken ct) =>
        Task.FromResult(Pedido?.Folio == folio ? Pedido : null);
    public Task<ModificacionComanda?> UltimaModificacionAsync(long idPedido, long idRestaurante, CancellationToken ct) => Task.FromResult(Modificacion);
    public Task<bool> TieneComandasAsync(long idPedido, string tipo, CancellationToken ct) => Task.FromResult(Comandas.Any(c => c.Tipo == tipo));
    public Task<long> RegistrarAsync(long idPedido, EstacionComanda estacion, string tipo, DocumentoImpresion documento, CancellationToken ct)
    {
        Comandas.Add((Comandas.Count + 1, estacion, tipo, documento, null));
        return Task.FromResult((long)Comandas.Count);
    }
    public Task RegistrarResultadoAsync(long idComanda, bool exito, CancellationToken ct)
    {
        var i = (int)idComanda - 1;
        Comandas[i] = Comandas[i] with { Exito = exito };
        return Task.CompletedTask;
    }
    public Task<IReadOnlyList<ComandaPendiente>> PorReintentarAsync(long idPedido, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ComandaPendiente>>(Comandas.Where(c => c.Exito != true).Select(c => new ComandaPendiente(c.Id, c.Estacion, c.Tipo, c.Doc)).ToList());
    public Task<IReadOnlyList<ComandaRegistrada>> ListarAsync(long idPedido, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ComandaRegistrada>>(Comandas.Select(c => new ComandaRegistrada(c.Id, c.Estacion.Nombre, c.Tipo,
            c.Exito switch { true => "Enviada", false => "Fallida", _ => "Pendiente" }, 1, DateTimeOffset.UtcNow)).ToList());
}

static class DatosComandaPrueba
{
    // Pedido a las 19:35 de Ciudad de México
    public static readonly DateTimeOffset Pedido1935 = new(2026, 10, 29, 1, 35, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset Ahora1942 = new(2026, 10, 29, 1, 42, 0, TimeSpan.Zero);

    public static DatosComandas Pedido(string estado, bool sinEstacionNiCaja = false) => new(127, 1, "LO-0127", estado, TiposEntrega.Domicilio, Pedido1935,
    [
        new(new(10, "Alitas", "10 piezas", 1, "Salsa BBQ\nSin aderezo ranch"), ComandaRepoFalso.Alitas),
        new(new(20, "Boneless 250 g", null, 1, "Salsa búfalo"), ComandaRepoFalso.Alitas),
        new(new(30, "Papas a la francesa", null, 2, null), ComandaRepoFalso.Papas),
        new(new(40, "Refresco", "Cola", 1, null), sinEstacionNiCaja ? null : ComandaRepoFalso.General),
    ]);

    public static (ComandaRepoFalso Repo, ImpresoraFalsa Impresora, ServicioComandas Servicio) Crear()
    {
        var repo = new ComandaRepoFalso();
        var impresora = new ImpresoraFalsa();
        return (repo, impresora, new ServicioComandas(repo, impresora, DatosTicketPrueba.Config(), new RelojFalso(Ahora1942)));
    }
}

static partial class Pruebas
{
    public static Task Prueba_ComandaNormalComoElDiseno54()
    {
        var doc = FormatoComanda.Crear(TiposComanda.Normal, "Alitas", "LO-0127", TiposEntrega.Domicilio, DatosComandaPrueba.Pedido1935,
            DatosComandaPrueba.Pedido1935, DatosTicketPrueba.Mexico,
            [new(10, "Alitas", "10 piezas", 1, "Salsa BBQ\nSin aderezo ranch"), new(20, "Boneless 250 g", null, 1, "Salsa búfalo")],
            ["Alitas", "Papas y complementos"]);
        var texto = doc.ComoTexto();
        foreach (var esperado in new[] { "ALITAS", "COMANDA", "FOLIO LO-0127", "Pedido: 19:35", "Impresa: 19:35", "A DOMICILIO",
                     "1 x Alitas 10 piezas", "    > Salsa BBQ", "    > Sin aderezo ranch", "1 x Boneless 250 g", "    > Salsa búfalo",
                     "Artículos de esta estación:", "Estaciones del pedido:", "Alitas, Papas y complementos", "Pedido en línea - LoyOrder" })
            Datos.Cierto(texto.Contains(esperado), $"falta \"{esperado}\"");
        Datos.Cierto(!texto.Contains('$'), "la comanda no lleva precios (RN-01)");
        Datos.Cierto(doc.Lineas.Single(l => l.Texto.StartsWith("Artículos de esta")).Texto.EndsWith(" 2"), "total de artículos de la estación");
        Datos.Cierto(doc.Lineas.Single(l => l.Texto.StartsWith("1 x Alitas")) is { Alto: true, Doble: false }, "artículos a doble alto");
        Datos.Cierto(doc.Lineas.All(l => l.Texto.Length <= (l.Doble ? 24 : 48)), "ancho máximo");
        return Task.CompletedTask;
    }

    public static Task Prueba_ComandasAdicionalAnulacionYPrioritaria()
    {
        var m = new ModificacionComanda(1, DatosComandaPrueba.Ahora1942, "Ana", "Agregar artículo", new(30, "Papas a la francesa", null, 1, "Extra queso"), ComandaRepoFalso.Papas);
        string Texto(string tipo, ModificacionComanda? mod) => FormatoComanda.Crear(tipo, "Papas y complementos", "LO-0127", TiposEntrega.Recoleccion,
            DatosComandaPrueba.Pedido1935, DatosComandaPrueba.Ahora1942, DatosTicketPrueba.Mexico, [m.Articulo], ["Alitas", "Papas y complementos"], mod).ComoTexto();
        var adicional = Texto(TiposComanda.Adicional, m);
        foreach (var e in new[] { "+ ADICIONAL +", "AGREGAR AL PEDIDO:", "+ 1 x Papas a la francesa", "      > Extra queso",
                     "Modificación 1 a las 19:42 (Ana)", "RECOGER EN EL LOCAL", "Impresa: 19:42" })
            Datos.Cierto(adicional.Contains(e), $"adicional: falta \"{e}\"");
        var anulacion = Texto(TiposComanda.Anulacion, m with { Tipo = "Anular artículo" });
        foreach (var e in new[] { "- ANULACIÓN -", "YA NO PREPARAR:", "- 1 x Papas a la francesa", "Lo demás de la comanda anterior sigue igual." })
            Datos.Cierto(anulacion.Contains(e), $"anulación: falta \"{e}\"");
        var prioritario = Texto(TiposComanda.Prioritario, null);
        foreach (var e in new[] { "*** PRIORITARIO ***", "PREPARAR PRIMERO", "Adelantado: 19:42", "Reemplaza a la comanda anterior de este folio." })
            Datos.Cierto(prioritario.Contains(e), $"prioritario: falta \"{e}\"");
        Datos.Cierto(!adicional.Contains("Artículos de esta estación"), "el conteo es solo de la comanda normal");
        return Task.CompletedTask;
    }

    public static async Task Prueba_NormalesUnaPorEstacionConGeneralEnCaja()
    {
        var (repo, impresora, s) = DatosComandaPrueba.Crear();
        var r = await s.ImprimirNormalesAsync(5, "LO-0127", default);
        Datos.Igual((3, 0), (r.Enviadas, r.Fallidas), "Alitas, Papas y General");
        Datos.Igual("Cocina alitas,Cocina papas,Caja", string.Join(",", impresora.Enviados.Select(e => e.Destino.Nombre)), "impresoras");
        var alitas = impresora.Enviados[0].Doc.ComoTexto();
        Datos.Cierto(alitas.Contains("Boneless") && !alitas.Contains("Papas a la francesa"), "cada estación solo con sus artículos");
        Datos.Cierto(repo.Comandas.All(c => c.Tipo == TiposComanda.Normal && c.Exito == true), "registradas como enviadas");
        var otra = await s.ImprimirNormalesAsync(5, "LO-0127", default);
        Datos.Igual(0, otra.Enviadas, "no se reimprimen si ya salieron");
        Datos.Cierto(otra.Avisos.Single().Contains("ya se habían impreso"), "aviso");
    }

    public static async Task Prueba_NormalesAvisanArticulosSinImpresoraYCaidas()
    {
        var (repo, impresora, s) = DatosComandaPrueba.Crear();
        repo.Pedido = DatosComandaPrueba.Pedido("En preparación", sinEstacionNiCaja: true);
        impresora.Caida = true;
        var r = await s.ImprimirNormalesAsync(5, "LO-0127", default);
        Datos.Igual((0, 2), (r.Enviadas, r.Fallidas), "dos estaciones caídas");
        Datos.Cierto(r.Avisos.Count(a => a.Contains("no respondió")) == 2 && r.Avisos.Any(a => a.StartsWith("1 artículo(s) no tienen estación")), "avisos");
        Datos.Cierto(repo.Comandas.All(c => c.Exito == false), "registradas como fallidas");
        impresora.Caida = false;
        var reintento = await s.ReintentarAsync(5, "LO-0127", default);
        Datos.Igual((2, 0), (reintento.Enviadas, reintento.Fallidas), "reintento de las fallidas");
        Datos.Cierto((await s.ReintentarAsync(5, "LO-0127", default)).Avisos.Single().Contains("No hay comandas"), "nada pendiente");
    }

    public static async Task Prueba_ModificacionSoloEnPreparacionYEnSuEstacion()
    {
        var (repo, impresora, s) = DatosComandaPrueba.Crear();
        repo.Modificacion = new(2, DatosComandaPrueba.Ahora1942, "Ana", "Anular artículo", new(20, "Boneless 250 g", null, 1, "Salsa búfalo"), ComandaRepoFalso.Alitas);
        var r = await s.ImprimirModificacionAsync(5, "LO-0127", default);
        Datos.Igual(1, r!.Enviadas, "una comanda");
        Datos.Cierto(repo.Comandas.Single() is { Tipo: TiposComanda.Anulacion } c && c.Estacion == ComandaRepoFalso.Alitas, "anulación en Alitas");
        Datos.Cierto(impresora.Enviados.Single().Doc.ComoTexto().Contains("Modificación 2 a las 19:42 (Ana)"), "pie de modificación");
        repo.Modificacion = repo.Modificacion with { Tipo = "Agregar artículo" };
        await s.ImprimirModificacionAsync(5, "LO-0127", default);
        Datos.Igual(TiposComanda.Adicional, repo.Comandas[^1].Tipo, "adicional");
        repo.Pedido = DatosComandaPrueba.Pedido("Recibido");
        Datos.Cierto(await s.ImprimirModificacionAsync(5, "LO-0127", default) is null, "en Recibido no se imprime");
    }

    public static async Task Prueba_PrioritarioSoloEnPreparacionYEnTodasLasEstaciones()
    {
        var (repo, impresora, s) = DatosComandaPrueba.Crear();
        var r = await s.ImprimirPrioritarioAsync(5, "LO-0127", default);
        Datos.Igual(3, r.Enviadas, "todas las estaciones");
        Datos.Cierto(repo.Comandas.All(c => c.Tipo == TiposComanda.Prioritario), "tipo prioritario");
        Datos.Cierto(impresora.Enviados.All(e => e.Doc.ComoTexto().Contains("PRIORITARIO")), "marca");
        repo.Pedido = DatosComandaPrueba.Pedido("Enviado");
        await Datos.Lanza<ComandaNoPermitidaException>(() => s.ImprimirPrioritarioAsync(5, "LO-0127", default));
        await Datos.Lanza<PedidoNoEncontradoException>(() => s.ImprimirPrioritarioAsync(5, "LO-OTRO", default));
        await Datos.Lanza<SolicitudInvalidaException>(() => s.ReintentarAsync(5, new string('x', 31), default));
    }
}
