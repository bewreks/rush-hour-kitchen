using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
namespace RHK.BalanceLab.BuildTools
{
    public static class LabBuildMode
    {
        public const string Symbol="RHK_BALANCE_LAB";
        public static void Enable()=>Set(true);
        public static void Disable()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/RushHourKitchen/Scenes/G4Kitchen.unity",UnityEditor.SceneManagement.OpenSceneMode.Single);
            Set(false);
        }
        private static void Set(bool enabled)
        {
            var target=NamedBuildTarget.WebGL;
            var flags=PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(x=>!string.IsNullOrWhiteSpace(x)&&x!=Symbol).ToList();
            if(enabled)flags.Add(Symbol);
            PlayerSettings.SetScriptingDefineSymbols(target,string.Join(";",flags));
            AssetDatabase.SaveAssets();UnityEngine.Debug.Log("RHK_BALANCE_LAB_MODE "+enabled);
        }
    }
}
