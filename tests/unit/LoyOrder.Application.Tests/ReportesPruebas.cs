using LoyOrder.Application;

static partial class Pruebas
{
    public static async Task Prueba_ReportesConviertenRangoLocalYAgrupanImportes()
    {
        var inicio = new DateTimeOffset(2026, 12, 3, 6, 0, 0, TimeSpan.Zero);
        var repo = new ReportesFalso([
            new("LY-1", inicio, "Domicilio", "Entregado", 75m, 25m, 100m, null),
            new("LY-2", inicio, "Recolección", "Entregado", 35m, 0m, 35m, null),
            new("LY-3", inicio, "Recolección", "Recibido", 40m, 0m, 40m, null),
        ]);
        var zona = TimeZoneInfo.CreateCustomTimeZone("UTC-6 prueba", TimeSpan.FromHours(-6), "UTC-6", "UTC-6");
        var dia = new DateOnly(2026, 12, 3);
        var reporte = await new ConsultarReportes(repo, zona).EjecutarAsync(17, "pedidos", dia, dia, default);

        Datos.Igual((17L, TipoReporte.Pedidos, inicio, inicio.AddDays(1)), repo.UltimaConsulta!.Value,
            "rango inclusivo por día local con fin exclusivo en UTC");
        Datos.Igual(new DateTime(2026, 12, 3), reporte.Registros[0].Fecha.DateTime, "fecha y hora locales");
        Datos.Igual(TimeSpan.FromHours(-6), reporte.Registros[0].Fecha.Offset, "desplazamiento local");
        Datos.Igual(175m, reporte.Importe, "importe general");
        Datos.Igual(new EstadoReporte("Entregado", 2, 135m), reporte.Estados.Single(e => e.Estado == "Entregado"), "entregados");
        Datos.Igual(new EstadoReporte("Recibido", 1, 40m), reporte.Estados.Single(e => e.Estado == "Recibido"), "recibidos");
    }

    public static async Task Prueba_ReportesRechazanFiltrosInvalidosYAceptanPeriodosVacios()
    {
        var repo = new ReportesFalso([]);
        var servicio = new ConsultarReportes(repo, TimeZoneInfo.Utc);
        var dia = new DateOnly(2026, 12, 3);
        foreach (var (tipo, desde, hasta) in new[]
                 { ("otro", dia, dia), ("ventas", dia, dia.AddDays(-1)), ("ventas", dia, dia.AddDays(366)) })
            await Datos.Lanza<SolicitudInvalidaException>(() => servicio.EjecutarAsync(17, tipo, desde, hasta, default));
        Datos.Cierto(repo.UltimaConsulta is null, "un filtro inválido llegó al repositorio");

        var reporte = await servicio.EjecutarAsync(17, "ventas", dia, dia.AddDays(365), default);
        Datos.Igual(TipoReporte.Ventas, reporte.Tipo, "tipo de reporte");
        Datos.Cierto(reporte.Registros.Count == 0 && reporte.Estados.Count == 0 && reporte.Importe == 0,
            "un periodo vacío produce un resumen sin registros y con importe cero");
    }

    private sealed class ReportesFalso(IReadOnlyList<RegistroReporte> filas) : IReporteRepository
    {
        public (long Admin, TipoReporte Tipo, DateTimeOffset Inicio, DateTimeOffset Fin)? UltimaConsulta { get; private set; }

        public Task<IReadOnlyList<RegistroReporte>> ConsultarAsync(long admin, TipoReporte tipo,
            DateTimeOffset inicio, DateTimeOffset fin, CancellationToken ct)
        {
            UltimaConsulta = (admin, tipo, inicio, fin);
            return Task.FromResult(filas);
        }
    }
}
