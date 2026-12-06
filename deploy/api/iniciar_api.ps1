<#
LoyOrder - Equipo de la API (actividades 7.1.7 y 7.3.5, despliegue en 3 equipos)

Compila la API en modo Release y la arranca escuchando en todas las interfaces, conectada a la base de datos
que está en OTRO equipo de la VPN Tailscale.

Uso (PowerShell, desde la raíz del repo):
  powershell -ExecutionPolicy Bypass -File deploy\api\iniciar_api.ps1 -IpBd 100.x.y.z -IpFront 100.g.h.i -AbrirFirewall

  -IpBd           IP de Tailscale del equipo de la base de datos (la imprime preparar_bd.ps1).
  -IpFront        IP de Tailscale del equipo del frontend. Se usa para los enlaces de los correos y para confiar en su
                  Nginx al leer la IP real del navegador (límite de intentos de acceso por cliente).
  -AbrirFirewall  Abre el puerto 5080 solo para la red de Tailscale. Requiere PowerShell como administrador;
                  basta con usarlo la primera vez.
  -SinCompilar    Arranca la versión ya publicada en publish\api sin volver a compilar.
  -Reconfigurar   Vuelve a preguntar todo (contraseñas, token, correo, ventas, ticket) aunque ya esté guardado.

La primera vez pregunta lo necesario y lo guarda en %APPDATA%\LoyOrder\api_despliegue.xml, FUERA del repositorio.
Los secretos (contraseña de la BD, token de Loyverse, contraseña de correo y las claves de firma y de códigos) quedan
cifrados con la cuenta de Windows de este equipo (DPAPI): solo esta cuenta en este equipo puede leerlos. Así la clave
de firma ya no cambia en cada arranque y las sesiones no se pierden por reiniciar la API.

Usa SIEMPRE el token de la cuenta de PRUEBA de Loyverse, nunca el de la cuenta real del restaurante.
Las impresoras de tickets y comandas (7.2.11 y 7.2.20) solo se alcanzan si este equipo está en la MISMA red física
que ellas: por eso la API va en el equipo que está junto a la impresora.
Deja esta ventana abierta mientras se use el sistema; Ctrl+C detiene la API.
#>
param(
    [Parameter(Mandatory = $true)][string]$IpBd,
    [string]$IpFront = "",
    [int]$Puerto = 5080,
    [int]$PuertoFront = 8080,
    [string]$RedVpn = "100.64.0.0/10",
    [switch]$AbrirFirewall,
    [switch]$SinCompilar,
    [switch]$Reconfigurar
)
$ErrorActionPreference = "Stop"
$raiz = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$salida = Join-Path $raiz "publish\api"
$carpetaConfig = Join-Path $env:APPDATA "LoyOrder"
$archivoConfig = Join-Path $carpetaConfig "api_despliegue.xml"

function Texto([Security.SecureString]$s) {
    if ($null -eq $s) { return "" }
    $p = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($s)
    try { [Runtime.InteropServices.Marshal]::PtrToStringBSTR($p) } finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($p) }
}
function Secreto([string]$t) { if ($t) { ConvertTo-SecureString $t -AsPlainText -Force } else { $null } }
function ClaveAleatoria {
    $b = New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    Secreto ([Convert]::ToBase64String($b))
}
function Preguntar([string]$texto, [string]$porDefecto = "") {
    $r = Read-Host $(if ($porDefecto) { "$texto [$porDefecto]" } else { $texto })
    if ($r) { $r.Trim() } else { $porDefecto }
}
function SiNo([string]$texto) { (Preguntar "$texto (s/n)" "n") -match '^[sS]' }

if ($AbrirFirewall) {
    $admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)
    if (-not $admin) { throw "Para -AbrirFirewall abre PowerShell como administrador." }
    if (-not (Get-NetFirewallRule -DisplayName "LoyOrder API $Puerto (Tailscale)" -ErrorAction SilentlyContinue)) {
        New-NetFirewallRule -DisplayName "LoyOrder API $Puerto (Tailscale)" -Direction Inbound -Protocol TCP `
            -LocalPort $Puerto -RemoteAddress $RedVpn -Action Allow -Profile Any | Out-Null
    }
    Write-Host "Firewall: puerto $Puerto abierto solo para $RedVpn"
}

Write-Host "Probando la conexión con la base de datos en ${IpBd}:5432..."
if (-not (Test-NetConnection -ComputerName $IpBd -Port 5432 -InformationLevel Quiet -WarningAction SilentlyContinue)) {
    throw "No hay conexión con ${IpBd}:5432. Revisa que Tailscale esté conectado en los dos equipos y que preparar_bd.ps1 haya terminado."
}

# ------------------------------------------------------------------ configuración guardada (fuera del repo)
if ((Test-Path $archivoConfig) -and -not $Reconfigurar) {
    $c = Import-Clixml $archivoConfig
    Write-Host "Configuración tomada de $archivoConfig (usa -Reconfigurar para cambiarla)."
} else {
    Write-Host "`nConfiguración de este equipo (se guarda cifrada en $archivoConfig)"
    $c = @{}
    $c.ClaveBd = Read-Host "Contraseña de loyorder_app_user (la que se puso en preparar_bd.ps1)" -AsSecureString
    $c.TokenLoyverse = Read-Host "Token de Loyverse de la cuenta de PRUEBA (Enter para omitir)" -AsSecureString
    $c.ClaveFirma = ClaveAleatoria
    $c.ClaveCodigos = ClaveAleatoria

    $c.Correo = SiNo "¿Activar correo (verificación, recuperación de contraseña y avisos de pedido)?"
    if ($c.Correo) {
        $c.SmtpHost = Preguntar "Servidor SMTP" "smtp.gmail.com"
        $c.SmtpPuerto = Preguntar "Puerto SMTP" "587"
        $c.SmtpRemitente = Preguntar "Dirección que envía los correos"
        $c.SmtpClave = Read-Host "Contraseña de aplicación del correo" -AsSecureString
    }
    $c.Ventas = (Texto $c.TokenLoyverse) -and (SiNo "¿Registrar las ventas entregadas en la cuenta de PRUEBA de Loyverse (7.2.13)?")
    if ($c.Ventas) { $c.IdVarianteEnvio = Preguntar "Id de Loyverse de la variante para el costo de envío (Enter si no hay)" }
    $c.TicketDireccion = Preguntar "Dirección del restaurante para el ticket (Enter para omitir)"
    $c.TicketTelefono = Preguntar "Teléfono del restaurante para el ticket (Enter para omitir)"
    $c.PaginaCodigos = Preguntar "Página de códigos de la impresora (PC858, PC850 o WPC1252; la elige la hoja de prueba)" "PC858"

    New-Item -ItemType Directory -Force -Path $carpetaConfig | Out-Null
    $c | Export-Clixml $archivoConfig   # Las SecureString se cifran con DPAPI (cuenta y equipo actuales)
}

