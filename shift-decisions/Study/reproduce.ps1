param([switch]$Full)
$ErrorActionPreference='Stop'
Set-Location (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent)
$study='outputs/DECISION-LEVER-STUDY'
if(-not (Test-Path "$study/model-pilot.jsonl")){Expand-Archive -LiteralPath "$study/raw-results.zip" -DestinationPath $study -Force}
if(-not (Test-Path 'outputs/SHIFT-DECISIONS-QA/inputs')){New-Item -ItemType Directory -Force 'outputs/SHIFT-DECISIONS-QA/inputs' | Out-Null;Copy-Item "$study/inputs/*.json" 'outputs/SHIFT-DECISIONS-QA/inputs'}
if($Full){
 $env:RHK_STUDY_OUTPUT="$study/reproduced"
 dotnet run --project shift-decisions/Study/RHK.DecisionStudy.csproj -c Release
 if($LASTEXITCODE -ne 0){throw 'ablation failed'}
 dotnet run --no-build --project shift-decisions/Study/RHK.DecisionStudy.csproj -c Release -- bursts
 if($LASTEXITCODE -ne 0){throw 'bursts failed'}
 dotnet run --no-build --project shift-decisions/Study/RHK.DecisionStudy.csproj -c Release -- model pilot
 if($LASTEXITCODE -ne 0){throw 'pilot failed'}
 dotnet run --no-build --project shift-decisions/Study/RHK.DecisionStudy.csproj -c Release -- confirm
 if($LASTEXITCODE -ne 0){throw 'confirm failed'}
}
dotnet run --project shift-decisions/Study/RHK.DecisionStudy.csproj -c Release -- verify
if($LASTEXITCODE -ne 0){throw 'future isolation failed'}
dotnet run --no-build --project shift-decisions/Study/RHK.DecisionStudy.csproj -c Release -- dispatch
if($LASTEXITCODE -ne 0){throw 'dispatch failed'}
Remove-Item Env:RHK_STUDY_OUTPUT -ErrorAction SilentlyContinue
