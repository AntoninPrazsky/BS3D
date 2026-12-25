# look.ps1 -Level <level.json> -Out <name> [-Args 'aim=... fire=...'] : the level in the real game from four bearings, as caps\<name>.png
# (front, then walking right: about an eighth, a quarter and three eighths of the round). One run at a time on this machine; about 35 s.
param([string]$Level,[string]$Out,[string]$Args2='')
$k=(Split-Path -Parent $MyInvocation.MyCommand.Path).Replace('\','/'); $r=(Resolve-Path "$k/../../..").Path.Replace('\','/'); New-Item -ItemType Directory -Force "$k/caps" | Out-Null; $Level=(Resolve-Path $Level).Path.Replace('\','/')
$m=New-Object System.Threading.Mutex($false,'bs3d-look'); try { [void]$m.WaitOne() } catch [System.Threading.AbandonedMutexException] {}
try {
  & "$r/Tools/quiet-capture.ps1" -Exe "$r/Game/bin/Release/net10.0-windows/BS3D.exe" -OutDir "$k/caps" -Tag "$Out" -Shots 4 -Timeout 70 -StdOut "$k/caps/$Out.log" -Arguments "nosplash windowed width=1280 height=720 nofocuspause nodropcinematic seed=5 turn=9:24:right shot=8,12.5,17,21.5 $Args2 userdata=$k/ud level=Donut levelfile=$Level"
} finally { $m.ReleaseMutex() }
Add-Type -AssemblyName System.Drawing; $b=New-Object System.Drawing.Bitmap 1408,880; $g=[System.Drawing.Graphics]::FromImage($b)
foreach ($i in 0..3) { $f="$k/caps/$Out-$($i+1).png"; if (Test-Path $f) { $p=[System.Drawing.Image]::FromFile($f); $g.DrawImage($p,(New-Object System.Drawing.Rectangle (($i%2)*704),([math]::Floor($i/2)*440),704,440),(New-Object System.Drawing.Rectangle 208,60,864,540),[System.Drawing.GraphicsUnit]::Pixel); $p.Dispose() } }
$b.Save("$k/caps/$Out.png"); $g.Dispose(); $b.Dispose(); "$k/caps/$Out.png"
$e=@(Get-Content "$k/caps/$Out.log" | Select-String 'error|exception|unhandled|\[level\] Lost'); if ($e.Count) { "LOG: $($e[0].Line)" }
