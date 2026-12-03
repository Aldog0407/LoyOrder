using LoyOrder.Application;

static partial class Pruebas
{
    public static async Task Prueba_EstacionesNormalizanNombreEIpAlEditarImpresora()
    {
        var repo = new EstacionesFalso();
        var id = await new Estaciones(repo).GuardarImpresoraAsync(17, 4,
            new("  Cocina  ", "2001:0db8:0:0:0:0:0:12", true), default);
        Datos.Igual(4L, id, "identificador de impresora editada");
        Datos.Igual((17L, (long?)4, new GuardarImpresora("Cocina", "2001:db8::12", true)),
            repo.Impresora!.Value, "datos enviados al repositorio");
    }

    public static async Task Prueba_EstacionesRechazanIpInvalidaEImpresoraNoSeleccionada()
    {
        var repo = new EstacionesFalso();
        var servicio = new Estaciones(repo);
        foreach (var ip in new[] { "192.168.1", "192.168.001.1", "256.0.0.1", "0.0.0.0", "::", "fe80::1%en0" })
            await Datos.Lanza<SolicitudInvalidaException>(() =>
                servicio.GuardarImpresoraAsync(17, null, new("Cocina", ip, true), default));
        await Datos.Lanza<SolicitudInvalidaException>(() =>
            servicio.GuardarEstacionAsync(17, null, new("Parrilla", 0, true), default));
        Datos.Cierto(repo.Impresora is null && repo.Estacion is null, "una entrada inválida llegó al repositorio");
    }

    public static async Task Prueba_EstacionesRequierenUnSoloElementoYConservanReasignacion()
    {
        var repo = new EstacionesFalso();
        var servicio = new Estaciones(repo);
        foreach (var invalida in new GuardarAsignacion[] { new(null, null), new(1, 2), new(null, 0) })
            await Datos.Lanza<SolicitudInvalidaException>(() => servicio.AsignarAsync(17, 5, invalida, default));
        Datos.Cierto(repo.Asignacion is null, "se guardó una asignación inválida");
        await servicio.GuardarEstacionAsync(17, null, new("  Parrilla  ", 4, true), default);
        Datos.Igual(new GuardarEstacion("Parrilla", 4, true), repo.Estacion!, "datos de alta");
        var solicitud = new GuardarAsignacion(null, 2, true);
        await servicio.AsignarAsync(17, 5, solicitud, default);
        Datos.Igual((17L, 5L, solicitud), repo.Asignacion!.Value, "variante y confirmación de reasignación");
    }

    private sealed class EstacionesFalso : IEstacionRepository
    {
        public (long Admin, long? Id, GuardarImpresora Datos)? Impresora { get; private set; }
        public GuardarEstacion? Estacion { get; private set; }
        public (long Admin, long Estacion, GuardarAsignacion Datos)? Asignacion { get; private set; }

        public Task<long> GuardarImpresoraAsync(long admin, long? id, GuardarImpresora datos, CancellationToken ct)
        {
            Impresora = (admin, id, datos);
            return Task.FromResult(id ?? 4L);
        }
        public Task<long> GuardarEstacionAsync(long admin, long? id, GuardarEstacion datos, CancellationToken ct)
        {
            Estacion = datos;
            return Task.FromResult(id ?? 5L);
        }
        public Task<long> AsignarAsync(long admin, long estacion, GuardarAsignacion datos, CancellationToken ct)
        {
            Asignacion = (admin, estacion, datos);
            return Task.FromResult(6L);
        }
        public Task<ConfiguracionEstaciones> ConsultarAsync(long admin, CancellationToken ct) => throw new NotSupportedException();
        public Task RetirarAsync(long admin, long estacion, long asignacion, CancellationToken ct) => throw new NotSupportedException();
    }
}
