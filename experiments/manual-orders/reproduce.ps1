$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Push-Location $root
try {
 python experiments/manual-orders/export-controls.py
 if($LASTEXITCODE -ne 0){throw 'Control export failed'}
 dotnet run -c Release --project experiments/manual-orders/Study.csproj -- experiments/manual-orders/results --study --side --campaign --verify
 if($LASTEXITCODE -ne 0){throw 'Baseline research failed'}
 dotnet run -c Release --project experiments/manual-orders/Study.csproj -p:DefineConstants=RHK_LINEAR_PAYMENT -p:BaseOutputPath=bin/linear/ -p:BaseIntermediateOutputPath=obj/linear/ -- experiments/manual-orders/results --campaign
 if($LASTEXITCODE -ne 0){throw 'Linear campaign failed'}
 python experiments/manual-orders/analyze.py
 if($LASTEXITCODE -ne 0){throw 'Analysis failed'}
} finally { Pop-Location }
