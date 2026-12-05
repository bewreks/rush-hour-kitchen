using System;
using System.IO;
using System.Linq;
using RHK.BalanceLab.Unity;
using RHK.Bootstrap;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RHK.BalanceLab.Editor
{
    public static class LabWebBuild
    {
        public const string ScenePath="Assets/ChefBalanceLab/Scenes/ChefBalanceLab.unity";
        public const string ConfigurationPath="Assets/ChefBalanceLab/Config/chef-balances.json";
        public static void PrepareScene()
        {
            var source=AssetDatabase.LoadAssetAtPath<TextAsset>(ConfigurationPath);
            if(source==null)throw new InvalidOperationException("Не найден единственный JSON профилей.");
            var registry=BalanceRegistry.Parse(source.text);
            var scene=EditorSceneManager.OpenScene("Assets/RushHourKitchen/Scenes/G4Kitchen.unity",OpenSceneMode.Single);
            var configuration=new GameObject("Chef balance lab configuration — TEST ONLY").AddComponent<LabConfiguration>();configuration.Profiles=source;
            var app=UnityEngine.Object.FindFirstObjectByType<GameAppLifetimeScope>();if(app==null)throw new InvalidOperationException("Missing production composition root.");
            app.EnableCampaignFlow=true;app.AutoStart=true;
            var serialized=new SerializedObject(app);serialized.FindProperty("balanceLabConfiguration").objectReferenceValue=configuration;serialized.ApplyModifiedPropertiesWithoutUndo();
            if(!AssetDatabase.IsValidFolder("Assets/ChefBalanceLab/Scenes"))AssetDatabase.CreateFolder("Assets/ChefBalanceLab","Scenes");
            if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new InvalidOperationException("Test scene could not be saved.");
            AssetDatabase.SaveAssets();
            Debug.Log("RHK_BALANCE_LAB_SCENE "+ScenePath+" config="+registry.Hash);
        }
        public static void Build()
        {
            PrepareScene();var registry=BalanceRegistry.Parse(File.ReadAllText(ConfigurationPath));
            PlayerSettings.WebGL.compressionFormat=WebGLCompressionFormat.Disabled;PlayerSettings.WebGL.decompressionFallback=false;
            PlayerSettings.WebGL.nameFilesAsHashes=true;PlayerSettings.WebGL.template="PROJECT:G4";PlayerSettings.runInBackground=false;
            var path=Path.GetFullPath("../work/chef-balance-lab-web");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName=path,target=BuildTarget.WebGL,options=BuildOptions.None,extraScriptingDefines=new[]{"RHK_BALANCE_LAB"}});
            var result=new Result{result=report.summary.result.ToString(),bytes=(long)report.summary.totalSize,seconds=report.summary.totalTime.TotalSeconds,errors=(int)report.summary.totalErrors,warnings=(int)report.summary.totalWarnings,configHash=registry.Hash,baselineCommit=registry.BaselineCommit,define="RHK_BALANCE_LAB",developmentBuild=false,scene=ScenePath,
                playerAssemblies=CompilationPipeline.GetAssemblies(AssembliesType.Player).Where(a=>a.name.Contains("BalanceLab")).Select(a=>a.name).OrderBy(x=>x).ToArray(),
                includedLabAssets=report.packedAssets.SelectMany(p=>p.contents).Select(c=>c.sourceAssetPath).Where(p=>p.Contains("ChefBalanceLab")).Distinct().OrderBy(x=>x).ToArray()};
            var output=Path.GetFullPath("../outputs/CHEF-BALANCE-LAB/qa/test-build.json");Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllText(output,JsonUtility.ToJson(result,true));
            if(report.summary.result!=BuildResult.Succeeded||result.playerAssemblies.Length<2||!result.includedLabAssets.Contains(ConfigurationPath))throw new InvalidOperationException("Test build failed or lost its explicit lab configuration/modules.");
            File.WriteAllText(Path.Combine(path,".nojekyll"),"");Debug.Log("RHK_BALANCE_LAB_WEB_PASS "+path);
        }
        [Serializable] private sealed class Result
        {public string result,configHash,baselineCommit,define,scene;public long bytes;public double seconds;public int errors,warnings;public bool developmentBuild;public string[] playerAssemblies,includedLabAssets;}
    }
}
