using System;
using System.IO;
using System.Linq;
using RHK.Bootstrap;
using RHK.Presentation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace RHK.Editor
{
    public static class G3ProjectSetup
    {
        public const string ScenePath="Assets/RushHourKitchen/Scenes/G3Kitchen.unity";
        private const string Root="Assets/Art/G1Import/";
        [MenuItem("Rush Hour Kitchen/G3/Apply playable scene lighting")]
        public static void ApplyLighting()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            SetAmbientLighting();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("G3_LIGHTING_APPLIED Flat ambient fill");
        }
        private static void SetAmbientLighting()
        {
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.62f,.60f,.53f);
        }
        [MenuItem("Rush Hour Kitchen/G3/Create playable scene")]
        public static void Configure()
        {
            G1ProjectSetup.ConfigureInputSettings();
            const string data="Assets/RushHourKitchen/Presentation/Resources";
            Directory.CreateDirectory(data);Directory.CreateDirectory("Assets/RushHourKitchen/Scenes");
            AssetDatabase.Refresh();
            var assets=AssetDatabase.LoadAssetAtPath<PlayableSceneAssets>(data+"/PlayableSceneAssets.asset");
            if(assets==null){assets=ScriptableObject.CreateInstance<PlayableSceneAssets>();AssetDatabase.CreateAsset(assets,data+"/PlayableSceneAssets.asset");}
            GameObject Model(string id)=>AssetDatabase.LoadAssetAtPath<GameObject>(Root+id+".fbx")??throw new InvalidOperationException("Missing existing FBX "+id);
            assets.room=Model("room");assets.fridge=Model("fridge");assets.prep=Model("prep-counter");assets.stove=Model("single-stove");assets.assembly=Model("assembly-counter");assets.hatch=Model("serving-hatch");assets.chefPrep=Model("chef-prep");assets.chefCook=Model("chef-cook");
            assets.prepAnimator=Controller("chef-prep",data);assets.cookAnimator=Controller("chef-cook",data);EditorUtility.SetDirty(assets);
            const string panelPath="Assets/RushHourKitchen/UI/Resources/GamePanelSettings.asset";
            var settings=AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
            if(settings==null){settings=ScriptableObject.CreateInstance<PanelSettings>();AssetDatabase.CreateAsset(settings,panelPath);}
            settings.scaleMode=PanelScaleMode.ScaleWithScreenSize;settings.referenceResolution=new Vector2Int(1366,768);settings.screenMatchMode=PanelScreenMatchMode.MatchWidthOrHeight;settings.match=.5f;settings.themeStyleSheet=Resources.Load<ThemeStyleSheet>("HarnessTheme");EditorUtility.SetDirty(settings);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var owner=new GameObject("Game App");owner.SetActive(false);
            var cameraObject=new GameObject("Main Camera");cameraObject.transform.SetParent(owner.transform,false);cameraObject.tag="MainCamera";
            var camera=cameraObject.AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=3.5f;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.83f,.66f);cameraObject.AddComponent<AudioListener>();cameraObject.AddComponent<CinemachineBrain>();
            var rigObject=new GameObject("Game Cinemachine");rigObject.transform.SetParent(owner.transform,false);var rig=rigObject.AddComponent<CinemachineCamera>();rig.transform.position=new Vector3(-7,9,10);rig.transform.rotation=Quaternion.LookRotation(new Vector3(0,.65f,0)-rig.transform.position,Vector3.up);var lens=rig.Lens;lens.ModeOverride=LensSettings.OverrideModes.Orthographic;lens.OrthographicSize=3.5f;lens.NearClipPlane=.1f;lens.FarClipPlane=100;rig.Lens=lens;camera.transform.SetPositionAndRotation(rig.transform.position,rig.transform.rotation);
            var lightObject=new GameObject("Warm key light");lightObject.transform.SetParent(owner.transform,false);var light=lightObject.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.15f;light.color=new Color(1,.93f,.81f);light.transform.rotation=Quaternion.Euler(50,-30,0);SetAmbientLighting();
            var app=owner.AddComponent<GameAppLifetimeScope>();app.Assets=assets;app.SceneCamera=camera;app.Rig=rig;owner.SetActive(true);
            EditorSceneManager.SaveScene(scene,ScenePath);EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();Debug.Log("G3_SETUP_COMPLETE "+ScenePath);
        }
        private static AnimatorController Controller(string model,string folder)
        {
            string path=folder+"/"+model+".controller";var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path)??AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine=controller.layers[0].stateMachine;
            foreach(var source in AssetDatabase.LoadAllAssetsAtPath(Root+model+".fbx").OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")))
            {
                string clipPath=folder+"/"+model+"-"+source.name+".anim";var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if(clip==null){clip=UnityEngine.Object.Instantiate(source);clip.name=source.name;var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=true;AnimationUtility.SetAnimationClipSettings(clip,settings);AssetDatabase.CreateAsset(clip,clipPath);}
                var state=machine.states.Select(s=>s.state).FirstOrDefault(s=>s.name==source.name)??machine.AddState(source.name);state.motion=clip;if(source.name=="idle")machine.defaultState=state;
            }
            EditorUtility.SetDirty(controller);return controller;
        }
    }
}
