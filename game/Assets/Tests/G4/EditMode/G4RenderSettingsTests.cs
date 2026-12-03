using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using RHK.G1Import.Editor;
using RHK.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RHK.Tests.G4
{
    public sealed class G4RenderSettingsTests
    {
        [Test] public void G4_RENDER_001_SolidSourceLinearColorIsTranslatedOnceAndRepeatedImportPreservesSourceBytes()
        {
            var plaster=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/G1Import/Materials/room_Cream_plaster.mat");
            Assert.That(plaster,Is.Not.Null);
            // Independent sRGB encoding of source-linear (.78,.64,.44), not a copy of the conversion helper.
            AssertColor(plaster.color,new Color(.89624f,.82098f,.69436f,1),.001f);
            var materials=Directory.GetFiles("Assets/Art/G1Import/Materials","*.mat").ToDictionary(p=>p,p=>AssetDatabase.LoadAssetAtPath<Material>(p).color);
            var sourceFiles=Directory.GetFiles("Assets/Art/G1Import","*",SearchOption.AllDirectories).Where(p=>p.EndsWith(".fbx",StringComparison.OrdinalIgnoreCase)||p.EndsWith(".png",StringComparison.OrdinalIgnoreCase)||p.EndsWith("source-import-manifest.json",StringComparison.OrdinalIgnoreCase)).ToDictionary(p=>p,Hash);
            G1ArtImportProbe.ApplySourceMaterialColors();G1ArtImportProbe.ApplySourceMaterialColors();
            foreach(var pair in materials)AssertColor(AssetDatabase.LoadAssetAtPath<Material>(pair.Key).color,pair.Value,.00001f);
            foreach(var pair in sourceFiles)Assert.That(Hash(pair.Key),Is.EqualTo(pair.Value),pair.Key+" must remain unchanged");
            var textured=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/G1Import/Materials/fridge_Painted_vertex_colors.mat");
            AssertColor(textured.color,Color.white,.00001f);Assert.That(textured.mainTexture,Is.Not.Null);Assert.That(textured.GetTexture("_BumpMap"),Is.Not.Null);
        }

        [Test] public void G4_RENDER_002_WebDefaultRetainsFourBoneWeightsAndBoundedMsaaAndOnlyTheKeyCastsShadows()
        {
            var serialized=new SerializedObject(QualitySettings.GetQualitySettings());
            var web=serialized.FindProperty("m_QualitySettings").GetArrayElementAtIndex(3);
            Assert.That(web.FindPropertyRelative("antiAliasing").intValue,Is.EqualTo(2));
            Assert.That(web.FindPropertyRelative("skinWeights").intValue,Is.EqualTo((int)SkinWeights.FourBones));
            float shadowDistance=web.FindPropertyRelative("shadowDistance").floatValue;
            Assert.That(shadowDistance,Is.LessThanOrEqualTo(20));
            Assert.That(web.FindPropertyRelative("shadowCascades").intValue,Is.EqualTo(1),"One unsplit shadow map");
            var previousProbe=RenderSettings.ambientProbe;var previousAmbient=RenderSettings.ambientLight;var previousMode=RenderSettings.ambientMode;
            const string scenePath="Assets/RushHourKitchen/Scenes/G4Kitchen.unity";
            var scene=SceneManager.GetSceneByPath(scenePath);bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(scenePath,OpenSceneMode.Additive);
            try
            {
                var roots=scene.GetRootGameObjects();var lights=roots.SelectMany(r=>r.GetComponentsInChildren<Light>(true)).Where(l=>l.type==LightType.Directional).ToArray();
                Assert.That(lights.Length,Is.EqualTo(3));Assert.That(lights.Count(l=>l.shadows!=LightShadows.None),Is.EqualTo(1));
                var key=lights.Single(l=>l.name=="Warm key light");Assert.That(key.shadows,Is.EqualTo(LightShadows.Soft));
                // Rear-wall interior faces +Z. The light must arrive from inside/front, not illuminate the exterior.
                Assert.That(Vector3.Dot(-key.transform.forward,Vector3.forward),Is.GreaterThan(.2f));
                foreach(var camera in roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)))
                {
                    Assert.That(camera.allowMSAA,Is.True);Assert.That(camera.allowHDR,Is.False);
                    // Shadow distance is camera-relative, not the room's physical width.
                    // Every actual floor corner must fit, including the far wall side.
                    var corners=new[]{new Vector3(-2.5f,.0175f,-2),new Vector3(2.5f,.0175f,-2),new Vector3(-2.5f,.0175f,2),new Vector3(2.5f,.0175f,2)};
                    Assert.That(corners.Max(p=>Vector3.Distance(camera.transform.position,p)),Is.LessThan(shadowDistance),"Shadow coverage must contain the authored floor from the real camera.");
                }
                Assert.That(roots.SelectMany(r=>r.GetComponentsInChildren<KitchenLightingEnvironment>(true)).Count(),Is.EqualTo(1));
            }
            finally{if(opened)EditorSceneManager.CloseScene(scene,true);RenderSettings.ambientMode=previousMode;RenderSettings.ambientLight=previousAmbient;RenderSettings.ambientProbe=previousProbe;}
        }

        [Test] public void G4_RENDER_003_AmbientProbeOwnerRestoresItsPriorProbeButDoesNotOverwriteANewerOwner()
        {
            var original=RenderSettings.ambientProbe;var color=RenderSettings.ambientLight;GameObject owner=null;
            try
            {
                var sentinel=new SphericalHarmonicsL2();sentinel[0,0]=.123f;sentinel[1,0]=.234f;sentinel[2,0]=.345f;RenderSettings.ambientProbe=sentinel;
                RenderSettings.ambientLight=new Color(.74f,.72f,.65f);owner=new GameObject("QA ambient owner");owner.AddComponent<KitchenLightingEnvironment>();
                Assert.That(RenderSettings.ambientProbe.Equals(sentinel),Is.False);Assert.That(RenderSettings.ambientProbe[0,0],Is.GreaterThan(0));
                owner.SetActive(false);Assert.That(RenderSettings.ambientProbe.Equals(sentinel),Is.True);
                owner.SetActive(true);var newer=new SphericalHarmonicsL2();newer[0,0]=.456f;RenderSettings.ambientProbe=newer;
                owner.SetActive(false);Assert.That(RenderSettings.ambientProbe.Equals(newer),Is.True,"Old owner must not clear a replacement environment.");
            }
            finally{if(owner!=null)UnityEngine.Object.DestroyImmediate(owner);RenderSettings.ambientLight=color;RenderSettings.ambientProbe=original;}
        }

        [Test] public void G4_RENDER_004_WorldOverlayReallyBlendsAQuarterTintOverTheFloorInsteadOfPaintingOpaque()
        {
            var shader=Resources.Load<Shader>("KitchenOverlay");Assert.That(shader,Is.Not.Null);Assert.That(shader.isSupported,Is.True);
            var scene=EditorSceneManager.NewPreviewScene();var material=new Material(shader);var rt=new RenderTexture(16,16,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);Texture2D pixels=null;Camera camera=null;var previous=RenderTexture.active;
            try
            {
                var cameraObject=new GameObject("QA overlay camera");SceneManager.MoveGameObjectToScene(cameraObject,scene);camera=cameraObject.AddComponent<Camera>();camera.scene=scene;camera.orthographic=true;camera.orthographicSize=1;camera.transform.position=new Vector3(0,0,-10);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.2f,.3f,.4f);camera.cullingMask=1<<31;camera.allowHDR=false;camera.allowMSAA=false;
                var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);SceneManager.MoveGameObjectToScene(quad,scene);quad.layer=31;quad.transform.localScale=Vector3.one*2;material.color=new Color(.8f,.1f,.2f,.25f);quad.GetComponent<Renderer>().sharedMaterial=material;
                rt.Create();camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;pixels=new Texture2D(16,16,TextureFormat.RGBA32,false,true);pixels.ReadPixels(new Rect(0,0,16,16),0,0);pixels.Apply();
                // straight alpha: tint*.25 + background*.75; center is far from all geometry edges.
                var actual=pixels.GetPixel(8,8);Assert.That(actual.r,Is.EqualTo(.35f).Within(.012f));Assert.That(actual.g,Is.EqualTo(.25f).Within(.012f));Assert.That(actual.b,Is.EqualTo(.35f).Within(.012f));
            }
            finally{if(camera!=null)camera.targetTexture=null;RenderTexture.active=previous;if(pixels!=null)UnityEngine.Object.DestroyImmediate(pixels);rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(material);EditorSceneManager.ClosePreviewScene(scene);}
        }
        static void AssertColor(Color actual,Color expected,float tolerance)
        {Assert.That(actual.r,Is.EqualTo(expected.r).Within(tolerance));Assert.That(actual.g,Is.EqualTo(expected.g).Within(tolerance));Assert.That(actual.b,Is.EqualTo(expected.b).Within(tolerance));Assert.That(actual.a,Is.EqualTo(expected.a).Within(tolerance));}
        static string Hash(string path){using(var sha=SHA256.Create())return string.Concat(sha.ComputeHash(File.ReadAllBytes(path)).Select(x=>x.ToString("x2")));}
    }
}
