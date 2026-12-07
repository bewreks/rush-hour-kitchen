$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$unity='C:/Program Files/Unity/Hub/Editor/6000.3.24f1/Editor/Unity.exe'
function RunUnity([string]$name,[string[]]$extra) {
 $log=Join-Path $root "work/$name.log"
 $process=Start-Process $unity -WindowStyle Hidden -ArgumentList (@('-batchmode','-projectPath',"$root/game",'-logFile',$log)+$extra) -PassThru
 $process.WaitForExit();if($process.ExitCode -ne 0){throw "$name failed: $log"}
}
RunUnity 'manual-editmode' @('-runTests','-testPlatform','EditMode','-testFilter','RHK.Tests.G2.NavigationTests;RHK.Tests.G4.ManualExperimentPersistenceTests;RHK.Tests.G4.UiStyleCompatibilityTests','-testResults',"$root/experiments/manual-orders/results/unity-editmode.xml")
[xml]$editResult=Get-Content "$root/experiments/manual-orders/results/unity-editmode.xml"
if([int]$editResult.'test-run'.failed -ne 0){throw 'EditMode tests failed'}
RunUnity 'coach-playmode' @('-runTests','-testPlatform','PlayMode','-testFilter','ManualExperiment;G4_UI_004;FirstCrewIsReadOnlyAndSecondCrewLessonIsInline;RHK.Tests.G3.PlayableInputTests;RHK.Tests.G3.PlayableWorldTests;RHK.Tests.G4.PersistentInputTests','-testResults',"$root/experiments/manual-orders/results/coach-playmode.xml")
[xml]$playResult=Get-Content "$root/experiments/manual-orders/results/coach-playmode.xml"
if([int]$playResult.'test-run'.failed -ne 0){throw 'Manual UI tests failed'}
RunUnity 'manual-final-baseline' @('-quit','-buildTarget','WebGL','-executeMethod','RHK.G4.Editor.G4WebBuild.BuildManualBaseline')
RunUnity 'manual-final-linear' @('-quit','-buildTarget','WebGL','-executeMethod','RHK.G4.Editor.G4WebBuild.BuildManualLinear')
