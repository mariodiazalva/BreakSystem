# Ejecutar como Administrador: clic derecho -> "Ejecutar con PowerShell" como admin
# o:  Start-Process powershell -Verb RunAs -ArgumentList '-File', $PSCommandPath

$ruleName = "BreakSystem Dev HTTP 5233"
$existing = Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue
if ($existing) {
    Write-Host "La regla '$ruleName' ya existe."
} else {
    New-NetFirewallRule -DisplayName $ruleName -Direction Inbound -Action Allow -Protocol TCP -LocalPort 5233
    Write-Host "Regla de firewall creada para el puerto 5233."
}

Write-Host ""
Write-Host "Desde otra PC en la misma red abre:"
$ip = (Get-NetIPAddress -AddressFamily IPv4 | Where-Object {
    $_.IPAddress -notlike '127.*' -and $_.PrefixOrigin -ne 'WellKnown'
} | Select-Object -First 1).IPAddress
if ($ip) {
    Write-Host "  http://${ip}:5233"
} else {
    Write-Host "  http://TU_IP_LOCAL:5233   (mira ipconfig)"
}
