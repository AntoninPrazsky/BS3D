<#
.SYNOPSIS
Starts the built Game once on each render path, lets it play the first level for a few seconds and exits 1 when a run
crashed, drew no level or did not come to its scripted end (#1413). build.yml runs it on every push.

.DESCRIPTION
CI built the Game and never started it, so a fault only a drawn frame shows left main green: the Potato path crashed in
every level for hours (#1411). This is the smallest run that would have said so: "level=1" on the desktop path at Low and
on the Potato path, on WARP - Microsoft's software rasteriser, because a GitHub runner has no graphics card, and so that a
run here and a run there ask for the same device. The chapter's intro starts, is skipped, two shots are fired, a frame is
photographed, and the Quit page's own Quit ends it.

A run passes only when every one of these holds, and each refusal is named in the output with the run's last lines:
  - the exe is there, and the process ended by itself inside -LimitSeconds
  - no [crash] line in what it said and no crash-*.txt in its profile
  - exit code 0 (a native crash leaves nothing else)
  - it reached its scripted Quit, so it did not merely stop early
  - it drew through the path it was started for (the tier on every [fps] line, and at least one such
    line), so that one path cannot be run twice and both be called good
  - at least -MinFrames frames with the level on top ([lens] lines, one a frame) and the photograph of one ([shot], which
    is written from Draw)

Nothing here judges the picture. The words are in docs/game-session/controls-and-testing.md; the profile is a scratch one.

.PARAMETER Exe
The built Game. By default the Release build of this checkout.

.PARAMETER OutDir
Where each run's profile (<path>\) and its whole output (<path>.log) are left. By default a folder in the temp directory.

.PARAMETER SelfTest
Proves the refusals instead: an exe that is not there, a run that ends at once and draws nothing (the Game's own
"checkargs"), and a run that really crashes (one Potato effect taken away for its length, so the Game throws out of its
loop). Exits 1 unless each is refused, and for its own reason.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools\game-smoke.ps1
#>
param(
    [string]$Exe = (Join-Path $PSScriptRoot '..\Game\bin\Release\net10.0-windows\BS3D.exe'),
    [string]$OutDir = (Join-Path ([IO.Path]::GetTempPath()) 'bs3d-smoke'),
    [int]$LimitSeconds = 120,
    [int]$MinFrames = 30,
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'

#The seconds are the Game's own clock, and MonoGame counts at most half a second a frame into it. So seventeen seconds are over
#thirty frames on any machine, however slow (it takes longer, and -LimitSeconds is the end of that), and -MinFrames cannot
#refuse a run for the runner's speed. The seeds are pinned so that two runs play the same thing
$words = 'warp nosplash mute nofocuspause windowed width=640 height=360 level=1 seed=1 sceneseed=1 loglens logfps logshots skiptakeover=5 fire=8,11 shot=14 quitconfirm=17:quit'

$paths = @(
    @{ Name = 'desktop'; Words = 'quality=low'; Tier = 'low' }
    @{ Name = 'potato'; Words = 'potato'; Tier = 'potato' }
)

#Runs the Game once and returns why it is refused, a line a reason; nothing when it passed
function Test-Run([hashtable]$path, [string]$exePath, [string]$extra = '') {
    if (-not (Test-Path -LiteralPath $exePath -PathType Leaf)) { return @("there is no Game at '$exePath'") }

    $userData = Join-Path $OutDir $path.Name
    $log = Join-Path $OutDir "$($path.Name).log"
    if (Test-Path -LiteralPath $userData) { Remove-Item -LiteralPath $userData -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $userData | Out-Null

    $arguments = "$words $($path.Words) `"userdata=$userData`" $extra".Trim()
    Write-Host "[$($path.Name)] BS3D.exe $arguments"

    $clock = [Diagnostics.Stopwatch]::StartNew()
    $process = Start-Process -FilePath $exePath -ArgumentList $arguments -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $null = $process.Handle   #without it Windows PowerShell forgets the exit code
    $ended = $process.WaitForExit($LimitSeconds * 1000)
    if ($ended) { $process.WaitForExit() } else { $process.Kill(); $process.WaitForExit() }
    $seconds = $clock.Elapsed.TotalSeconds

    $said = @(Get-Content -LiteralPath $log -Encoding UTF8) + @(Get-Content -LiteralPath "$log.err" -Encoding UTF8)
    $frames = @($said -match '^\[lens\] t \S+ GameplayScreen ').Count
    $rates = @($said -match '^\[fps\] ')
    $shots = @($said -match '^\[shot\] .*\.png').Count
    $crashes = @($said -match '^\[crash\] ')
    $reports = @(Get-ChildItem -Path (Join-Path $userData 'Logs') -Filter 'crash-*.txt' -ErrorAction SilentlyContinue)

    Write-Host ('[{0}] {1:0.0} s, exit code {2}, {3} frames of the level, {4} photographed' -f
        $path.Name, $seconds, $(if ($ended) { $process.ExitCode } else { 'none (stopped)' }), $frames, $shots)
    if ($rates.Count -gt 0) { Write-Host "[$($path.Name)] its last rate: $($rates[-1])" }
    $resolved = @($said -match '^\[shotlog\] ')
    foreach ($line in $resolved) { Write-Host "[$($path.Name)] $line" }
    Write-Host "[$($path.Name)] a shot landed: $(if (@($resolved -match '^\[shotlog\] landed ').Count -gt 0) { 'yes' } else { 'no' })"

    $why = @()
    foreach ($line in $crashes) { $why += "it crashed: $line" }
    if ($reports.Count -gt 0 -and $crashes.Count -eq 0) { $why += "it left a crash report, $($reports[0].Name)" }
    if (-not $ended) { $why += "it did not end inside $LimitSeconds s and was stopped" }
    elseif ($process.ExitCode -ne 0) { $why += "its exit code is $($process.ExitCode)" }
    if (-not ($said -match "^\[quit\] Testing: doing 'quit'")) { $why += 'it never reached its scripted Quit' }
    if ($frames -lt $MinFrames) { $why += "it drew $frames frames of the level, at least $MinFrames are asked for" }
    if ($shots -eq 0) { $why += 'no frame of it was photographed' }
    #No [fps] line at all is a refusal too, or a run that never named its tier would pass for the right path
    if ($rates.Count -eq 0) { $why += "no [fps] line says which path it drew through" }
    elseif (@($rates -match ", $($path.Tier), msaa ").Count -ne $rates.Count) { $why += "it did not draw through the $($path.Name) path" }

    if ($why.Count -gt 0) {
        foreach ($report in $reports) {
            Write-Host "--- $($report.Name)"
            Get-Content -LiteralPath $report.FullName -Encoding UTF8 -TotalCount 20 | Write-Host
        }
        Write-Host "--- the last lines it said (the whole of it: $log)"
        $said -notmatch '^\[(lens|pace|alloc)\]' | Select-Object -Last 25 | Write-Host
        Write-Host '---'
    }

    return $why
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$OutDir = (Resolve-Path -LiteralPath $OutDir).ProviderPath
$failed = $false

if (-not $SelfTest) {
    foreach ($path in $paths) {
        $why = @(Test-Run $path $Exe)
        if ($why.Count -eq 0) { Write-Host "[$($path.Name)] PASSED" }
        foreach ($reason in $why) { Write-Host "[$($path.Name)] REFUSED: $reason"; $failed = $true }
    }
}
else {
    $potato = $paths[1]

    function Expect([string]$what, [string]$reason, [string[]]$why) {
        foreach ($line in $why) { Write-Host "    refused: $line" }
        if (@($why -match $reason).Count -gt 0) { Write-Host "  ok    $what" }
        else { Write-Host "  WRONG $what was not refused for '$reason'"; $script:failed = $true }
    }

    Expect 'an exe that is not there' 'there is no Game' @(Test-Run $potato "$Exe.missing")
    Expect 'a run that starts nothing' 'drew 0 frames' @(Test-Run $potato $Exe 'checkargs')

    $effect = Join-Path (Split-Path $Exe) 'Content\Potato\Shaders\PotatoModel.xnb'
    Move-Item -LiteralPath $effect -Destination "$effect.away"
    try { $why = @(Test-Run $potato $Exe) }
    finally { Move-Item -LiteralPath "$effect.away" -Destination $effect }
    Expect 'a run that crashes' '^it crashed: \[crash\] ' $why
}

if ($failed) { Write-Host 'FAILED'; exit 1 }
Write-Host $(if ($SelfTest) { 'game-smoke: every refusal fires' } else { 'game-smoke: the Game plays a level on both paths' })
exit 0
