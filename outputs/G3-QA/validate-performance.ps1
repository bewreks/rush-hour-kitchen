param(
    [string]$InputPath = (Join-Path $PSScriptRoot 'public-performance.json'),
    [string]$OutputPath = (Join-Path $PSScriptRoot 'public-performance-validation.json')
)
$ErrorActionPreference = 'Stop'
$record = Get-Content -Raw -LiteralPath $InputPath | ConvertFrom-Json
$times = [double[]]$record.renderFrameElapsedSeconds
$bins = New-Object 'int[]' 240
$boundarySamples = New-Object 'int[]' 241
$nonfinite = 0; $nonIncreasing = 0
$minDelta = [double]::PositiveInfinity; $maxDelta = 0.0
for ($i = 0; $i -lt $times.Count; $i++) {
    $time = $times[$i]
    if ([double]::IsNaN($time) -or [double]::IsInfinity($time) -or $time -lt 0) { $nonfinite++ }
    if ($i -gt 0) {
        $delta = $time - $times[$i - 1]
        if ($delta -le 0) { $nonIncreasing++ }
        $minDelta = [Math]::Min($minDelta, $delta); $maxDelta = [Math]::Max($maxDelta, $delta)
    }
    $second = [int][Math]::Floor($time)
    if ($second -ge 0 -and $second -lt 240) { $bins[$second]++ }
    $boundary = [int][Math]::Round($time)
    if ($boundary -ge 0 -and $boundary -le 240 -and [Math]::Abs($time - $boundary) -le 0.0000005) { $boundarySamples[$boundary]++ }
}
# Summary bins use unrounded elapsed; exported timestamps round to six decimals.
# At boundary b, only an existing sample rounded to b may move from raw bin b
# to source bin b-1. Let x_b be this count. Then source_s - raw_s = x_(s+1)-x_s.
# The recurrence uniquely determines the transfer; require 0<=x_b<=available_b.
$shift = 0; $boundaryConsistent = $true; $transfers = @(); $differences = @()
for ($second = 0; $second -lt 240; $second++) {
    $difference = [int]$record.framesPerSecond[$second] - $bins[$second]
    if ($difference -ne 0) { $differences += [pscustomobject]@{ second = $second; reported = [int]$record.framesPerSecond[$second]; recomputed = $bins[$second] } }
    $shift += $difference; $boundary = $second + 1
    if ($shift -lt 0 -or $shift -gt $boundarySamples[$boundary]) { $boundaryConsistent = $false }
    if ($shift -gt 0) { $transfers += [pscustomobject]@{ boundarySecond = $boundary; framesMovedToPreviousBin = $shift; availableRoundedBoundarySamples = $boundarySamples[$boundary] } }
}
$boundaryConsistent = $boundaryConsistent -and $shift -eq 0
$average = $times.Count / [double]$record.wallSeconds
$qualified = @($bins | Where-Object { $_ -ge 30 }).Count
$checks = [ordered]@{
    hasRaw = $times.Count -gt 0
    rawCountMatchesFrames = $times.Count -eq $record.frames
    allFiniteNonnegative = $nonfinite -eq 0
    strictlyIncreasing = $nonIncreasing -eq 0
    binsExactlyReproduced = $differences.Count -eq 0
    reportedQualifiedCountMatches = $qualified -eq $record.secondsAtLeast30
    averageMatches = [Math]::Abs($average - [double]$record.averageFPS) -lt 0.000000001
    frameRangeMatches = [int]$record.endFrame - [int]$record.beginFrame -eq $times.Count
    full240Window = $record.complete240SecondWindow -and $record.uninterrupted -and $record.ticks -eq 2400 -and $record.wallSeconds -ge 240
    fhd = $record.width -eq 1920 -and $record.height -eq 1080
    localHostCriterion = $average -ge 30 -and $qualified -ge 228
    roundedBoundaryConsistency = $boundaryConsistent
}
$failures = @($checks.Keys | Where-Object { $_ -ne 'binsExactlyReproduced' -and !$checks[$_] })
$result = if ($failures.Count -gt 0) { 'FAIL' } elseif ($differences.Count -gt 0) { 'PASS_WITH_ROUNDING_NOTE' } else { 'PASS' }
[ordered]@{
    purpose = 'Independent QA arithmetic audit of public Unity render-loop raw timestamps; not VM/display-present/browser-process RAM acceptance'
    atUtc = [DateTime]::UtcNow.ToString('o')
    source = 'outputs/G3-QA/public-performance.json'
    sourceSha256 = (Get-FileHash -LiteralPath $InputPath -Algorithm SHA256).Hash.ToLowerInvariant()
    result = $result; checks = $checks; buildGuid = $record.buildGuid
    rawCount = $times.Count; firstTimestamp = $times[0]; lastTimestamp = $times[-1]
    beginFrame = $record.beginFrame; endFrame = $record.endFrame
    recomputedAverageFPS = $average; recomputedSecondsAtLeast30 = $qualified; recomputedFrameBins = $bins
    minFrameDeltaSeconds = $minDelta; maxFrameDeltaSeconds = $maxDelta
    peakAllocatedBytes = $record.peakAllocatedBytes; peakReservedBytes = $record.peakReservedBytes
    roundingBoundaryAudit = [ordered]@{
        consistentWithSourceRounding = $boundaryConsistent; exportRoundingDigits = 6
        exactBinDifferences = $differences; requiredBoundaryTransfers = $transfers
        explanation = 'Summary bins floor unrounded elapsed; export rounds to six decimals. Only existing boundary samples can be moved to the preceding bin. Total frames and every >=30 decision are unchanged.'
    }
    limits = 'Workstation RTX4070TiS/7800X3D, embedded Chromium; not formal 4GB VM, native Chrome/Edge complete matrix or physical display-present FPS'
} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $OutputPath
Write-Output "$result; frames=$($times.Count), average=$average, intervals>=30=$qualified/240, differingBins=$($differences.Count)"
if ($result -eq 'FAIL') { exit 1 }
