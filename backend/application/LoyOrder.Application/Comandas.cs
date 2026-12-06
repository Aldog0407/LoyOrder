namespace LoyOrder.Application;

// Actividad 7.2.20 · CU-18 Imprimir comandas por estación de preparación (req. 16). Diseño 5.4, PNG 1 a 4.
// La cocina no tiene pantallas: cada estación recibe en su impresora (7.2.21) solo sus artículos, sin precios.
//   NORMAL      al aceptar el pedido (Recibido → En preparación), una por estación.
//   ADICIONAL   al agregar un artículo con el pedido en preparación (7.2.12), solo en su estación (FA 3.a, RN-02).
//   ANULACIÓN   al anular un artículo con el pedido en preparación, solo en su estación (FA 3.a).
//   PRIORITARIO al adelantar el pedido, en todas sus estaciones (FA 3.b).
// Los artículos sin estación salen en la estación general, que se imprime en la impresora de caja (CU-10 FA 4.a).
// Cada comanda queda en la tabla comanda (Pendiente, Enviada o Fallida) y las fallidas se pueden reintentar.
// Una impresora caída nunca deshace el cambio de estado ni la modificación del pedido: solo deja un aviso.

public static class TiposComanda
{
    public const string Normal = "Normal";
    public const string Adicional = "Adicional";
    public const string Anulacion = "Anulación";
    public const string Prioritario = "Prioritario";
}

public sealed record ArticuloComanda(long IdVariante, string Nombre, string? Variante, int Cantidad, string? Indicaciones);

/// <param name="IdEstacion">null en la estación general (impresora de caja).</param>
public sealed record EstacionComanda(long? IdEstacion, string Nombre, ImpresoraDestino Impresora);

/// <param name="Estacion">null si el artículo no tiene estación y tampoco hay impresora de caja.</param>
public sealed record ArticuloConEstacion(ArticuloComanda Articulo, EstacionComanda? Estacion);

public sealed record DatosComandas(long IdPedido, long IdRestaurante, string Folio, string Estado, string TipoEntrega,
    DateTimeOffset FechaPedido, IReadOnlyList<ArticuloConEstacion> Articulos);

/// <param name="Numero">Cuántas modificaciones lleva el pedido.</param>
public sealed record ModificacionComanda(int Numero, DateTimeOffset Fecha, string Operador, string Tipo,
    ArticuloComanda Articulo, EstacionComanda? Estacion);

public sealed record ComandaPendiente(long IdComanda, EstacionComanda Estacion, string Tipo, DocumentoImpresion Documento);

public sealed record ComandaRegistrada(long IdComanda, string Estacion, string Tipo, string Estado, int Intentos, DateTimeOffset Fecha);

public sealed record ResultadoComandas(int Enviadas, int Fallidas, IReadOnlyList<string> Avisos);

public interface IComandaRepository
{
    /// <summary>Pedido del restaurante del operador con la estación de cada artículo; null si no existe o es de otro restaurante.</summary>
    Task<DatosComandas?> ObtenerAsync(long idOperador, string folio, CancellationToken ct);
    /// <summary>Última modificación de artículos del pedido (7.2.12), con la estación del artículo.</summary>
    Task<ModificacionComanda?> UltimaModificacionAsync(long idPedido, long idRestaurante, CancellationToken ct);
    Task<bool> TieneComandasAsync(long idPedido, string tipo, CancellationToken ct);
    /// <summary>Guarda la comanda como Pendiente con su contenido y regresa su id.</summary>
    Task<long> RegistrarAsync(long idPedido, EstacionComanda estacion, string tipo, DocumentoImpresion documento, CancellationToken ct);
    /// <summary>Marca Enviada o Fallida y suma un intento (sp_registrar_resultado_impresion).</summary>
    Task RegistrarResultadoAsync(long idComanda, bool exito, CancellationToken ct);
    /// <summary>Comandas Pendientes o Fallidas del pedido, para reintentar.</summary>
    Task<IReadOnlyList<ComandaPendiente>> PorReintentarAsync(long idPedido, CancellationToken ct);
    Task<IReadOnlyList<ComandaRegistrada>> ListarAsync(long idPedido, CancellationToken ct);
}

