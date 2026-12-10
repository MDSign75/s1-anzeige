# Richtet die S1-Anzeige als Aufgabe ein: Start beim Hochfahren, ohne Fenster, mit hoechsten Rechten.
# Vorher den Ordner an seinen endgueltigen Platz legen (z. B. C:\Tools\S1-Anzeige).
$ErrorActionPreference = "Stop"
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) {
    Start-Process powershell -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    exit
}
$ordner = Split-Path -Parent $PSCommandPath
$exe = Join-Path $ordner "S1-Anzeige.exe"
if (-not (Test-Path $exe)) { Write-Host "S1-Anzeige.exe nicht gefunden in $ordner"; Read-Host "Enter zum Schliessen"; exit 1 }

$aktion = New-ScheduledTaskAction -Execute $exe -WorkingDirectory $ordner
$ausloeser = New-ScheduledTaskTrigger -AtStartup
$konto = New-ScheduledTaskPrincipal -UserId "SYSTEM" -LogonType ServiceAccount -RunLevel Highest
$regeln = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1) `
    -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -MultipleInstances IgnoreNew
Register-ScheduledTask -TaskName "S1-Anzeige" -Action $aktion -Trigger $ausloeser -Principal $konto -Settings $regeln `
    -Description "Frontdisplay des Acemagic S1 (eigenes Programm, Ordner $ordner)" -Force | Out-Null
Start-ScheduledTask -TaskName "S1-Anzeige"

# Einstellungsdatei: Die Anzeige legt sie beim ersten Start an. Danach duerfen normale Benutzer
# genau diese Datei aendern (fuer das Menue). Der Ordner mit der Exe bleibt geschuetzt.
$ini = Join-Path $ordner "s1-anzeige.ini"
for ($i = 0; $i -lt 20 -and -not (Test-Path $ini); $i++) { Start-Sleep -Milliseconds 500 }
if (Test-Path $ini) { icacls "$ini" /grant "*S-1-5-32-545:M" | Out-Null }

# Menue-Symbol in der Taskleiste: startet bei jeder Anmeldung, fuer alle Benutzer
$menue = Join-Path $ordner "S1-Menue.exe"
if (Test-Path $menue) {
    $start = [Environment]::GetFolderPath("CommonStartup")
    $sh = New-Object -ComObject WScript.Shell
    $lnk = $sh.CreateShortcut((Join-Path $start "S1-Anzeige Menue.lnk"))
    $lnk.TargetPath = $menue
    $lnk.WorkingDirectory = $ordner
    $lnk.Description = "Menue der S1-Anzeige"
    $lnk.Save()
    # ohne Administratorrechte starten, wie nach einer Anmeldung
    if (-not (Get-Process -Name "S1-Menue" -ErrorAction SilentlyContinue)) { Start-Process explorer.exe -ArgumentList "`"$menue`"" }
}
Write-Host ""
Write-Host "Fertig. Die S1-Anzeige laeuft jetzt und startet kuenftig bei jedem Hochfahren von selbst."
Write-Host "Das Menue steckt im Symbol unten rechts neben der Uhr (eventuell hinter dem Pfeil ^)."
Write-Host "Protokoll: $ordner\s1-anzeige.log"
Read-Host "Enter zum Schliessen"