if (-not $SinCompilar) {
    Write-Host "Compilando la API (Release)..."
    dotnet publish (Join-Path $raiz "backend\presentation\LoyOrder.Api") -c Release -o $salida --nologo
    if ($LASTEXITCODE -ne 0) { throw "La compilación falló." }
}

# ------------------------------------------------------------------ variables de la API (solo en este proceso)
$env:ASPNETCORE_ENVIRONMENT = "Production"
$env:ASPNETCORE_URLS = "http://0.0.0.0:$Puerto"
$env:ConnectionStrings__LoyOrder = "Host=$IpBd;Port=5432;Database=loyorder;Username=loyorder_app_user;Password=$(Texto $c.ClaveBd);Timeout=5;Command Timeout=10"
$env:Auth__SigningKey = Texto $c.ClaveFirma
$env:Pedidos__ZonaHoraria = "America/Mexico_City"
$env:Impresion__PaginaCodigos = $c.PaginaCodigos
if ($c.TicketDireccion) { $env:Ticket__Direccion = $c.TicketDireccion } else { Remove-Item Env:\Ticket__Direccion -ErrorAction SilentlyContinue }
if ($c.TicketTelefono) { $env:Ticket__Telefono = $c.TicketTelefono } else { Remove-Item Env:\Ticket__Telefono -ErrorAction SilentlyContinue }
# Detrás de Nginx: la API confía en X-Forwarded-For solo si viene de la red de Tailscale (limita intentos por navegador).
$env:Proxy__RedesConfiables = $RedVpn

$token = Texto $c.TokenLoyverse
if ($token) { $env:Loyverse__Token = $token; Write-Host "Sincronización con Loyverse: activa (cuenta de prueba)." }
else { Remove-Item Env:\Loyverse__Token -ErrorAction SilentlyContinue; Write-Host "Sincronización con Loyverse: desactivada (sin token)." }

$urlFront = if ($IpFront) { "http://${IpFront}:$PuertoFront" } else { "" }
if ($c.Correo -and $urlFront) {
    $env:CorreoAutenticacion__Habilitado = "true"
    $env:CorreoAutenticacion__UrlFrontend = $urlFront
    $env:CorreoAutenticacion__ClaveCodigo = Texto $c.ClaveCodigos
    $env:CorreoAutenticacion__Smtp__Host = $c.SmtpHost
    $env:CorreoAutenticacion__Smtp__Puerto = $c.SmtpPuerto
    $env:CorreoAutenticacion__Smtp__Seguridad = "StartTls"
    $env:CorreoAutenticacion__Smtp__Remitente = $c.SmtpRemitente
    $env:CorreoAutenticacion__Smtp__Usuario = $c.SmtpRemitente
    $env:CorreoAutenticacion__Smtp__Contrasena = Texto $c.SmtpClave
    $env:Notificaciones__Habilitado = "true"
    Write-Host "Correo: activo ($($c.SmtpRemitente) por $($c.SmtpHost)). Enlaces a $urlFront"
} else {
    $env:CorreoAutenticacion__Habilitado = "false"
    $env:Notificaciones__Habilitado = "false"
    Write-Host $(if ($c.Correo) { "Correo: desactivado porque falta -IpFront (los enlaces apuntan al frontend)." } else { "Correo: desactivado." })
}

if ($c.Ventas -and $token) {
    $env:Ventas__Habilitado = "true"
    if ($c.IdVarianteEnvio) { $env:Ventas__IdVarianteEnvio = $c.IdVarianteEnvio }
    Write-Host "Registro de ventas en Loyverse: activo (cuenta de prueba)."
} else {
    $env:Ventas__Habilitado = "false"
    Write-Host "Registro de ventas en Loyverse: desactivado."
}

$ip = $null
if (Get-Command tailscale -ErrorAction SilentlyContinue) { $ip = (tailscale ip -4 | Select-Object -First 1) }
Write-Host "`nAPI en http://${ip}:$Puerto  (pásale esta IP al equipo del frontend: -IpApi $ip)"
Write-Host "Comprobación: http://${ip}:$Puerto/health/ready debe responder estado = Disponible`n"
Set-Location $salida
dotnet LoyOrder.Api.dll