public sealed class ComandaNoPermitidaException(string mensaje) : Exception(mensaje);

// ------------------------------------------------------------------ formato (diseño 5.4, PNG 1 a 4)

public static class FormatoComanda
{
    /// <param name="articulos">Solo los de esta estación.</param>
    /// <param name="estacionesDelPedido">Todas las estaciones del pedido, para el pie.</param>
    public static DocumentoImpresion Crear(string tipo, string estacion, string folio, string tipoEntrega,
        DateTimeOffset fechaPedido, DateTimeOffset fechaImpresion, TimeZoneInfo zona, IReadOnlyList<ArticuloComanda> articulos,
        IReadOnlyList<string> estacionesDelPedido, ModificacionComanda? modificacion = null)
    {
        var l = new List<LineaImpresion>();
        string Hora(DateTimeOffset f) => TimeZoneInfo.ConvertTime(f, zona).ToString("HH:mm");
        void Agregar(IEnumerable<string> textos, Alineacion a = Alineacion.Izquierda, bool negrita = false, bool doble = false, bool alto = false)
        {
            foreach (var texto in textos) l.Add(new(texto, a, negrita, doble, false, alto));
        }

        // Encabezado: estación y tipo de comanda
        Agregar(Papel.Partir(Papel.Limpiar(estacion).ToUpperInvariant(), Papel.AnchoDoble), Alineacion.Centro, true, true);
        if (tipo == TiposComanda.Normal) Agregar(["COMANDA"], Alineacion.Centro, true, true);
        else l.Add(new(Papel.Banda(tipo switch
        {
            TiposComanda.Adicional => "+ ADICIONAL +",
            TiposComanda.Anulacion => "- ANULACIÓN -",
            _ => "*** PRIORITARIO ***",
        }, Papel.AnchoDoble), Alineacion.Izquierda, true, true, true));
        if (tipo == TiposComanda.Prioritario) l.Add(new("PREPARAR PRIMERO", Alineacion.Centro, true));
        l.Add(new(Papel.Linea('=')));

        // Folio, horas y entrega
        Agregar(Papel.Partir("FOLIO " + Papel.Limpiar(folio), Papel.AnchoDoble), Alineacion.Centro, true, true);
        var etiqueta = tipo == TiposComanda.Prioritario ? "Adelantado: " : "Impresa: ";
        Agregar(Papel.DosColumnas("Pedido: " + Hora(fechaPedido), etiqueta + Hora(fechaImpresion)), negrita: true);
        Agregar(Papel.DosColumnas("Entrega:", tipoEntrega == TiposEntrega.Domicilio ? "A DOMICILIO" : "RECOGER EN EL LOCAL"), negrita: true);
        l.Add(new(Papel.Linea('=')));

        // Artículos de esta estación, sin precios
        if (tipo == TiposComanda.Adicional) l.Add(new("AGREGAR AL PEDIDO:", Negrita: true));
        if (tipo == TiposComanda.Anulacion) l.Add(new("YA NO PREPARAR:", Negrita: true));
        var signo = tipo switch { TiposComanda.Adicional => "+ ", TiposComanda.Anulacion => "- ", _ => "" };
        var sangria = signo.Length == 0 ? 4 : 6;
        foreach (var a in articulos)
        {
            Agregar(Papel.Partir($"{signo}{a.Cantidad} x {NombreArticulo(a)}", Papel.Ancho, sangria), negrita: true, alto: true);
            foreach (var indicacion in (a.Indicaciones ?? "").Split('\n').Select(Papel.Limpiar).Where(i => i.Length > 0))
                foreach (var parte in Papel.Partir("> " + indicacion, Papel.Ancho - sangria, 2))
                    l.Add(new(new string(' ', sangria) + parte, Negrita: true));
        }
        l.Add(new(""));

        // Pie
        if (tipo == TiposComanda.Normal)
            Agregar(Papel.DosColumnas("Artículos de esta estación:", articulos.Sum(a => a.Cantidad).ToString()), negrita: true);
        if (tipo == TiposComanda.Anulacion) l.Add(new("Lo demás de la comanda anterior sigue igual.", Negrita: true));
        l.Add(new(Papel.Linea('-')));
        if (modificacion is not null)
            Agregar(Papel.Partir($"Modificación {modificacion.Numero} a las {Hora(modificacion.Fecha)} ({Papel.Limpiar(modificacion.Operador)})", Papel.Ancho), negrita: true);
        if (tipo == TiposComanda.Prioritario) l.Add(new("Reemplaza a la comanda anterior de este folio.", Negrita: true));
        l.Add(new("Estaciones del pedido:"));
        Agregar(Papel.Partir(string.Join(", ", estacionesDelPedido.Select(Papel.Limpiar)), Papel.Ancho));
        l.Add(new("Pedido en línea - LoyOrder", Alineacion.Centro));
        return new DocumentoImpresion(l);
    }

