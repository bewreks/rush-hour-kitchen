using System;
using System.IO;
using RHK.Bootstrap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RHK.Editor
{
    public static class G4ProjectSetup
    {
        public const string ScenePath = "Assets/RushHourKitchen/Scenes/G4Kitchen.unity";
        [MenuItem("Rush Hour Kitchen/G4/Prepare campaign scene")]
        public static void Configure()
        {
            if (!File.Exists(ScenePath) && !AssetDatabase.CopyAsset(G3ProjectSetup.ScenePath, ScenePath))
                throw new InvalidOperationException("Cannot copy the existing playable scene.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var app = UnityEngine.Object.FindFirstObjectByType<GameAppLifetimeScope>();
            if (app == null) throw new InvalidOperationException("Campaign scene has no composition root.");
            app.EnableCampaignFlow = true;
            app.AutoStart = true;
            EditorUtility.SetDirty(app);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("G4_SCENE_READY " + ScenePath);
        }
    }
}
