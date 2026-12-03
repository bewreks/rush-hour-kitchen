using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using RHK.Application;
using RHK.Core;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RHK.VisualDiagnostics.Editor
{
    /// <summary>Editor-only, reproducible photographs. Does not resave source models or generate assets.</summary>
    public static class G4VisualAudit
    {
        const string ScenePath="Assets/RushHourKitchen/Scenes/G4Kitchen.unity";
        const string ArtRoot="Assets/Art/G1Import/";
        static readonly string[] ModelIds={"room","fridge","prep-counter","single-stove","assembly-counter","serving-hatch","chef-prep","chef-cook"};
        [Serializable] sealed class Report
        {
            public string stage,unity,scene,colorSpace,graphicsDevice,captureConditions;
            public int qualityIndex,msaa,skinWeights,photoWidth=1920,photoHeight=1080;
            public float shadowDistance;public int shadowCascades;
            public bool sourceCameraMsaa,sourceCameraHdr;
            public string sourceCameraRenderingPath;
            public Color ambient,keyColor;public float keyIntensity;public string keyShadows;
            public List<LightReport> lights=new List<LightReport>();
            public float[] ambientProbeRgbL0;
            public List<ModelReport> models=new List<ModelReport>();
            public List<MaterialReport> materials=new List<MaterialReport>();
            public string[] photographs;
        }
        [Serializable] sealed class LightReport
        {
            public string name,shadows;public Color color;public Vector3 direction;
            public float intensity,strength,bias,normalBias,nearPlane;
        }
        [Serializable] sealed class ModelReport
        {
            public string id,path,sha256,normalImport,tangentImport;
            public int vertices,triangles,meshes,renderers,bones;
            public bool normalsPresent=true,tangentsPresent=true,uvPresent=true;
            public Vector3 dimensions;
        }
        [Serializable] sealed class MaterialReport
        {
            public string path,shader,albedo,normal;public Color color;
            public float smoothness,metallic;public bool normalKeyword;
            public int albedoWidth,albedoHeight,normalWidth,normalHeight;
            public bool albedoSrgb,normalSrgb;public string normalTextureType;
        }
        [MenuItem("Rush Hour Kitchen/Visual audit/Capture before")]
        public static void CaptureBefore()=>Capture("before");
        [MenuItem("Rush Hour Kitchen/Visual audit/Capture after")]
        public static void CaptureAfter()=>Capture("after");
        [MenuItem("Rush Hour Kitchen/Visual audit/Capture bounded lighting variants")]
        public static void CaptureLightingVariants()
        {
            Capture("variant-a",.28f,.12f,.05f,.74f);
            Capture("variant-b",.24f,.10f,.04f,.68f);
            Capture("variant-c",.32f,.14f,.06f,.64f);
        }


        [MenuItem("Rush Hour Kitchen/Visual audit/Capture final lighting choices")]
        public static void CaptureFinalLightingVariants()
        {
            Capture("variant-d",.48f,.22f,.08f,.74f);
            Capture("variant-e",.40f,.18f,.07f,.80f);
        }

        [MenuItem("Rush Hour Kitchen/Visual audit/Apply bounded Web candidate")]
        public static void ApplyCandidate()
        {
            RequireSavedScenes();
            RHK.G1Import.Editor.G1ArtImportProbe.ApplySourceMaterialColors();
            var quality=QualitySettings.GetQualitySettings();var serialized=new SerializedObject(quality);
            var levels=serialized.FindProperty("m_QualitySettings");
            if(levels==null||levels.arraySize<=3)throw new InvalidOperationException("Expected existing WebGL quality index 3.");
            var web=levels.GetArrayElementAtIndex(3);
            web.FindPropertyRelative("antiAliasing").intValue=2;
            web.FindPropertyRelative("skinWeights").intValue=(int)SkinWeights.FourBones;
            web.FindPropertyRelative("shadowDistance").floatValue=20;
            web.FindPropertyRelative("shadowCascades").intValue=1;
            serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(quality);
            var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var key=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Single(l=>l.name=="Warm key light");
            // Match the source Blender light sides after the calibrated X/Y to -X/-Z mapping.
            SetLight(key,new Vector3(4,6,3),.40f,new Color(1,.93f,.81f),LightShadows.Soft);
            key.shadowStrength=.55f;key.shadowBias=.02f;key.shadowNormalBias=.04f;key.shadowNearPlane=.1f;
            Light Fill(string name)
            {
                var existing=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).SingleOrDefault(l=>l.name==name);
                return existing!=null?existing:new GameObject(name).AddComponent<Light>();
            }
            SetLight(Fill("Kitchen soft fill"),new Vector3(-4,5,1),.18f,new Color(1,.97f,.9f),LightShadows.None);
            SetLight(Fill("Kitchen ceiling warmth"),new Vector3(0,6,-2),.07f,new Color(1,.85f,.7f),LightShadows.None);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.80f,.78f,.71f);
            if(UnityEngine.Object.FindFirstObjectByType<KitchenLightingEnvironment>()==null)new GameObject("Kitchen lighting environment").AddComponent<KitchenLightingEnvironment>();
            KitchenLightingEnvironment.ApplyFlatAmbientProbe();
            foreach(var camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {camera.allowMSAA=true;camera.allowHDR=false;EditorUtility.SetDirty(camera);}
            EditorUtility.SetDirty(key);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("G4_VISUAL_CANDIDATE_APPLIED WebHigh MSAA2/FourBones, one bounded soft key shadow; Gamma/meshes unchanged; source-linear solid material colors translated once from manifest");
        }
        static void SetLight(Light light,Vector3 from,float intensity,Color color,LightShadows shadows)
        {
            light.type=LightType.Directional;light.transform.SetPositionAndRotation(from,Quaternion.LookRotation(new Vector3(0,.8f,0)-from));
            light.intensity=intensity;light.color=color;light.shadows=shadows;EditorUtility.SetDirty(light);
        }
        static void RequireSavedScenes()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Visual audit runs in Edit Mode only.");
            for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Save open scenes before visual audit.");
        }
        static void Capture(string stage,float keyOverride=-1,float fillOverride=-1,float rimOverride=-1,float ambientOverride=-1)
        {
            RequireSavedScenes();var previousScenes=EditorSceneManager.GetSceneManagerSetup();int previousQuality=QualitySettings.GetQualityLevel();
            var temporaryMaterials=new List<Material>();
            string directory=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../outputs/G4-QA/render-audit",stage));Directory.CreateDirectory(directory);
            try
            {
                EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
                var sourceCamera=UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Single();
                var sourceLights=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l=>l.type==LightType.Directional).ToArray();
                var sourceKey=sourceLights.Single(l=>l.name=="Warm key light");
                var report=new Report {stage=stage,unity=UnityEngine.Application.unityVersion,scene=ScenePath,colorSpace=PlayerSettings.colorSpace.ToString(),graphicsDevice=SystemInfo.graphicsDeviceType.ToString(),
                    sourceCameraMsaa=sourceCamera.allowMSAA,sourceCameraHdr=sourceCamera.allowHDR,sourceCameraRenderingPath=sourceCamera.renderingPath.ToString(),
                    ambient=RenderSettings.ambientLight,keyColor=sourceKey.color,keyIntensity=sourceKey.intensity,keyShadows=sourceKey.shadows.ToString(),
                    captureConditions="Editor controlled 1920x1080 LDR/ARGB32, WebGL-default quality 3, fixed orthographic camera, no UI. Main shows authored material/normal maps; clay removes textures/normal maps only in temporary scene. Rest-pose meshes and sampled idle clips are diagnostic, not gameplay timing. This is not a browser performance test."};
                var ambientMode=RenderSettings.ambientMode;var ambient=ambientOverride>=0?new Color(ambientOverride,ambientOverride-.02f,ambientOverride-.09f):RenderSettings.ambientLight;
                report.ambient=ambient;
                foreach(var light in sourceLights)report.lights.Add(new LightReport {name=light.name,shadows=light.shadows.ToString(),color=light.color,direction=light.transform.forward,intensity=light.intensity,strength=light.shadowStrength,bias=light.shadowBias,normalBias=light.shadowNormalBias,nearPlane=light.shadowNearPlane});
                if(keyOverride>=0)
                {
                    foreach(var light in report.lights)
                        light.intensity=light.name=="Warm key light"?keyOverride:light.name=="Kitchen soft fill"?fillOverride:rimOverride;
                    report.keyIntensity=keyOverride;
                }
                bool explicitProbe=UnityEngine.Object.FindFirstObjectByType<KitchenLightingEnvironment>()!=null;
                var sourceProbe=RenderSettings.ambientProbe;report.ambientProbeRgbL0=new[]{sourceProbe[0,0],sourceProbe[1,0],sourceProbe[2,0]};
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                QualitySettings.SetQualityLevel(3,false);
                report.qualityIndex=QualitySettings.GetQualityLevel();report.msaa=QualitySettings.antiAliasing;report.skinWeights=(int)QualitySettings.skinWeights;
                report.shadowDistance=QualitySettings.shadowDistance;report.shadowCascades=QualitySettings.shadowCascades;
                RenderSettings.ambientMode=ambientMode;RenderSettings.ambientLight=ambient;
                if(explicitProbe)KitchenLightingEnvironment.ApplyFlatAmbientProbe();else RenderSettings.ambientProbe=sourceProbe;
                var effectiveProbe=RenderSettings.ambientProbe;report.ambientProbeRgbL0=new[]{effectiveProbe[0,0],effectiveProbe[1,0],effectiveProbe[2,0]};
                foreach(var source in report.lights)
                {
                    var light=new GameObject(source.name).AddComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.LookRotation(source.direction);light.color=source.color;light.intensity=source.intensity;
                    light.shadows=(LightShadows)Enum.Parse(typeof(LightShadows),source.shadows);light.shadowStrength=source.strength;light.shadowBias=source.bias;light.shadowNormalBias=source.normalBias;light.shadowNearPlane=source.nearPlane;
                }
                var owner=new GameObject("Temporary authored kitchen");
                GameObject Model(string id,Transform parent)
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(ArtRoot+id+".fbx")??throw new InvalidOperationException("Missing "+id);
                    return UnityEngine.Object.Instantiate(prefab,parent,false);
                }
                Model("room",owner.transform);
                var layout=BaselineKitchen.CreateLayout();
                foreach(var station in layout.Stations)
                {
                    string id=station.Kind==StationKind.Fridge?"fridge":station.Kind==StationKind.Prep?"prep-counter":station.Kind==StationKind.Stove?"single-stove":station.Kind==StationKind.Assembly?"assembly-counter":"serving-hatch";
                    var wrapper=new GameObject("Station "+station.Id);wrapper.transform.SetParent(owner.transform,false);Model(id,wrapper.transform);
                    wrapper.transform.SetPositionAndRotation(KitchenCoordinateMapper.StationPosition(station),KitchenCoordinateMapper.StationRotation(station.Rotation));
                }
                for(int i=0;i<2;i++)
                {
                    string id=i==0?"chef-prep":"chef-cook";var wrapper=new GameObject(id);wrapper.transform.SetParent(owner.transform,false);var chef=Model(id,wrapper.transform);
                    wrapper.transform.position=KitchenCoordinateMapper.CellCenter(new Cell(2+i,0));
                    var idle=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/RushHourKitchen/Presentation/Resources/"+id+"-idle.anim");if(idle!=null)idle.SampleAnimation(chef,.5f);
                }
                foreach(var id in ModelIds)report.models.Add(DescribeModel(id));
                foreach(var material in owner.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Distinct())report.materials.Add(DescribeMaterial(material));
                var camera=new GameObject("Audit camera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=3.5f;camera.nearClipPlane=.1f;camera.farClipPlane=100;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.83f,.66f);camera.allowHDR=false;camera.allowMSAA=true;
                var photos=new List<string>();var target=new Vector3(0,.65f,0);var offset=new Vector3(-7,9,10)-target;
                for(int angle=0;angle<4;angle++)
                {
                    camera.transform.position=target+Quaternion.Euler(0,angle*90,0)*offset;camera.transform.LookAt(target);
                    string name="material-"+(angle*90)+".png";Photo(camera,Path.Combine(directory,name));photos.Add(name);
                }
                camera.transform.position=target+offset;camera.transform.LookAt(target);
                var overlays=new GameObject("Diagnostic candidate-alpha placement overlay");
                var overlayShader=stage=="before"?Shader.Find("Sprites/Default"):Resources.Load<Shader>("KitchenOverlay");
                var green=new Material(overlayShader){color=new Color(.12f,.62f,.32f,stage=="before"?.42f:.28f)};var red=new Material(overlayShader){color=new Color(.9f,.19f,.15f,stage=="before"?.38f:.25f)};temporaryMaterials.Add(green);temporaryMaterials.Add(red);
                for(int y=0;y<8;y++)for(int x=0;x<10;x++)
                {
                    var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);quad.transform.SetParent(overlays.transform,false);quad.transform.position=KitchenCoordinateMapper.CellCenter(new Cell(x,y))+Vector3.up*.0275f;quad.transform.rotation=Quaternion.Euler(90,0,0);quad.transform.localScale=new Vector3(.475f,.475f,1);quad.GetComponent<Renderer>().sharedMaterial=(x+y)%2==0?green:red;
                }
                string overlayName=stage=="before"?"overlay-original-alpha.png":"overlay-candidate-alpha.png";
                Photo(camera,Path.Combine(directory,overlayName));photos.Add(overlayName);overlays.SetActive(false);
                var clay=new Material(Shader.Find("Standard")){color=new Color(.65f,.65f,.65f)};clay.SetFloat("_Glossiness",.1f);temporaryMaterials.Add(clay);
                foreach(var renderer in owner.GetComponentsInChildren<Renderer>(true))renderer.sharedMaterials=renderer.sharedMaterials.Select(_=>clay).ToArray();
                Photo(camera,Path.Combine(directory,"neutral-clay.png"));photos.Add("neutral-clay.png");report.photographs=photos.ToArray();
                File.WriteAllText(Path.Combine(directory,"diagnostics.json"),JsonUtility.ToJson(report,true));Debug.Log("G4_VISUAL_CAPTURE_COMPLETE "+stage+" "+directory);
            }
            finally
            {
                foreach(var material in temporaryMaterials)UnityEngine.Object.DestroyImmediate(material);
                QualitySettings.SetQualityLevel(previousQuality,false);
                var savedScenes=previousScenes.Where(s=>!string.IsNullOrEmpty(s.path)).ToArray();
                if(savedScenes.Any(s=>s.isLoaded))
                {
                    if(!savedScenes.Any(s=>s.isLoaded&&s.isActive))
                    {int first=Array.FindIndex(savedScenes,s=>s.isLoaded);savedScenes[first].isActive=true;}
                    EditorSceneManager.RestoreSceneManagerSetup(savedScenes);
                }
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            }
        }
        static void Photo(Camera camera,string path)
        {
            var rt=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32){antiAliasing=QualitySettings.antiAliasing>0?QualitySettings.antiAliasing:1};
            var previous=RenderTexture.active;var previousTarget=camera.targetTexture;Texture2D image=null;
            try{rt.Create();camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{camera.targetTexture=previousTarget;RenderTexture.active=previous;if(image!=null)UnityEngine.Object.DestroyImmediate(image);rt.Release();UnityEngine.Object.DestroyImmediate(rt);}
        }
        static ModelReport DescribeModel(string id)
        {
            string path=ArtRoot+id+".fbx";var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);var importer=(ModelImporter)AssetImporter.GetAtPath(path);
            var result=new ModelReport {id=id,path=path,sha256=Hash(path),normalImport=importer.importNormals.ToString(),tangentImport=importer.importTangents.ToString(),renderers=prefab.GetComponentsInChildren<Renderer>(true).Length,bones=prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Sum(r=>r.bones.Length)};
            var meshes=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray();result.meshes=meshes.Length;
            foreach(var mesh in meshes)
            {
                result.vertices+=mesh.vertexCount;for(int i=0;i<mesh.subMeshCount;i++)if(mesh.GetTopology(i)==MeshTopology.Triangles)result.triangles+=(int)mesh.GetIndexCount(i)/3;
                result.normalsPresent&=mesh.HasVertexAttribute(VertexAttribute.Normal);result.tangentsPresent&=mesh.HasVertexAttribute(VertexAttribute.Tangent);result.uvPresent&=mesh.HasVertexAttribute(VertexAttribute.TexCoord0);
            }
            var instance=UnityEngine.Object.Instantiate(prefab);var renderers=instance.GetComponentsInChildren<Renderer>(true);if(renderers.Length>0){var bounds=renderers[0].bounds;foreach(var renderer in renderers.Skip(1))bounds.Encapsulate(renderer.bounds);result.dimensions=bounds.size;}UnityEngine.Object.DestroyImmediate(instance);return result;
        }
        static MaterialReport DescribeMaterial(Material material)
        {
            var albedo=material.mainTexture;var normal=material.HasProperty("_BumpMap")?material.GetTexture("_BumpMap"):null;
            var ai=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(albedo)) as TextureImporter;var ni=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) as TextureImporter;
            return new MaterialReport {path=AssetDatabase.GetAssetPath(material),shader=material.shader.name,color=material.color,smoothness=material.HasProperty("_Glossiness")?material.GetFloat("_Glossiness"):0,metallic=material.HasProperty("_Metallic")?material.GetFloat("_Metallic"):0,
                albedo=AssetDatabase.GetAssetPath(albedo),normal=AssetDatabase.GetAssetPath(normal),normalKeyword=material.IsKeywordEnabled("_NORMALMAP"),albedoWidth=albedo!=null?albedo.width:0,albedoHeight=albedo!=null?albedo.height:0,normalWidth=normal!=null?normal.width:0,normalHeight=normal!=null?normal.height:0,
                albedoSrgb=ai!=null&&ai.sRGBTexture,normalSrgb=ni!=null&&ni.sRGBTexture,normalTextureType=ni!=null?ni.textureType.ToString():null};
        }
        static string Hash(string path){using(var sha=SHA256.Create())return string.Concat(sha.ComputeHash(File.ReadAllBytes(path)).Select(x=>x.ToString("x2")));}
    }
}
