using LoyOrder.Application;

// Repositorios deterministas: estas pruebas no requieren PostgreSQL, Loyverse ni HTTP.
sealed class DashboardRepositorioFalso : IDashboardRepository
{
    public long Usuario { get; private set; }
    public DateOnly Fecha { get; private set; }
    public DateTimeOffset Inicio { get; private set; }
    public DateTimeOffset Fin { get; private set; }
    public ResumenDashboard Resultado { get; set; } = new(new(2026, 11, 30), 1250.5m, 3, 7,
        [new IndicadorProducto(11, "Tacos", "Grande", 9, 900m)]);
    public Task<ResumenDashboard> ConsultarAsync(long administrador, DateOnly fecha, DateTimeOffset inicio, DateTimeOffset fin, CancellationToken ct)
    {
        Usuario = administrador; Fecha = fecha; Inicio = inicio; Fin = fin;
        return Task.FromResult(Resultado);
    }
}

sealed class ConfiguracionRepositorioFalso : IConfiguracionRestauranteRepository
{
    public int Guardados { get; private set; }
    public int Cajas { get; private set; }
    public ActualizarRestaurante? Configuracion { get; private set; }
    public GuardarImpresoraCaja? Caja { get; private set; }
    public bool Resultado { get; set; } = true;
    public Task<ConfiguracionRestauranteAdmin?> ConsultarAsync(long id, CancellationToken ct) =>
        Task.FromResult<ConfiguracionRestauranteAdmin?>(new(new(9,0),new(22,0),35,true,true,
            [new MetodoPagoAdmin(7,"Efectivo",true,true)],null));
    public Task<bool> GuardarAsync(long id, ActualizarRestaurante datos, CancellationToken ct)
    {
        Guardados++; Configuracion=datos; return Task.FromResult(Resultado);
    }
    public Task<bool> GuardarCajaAsync(long id, GuardarImpresoraCaja datos, CancellationToken ct)
    {
        Cajas++; Caja=datos; return Task.FromResult(Resultado);
    }
}

static partial class Pruebas
{
    public static async Task Prueba_DashboardConsultaFechaYZonaDelRestaurante()
    {
        var repo = new DashboardRepositorioFalso();
        var zona = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");
        var service = new ConsultarDashboard(repo,zona);
        var dia = new DateOnly(2026,11,20);
        var r = await service.EjecutarAsync(21,dia,default);
        Datos.Igual(21L,repo.Usuario,"administrador");
        Datos.Igual(dia,repo.Fecha,"fecha");
        Datos.Igual(TimeSpan.FromHours(24),repo.Fin-repo.Inicio,"intervalo de un día");
        Datos.Igual(1250.5m,r.VentasDia,"venta devuelta sin transformación");
        Datos.Igual(3L,r.PedidosPendientes,"pendientes");
        Datos.Igual(9L,r.ProductosMasVendidos[0].Unidades,"unidades vendidas");
    }

    public static async Task Prueba_DashboardRechazaFechasFueraDelRango()
    {
        var service = new ConsultarDashboard(new DashboardRepositorioFalso(), TimeZoneInfo.Utc);
        await Datos.Lanza<SolicitudInvalidaException>(() => service.EjecutarAsync(1,new DateOnly(2019,12,31),default));
        await Datos.Lanza<SolicitudInvalidaException>(() => service.EjecutarAsync(1,new DateOnly(2099,1,1),default));
    }

    public static async Task Prueba_ConfigurarRestauranteGuardaOpcionesValidas()
    {
        var repo = new ConfiguracionRepositorioFalso(); var service = new ConfigurarRestaurante(repo);
        await service.GuardarAsync(1,new(new(8,0),new(23,0),45,true,false,[7,9]),default);
        Datos.Igual(1,repo.Guardados,"llamada a persistencia");
        Datos.Igual(45m,repo.Configuracion!.CostoEnvio,"tarifa");
        Datos.Igual(2,repo.Configuracion.MetodosActivos.Count,"IDs del medio de pago");
    }

    public static async Task Prueba_ConfigurarRestauranteRechazaValoresSinConsultarRepositorio()
    {
        var repo = new ConfiguracionRepositorioFalso(); var service = new ConfigurarRestaurante(repo);
        foreach (var datos in new ActualizarRestaurante[] {
            new(new(9,0),new(20,0),-1,true,true,[7]),
            new(new(9,0),new(20,0),10001,true,true,[7]),
            new(new(9,0),new(20,0),10,false,false,[7]),
            new(new(9,0),new(20,0),10,true,false,[]),
            new(new(9,0),new(20,0),10,true,false,[7,7]),
            new(new(9,0),new(20,0),10,true,false,[0]),
        }) await Datos.Lanza<SolicitudInvalidaException>(() => service.GuardarAsync(1,datos,default));
        Datos.Igual(0,repo.Guardados,"sin escritura al fallar validación");
    }

    public static async Task Prueba_ImpresoraAceptaIpDeRedYNormalizaNombre()
    {
        var repo=new ConfiguracionRepositorioFalso(); var service=new ConfigurarRestaurante(repo);
        var resultado=await service.GuardarCajaAsync(1,new("  Caja  ","192.168.1.50",true),default);
        Datos.Cierto(resultado,"se pudo guardar");
        Datos.Igual("Caja",repo.Caja!.Nombre,"nombre normalizado");
        Datos.Igual(1,repo.Cajas,"se llamó al repositorio");
    }

    public static async Task Prueba_ImpresoraRechazaLoopbackYDireccionInvalida()
    {
        var repo=new ConfiguracionRepositorioFalso(); var service=new ConfigurarRestaurante(repo);
        foreach(var ip in new[]{"127.0.0.1","0.0.0.0","direccion-sin-ip","224.0.0.1"})
            await Datos.Lanza<SolicitudInvalidaException>(()=>service.GuardarCajaAsync(1,new("Caja",ip,true),default));
        Datos.Igual(0,repo.Cajas,"no se escribe al fallar validación");
    }
}
