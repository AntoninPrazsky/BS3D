# What a script that starts the Testbed or the Game asks of the run's output: was the launch refused? Either program
# starts nothing when its arguments are not exact (#1280, #1458): no window, exit code 2, one "[args] Refused" line an
# argument. A script that only waits for frames or [fps] lines would sit out its time and hand back an empty result.
# Dot-source it, as PathGuard.ps1 is.

function Get-RefusedLaunch([string]$Log) {
    if (-not (Test-Path -LiteralPath $Log)) { return @() }
    $lines = @(Get-Content -LiteralPath $Log -Encoding UTF8 | Where-Object { $_ -match '^\[args\] ' })
    if (-not ($lines -match '^\[args\] Nothing was started')) { return @() }
    return $lines
}

function Assert-NotRefused([string]$Log) {
    $lines = @(Get-RefusedLaunch $Log)
    if ($lines.Count -gt 0) { throw ("The launch was refused:`n" + ($lines -join "`n")) }
}
