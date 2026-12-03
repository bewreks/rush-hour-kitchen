param(
    [string]$InputPath = (Join-Path $PSScriptRoot 'browser-shift-1-performance-console.json'),
    [string]$OutputPath,
    [string]$ExpectedBuildGuid,
    [int]$ExpectedShift = 0
)
$ErrorActionPreference = 'Stop'
if (!$OutputPath) {
    $OutputPath = Join-Path (Split-Path -Parent $InputPath) (([IO.Path]::GetFileNameWithoutExtension($InputPath)) + '-validation.json')
}
$records = @(Get-Content -Raw -LiteralPath $InputPath | ConvertFrom-Json)
$groups = @{}; $endings = @{}
foreach ($record in $records) {
    $message = [string]$record.message
    $end = [regex]::Match($message, 'G4_LOCAL_PERFORMANCE_END (\S+) (\d+) (\d+)')
    if ($end.Success) {
        $key = $end.Groups[1].Value
        if ($endings.ContainsKey($key)) { throw "Duplicate END marker: $key" }
        $endings[$key] = @{ parts = [int]$end.Groups[2].Value; chars = [int]$end.Groups[3].Value }
    }
    $part = [regex]::Match($message, 'G4_LOCAL_PERFORMANCE_PART (\S+) (\d+)/(\d+) (.*)', [Text.RegularExpressions.RegexOptions]::Singleline)
    if (!$part.Success) { continue }
    $key = $part.Groups[1].Value; $index = [int]$part.Groups[2].Value; $count = [int]$part.Groups[3].Value
    if (!$groups.ContainsKey($key)) { $groups[$key] = @{ count = $count; parts = @{} } }
    if ($groups[$key].count -ne $count -or $index -lt 1 -or $index -gt $count) { throw "Inconsistent chunk count/index: $key" }
    if ($groups[$key].parts.ContainsKey($index)) { throw "Duplicate chunk $index of $key" }
    # JsonUtility emits compact JSON. This removes Debug.Log's transport newline,
    # never JSON characters; END verifies the original UTF-16 character count.
    $groups[$key].parts[$index] = $part.Groups[4].Value.TrimEnd([char[]]"`r`n")
}
if ($groups.Count -eq 0) { throw 'No G4 performance records found.' }
$samples = @(); $allPassed = $true
foreach ($key in @($groups.Keys | Sort-Object)) {
    $group = $groups[$key]
    if (!$endings.ContainsKey($key) -or $group.parts.Count -ne $group.count -or $endings[$key].parts -ne $group.count) { throw "Incomplete chunk/END set: $key" }
    $builder = New-Object Text.StringBuilder
    for ($index = 1; $index -le $group.count; $index++) {
        if (!$group.parts.ContainsKey($index)) { throw "Missing chunk $index of $key" }
        [void]$builder.Append($group.parts[$index])
    }
    $json = $builder.ToString()
    if ($json.Length -ne $endings[$key].chars) { throw "UTF-16 length mismatch: $key" }
    $data = $json | ConvertFrom-Json
    $times = [double[]]$data.renderFrameElapsedSeconds
    $indices = [int[]]$data.renderFrameSecondIndices
    $bins = New-Object 'int[]' 240
    $invalidTime = 0; $invalidIndex = 0; $nonmonotonic = 0; $roundingMismatch = 0; $floorDifference = 0; $tail = 0
    $wall = [double]$data.wallSeconds
    if ([double]::IsNaN($wall) -or [double]::IsInfinity($wall) -or $wall -lt 240) { throw "Invalid elapsed interval: $key" }
    for ($frame = 0; $frame -lt $times.Count; $frame++) {
        $time = $times[$frame]
        if ([double]::IsNaN($time) -or [double]::IsInfinity($time) -or $time -lt 0 -or $time -gt $wall + 0.00000051) { $invalidTime++ }
        if ($frame -gt 0 -and $time -lt $times[$frame - 1]) { $nonmonotonic++ }
        if ($frame -ge $indices.Count) { $invalidIndex++; continue }
        $second = $indices[$frame]
        if ($second -lt 0 -or $second -gt [Math]::Floor($wall)) { $invalidIndex++; continue }
        if ($time -lt $second - 0.00000051 -or $time -gt $second + 1 + 0.00000051) { $roundingMismatch++ }
        if ([Math]::Floor($time) -ne $second) { $floorDifference++ }
        if ($second -lt 240) { $bins[$second]++ } else { $tail++ }
    }
    $differences = @(); $windowFrames = 0; $qualified = 0
    for ($second = 0; $second -lt 240; $second++) {
        $windowFrames += $bins[$second]
        if ($bins[$second] -ge 30) { $qualified++ }
        if ($data.framesPerSecond.Count -le $second -or $bins[$second] -ne [int]$data.framesPerSecond[$second]) { $differences += $second }
    }
    $average = $times.Count / $wall
    $windowAverage = $windowFrames / 240.0
    $checks = [ordered]@{
        chunksCompleteAndUtf16LengthExact = $true
        nonemptyRaw = $times.Count -gt 0
        countsMatch = $times.Count -eq [int]$data.frames -and $indices.Count -eq $times.Count
        exactFrameCounterDifference = ([long]$data.endFrame - [long]$data.beginFrame) -eq $times.Count
        allFiniteWithinObservedWall = $invalidTime -eq 0
        nondecreasingTimestamps = $nonmonotonic -eq 0
        indicesWithinObservedWall = $invalidIndex -eq 0
        unroundedIndicesConsistentWithSixDecimalTimestamps = $roundingMismatch -eq 0 -and $data.timestampRoundingDigits -eq 6
        exact240RecordedBins = $differences.Count -eq 0 -and $data.framesPerSecond.Count -eq 240
        allFramesAccountedIncludingPost240Tail = $windowFrames + $tail -eq $times.Count
        qualifiedSecondsMatch = $qualified -eq [int]$data.secondsAtLeast30
        averageMatches = [Math]::Abs($average - [double]$data.averageFPS) -le 0.00000001
        fullShift = $data.complete240SecondWindow -and $data.uninterrupted -and $data.ticks -eq 2400 -and $data.totalSeconds -eq [int][Math]::Floor($wall)
        fhd = $data.width -eq 1920 -and $data.height -eq 1080
        unityWeb = $data.platform -eq 'WebGLPlayer' -and $data.unity -eq '6000.3.24f1'
        expectedBuild = !$ExpectedBuildGuid -or $data.buildGuid -eq $ExpectedBuildGuid
        expectedShift = $ExpectedShift -eq 0 -or $data.shiftNumber -eq $ExpectedShift
        wholeShiftAverageAtLeast30 = $average -ge 30
        exact240WindowAverageAtLeast30 = $windowAverage -ge 30
        atLeast95PercentSecondsAtLeast30 = $qualified -ge 228
    }
    $failures = @($checks.Keys | Where-Object { !$checks[$_] })
    if ($failures.Count -gt 0) { $allPassed = $false }
    $rawPath = Join-Path (Split-Path -Parent $OutputPath) (([IO.Path]::GetFileNameWithoutExtension($OutputPath)) + '-shift-' + $data.shiftNumber + '-raw.json')
    [IO.File]::WriteAllText($rawPath, $json, [Text.UTF8Encoding]::new($false))
    $samples += [ordered]@{
        key = $key; result = $(if ($failures.Count -eq 0) { 'PASS' } else { 'FAIL' }); checks = $checks; failedChecks = $failures
        buildGuid = $data.buildGuid; shiftNumber = $data.shiftNumber; rawPath = $rawPath
        rawSha256 = (Get-FileHash -LiteralPath $rawPath -Algorithm SHA256).Hash.ToLowerInvariant()
        chunkCount = $group.count; utf16CharacterCount = $json.Length
        frames = $times.Count; framesInExact240Window = $windowFrames; post240TailFrames = $tail
        wallSeconds = $wall; wholeShiftAverageFPS = $average; exact240WindowAverageFPS = $windowAverage
        secondsAtLeast30 = $qualified; reproducedFrameBins = $bins; roundedTimestampFloorDifferences = $floorDifference
        peakAllocatedBytes = $data.peakAllocatedBytes; peakReservedBytes = $data.peakReservedBytes
    }
}
$validation = [ordered]@{
    result = $(if ($allPassed) { 'PASS' } else { 'FAIL' })
    purpose = 'Independent bounded-console reassembly and exact raw-index/240-second frame audit; workstation engine-loop metrics only.'
    sourceSha256 = (Get-FileHash -LiteralPath $InputPath -Algorithm SHA256).Hash.ToLowerInvariant()
    samples = $samples
    limits = 'Running frames between wall second 240 and actual Closed are explicitly accounted as tail, not silently discarded or added to the 240 one-second bins. Both whole-shift and exact-240 averages must pass. Not display-present FPS, whole-browser RAM, native Chrome/Edge complete matrix or formal 4GB VM acceptance.'
}
$outputJson = ($validation | ConvertTo-Json -Depth 10).Replace("`r`n", "`n")
[IO.File]::WriteAllText($OutputPath, $outputJson + "`n", [Text.UTF8Encoding]::new($false))
foreach ($sample in $samples) { Write-Output "$($sample.result); shift=$($sample.shiftNumber), frames=$($sample.frames), exact240=$($sample.framesInExact240Window), tail=$($sample.post240TailFrames), average=$($sample.wholeShiftAverageFPS), intervals>=30=$($sample.secondsAtLeast30)/240" }
if (!$allPassed) { exit 1 }
