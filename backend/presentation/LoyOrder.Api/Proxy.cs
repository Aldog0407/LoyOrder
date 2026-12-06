using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
namespace LoyOrder.Api;

/// <summary>
/// 7.3.5 · Despliegue en 3 equipos: el navegador llega a la API a través del Nginx del equipo del frontend, así que la
/// API ve siempre la IP de ese equipo y todos los clientes compartían el límite de intentos de acceso (20 por minuto).
/// Con <c>Proxy:RedesConfiables</c> (por ejemplo "100.64.0.0/10", la red de Tailscale) la API toma la IP real de
/// X-Forwarded-For, pero SOLO si la petición viene de una de esas redes. Sin configurarla el middleware ni siquiera se
/// agrega y todo sigue igual que antes. OJO: ASP.NET Core confía en CUALQUIER origen si las listas de redes y proxies
/// conocidos quedan vacías; por eso nunca se usa UseForwardedHeaders sin redes (se podría saltar el límite de intentos).
/// </summary>
public static class ConfigurarProxy
{
    private static string[] Redes(IConfiguration configuracion) => (configuracion["Proxy:RedesConfiables"] ?? "")
        .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Solo si hay redes configuradas: con listas vacías ASP.NET Core aceptaría el encabezado de cualquiera.</summary>
    public static void UsarProxy(this WebApplication app)
    {
        if (Redes(app.Configuration).Length > 0) app.UseForwardedHeaders();
    }

    public static void AgregarProxy(this WebApplicationBuilder builder)
    {
        var redes = Redes(builder.Configuration);
        if (redes.Length == 0) return;
        builder.Services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.ForwardLimit = 1;   // solo el Nginx del frontend
            // Por defecto ASP.NET Core confía en loopback. Se limpian las dos listas (la de .NET 10 y la anterior, obsoleta
            // pero todavía revisada) para confiar solo en las redes configuradas.
            o.KnownIPNetworks.Clear();
#pragma warning disable ASPDEPR005
            o.KnownNetworks.Clear();
#pragma warning restore ASPDEPR005
            o.KnownProxies.Clear();
            foreach (var red in redes)
            {
                if (!System.Net.IPNetwork.TryParse(red, out var valida))
                    throw new InvalidOperationException($"Proxy:RedesConfiables tiene una red inválida: {red}");
                o.KnownIPNetworks.Add(valida);
            }
        });
    }
}
