# Wydanie dla starszych Windows: cicha instalacja, okno programu, odinstalowanie.
param([string]$Setup, [string]$Version)
$ErrorActionPreference = 'Stop'
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Paker'
$p = Start-Process -FilePath $Setup -ArgumentList '/S' -Wait -PassThru; if ($p.ExitCode -ne 0) { throw "instalator $($p.ExitCode)" }
$k = Get-ItemProperty $key; if ($k.DisplayVersion -ne $Version) { throw "wersja $($k.DisplayVersion)" }
$exe = Join-Path $k.InstallLocation 'Paker.exe'
$b = [IO.File]::ReadAllBytes($exe); if ([BitConverter]::ToUInt16($b, [BitConverter]::ToInt32($b, 0x3c) + 4) -ne 0x14c) { throw 'nie jest 32-bitowy' }
$r = Start-Process $exe -PassThru
for ($i = 0; $i -lt 40; $i++) { Start-Sleep 1; $r.Refresh(); if ($r.HasExited) { throw "program się zamknął: $($r.ExitCode)" }; if ($r.MainWindowHandle -ne 0) { break } }
if ($r.MainWindowHandle -eq 0) { throw 'brak okna' }; Start-Sleep 5; $r.Refresh(); if ($r.HasExited) { throw 'program się zamknął' }; Write-Host "okno: $($r.MainWindowTitle)"; $r | Stop-Process -Force; Start-Sleep 2
$u = Get-ChildItem $k.InstallLocation -Filter '*nst*.exe' | Select-Object -First 1
Start-Process $u.FullName -ArgumentList '/S' -Wait; for ($i = 0; $i -lt 40 -and (Test-Path $key); $i++) { Start-Sleep 1 }
if ((Test-Path $key) -or (Test-Path $exe)) { throw 'odinstalowanie' }
Write-Host 'Wydanie dla starszych Windows: OK'
