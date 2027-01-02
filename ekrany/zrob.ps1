param([string]$Exe, [string]$Out)
. "$PSScriptRoot\wspolne.ps1"
$S = 'C:\Paker'; New-Item -ItemType Directory -Force "$S\Documents" | Out-Null; Copy-Item "$PSScriptRoot\probki\*" "$S\Documents"
1..3 | ForEach-Object { Copy-Item "$S\Documents\Holiday photo.jpg" "$S\Documents\Photo $_.jpg" }
Compress-Archive "$S\Documents\*" "$S\Documents.zip" -Force
New-NetFirewallRule -DisplayName 'Paker' -Direction Inbound -Program $Exe -Action Allow | Out-Null
New-Item -Force 'HKCU:\Software\Paker' | Out-Null; New-Item -Force 'HKCU:\Software\Paker\Settings' | Out-Null
Set-ItemProperty 'HKCU:\Software\Paker' Theme 1 -Type DWord; Set-ItemProperty 'HKCU:\Software\Paker\Settings' FirstRunDone 1 -Type DWord
foreach ($l in $langs) { $d = "$Out\$l"; New-Item -ItemType Directory -Force $d | Out-Null; Set-ItemProperty 'HKCU:\Software\Paker\Settings' Language $l
  Safe "$l start" { $p = Run1 $Exe $null; Shot $p $d 'start'; Stop1 $p }
  Safe "$l arch" { $p = Run1 $Exe "`"$S\Documents.zip`""; Shot $p $d 'arch'; Stop1 $p }
  Safe "$l dodaj" { $p = Run1 $Exe "/add `"$S\Documents`""; Shot $p $d 'dodaj'; Stop1 $p }
  Safe "$l wyslij" { $p = Run1 $Exe "/send `"$S\Documents\Report.pdf`""; Shot $p $d 'wyslij'; Stop1 $p }
  Safe "$l odbierz" { $p = Run1 $Exe '/receive'; Shot $p $d 'odbierz'; Stop1 $p }
  Write-Host "$l gotowe" }
exit [int]$zle
