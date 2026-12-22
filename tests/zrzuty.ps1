# Uruchamia program i zapisuje zrzuty okna głównego oraz obu zakładek ustawień (jasny i ciemny tryb).
param([string]$Exe, [string]$Out)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes
Add-Type 'using System; using System.Runtime.InteropServices; public static class W {
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] public static extern void mouse_event(uint f,uint x,uint y,uint d,UIntPtr e);
 public static void Click(int x,int y){ SetCursorPos(x,y); System.Threading.Thread.Sleep(150); mouse_event(2,0,0,0,UIntPtr.Zero); mouse_event(4,0,0,0,UIntPtr.Zero); } }'
$A = [System.Windows.Automation.AutomationElement]; $T = [System.Windows.Automation.TreeScope]
function Shot($n) { $b = [System.Windows.Forms.SystemInformation]::VirtualScreen; $m = New-Object System.Drawing.Bitmap $b.Width, $b.Height; $g = [System.Drawing.Graphics]::FromImage($m); $g.CopyFromScreen(0, 0, 0, 0, $m.Size); $m.Save("$Out\$n.png"); $g.Dispose(); $m.Dispose() }
function LogShot($n) { # mały podgląd w dzienniku (do obejrzenia bez pobierania paczki)
  $s = [System.Drawing.Image]::FromFile("$Out\$n.png"); $k = New-Object System.Drawing.Bitmap $s, ([int](1000)), ([int](1000 * $s.Height / $s.Width)); $o = New-Object System.IO.MemoryStream
  $k.Save($o, [System.Drawing.Imaging.ImageFormat]::Jpeg); $b = [Convert]::ToBase64String($o.ToArray()); $s.Dispose(); $k.Dispose()
  for ($i = 0; $i -lt $b.Length; $i += 3000) { Write-Host "IMG:${n}:$($b.Substring($i, [Math]::Min(3000, $b.Length - $i)))" }
}
function ClickName($p, $name) {
  $c = New-Object System.Windows.Automation.AndCondition (New-Object System.Windows.Automation.PropertyCondition $A::ProcessIdProperty, $p.Id), (New-Object System.Windows.Automation.PropertyCondition $A::NameProperty, $name)
  $all = $A::RootElement.FindAll($T::Descendants, $c) | Where-Object { $_.Current.ControlType.ProgrammaticName -notmatch 'Window|TitleBar' }
  if (-not $all) { $A::RootElement.FindAll($T::Descendants, (New-Object System.Windows.Automation.PropertyCondition $A::ProcessIdProperty, $p.Id)) | ForEach-Object { Write-Host "UIA: $($_.Current.ControlType.ProgrammaticName) | $($_.Current.Name)" }; throw "Brak elementu: $name" }
  $r = @($all)[-1].Current.BoundingRectangle; [W]::Click([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)); Start-Sleep 2
}
foreach ($m in @(@('jasny', '1'), @('ciemny', '2'))) {
  New-Item -Force 'HKCU:\Software\Paker' | Out-Null
  New-Item -Force 'HKCU:\Software\Paker\Settings' | Out-Null; Set-ItemProperty 'HKCU:\Software\Paker\Settings' Language 'pl'; Set-ItemProperty 'HKCU:\Software\Paker' Theme ([int]$m[1]) -Type DWord
  if (-not (Test-Path 'HKCU:\Software\Paker\Settings')) { New-Item -Force 'HKCU:\Software\Paker\Settings' | Out-Null }; Set-ItemProperty 'HKCU:\Software\Paker\Settings' FirstRunDone 1 -Type DWord
  $p = Start-Process $Exe -PassThru; Start-Sleep 8
  try {
    Shot "$($m[0])-1-okno"
    ClickName $p 'Ustawienia'; Shot "$($m[0])-2-ustawienia"
    ClickName $p 'Ustawienia programu'; Shot "$($m[0])-3-program"; 1..3 | ForEach-Object { LogShot "$($m[0])-$(@('1-okno','2-ustawienia','3-program')[$_ - 1])" }
  } catch { Shot "$($m[0])-blad"; LogShot "$($m[0])-blad"; throw } finally { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
  Start-Sleep 1
}
