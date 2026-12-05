param([switch]$Quick)
$ErrorActionPreference='Stop'
Set-Location (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$python='work/chef-balance-lab/python/Scripts/python.exe'
if(!(Test-Path $python)){$python='python'}
function Check([scriptblock]$action){& $action;if($LASTEXITCODE -ne 0){throw "Failed: $action"}}
try{
 $env:RHK_DISPATCH_RUN_CAMPAIGNS='0'
 Check {dotnet run -c Release --project balance-lab/Runner/RHK.BalanceLab.Runner.csproj -- dispatch-audit}
 foreach($mode in @('eta','feasible','specialist','chain','chain-only')){
  $env:RHK_DISPATCH_PROBE=$mode
  $env:RHK_DISPATCH_RUN_CAMPAIGNS=if(!$Quick -and $mode -in @('eta','chain','chain-only')){'1'}else{'0'}
  Check {& $python balance-lab/dispatch_experiment.py --mode $mode}
  Check {dotnet run -c Release -p:DispatchExperiment=true --project balance-lab/Runner/RHK.BalanceLab.Runner.csproj -- dispatch-audit}
 }
 if(!$Quick){Check {& $python balance-lab/analyze_dispatch.py}}
}finally{Remove-Item Env:RHK_DISPATCH_PROBE -ErrorAction SilentlyContinue;Remove-Item Env:RHK_DISPATCH_RUN_CAMPAIGNS -ErrorAction SilentlyContinue}
