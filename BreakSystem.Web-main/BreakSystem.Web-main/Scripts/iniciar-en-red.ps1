$projectRoot = Split-Path $PSScriptRoot -Parent
Set-Location $projectRoot

$ip = (Get-NetIPAddress -AddressFamily IPv4 | Where-Object {
    $_.IPAddress -notlike '127.*' -and $_.InterfaceAlias -notmatch 'Bluetooth'
} | Select-Object -First 1).IPAddress

Write-Host "Iniciando BreakSystem en http://0.0.0.0:5233 ..."
if ($ip) {
    Write-Host "Desde otra PC abre: http://${ip}:5233"
    Write-Host "(No uses IIS Express; debe decir 'Now listening on: http://0.0.0.0:5233')"
}
Write-Host ""

dotnet run --launch-profile http
