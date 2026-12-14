using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RHK.G4.Editor
{
    public static class G4WebBuild
    {
        [Serializable] private sealed class Result
        {
            public string editor, result, path, scene;
            public long bytes;
            public double seconds;
            public int errors, warnings, lateWindowTicks;
            public bool isolatedStorageFailureHarness, developmentBuild;
        }
        public static void Build()
            =>BuildTo("../work/g4-web","../outputs/G4-QA/web-build-report.json",false,true);
        public static void BuildUiFidelity()
            =>BuildTo("../work/ui-fidelity-web","../outputs/UI-FIDELITY-QA/web-build-report.json",false,true);
        public static void BuildStorageFaultHarness()
            =>BuildTo("../work/g4-storage-fault-web","../outputs/G4-QA/storage-fault-web-build.json",true);
        public static void BuildManualBaseline()=>BuildTo("../work/manual-baseline-web","../experiments/manual-orders/results/build-baseline.json",false);
        public static void BuildManualLinear()=>BuildTo("../work/manual-linear-web","../experiments/manual-orders/results/build-linear.json",false,true);
        public static void BuildDisplayRelease()=>BuildTo("../work/display-release-web","../outputs/FULLSCREEN-RETINA-QA/web-build-report.json",false,true);
        public static void BuildCampaignExtension()=>BuildTo("../work/campaign-extension-web","../outputs/CAMPAIGN-EXTENSION-QA/web-build-report.json",false,true);
        public static void BuildResultsViewportRelease()=>BuildTo("../work/results-viewport-web","../outputs/RESULTS-VIEWPORT-QA/web-build-report.json",false,true);
        public static void BuildCompactService()=>BuildTo("../work/player-review-20261214/compact-service","../outputs/COMPACT-SERVICE-QUEUES-QA/web-build-report.json",false,true);
        public static void BuildReplayShifts()=>BuildTo("../work/player-review-20261214/replay-shifts","../outputs/REPLAY-SHIFTS-QA/web-build-report.json",false,true);
        private static void BuildTo(string destinationPath,string reportPath,bool storageFaultHarness,bool linear=false)
        {
            const string scene = "Assets/RushHourKitchen/Scenes/G4Kitchen.unity";
            if (!File.Exists(scene)) throw new InvalidOperationException("Configure the G4 scene before building.");
            string destination = Path.GetFullPath(destinationPath);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.template = "PROJECT:G4";
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = false;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scene }, locationPathName = destination,
                target = BuildTarget.WebGL, options = storageFaultHarness ? BuildOptions.Development : BuildOptions.None,
                extraScriptingDefines = storageFaultHarness ? new[] {"RHK_QA_STORAGE_FAILURE"} : linear?new[]{"RHK_LINEAR_PAYMENT"}:Array.Empty<string>()
            });
            var summary = report.summary;
            var result = new Result { editor = UnityEngine.Application.unityVersion, result = summary.result.ToString(), path = destination,
                scene = scene, bytes = (long)summary.totalSize, seconds = summary.totalTime.TotalSeconds,
                errors = (int)summary.totalErrors, warnings = (int)summary.totalWarnings, lateWindowTicks=linear?400:0,
                isolatedStorageFailureHarness = storageFaultHarness, developmentBuild = storageFaultHarness };
            string output = Path.GetFullPath(reportPath);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(output, JsonUtility.ToJson(result, true));
            if (summary.result != BuildResult.Succeeded) throw new InvalidOperationException("G4 Web build failed: " + summary.result);
            File.WriteAllText(Path.Combine(destination, ".nojekyll"), "");
            Debug.Log("G4_WEB_BUILD_PASS " + destination);
        }
    }
}
