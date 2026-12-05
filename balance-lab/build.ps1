param([string]$Unity='C:\Program Files\Unity\Hub\Editor\6000.3.24f1\Editor\Unity.exe',[switch]$NormalOnly)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$qa=Join-Path $root 'outputs/CHEF-BALANCE-LAB/qa'
New-Item -ItemType Directory -Force $qa | Out-Null
function Run([string]$name,[string[]]$extra){
 $arguments=@('-batchmode','-projectPath',('"'+$root+'/game"'),'-logFile',('"'+$qa+'/'+$name+'.log"'))+$extra
 $p=Start-Process $Unity -WindowStyle Hidden -ArgumentList $arguments -PassThru
 Write-Output "START $name"; $p.WaitForExit(); if($p.ExitCode -ne 0){throw "$name exit $($p.ExitCode)"}; Write-Output "DONE $name"
}
try {
 if(!$NormalOnly){
  Run 'enable-lab' @('-quit','-executeMethod','RHK.BalanceLab.BuildTools.LabBuildMode.Enable')
  Run 'prepare-scene' @('-quit','-executeMethod','RHK.BalanceLab.Editor.LabWebBuild.PrepareScene')
  Run 'lab-editmode' @('-runTests','-testPlatform','EditMode','-testFilter','RHK.Tests.BalanceLab','-testResults',('"'+$qa+'/lab-editmode.xml"'))
  Run 'lab-playmode' @('-runTests','-testPlatform','PlayMode','-testFilter','RHK.Tests.BalanceLab','-testResults',('"'+$qa+'/lab-playmode.xml"'))
  Run 'test-web-build' @('-quit','-buildTarget','WebGL','-executeMethod','RHK.BalanceLab.Editor.LabWebBuild.Build')
 }
} finally {Run 'disable-lab' @('-quit','-executeMethod','RHK.BalanceLab.BuildTools.LabBuildMode.Disable')}
if($NormalOnly){
 Run 'production-editmode' @('-runTests','-testPlatform','EditMode','-testFilter','RHK.Tests','-testResults',('"'+$qa+'/production-editmode.xml"'))
 Run 'production-playmode' @('-runTests','-testPlatform','PlayMode','-testFilter','RHK.Tests','-testResults',('"'+$qa+'/production-playmode.xml"'))
 Run 'normal-web-build' @('-quit','-buildTarget','WebGL','-executeMethod','RHK.G4.Editor.G4WebBuild.BuildUiFidelity')
 Copy-Item -LiteralPath (Join-Path $root 'outputs/UI-FIDELITY-QA/web-build-report.json') -Destination (Join-Path $qa 'normal-build.json')
}
