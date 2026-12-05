$ErrorActionPreference='Stop'
$u='C:\Program Files\Unity\Hub\Editor\6000.3.24f1\Editor\Unity.exe'
function Run([string]$name,[string[]]$extra){$p=Start-Process $u -WindowStyle Hidden -ArgumentList (@('-batchmode','-projectPath','E:/Work/rush-hour-kitchen/game','-logFile',"E:/Work/rush-hour-kitchen/outputs/BALANCE-SELECTION-QA/$name.log")+$extra) -PassThru; "START $name"; $p.WaitForExit(); if($p.ExitCode -ne 0){throw "$name exit $($p.ExitCode)"}; "DONE $name"}
Run 'localization' @('-quit','-executeMethod','RHK.Localization.Editor.LocalizationCatalogAuthoring.Regenerate')
Run 'editmode' @('-runTests','-testPlatform','EditMode','-testFilter','RHK.Tests','-testResults','E:/Work/rush-hour-kitchen/outputs/BALANCE-SELECTION-QA/editmode.xml')
Run 'playmode' @('-runTests','-testPlatform','PlayMode','-testFilter','RHK.Tests','-testResults','E:/Work/rush-hour-kitchen/outputs/BALANCE-SELECTION-QA/playmode.xml')
Run 'web-build' @('-quit','-buildTarget','WebGL','-executeMethod','RHK.G4.Editor.G4WebBuild.BuildUiFidelity')
