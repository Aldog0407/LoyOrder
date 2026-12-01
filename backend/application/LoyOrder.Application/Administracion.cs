namespace LoyOrder.Application;

public sealed record IndicadorProducto(long IdVariante, string Producto, string Variante, long Unidades, decimal Importe);
public sealed record ResumenDashboard(DateOnly Fecha, decimal VentasDia, long PedidosPendientes, long PedidosEntregados,
    IReadOnlyList<IndicadorProducto> ProductosMasVendidos);
public interface IDashboardRepository
{
    Task<ResumenDashboard> ConsultarAsync(long administrador, DateOnly fecha, DateTimeOffset inicio, DateTimeOffset fin, CancellationToken ct);
}
public sealed class ConsultarDashboard(IDashboardRepository repositorio, TimeZoneInfo zona)
{
    public Task<ResumenDashboard> EjecutarAsync(long administrador, DateOnly? fecha, CancellationToken ct)
    {
        var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zona).DateTime);
        var dia = fecha ?? hoy;
        if (dia < new DateOnly(2020, 1, 1) || dia > hoy.AddDays(1))
            throw new SolicitudInvalidaException("Fecha del dashboard no válida.");
        DateTimeOffset Inicio(DateOnly valor)
        {
            var hora = valor.ToDateTime(TimeOnly.MinValue);
            while (zona.IsInvalidTime(hora)) hora = hora.AddMinutes(1);
            return new DateTimeOffset(hora, zona.GetUtcOffset(hora)).ToUniversalTime();
        }
        return repositorio.ConsultarAsync(administrador, dia, Inicio(dia), Inicio(dia.AddDays(1)), ct);
    }
}

public sealed record UsuarioAdministrado(long Id, string Nombre, string Correo, string Rol, bool Activo);
public sealed record ActualizarPermisos(string Rol, bool Activo);
public interface IAdministrarUsuariosRepository
{
    Task<IReadOnlyList<UsuarioAdministrado>> ListarAsync(long administrador, CancellationToken ct);
    Task<bool> ActualizarAsync(long administrador, long usuario, ActualizarPermisos datos, CancellationToken ct);
}
public sealed class AdministrarUsuarios(IAdministrarUsuariosRepository repo)
{
    public Task<IReadOnlyList<UsuarioAdministrado>> ListarAsync(long administrador, CancellationToken ct) => repo.ListarAsync(administrador, ct);
    public async Task ActualizarAsync(long administrador, long id, ActualizarPermisos datos, CancellationToken ct)
    {
        if (id <= 0 || datos.Rol is not ("ADMINISTRADOR" or "OPERADOR"))
            throw new SolicitudInvalidaException("Elige un empleado y un rol válido.");
        if (administrador == id && (datos.Rol != "ADMINISTRADOR" || !datos.Activo))
            throw new SolicitudInvalidaException("No puedes desactivar o degradar tu propia cuenta.");
        if (!await repo.ActualizarAsync(administrador, id, datos, ct))
            throw new SolicitudInvalidaException("Empleado no encontrado o cambio no permitido.");
    }
}

public sealed record MetodoPagoAdmin(long Id, string Nombre, bool Activo, bool Vinculado);
public sealed record ImpresoraCajaAdmin(long Id, string Nombre, string DireccionIp, bool Activa);
public sealed record ConfiguracionRestauranteAdmin(TimeOnly Apertura, TimeOnly Cierre, decimal CostoEnvio,
    bool PermiteDomicilio, bool PermiteRecoleccion, IReadOnlyList<MetodoPagoAdmin> MetodosPago, ImpresoraCajaAdmin? Impresora);
public sealed record ActualizarRestaurante(TimeOnly Apertura, TimeOnly Cierre, decimal CostoEnvio,
    bool PermiteDomicilio, bool PermiteRecoleccion, IReadOnlyList<long> MetodosActivos);
public sealed record GuardarImpresoraCaja(string Nombre, string DireccionIp, bool Activa);
public interface IConfiguracionRestauranteRepository
{
    Task<bool> GuardarCajaAsync(long administrador, GuardarImpresoraCaja datos, CancellationToken ct);
    Task<ConfiguracionRestauranteAdmin?> ConsultarAsync(long administrador, CancellationToken ct);
    Task<bool> GuardarAsync(long administrador, ActualizarRestaurante datos, CancellationToken ct);
}
public sealed class ConfigurarRestaurante(IConfiguracionRestauranteRepository repo)
{
    public Task<bool> GuardarCajaAsync(long administrador, GuardarImpresoraCaja datos, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(datos.Nombre) || datos.Nombre.Trim().Length > 100 ||
            !System.Net.IPAddress.TryParse(datos.DireccionIp, out var ip) ||
            ip.AddressFamily is not (System.Net.Sockets.AddressFamily.InterNetwork or System.Net.Sockets.AddressFamily.InterNetworkV6) ||
            System.Net.IPAddress.IsLoopback(ip) || ip.Equals(System.Net.IPAddress.Any) || ip.Equals(System.Net.IPAddress.IPv6Any) ||
            ip.IsIPv6Multicast || (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && ip.GetAddressBytes()[0] >= 224))
            throw new SolicitudInvalidaException("Indica un nombre y una IP de impresora válidos.");
        return repo.GuardarCajaAsync(administrador, datos with { Nombre=datos.Nombre.Trim(), DireccionIp=ip.ToString() }, ct);
    }
    public Task<ConfiguracionRestauranteAdmin?> ConsultarAsync(long administrador, CancellationToken ct) => repo.ConsultarAsync(administrador, ct);
    public async Task GuardarAsync(long administrador, ActualizarRestaurante datos, CancellationToken ct)
    {
        if (datos.CostoEnvio < 0 || datos.CostoEnvio > 10000 || (!datos.PermiteDomicilio && !datos.PermiteRecoleccion)
            || datos.MetodosActivos is null || datos.MetodosActivos.Count == 0 || datos.MetodosActivos.Distinct().Count() != datos.MetodosActivos.Count
            || datos.MetodosActivos.Any(id => id <= 0))
            throw new SolicitudInvalidaException("Revisa la configuración de entrega, tarifa y métodos de pago.");
        if (!await repo.GuardarAsync(administrador, datos, ct))
            throw new SolicitudInvalidaException("Restaurante no encontrado o métodos de pago no válidos.");
    }
}
