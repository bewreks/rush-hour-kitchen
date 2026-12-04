param([string]$UnityEditor='C:\Program Files\Unity\Hub\Editor\6000.3.24f1\Editor\Unity.exe',[switch]$BuildWeb)
$ErrorActionPreference='Stop'
$repo=([IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))).Replace('\','/')
function Invoke-Check([string]$name,[string[]]$extra){
 $p=Start-Process -FilePath $UnityEditor -WindowStyle Hidden -ArgumentList (@('-batchmode','-projectPath',"$repo/game",'-logFile',"$repo/outputs/PLANNING-V2-QA/$name.log")+$extra) -PassThru
 $p.WaitForExit(); if($p.ExitCode -ne 0){throw "$name failed: $($p.ExitCode)"}
}
Invoke-Check 'room-configure' @('-quit','-executeMethod','RHK.RoomsV2.Editor.RoomAssetsSetup.Configure')
foreach($platform in @('EditMode','PlayMode')){Invoke-Check $platform.ToLowerInvariant() @('-runTests','-testPlatform',$platform,'-testFilter','RHK.Tests','-testResults',"$repo/outputs/PLANNING-V2-QA/$($platform.ToLowerInvariant()).xml")}
Invoke-Check 'headless-campaign' @('-quit','-executeMethod','RHK.RoomsV2.Editor.PlanningV2CampaignProbe.Run')
if($BuildWeb){Invoke-Check 'web-build' @('-quit','-buildTarget','WebGL','-executeMethod','RHK.G4.Editor.G4WebBuild.BuildUiFidelity')}
