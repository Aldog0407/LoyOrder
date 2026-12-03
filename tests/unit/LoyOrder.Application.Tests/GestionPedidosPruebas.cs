using LoyOrder.Application;

static partial class Pruebas
{
    public static async Task Prueba_GestionPedidosValidaFolioEstadoYMotivo()
    {
        var repo = new OperacionFalsa();
        var servicio = new OperacionPedidos(repo);
        foreach (var (folio, estado, motivo) in new (string, string, string?)[]
                 { (" ", "Cancelado", "Sin stock"), (new string('X', 31), "En preparación", null),
                   ("LY-1", "Rechazado", null), ("LY-1", "Cancelado", " "), ("LY-1", "Cancelado", new string('X', 1001)) })
            await Datos.Lanza<SolicitudInvalidaException>(() => servicio.CambiarAsync(18, folio, estado, motivo, default));
        Datos.Igual(0, repo.Cambios.Count, "solicitudes inválidas sin persistir");

        await servicio.CambiarAsync(18, "LY-1", "En preparación", "  ", default);
        await servicio.CambiarAsync(18, "LY-1", "Cancelado", "  Sin stock  ", default);
        Datos.Igual<(long, string, string, string?)>((18, "LY-1", "En preparación", null), repo.Cambios[0], "aceptación");
        Datos.Igual<(long, string, string, string?)>((18, "LY-1", "Cancelado", "Sin stock"), repo.Cambios[1], "cancelación con motivo normalizado");
    }

    public static async Task Prueba_EdicionPedidosBloqueaPedidosDespachadosYRevisionesAnteriores()
    {
        var repo = new EdicionPedidoFalsa();
        var stock = new StockCheckout();
        var menu = new MenuFalso();
        var servicio = new EdicionPedidos(repo, menu, new CheckoutFalso(), stock);
        var solicitud = new AgregarArticuloPedido(5, 11, 1, 100);
        await Datos.Lanza<CheckoutCambioException>(() => servicio.AgregarAsync(18, "LY-1", solicitud, default));
        repo.Pedido = repo.Pedido with { Editable = false, Estado = "Enviado" };
        await Datos.Lanza<CheckoutCambioException>(() =>
            servicio.AgregarAsync(18, "LY-1", solicitud with { Revision = 6 }, default));
        var detalle = await servicio.ConsultarAsync(18, "LY-1", default);
        Datos.Cierto(!detalle.Pedido.Editable && detalle.Catalogo.Count == 0, "pedido despachado en modo consulta");
        Datos.Igual(0, menu.Consultados.Count, "no consulta catálogo para pedidos despachados");
        Datos.Igual(0, stock.Consultas, "sin consulta de inventario para ediciones inválidas");
        Datos.Cierto(repo.Agregado is null, "no guarda ediciones fuera de estado o revisión");
    }

    public static async Task Prueba_EdicionPedidosValidaPrecioYStockIncluyendoCantidadExistente()
    {
        var repo = new EdicionPedidoFalsa();
        var catalogo = new CheckoutFalso();
        var stock = new StockCheckout { Stock = [new("v11", 2)] };
        var servicio = new EdicionPedidos(repo, new MenuFalso(), catalogo, stock);
        var solicitud = new AgregarArticuloPedido(6, 11, 1, 100);
        await Datos.Lanza<CheckoutCambioException>(() =>
            servicio.AgregarAsync(18, "LY-1", solicitud with { PrecioEsperado = 101 }, default));
        Datos.Igual(0, stock.Consultas, "no consulta stock con precio desactualizado");
        await Datos.Lanza<CheckoutCambioException>(() => servicio.AgregarAsync(18, "LY-1", solicitud, default));
        Datos.Cierto(repo.Agregado is null, "dos unidades en pedido más una nueva superan existencias");
        stock.Stock = [new("v11", 3)];
        await servicio.AgregarAsync(18, "LY-1", solicitud, default);
        Datos.Igual((18L, "LY-1", solicitud, catalogo.Variantes.Single(), "t1"),
            repo.Agregado!.Value, "agregado validado que se envía al repositorio");
    }

    public static async Task Prueba_EdicionPedidosAnulacionExigeMotivoYIdentificaRenglon()
    {
        var repo = new EdicionPedidoFalsa();
        var servicio = new EdicionPedidos(repo, new MenuFalso(), new CheckoutFalso(), new StockCheckout());
        foreach (var invalida in new AnularArticuloPedido[] { new(6, 9, " "), new(6, 0, "Cambio"), new(-1, 9, "Cambio") })
            await Datos.Lanza<SolicitudInvalidaException>(() => servicio.AnularAsync(18, "LY-1", invalida, default));
        Datos.Cierto(repo.Anulado is null, "anulación inválida sin persistir");
        await servicio.AnularAsync(18, "LY-1", new(6, 9, "  Cambio  "), default);
        Datos.Igual((18L, "LY-1", new AnularArticuloPedido(6, 9, "Cambio")), repo.Anulado!.Value, "anulación solicitada");
    }

    private sealed class OperacionFalsa : IOperacionPedidoRepository
    {
        public List<(long Operador, string Folio, string Estado, string? Motivo)> Cambios { get; } = [];
        public Task<EstadoPedidoActualizado> CambiarAsync(long operador, string folio, string estado, string? motivo, CancellationToken ct)
        {
            Cambios.Add((operador, folio, estado, motivo));
            return Task.FromResult(new EstadoPedidoActualizado(folio, estado));
        }
        public Task<IReadOnlyList<PedidoOperativo>> ListarAsync(long operador, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class EdicionPedidoFalsa : IEdicionPedidoRepository
    {
        public DetalleEdicionPedido Pedido { get; set; } = new("LY-1", "Recibido", true, 6, 200, 25, 225,
            [new(9, 11, "Producto", null, 2, 100, 200)], []);
        public (long Operador, string Folio, AgregarArticuloPedido Datos, VariantePedido Variante, string? Tienda)? Agregado { get; private set; }
        public (long Operador, string Folio, AnularArticuloPedido Datos)? Anulado { get; private set; }

        public Task<DatosEdicionPedido> ConsultarAsync(long operador, string folio, CancellationToken ct) =>
            Task.FromResult(new DatosEdicionPedido(1, "t1", Pedido));
        public Task AgregarAsync(long operador, string folio, AgregarArticuloPedido datos, VariantePedido variante, string? tienda, CancellationToken ct)
        {
            Agregado = (operador, folio, datos, variante, tienda);
            return Task.CompletedTask;
        }
        public Task AnularAsync(long operador, string folio, AnularArticuloPedido datos, CancellationToken ct)
        {
            Anulado = (operador, folio, datos);
            return Task.CompletedTask;
        }
    }
}
