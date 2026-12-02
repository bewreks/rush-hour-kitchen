using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RHK.G3.Editor
{
    public static class G3WebBuild
    {
        [Serializable] private sealed class Result
        {
            public string editor, result, path, scene;
            public long bytes;
            public double seconds;
            public int errors, warnings;
        }
        public static void Build()
        {
            const string scene = "Assets/RushHourKitchen/Scenes/G3Kitchen.unity";
            if (!File.Exists(scene)) throw new InvalidOperationException("Configure the G3 scene before building.");
            string destination = Path.GetFullPath("../work/g3-web");
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.template = "PROJECT:G3";
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = false;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scene }, locationPathName = destination,
                target = BuildTarget.WebGL, options = BuildOptions.Development
            });
            var summary = report.summary;
            var result = new Result { editor = UnityEngine.Application.unityVersion, result = summary.result.ToString(), path = destination,
                scene = scene, bytes = (long)summary.totalSize, seconds = summary.totalTime.TotalSeconds,
                errors = (int)summary.totalErrors, warnings = (int)summary.totalWarnings };
            string output = Path.GetFullPath("../outputs/G3-QA/web-build-report.json");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(output, JsonUtility.ToJson(result, true));
            if (summary.result != BuildResult.Succeeded) throw new InvalidOperationException("G3 Web build failed: " + summary.result);
            File.WriteAllText(Path.Combine(destination, ".nojekyll"), "");
            Debug.Log("G3_WEB_BUILD_PASS " + destination);
        }
    }
}
