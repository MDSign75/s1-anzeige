# Setzt einen Wert in s1-anzeige.ini (ein Ordner hoeher). Die Anzeige uebernimmt ihn nach etwa einer Sekunde.
param([string]$Schluessel, [string]$Wert)
$ini = Join-Path (Split-Path -Parent (Split-Path -Parent $PSCommandPath)) "s1-anzeige.ini"
if (-not (Test-Path $ini)) { Write-Host "s1-anzeige.ini fehlt. Die Anzeige muss einmal gelaufen sein."; Start-Sleep 4; exit 1 }
$zeilen = @(Get-Content $ini)
$gefunden = $false
for ($i = 0; $i -lt $zeilen.Count; $i++) { if ($zeilen[$i] -match "^\s*$Schluessel\s*=") { $zeilen[$i] = "$Schluessel=$Wert"; $gefunden = $true } }
if (-not $gefunden) { $zeilen += "$Schluessel=$Wert" }
[IO.File]::WriteAllLines($ini, $zeilen)
Write-Host "Eingestellt: $Schluessel=$Wert"
Start-Sleep 1
