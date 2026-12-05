using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEngine;

namespace RHK.BalanceLab.BuildTools
{
    public sealed class LabIsolationGuard:IPreprocessBuildWithReport,IPostprocessBuildWithReport
    {
        public int callbackOrder=>900;
        private static bool Enabled=>PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.WebGL).Split(';').Contains(LabBuildMode.Symbol);
        public void OnPreprocessBuild(BuildReport report)
        {
            if(report.summary.platform!=BuildTarget.WebGL)return;
            bool testPath=report.summary.outputPath.Replace('\\','/').Contains("/chef-balance-lab-web");
            if(Enabled!=testPath)throw new BuildFailedException("RHK_BALANCE_LAB define/output mismatch: refusing to publish an experimental normal game or incomplete test player.");
        }
        public void OnPostprocessBuild(BuildReport report)
        {
            if(report.summary.platform!=BuildTarget.WebGL||Enabled)return;
            var assemblies=CompilationPipeline.GetAssemblies(AssembliesType.Player);
            var leakedAssemblies=assemblies.Where(a=>a.name.StartsWith("RHK.BalanceLab",StringComparison.Ordinal)).Select(a=>a.name).ToArray();
            var leakedReferences=assemblies.Where(a=>a.name.StartsWith("RHK.",StringComparison.Ordinal)).SelectMany(a=>a.assemblyReferences.Where(r=>r.name.StartsWith("RHK.BalanceLab",StringComparison.Ordinal)).Select(r=>a.name+" -> "+r.name)).ToArray();
            var leakedAssets=report.packedAssets.SelectMany(a=>a.contents).Select(a=>a.sourceAssetPath).Where(p=>p.Contains("ChefBalanceLab")).Distinct().ToArray();
            var parserReferences=assemblies.Where(a=>a.name.StartsWith("RHK.",StringComparison.Ordinal)).SelectMany(a=>a.compiledAssemblyReferences.Where(path=>Path.GetFileName(path)=="Newtonsoft.Json.dll").Select(path=>a.name+" -> "+path)).ToArray();
            var result=new Evidence{normalBuild=true,labDefine=false,labAssemblies=leakedAssemblies,labReferences=leakedReferences,labAssets=leakedAssets,parserReferences=parserReferences};
            var output=Path.GetFullPath("../outputs/CHEF-BALANCE-LAB/qa/normal-isolation.json");Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllText(output,JsonUtility.ToJson(result,true));
            if(leakedAssemblies.Length+leakedReferences.Length+leakedAssets.Length+parserReferences.Length!=0)throw new BuildFailedException("Experimental chef balance code/content leaked into normal player.");
        }
        [Serializable] private sealed class Evidence {public bool normalBuild,labDefine;public string[] labAssemblies,labReferences,labAssets,parserReferences;}
    }
}
