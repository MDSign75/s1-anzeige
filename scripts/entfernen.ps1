# Stoppt die S1-Anzeige und entfernt den automatischen Start. Die Dateien im Ordner bleiben.
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) {
    Start-Process powershell -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    exit
}
try { Stop-ScheduledTask -TaskName "S1-Anzeige" -ErrorAction Stop } catch {}
try { Unregister-ScheduledTask -TaskName "S1-Anzeige" -Confirm:$false -ErrorAction Stop; Write-Host "Automatischer Start entfernt." } catch { Write-Host "Keine Aufgabe S1-Anzeige gefunden." }
Get-Process -Name "S1-Anzeige" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
$lnk = Join-Path ([Environment]::GetFolderPath("CommonStartup")) "S1-Anzeige Menue.lnk"
if (Test-Path $lnk) { Remove-Item $lnk; Write-Host "Menue-Symbol aus dem Autostart entfernt." }
Get-Process -Name "S1-Menue" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Write-Host "Die S1-Anzeige ist beendet."
Read-Host "Enter zum Schliessen"
