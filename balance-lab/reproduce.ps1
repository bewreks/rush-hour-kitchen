param([int]$Workers=8,[switch]$AnalyzeOnly)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $root
function Checked([scriptblock]$command){& $command;if($LASTEXITCODE -ne 0){throw "Command failed: $command"}}
if(!$AnalyzeOnly){
 # Preserve an existing run. Never overwrite evidence silently.
 $out=Join-Path $root 'outputs/CHEF-BALANCE-LAB'
 if(Test-Path (Join-Path $out 'independent-results.jsonl')){throw 'Existing run found. Preserve outputs/CHEF-BALANCE-LAB outside this path before an explicit new run, or use -AnalyzeOnly.'}
 $cfg=Get-Content 'game/Assets/ChefBalanceLab/Config/chef-balances.json' -Raw | ConvertFrom-Json
 $modules=@('Core','Localization','Application','Application.Contracts','Campaign','Campaign.Contracts','Economy','Economy.Contracts','Kitchen','Kitchen.Contracts','Orders','Orders.Contracts','Staff','Staff.Contracts')
 foreach($module in $modules){
  $dir=Join-Path $out "control-all-src/$module";New-Item -ItemType Directory -Force $dir | Out-Null
  $files=git ls-tree -r --name-only $cfg.baselineCommit -- "game/Assets/RushHourKitchen/$module/"
  foreach($file in $files){if($file.EndsWith('.cs')){ $text=git show ($cfg.baselineCommit+':'+$file);if($LASTEXITCODE -ne 0){throw "Cannot export $file"};[IO.File]::WriteAllText((Join-Path $dir ([IO.Path]::GetFileName($file))),($text -join "`n")+"`n",[Text.UTF8Encoding]::new($false))}}
 }
 Checked {dotnet run -c Release --project balance-lab/Runner/RHK.BalanceLab.Runner.csproj -- prepare}
 Checked {dotnet run -c Release --no-build --project balance-lab/Runner/RHK.BalanceLab.Runner.csproj -- sweep --workers $Workers}
 Checked {dotnet run -c Release --project balance-lab/Runner/RHK.BalanceLab.Control.csproj -- $Workers}
 Checked {dotnet run -c Release --no-build --project balance-lab/Runner/RHK.BalanceLab.Runner.csproj -- verify-control}
}
Checked {python balance-lab/analyze.py}
