# Builds S1-Anzeige.exe and S1-Pruefung.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# No Visual Studio or SDK needed.
#
# Usage:  powershell -ExecutionPolicy Bypass -File build.ps1
# Needs:  the libraries listed in lib\README.md inside the lib folder.
# Result: dist\S1-Anzeige\, dist\S1-Pruefung\ and release zips in dist\
param([string]$Ebene = "requireAdministrator")
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSCommandPath
$lib = Join-Path $root "lib"
$dist = Join-Path $root "dist"
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$benoetigt = "LibreHardwareMonitorLib.dll", "HidSharp.dll", "BlackSharp.Core.dll", "DiskInfoToolkit.dll", "RAMSPDToolkit-NDD.dll",
             "System.Buffers.dll", "System.Memory.dll", "System.Numerics.Vectors.dll", "System.Runtime.CompilerServices.Unsafe.dll"
foreach ($d in $benoetigt) { if (-not (Test-Path (Join-Path $lib $d))) { throw "Missing lib\$d (see lib\README.md)" } }
if (-not (Test-Path $csc)) { throw "C# compiler not found: $csc" }

$manifest = @"
<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity version="1.0.0.0" name="S1Anzeige.App" type="win32" />
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v2">
    <security><requestedPrivileges xmlns="urn:schemas-microsoft-com:asm.v3">
      <requestedExecutionLevel level="$Ebene" uiAccess="false" />
    </requestedPrivileges></security>
  </trustInfo>
</assembly>
"@
$mf = Join-Path $env:TEMP ("s1anzeige-" + [guid]::NewGuid().ToString("N") + ".manifest")
[IO.File]::WriteAllText($mf, $manifest, (New-Object System.Text.UTF8Encoding($false)))

function Bauen($quelle, $name) {
    $ziel = Join-Path $dist $name
    if (Test-Path $ziel) { Remove-Item $ziel -Recurse -Force }
    [void](New-Item -ItemType Directory -Force $ziel)
    $out = & $csc /nologo /target:winexe /codepage:65001 "/out:$ziel\$name.exe" "/win32manifest:$mf" `
        "/reference:$lib\LibreHardwareMonitorLib.dll" "/reference:$lib\HidSharp.dll" `
        "/reference:System.Drawing.dll" "/reference:System.ServiceProcess.dll" "/reference:System.Core.dll" `
        (Join-Path $root "src\$quelle") 2>&1
    if ($LASTEXITCODE -ne 0) { $out | ForEach-Object { Write-Host $_ }; throw "Compiler error in $quelle" }
    foreach ($d in $benoetigt) { Copy-Item (Join-Path $lib $d) $ziel }
    Copy-Item (Join-Path $root "LICENSE"), (Join-Path $root "THIRD-PARTY-NOTICES.md") $ziel
    Copy-Item (Join-Path $root "licenses") $ziel -Recurse
    return $ziel
}

$a = Bauen "S1Anzeige.cs" "S1-Anzeige"
Copy-Item (Join-Path $root "scripts\*") $a -Recurse
# Tray menu: no libraries, normal user rights
$out = & $csc /nologo /target:winexe /codepage:65001 "/out:$a\S1-Menue.exe" `
    "/reference:System.Windows.Forms.dll" "/reference:System.Drawing.dll" "/reference:System.Core.dll" `
    (Join-Path $root "src\S1Menue.cs") (Join-Path $root "src\S1Fenster.cs") 2>&1
if ($LASTEXITCODE -ne 0) { $out | ForEach-Object { Write-Host $_ }; throw "Compiler error in S1Menue.cs / S1Fenster.cs" }
# Preview pictures for the settings window: build a copy without admin rights, run it with /muster (no window, no display access)
$tmp = Join-Path $env:TEMP ("s1vorschau-" + [guid]::NewGuid().ToString("N"))
[void](New-Item -ItemType Directory -Force $tmp)
$mf2 = Join-Path $tmp "app.manifest"
[IO.File]::WriteAllText($mf2, $manifest.Replace('level="' + $Ebene + '"', 'level="asInvoker"'), (New-Object System.Text.UTF8Encoding($false)))
$out = & $csc /nologo /target:winexe /codepage:65001 "/out:$tmp\S1-Anzeige.exe" "/win32manifest:$mf2" `
    "/reference:$lib\LibreHardwareMonitorLib.dll" "/reference:$lib\HidSharp.dll" `
    "/reference:System.Drawing.dll" "/reference:System.ServiceProcess.dll" "/reference:System.Core.dll" `
    (Join-Path $root "src\S1Anzeige.cs") 2>&1
if ($LASTEXITCODE -ne 0) { $out | ForEach-Object { Write-Host $_ }; throw "Compiler error (preview copy)" }
foreach ($d in $benoetigt) { Copy-Item (Join-Path $lib $d) $tmp }
$pr = Start-Process (Join-Path $tmp "S1-Anzeige.exe") -ArgumentList "/muster" -Wait -PassThru -WindowStyle Hidden
if ($pr.ExitCode -ne 0) { throw "Preview pictures failed" }
$vs = Join-Path $a "vorschau"
[void](New-Item -ItemType Directory -Force $vs)
Get-ChildItem $tmp -Filter "muster-*.png" | Where-Object { $_.Name -match '-(hoch|quer)\.png$' } |
    ForEach-Object { Copy-Item $_.FullName (Join-Path $vs ($_.Name -replace '^muster-', '')) }
Remove-Item $tmp -Recurse -Force
$p = Bauen "S1Pruefung.cs" "S1-Pruefung"
Remove-Item $mf -ErrorAction SilentlyContinue

Add-Type -AssemblyName System.IO.Compression.FileSystem
foreach ($z in $a, $p) {
    $zip = "$z.zip"
    if (Test-Path $zip) { Remove-Item $zip }
    [IO.Compression.ZipFile]::CreateFromDirectory($z, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
    "Built: $zip (" + [int]((Get-Item $zip).Length / 1KB) + " KB)"
}
