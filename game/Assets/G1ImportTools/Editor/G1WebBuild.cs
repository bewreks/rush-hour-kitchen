using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RHK.G1Import.Editor
{
    /// <summary>Build the checked-in diagnostic scene without recreating/importing it.</summary>
    public static class G1WebBuild
    {
        [Serializable] sealed class Result
        {
            public string editor, result, path;
            public long bytes;
            public double seconds;
            public int errors, warnings;
        }

        public static void Build()
        {
            BuildTo("../work/g1-web-pages", "../outputs/G1-QA/web-build-report.json");
        }

        public static void BuildUiSystem()
        {
            BuildTo("../work/ui-system-web", "../outputs/UI-SYSTEM-QA/web-build-report.json");
        }

        private static void BuildTo(string destinationPath, string reportPath)
        {
            var destination = Path.GetFullPath(destinationPath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length != 1 || !File.Exists(scenes[0])) throw new InvalidOperationException("G1 diagnostic scene must exist before building.");
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            // Content names keep cached old data/wasm from mixing with a new loader.
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.template = "PROJECT:G1";
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = false;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = destination,
                target = BuildTarget.WebGL,
                options = BuildOptions.Development
            });
            var summary = report.summary;
            var result = new Result { editor = UnityEngine.Application.unityVersion, result = summary.result.ToString(), path = destination, bytes = (long)summary.totalSize, seconds = summary.totalTime.TotalSeconds, errors = (int)summary.totalErrors, warnings = (int)summary.totalWarnings };
            var path = Path.GetFullPath(reportPath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, JsonUtility.ToJson(result, true));
            if (summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Web build failed: " + summary.result);
            File.WriteAllText(Path.Combine(destination, ".nojekyll"), "");
            Debug.Log("G1_WEB_BUILD_PASS " + destination);
        }
    }
}
