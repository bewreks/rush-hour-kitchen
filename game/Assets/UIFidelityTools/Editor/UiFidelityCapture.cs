using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace RHK.UIFidelity.Editor
{
    [InitializeOnLoad]
    public static class UiFidelityCapture
    {
        private static TestRunnerApi runner;
        private const string ActiveKey="RHK.UIFidelity.Capture.Active";
        static UiFidelityCapture()
        {
            // TestRunner callbacks are not serialized over PlayMode domain reload.
            if(SessionState.GetBool(ActiveKey,false))RegisterCompletion();
        }
        private static void RegisterCompletion()
        {
            runner=ScriptableObject.CreateInstance<TestRunnerApi>();
            runner.RegisterCallbacks(new Completion());
        }
        [Serializable] private sealed class LightAuthoring
        {
            public Vector3 euler;public float intensity,shadowStrength,shadowBias,shadowNormalBias,shadowNearPlane;
            public Color color;public int shadows;
        }
        [Serializable] private sealed class Authoring
        {
            public LightAuthoring[] lights;public float[] ambientSH;
            public string scene,scope="Actual G4 scene authoring read-only; no scene save";
            public Vector3 cameraPosition,cameraEuler,lightEuler;
            public float orthographicSize,nearClip,farClip,lightIntensity,shadowStrength,shadowBias,shadowNormalBias,shadowNearPlane;
            public Color cameraBackground,lightColor,ambientLight;
            public bool orthographic,hdr,allowMsaa;
            public int ambientMode,lightShadows,antiAliasing,skinWeights,colorSpace,qualityLevel;
        }
        public static string OutputDirectory=>Path.GetFullPath(Environment.GetEnvironmentVariable("RHK_UI_FIDELITY_OUTPUT")??Path.Combine(UnityEngine.Application.dataPath,"../../outputs/UI-FIDELITY-QA/captures"));
        [MenuItem("Rush Hour Kitchen/QA/Capture controlled UI fidelity screens")]
        public static void RunBatch()
        {
            ExportAuthoring();
            SessionState.SetBool(ActiveKey,true);
            RegisterCompletion();
            runner.Execute(new ExecutionSettings(new Filter{testMode=TestMode.PlayMode,testNames=new[]{"RHK.UIFidelity.Captures.UiFidelityCaptures.CaptureControlledScreens"}}));
        }
        public static void ExportAuthoring()
        {
            Directory.CreateDirectory(OutputDirectory);
            var panel=Resources.Load<UnityEngine.UIElements.PanelSettings>("GamePanelSettings");
            if(panel==null)throw new InvalidOperationException("Missing production GamePanelSettings");
            File.WriteAllText(Path.Combine(OutputDirectory,"panel-settings-source.json"),EditorJsonUtility.ToJson(panel,true));
            var setup=EditorSceneManager.GetSceneManagerSetup();
            int previousQuality=QualitySettings.GetQualityLevel();
            string requestedQuality=Environment.GetEnvironmentVariable("RHK_UI_FIDELITY_QUALITY");
            if(!string.IsNullOrEmpty(requestedQuality))
            {
                if(!int.TryParse(requestedQuality,out int level)||level<0||level>=QualitySettings.names.Length)throw new ArgumentException("Invalid RHK_UI_FIDELITY_QUALITY: "+requestedQuality);
                QualitySettings.SetQualityLevel(level,true);
            }
            try
            {
                const string path="Assets/RushHourKitchen/Scenes/G4Kitchen.unity";
                var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Single);
                var objects=scene.GetRootGameObjects();
                var camera=objects.SelectMany(o=>o.GetComponentsInChildren<Camera>(true)).First();
                var light=objects.SelectMany(o=>o.GetComponentsInChildren<Light>(true)).First(l=>l.type==LightType.Directional);
                var data=new Authoring{scene=path,cameraPosition=camera.transform.position,cameraEuler=camera.transform.eulerAngles,orthographic=camera.orthographic,orthographicSize=camera.orthographicSize,nearClip=camera.nearClipPlane,farClip=camera.farClipPlane,cameraBackground=camera.backgroundColor,hdr=camera.allowHDR,allowMsaa=camera.allowMSAA,lightEuler=light.transform.eulerAngles,lightIntensity=light.intensity,lightColor=light.color,lightShadows=(int)light.shadows,shadowStrength=light.shadowStrength,shadowBias=light.shadowBias,shadowNormalBias=light.shadowNormalBias,shadowNearPlane=light.shadowNearPlane,ambientMode=(int)RenderSettings.ambientMode,ambientLight=RenderSettings.ambientLight,antiAliasing=QualitySettings.antiAliasing,skinWeights=(int)QualitySettings.skinWeights,colorSpace=(int)QualitySettings.activeColorSpace,qualityLevel=QualitySettings.GetQualityLevel()};
                data.lights=objects.SelectMany(o=>o.GetComponentsInChildren<Light>(true)).Where(l=>l.type==LightType.Directional&&l.enabled&&l.gameObject.activeInHierarchy).Select(l=>new LightAuthoring{euler=l.transform.eulerAngles,intensity=l.intensity,color=l.color,shadows=(int)l.shadows,shadowStrength=l.shadowStrength,shadowBias=l.shadowBias,shadowNormalBias=l.shadowNormalBias,shadowNearPlane=l.shadowNearPlane}).ToArray();
                data.ambientSH=new float[27];var probe=RenderSettings.ambientProbe;
                for(int channel=0;channel<3;channel++)for(int coefficient=0;coefficient<9;coefficient++)data.ambientSH[channel*9+coefficient]=probe[channel,coefficient];
                File.WriteAllText(Path.Combine(OutputDirectory,"scene-authoring.json"),JsonUtility.ToJson(data,true));
            }
            finally
            {
                var named=setup.Where(s=>!string.IsNullOrEmpty(s.path)).ToArray();
                if(named.Any(s=>s.isLoaded))
                {
                    if(!named.Any(s=>s.isLoaded&&s.isActive))named.First(s=>s.isLoaded).isActive=true;
                    EditorSceneManager.RestoreSceneManagerSetup(named);
                }
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                QualitySettings.SetQualityLevel(previousQuality,true);
            }
        }
        private sealed class Completion:ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun){}
            public void TestStarted(ITestAdaptor test){}
            public void TestFinished(ITestResultAdaptor result){}
            public void RunFinished(ITestResultAdaptor result)
            {
                SessionState.SetBool(ActiveKey,false);
                var passed=result.FailCount==0&&result.PassCount>0;
                File.WriteAllText(Path.Combine(OutputDirectory,"capture-run-result.json"),"{\"passed\":"+(passed?"true":"false")+",\"passCount\":"+result.PassCount+",\"failCount\":"+result.FailCount+"}");
                Debug.Log("UI_FIDELITY_CAPTURE_COMPLETE pass="+passed+" passed="+result.PassCount+" failed="+result.FailCount);
                if(UnityEngine.Application.isBatchMode)EditorApplication.Exit(passed?0:2);
            }
        }
    }
}
