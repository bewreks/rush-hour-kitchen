param([switch]$Full)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$archive=Join-Path (Get-Location) 'outputs/SHIFT-DECISIONS-QA/raw-evidence.zip'
if(-not (Test-Path 'outputs/SHIFT-DECISIONS-QA/examples/priority-1.json')) {Expand-Archive -LiteralPath $archive -DestinationPath 'outputs/SHIFT-DECISIONS-QA'}
dotnet run --project shift-decisions/Runner/RHK.ShiftDecisions.csproj -c Release -- verify
if($LASTEXITCODE -ne 0){throw 'Counterfactual failed'}
if($Full){
 python shift-decisions/export_baseline.py
 if($LASTEXITCODE -ne 0){throw 'Baseline export failed'}
 dotnet run --project shift-decisions/Runner/RHK.ShiftDecisions.csproj -c Release -p:Baseline=true -- run reproduced-baseline
 if($LASTEXITCODE -ne 0){throw 'Baseline failed'}
 dotnet run --no-build --project shift-decisions/Runner/RHK.ShiftDecisions.csproj -c Release -p:Baseline=true -- campaigns reproduced-baseline
 if($LASTEXITCODE -ne 0){throw 'Baseline campaign failed'}
 dotnet run --project shift-decisions/Runner/RHK.ShiftDecisions.csproj -c Release -- run reproduced-final
 if($LASTEXITCODE -ne 0){throw 'Final failed'}
 dotnet run --no-build --project shift-decisions/Runner/RHK.ShiftDecisions.csproj -c Release -- campaigns reproduced-final
 if($LASTEXITCODE -ne 0){throw 'Final campaign failed'}
 dotnet run --no-build --project shift-decisions/Runner/RHK.ShiftDecisions.csproj -c Release -- meat
 if($LASTEXITCODE -ne 0){throw 'Meat diagnostics failed'}
}
