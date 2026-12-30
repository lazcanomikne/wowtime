<#
.SYNOPSIS
  Levanta WOW! Time en local: API (http://localhost:5080) y front (http://localhost:5173).
.PARAMETER Semilla
  Borra la base y carga los datos de demostración antes de iniciar.
.PARAMETER Demo
  Borra la base de demostración y carga la empresa ficticia de 50 colaboradores, con fechas de hoy (docs/DEMO.md).
.EXAMPLE
  .\iniciar.ps1
  .\iniciar.ps1 -Demo
  .\iniciar.ps1 -Semilla
#>
param([switch]$Semilla, [switch]$Demo)
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$api = Join-Path $raiz 'backend\WowTime.Api'
$front = Join-Path $raiz 'frontend'

if (-not (Test-Path (Join-Path $api '.env'))) {
  Write-Host "Falta backend\WowTime.Api\.env. Copia .env.example como .env y llena la cadena de conexión y Jwt__Clave." -ForegroundColor Red
  exit 1
}
# Con la API publicada en IIS (publicar-iis.ps1), el puerto 5080 es de HTTP.sys (PID 4): solo se inicia el front
$enIis = [bool](Get-NetTCPConnection -State Listen -LocalPort 5080 -ErrorAction SilentlyContinue | Where-Object OwningProcess -eq 4)
# Si otra copia ya ocupa los puertos, la API nueva no arrancaría y Vite se movería de puerto en silencio
$ocupados = Get-NetTCPConnection -State Listen -LocalPort 5080, 5173 -ErrorAction SilentlyContinue | Where-Object OwningProcess -ne 4
if ($ocupados) {
  foreach ($c in ($ocupados | Sort-Object LocalPort -Unique)) {
    $p = Get-Process -Id $c.OwningProcess -ErrorAction SilentlyContinue
    Write-Host "El puerto $($c.LocalPort) ya está en uso por $($p.ProcessName) (PID $($c.OwningProcess))." -ForegroundColor Red
  }
  Write-Host "WOW! Time probablemente ya está corriendo: abre http://localhost:5173. Para reiniciarlo, cierra esos procesos (Stop-Process -Id <PID>) y vuelve a ejecutar este script." -ForegroundColor Yellow
  exit 1
}
if (-not (Test-Path (Join-Path $front '.env.local'))) { Copy-Item (Join-Path $front '.env.example') (Join-Path $front '.env.local') }
if (-not (Test-Path (Join-Path $front 'node_modules'))) { Push-Location $front; npm ci; Pop-Location }

# La API local corre desde su propia carpeta para no bloquear la compilación de las pruebas
$salida = Join-Path $api 'bin\local'
Push-Location $api
dotnet build -nologo -v q -o $salida
if ($LASTEXITCODE -ne 0) { Pop-Location; exit 1 }
$dll = Join-Path $salida 'WowTime.Api.dll'
if ($Demo) { dotnet $dll demo --reiniciar } elseif ($Semilla) { dotnet $dll semilla --reiniciar } else { dotnet $dll migrar }
$codigo = $LASTEXITCODE
Pop-Location
if ($codigo -ne 0) { exit $codigo }

$procApi = $null
if ($enIis) { Write-Host "La API ya corre en IIS (http://localhost:5080). Para publicar cambios del código: backend\publicar-iis.ps1" -ForegroundColor Green }
else {
Write-Host "Iniciando API en http://localhost:5080 (documentación: http://localhost:5080/api/docs)" -ForegroundColor Green
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$procApi = Start-Process dotnet -ArgumentList "`"$dll`"",'--urls','http://localhost:5080' -WorkingDirectory $api -PassThru -NoNewWindow
}
Write-Host "Iniciando front en http://localhost:5173" -ForegroundColor Green
try {
  Push-Location $front
  npm run dev
} finally {
  Pop-Location
  if ($procApi -and -not $procApi.HasExited) { Stop-Process -Id $procApi.Id -Force }
}