    public static string NombreArticulo(ArticuloComanda a) =>
        FormatoTicket.NombreArticulo(new ArticuloTicket(a.Nombre, a.Variante, a.Cantidad, 0, 0, null));
}

// ------------------------------------------------------------------ caso de uso

public sealed class ServicioComandas(IComandaRepository repositorio, IImpresoraTermica impresora, ConfiguracionTicket config,
    TimeProvider reloj)
{
    private const string EnPreparacion = "En preparación";

    /// <summary>Comandas normales al aceptar el pedido. Si ya se imprimieron, no se repiten.</summary>
    public async Task<ResultadoComandas> ImprimirNormalesAsync(long idOperador, string folio, CancellationToken ct)
    {
        var pedido = await PedidoAsync(idOperador, folio, ct);
        if (await repositorio.TieneComandasAsync(pedido.IdPedido, TiposComanda.Normal, ct))
            return new(0, 0, ["Las comandas de este pedido ya se habían impreso. Si alguna falló, usa \"Reintentar comandas\"."]);
        return await ImprimirPorEstacionAsync(pedido, TiposComanda.Normal, ct);
    }

    /// <summary>Comanda ADICIONAL o de ANULACIÓN de la última modificación, solo si el pedido ya está en preparación.</summary>
    public async Task<ResultadoComandas?> ImprimirModificacionAsync(long idOperador, string folio, CancellationToken ct)
    {
        var pedido = await PedidoAsync(idOperador, folio, ct);
        // En Recibido todavía no sale ninguna comanda: el cambio ya va incluido en la normal al aceptar.
        if (pedido.Estado != EnPreparacion) return null;
        var m = await repositorio.UltimaModificacionAsync(pedido.IdPedido, pedido.IdRestaurante, ct);
        if (m is null) return null;
        var tipo = m.Tipo.StartsWith("Anular", StringComparison.OrdinalIgnoreCase) ? TiposComanda.Anulacion : TiposComanda.Adicional;
        if (m.Estacion is null) return new(0, 0, [SinImpresora(1)]);
        var fecha = reloj.GetUtcNow();
        var documento = FormatoComanda.Crear(tipo, m.Estacion.Nombre, pedido.Folio, pedido.TipoEntrega, pedido.FechaPedido, fecha,
            config.Zona, [m.Articulo], Estaciones(pedido), m);
        var (ok, aviso) = await EnviarAsync(pedido.IdPedido, m.Estacion, tipo, documento, ct);
        return new(ok ? 1 : 0, ok ? 0 : 1, aviso is null ? [] : [aviso]);
    }

    /// <summary>Adelanta el pedido: reimprime las comandas de todas sus estaciones con la marca PRIORITARIO.</summary>
    public async Task<ResultadoComandas> ImprimirPrioritarioAsync(long idOperador, string folio, CancellationToken ct)
    {
        var pedido = await PedidoAsync(idOperador, folio, ct);
        if (pedido.Estado != EnPreparacion)
            throw new ComandaNoPermitidaException("Solo se puede adelantar un pedido en preparación.");
        return await ImprimirPorEstacionAsync(pedido, TiposComanda.Prioritario, ct);
    }

    /// <summary>Vuelve a mandar las comandas Pendientes o Fallidas del pedido (CU-18, reintentar).</summary>
    public async Task<ResultadoComandas> ReintentarAsync(long idOperador, string folio, CancellationToken ct)
    {
        var pedido = await PedidoAsync(idOperador, folio, ct);
        var pendientes = await repositorio.PorReintentarAsync(pedido.IdPedido, ct);
        if (pendientes.Count == 0) return new(0, 0, ["No hay comandas pendientes ni fallidas en este pedido."]);
        int enviadas = 0, fallidas = 0;
        var avisos = new List<string>();
        foreach (var c in pendientes)
        {
            var (ok, aviso) = await MandarAsync(c.IdComanda, c.Estacion, c.Documento, ct);
            if (ok) enviadas++; else fallidas++;
            if (aviso is not null) avisos.Add(aviso);
        }
        return new(enviadas, fallidas, avisos);
    }

    public async Task<IReadOnlyList<ComandaRegistrada>> ListarAsync(long idOperador, string folio, CancellationToken ct) =>
        await repositorio.ListarAsync((await PedidoAsync(idOperador, folio, ct)).IdPedido, ct);

    // ------------------------------------------------------------------

    private async Task<ResultadoComandas> ImprimirPorEstacionAsync(DatosComandas pedido, string tipo, CancellationToken ct)
    {
        var fecha = reloj.GetUtcNow();
        var estaciones = Estaciones(pedido);
        int enviadas = 0, fallidas = 0;
        var avisos = new List<string>();
        foreach (var grupo in pedido.Articulos.Where(a => a.Estacion is not null)
                     .GroupBy(a => (a.Estacion!.IdEstacion, a.Estacion.Impresora.IdImpresora)))
        {
            var estacion = grupo.First().Estacion!;
            var documento = FormatoComanda.Crear(tipo, estacion.Nombre, pedido.Folio, pedido.TipoEntrega, pedido.FechaPedido, fecha,
                config.Zona, grupo.Select(a => a.Articulo).ToList(), estaciones);
            var (ok, aviso) = await EnviarAsync(pedido.IdPedido, estacion, tipo, documento, ct);
            if (ok) enviadas++; else fallidas++;
            if (aviso is not null) avisos.Add(aviso);
        }
        var sinImpresora = pedido.Articulos.Count(a => a.Estacion is null);
        if (sinImpresora > 0) avisos.Add(SinImpresora(sinImpresora));
        return new(enviadas, fallidas, avisos);
    }

    private async Task<(bool Ok, string? Aviso)> EnviarAsync(long idPedido, EstacionComanda estacion, string tipo,
        DocumentoImpresion documento, CancellationToken ct)
    {
        var id = await repositorio.RegistrarAsync(idPedido, estacion, tipo, documento, ct);
        return await MandarAsync(id, estacion, documento, ct);
    }

    private async Task<(bool Ok, string? Aviso)> MandarAsync(long idComanda, EstacionComanda estacion, DocumentoImpresion documento,
        CancellationToken ct)
    {
        try
        {
            await impresora.ImprimirAsync(estacion.Impresora, documento, ct);
            await repositorio.RegistrarResultadoAsync(idComanda, true, ct);
            return (true, null);
        }
        catch (ImpresoraNoDisponibleException)
        {
            await repositorio.RegistrarResultadoAsync(idComanda, false, ct);
            return (false, $"La comanda de {estacion.Nombre} no se imprimió: la impresora {estacion.Impresora.Nombre} no respondió. Usa \"Reintentar comandas\".");
        }
    }

    private static IReadOnlyList<string> Estaciones(DatosComandas pedido) =>
        pedido.Articulos.Where(a => a.Estacion is not null).Select(a => a.Estacion!.Nombre).Distinct().ToList();

    private static string SinImpresora(int articulos) =>
        $"{articulos} artículo(s) no tienen estación ni impresora de caja configurada: no salió su comanda.";

    private async Task<DatosComandas> PedidoAsync(long idOperador, string folio, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(folio) || folio.Length > 30)
            throw new SolicitudInvalidaException("Escribe un folio de hasta 30 caracteres.");
        return await repositorio.ObtenerAsync(idOperador, folio.Trim(), ct) ?? throw new PedidoNoEncontradoException();
    }
}
