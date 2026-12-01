using System.Globalization;
using System.Security.Claims;
using LoyOrder.Application;
using LoyOrder.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoyOrder.Api;

[ApiController, Route("api/v1/admin"), Authorize(Roles=Roles.Administrador)]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AdministracionController(ConsultarDashboard dashboard, AdministrarUsuarios usuarios, ConfigurarRestaurante config) : ControllerBase
{
    private long Admin => long.Parse(User.FindFirstValue("sub")!,CultureInfo.InvariantCulture);
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard([FromQuery] DateOnly? fecha,CancellationToken ct) => Ok(await dashboard.EjecutarAsync(Admin,fecha,ct));
    [HttpGet("usuarios")]
    public async Task<IActionResult> Usuarios(CancellationToken ct) => Ok(await usuarios.ListarAsync(Admin,ct));
    [HttpPost("usuarios/{id:long}/permisos")]
    public async Task<IActionResult> Permisos(long id, ActualizarPermisos datos,CancellationToken ct)
    { await usuarios.ActualizarAsync(Admin,id,datos,ct);return NoContent(); }
    [HttpGet("configuracion")]
    public async Task<IActionResult> Configuracion(CancellationToken ct)
    { var actual=await config.ConsultarAsync(Admin,ct);return actual is null ? Forbid() : Ok(actual); }
    [HttpPost("configuracion/impresora")]
    public async Task<IActionResult> GuardarCaja(GuardarImpresoraCaja datos,CancellationToken ct)
    { return await config.GuardarCajaAsync(Admin,datos,ct) ? NoContent() : Forbid(); }
    [HttpPost("configuracion")]
    public async Task<IActionResult> Guardar(ActualizarRestaurante datos,CancellationToken ct)
    { await config.GuardarAsync(Admin,datos,ct);return NoContent(); }
}
