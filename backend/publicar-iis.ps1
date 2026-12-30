<#
.SYNOPSIS
  Publica la API de WOW! Time en IIS (hosting in-process con ASP.NET Core Module V2).
  Solo crea o toca el grupo de aplicaciones y el sitio de WOW! Time; no modifica otros sitios.
.PARAMETER Destino     Carpeta física del sitio. Por omisión C:\inetpub\wowtime-api
.PARAMETER Sitio       Nombre del sitio y del grupo de aplicaciones. Por omisión WowTimeApi
.PARAMETER Puerto      Puerto HTTP del sitio (si se crea). Por omisión 7030
.PARAMETER HostName    Encabezado de host opcional para el enlace (p. ej. api.wowtime.mx)
.PARAMETER CrearSitio  Crea el grupo de aplicaciones y el sitio si no existen
.PARAMETER SoloLocal   El sitio atiende solo dentro de este servidor (127.0.0.1 y ::1), p. ej. detrás de un túnel
.PARAMETER CopiarEnv   Copia backend\WowTime.Api\.env junto a la aplicación publicada
.EXAMPLE
  .\publicar-iis.ps1 -CrearSitio -CopiarEnv
.EXAMPLE
  .\publicar-iis.ps1 -CrearSitio -CopiarEnv -SoloLocal -Puerto 5080
#>
param(
  [string]$Destino = 'C:\inetpub\wowtime-api',
  [string]$Sitio = 'WowTimeApi',
  [int]$Puerto = 7030,
  [string]$HostName = '',
  [switch]$CrearSitio,
  [switch]$SoloLocal,
  [switch]$CopiarEnv
)
$ErrorActionPreference = 'Stop'
Import-Module WebAdministration
$proyecto = Join-Path $PSScriptRoot 'WowTime.Api'

if (-not (Test-Path 'C:\Program Files\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll')) {
  throw 'Falta el ASP.NET Core Hosting Bundle (.NET 10). Instálalo antes de publicar.'
}

# Compilar aparte: si algo falla, el sitio sigue atendiendo con la versión anterior
$temporal = Join-Path ([IO.Path]::GetTempPath()) "wowtime-publicar-$PID"
dotnet publish $proyecto -c Release -o $temporal --nologo
if ($LASTEXITCODE -ne 0) { Remove-Item $temporal -Recurse -Force -ErrorAction SilentlyContinue; throw 'Falló dotnet publish; el sitio no se tocó.' }

try {
# Detener el sitio y esperar a que el proceso suelte los archivos (los avisos en vivo abiertos retrasan el cierre)
if (Test-Path "IIS:\AppPools\$Sitio") {
  if ((Get-WebAppPoolState $Sitio).Value -eq 'Started') { Stop-WebAppPool $Sitio }
  $limite = (Get-Date).AddSeconds(120)
  while ((Get-WebAppPoolState $Sitio).Value -ne 'Stopped') {
    if ((Get-Date) -gt $limite) { throw "El grupo $Sitio no terminó de detenerse en 120 s." }
    Start-Sleep 1
  }
}
New-Item -ItemType Directory -Force $Destino | Out-Null
Copy-Item (Join-Path $temporal '*') $Destino -Recurse -Force

if ($CopiarEnv) {
  $env = Join-Path $proyecto '.env'
  if (-not (Test-Path $env)) { throw "No existe $env" }
  Copy-Item $env (Join-Path $Destino '.env') -Force
}
if (-not (Test-Path (Join-Path $Destino '.env'))) { Write-Warning "No hay .env en $Destino. La API no arrancará sin ConnectionStrings__Default y Jwt__Clave (o configúralos como variables de entorno del sitio)." }

if ($CrearSitio) {
  if (-not (Test-Path "IIS:\AppPools\$Sitio")) {
    New-WebAppPool $Sitio | Out-Null
    Set-ItemProperty "IIS:\AppPools\$Sitio" managedRuntimeVersion ''
    Set-ItemProperty "IIS:\AppPools\$Sitio" startMode 'AlwaysRunning'
    Set-ItemProperty "IIS:\AppPools\$Sitio" processModel.idleTimeout ([TimeSpan]::Zero)
    Set-ItemProperty "IIS:\AppPools\$Sitio" recycling.periodicRestart.time ([TimeSpan]::Zero)
    # La API cierra en 1 o 2 s, pero el proceso de IIS espera hasta este límite (90 s por omisión) y alarga cada publicación
    Set-ItemProperty "IIS:\AppPools\$Sitio" processModel.shutdownTimeLimit ([TimeSpan]::FromSeconds(15))
  }
  if (-not (Test-Path "IIS:\Sites\$Sitio")) {
    if ($SoloLocal) {
      New-Website -Name $Sitio -PhysicalPath $Destino -ApplicationPool $Sitio -IPAddress '127.0.0.1' -Port $Puerto | Out-Null
      New-WebBinding -Name $Sitio -Protocol http -IPAddress '[::1]' -Port $Puerto
    }
    else { New-Website -Name $Sitio -PhysicalPath $Destino -ApplicationPool $Sitio -Port $Puerto -HostHeader $HostName | Out-Null }
    Set-ItemProperty "IIS:\Sites\$Sitio" applicationDefaults.preloadEnabled $true
  }
}

# Permisos del grupo de aplicaciones sobre la carpeta de archivos (fuera de la carpeta pública)
$ruta = (Get-Content (Join-Path $Destino '.env') -ErrorAction SilentlyContinue | Where-Object { $_ -like 'Archivos__Ruta=*' }) -replace '^Archivos__Ruta=', ''
if ($ruta) {
  New-Item -ItemType Directory -Force $ruta | Out-Null
  icacls $ruta /grant "IIS AppPool\${Sitio}:(OI)(CI)M" /T /Q | Out-Null
}
icacls $Destino /grant "IIS AppPool\${Sitio}:(OI)(CI)RX" /T /Q | Out-Null
# El .env tiene secretos: solo el sistema, los administradores (S-1-5-32-544) y este grupo de aplicaciones pueden leerlo
$envPublicado = Join-Path $Destino '.env'
if (Test-Path $envPublicado) { icacls $envPublicado /inheritance:r /grant:r '*S-1-5-18:F' '*S-1-5-32-544:F' "IIS AppPool\${Sitio}:R" /Q | Out-Null }

}
finally {
  Remove-Item $temporal -Recurse -Force -ErrorAction SilentlyContinue
  # Pase lo que pase, el sitio queda encendido
  if (Test-Path "IIS:\AppPools\$Sitio") {
    if ((Get-WebAppPoolState $Sitio).Value -ne 'Started') { Start-WebAppPool $Sitio -ErrorAction Continue }
    if ((Test-Path "IIS:\Sites\$Sitio") -and (Get-WebsiteState $Sitio).Value -ne 'Started') { Start-Website $Sitio -ErrorAction Continue }
  }
}
Write-Host "Publicado en $Destino. Prueba: http://localhost:$Puerto/api/v1/salud" -ForegroundColor Green
