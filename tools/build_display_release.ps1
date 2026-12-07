$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$out=Join-Path $root 'outputs/FULLSCREEN-RETINA-QA'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$unity='C:/Program Files/Unity/Hub/Editor/6000.3.24f1/Editor/Unity.exe'
function RunUnity([string]$name,[string[]]$extra) {
 $p=Start-Process $unity -WindowStyle Hidden -ArgumentList (@('-batchmode','-projectPath',"$root/game",'-logFile',"$root/work/$name.log")+$extra) -PassThru
 $p.WaitForExit();if($p.ExitCode -ne 0){throw "$name failed"}
}
RunUnity 'display-editmode' @('-runTests','-testPlatform','EditMode','-testFilter','RHK.Tests.G2.NavigationTests;RHK.Tests.G4.ManualExperimentPersistenceTests;RHK.Tests.G4.UiStyleCompatibilityTests','-testResults',"$out/editmode.xml")
RunUnity 'display-playmode' @('-runTests','-testPlatform','PlayMode','-testFilter','ManualExperiment;G4_UI_004;FirstCrewIsReadOnlyAndSecondCrewLessonIsInline;RHK.Tests.G3.PlayableInputTests;RHK.Tests.G3.PlayableWorldTests;RHK.Tests.G4.PersistentInputTests','-testResults',"$out/playmode.xml")
foreach($name in @('editmode','playmode')){[xml]$result=Get-Content "$out/$name.xml";if([int]$result.'test-run'.failed -ne 0){throw "$name tests failed"}}
RunUnity 'display-web-build' @('-quit','-buildTarget','WebGL','-executeMethod','RHK.G4.Editor.G4WebBuild.BuildDisplayRelease')
