using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Cinemachine;

namespace RHK.G1Import.Editor
{
    /// <summary>Actual native FBX import, material preparation and coordinate calibration.</summary>
    public static class G1ArtImportProbe
    {
        const string Root = "Assets/Art/G1Import/";
        [Serializable] public sealed class Manifest { public Asset[] assets; }
        [Serializable] public sealed class Asset { public string id, file; public Box source_bounds_blender_m; public Mat[] materials; public int armature_bones; public bool animated; }
        [Serializable] public sealed class Box { public float[] min, max; }
        [Serializable] public sealed class Mat { public string name; public float[] color; public Image[] images; }
        [Serializable] public sealed class Image { public string file, color_space; }
        [Serializable] public sealed class Check { public string id; public Vector3 dimensions; public int renderers, bones, clips; public bool dimensionsMatch, rigPresent, materialsAssigned; public string[] clipNames; }
        [Serializable] public sealed class Report { public string editor; public Vector3 blenderX, blenderY, blenderZ; public bool passed; public List<Check> assets = new List<Check>(); }
        static Vector3 bx, by, bz;
        static Vector3 Map(float x, float y, float z) => bx * x + by * y + bz * z;

        public static void ConfigureAndReport()
        {
            RHK.Editor.G1ProjectSetup.Configure();
            Calibrate();
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Root + "source-import-manifest.json"));
            var report = new Report { editor = UnityEngine.Application.unityVersion, blenderX = bx, blenderY = by, blenderZ = bz, passed = true };
            Directory.CreateDirectory(Root + "Materials");
            var owner = GameObject.Find("App Scope");
            var preview = new GameObject("G1 Imported Art - existing sources");
            preview.transform.SetParent(owner.transform, false);
            foreach (var asset in manifest.assets)
            {
                Prepare(asset);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + asset.file);
                if (model == null) throw new InvalidOperationException("Missing import: " + asset.file);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                instance.name = asset.id;
                instance.transform.SetParent(preview.transform, false);
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) throw new InvalidOperationException("No renderers: " + asset.id);
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                var expected = new Vector3(asset.source_bounds_blender_m.max[0] - asset.source_bounds_blender_m.min[0], asset.source_bounds_blender_m.max[2] - asset.source_bounds_blender_m.min[2], asset.source_bounds_blender_m.max[1] - asset.source_bounds_blender_m.min[1]);
                var skin = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (asset.animated)
                {
                    // Skinned renderer bounds include animation extremes, not
                    // the measured source bind-pose mesh. Measure actual skin.
                    var points = new List<Vector3>();
                    foreach (var renderer in skin)
                    {
                        var baked = new Mesh(); renderer.BakeMesh(baked, true);
                        Debug.Log("G1_SKIN_MEASURE " + asset.id + " scale=" + renderer.transform.lossyScale + " source=" + renderer.sharedMesh.bounds.size + " baked=" + baked.bounds.size + " render=" + renderer.bounds.size);
                        points.AddRange(baked.vertices.Select(v => renderer.transform.TransformPoint(v)));
                        UnityEngine.Object.DestroyImmediate(baked);
                    }
                    if (points.Count == 0) throw new InvalidOperationException("Empty skin: " + asset.id);
                    bounds = new Bounds(points[0], Vector3.zero);
                    foreach (var point in points.Skip(1)) bounds.Encapsulate(point);
                }
                var clips = AssetDatabase.LoadAllAssetsAtPath(Root + asset.file).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__") && c.length > 0).ToArray();
                var check = new Check { id = asset.id, dimensions = bounds.size, renderers = renderers.Length, bones = skin.Sum(s => s.bones.Length), clips = clips.Length, clipNames = clips.Select(c => c.name).ToArray(), dimensionsMatch = Vector3.Distance(bounds.size, expected) < .035f, rigPresent = !asset.animated || skin.Any(s => s.bones.Length >= asset.armature_bones) && clips.Length >= 6, materialsAssigned = renderers.All(r => r.sharedMaterials.All(m => m != null)) };
                report.assets.Add(check);
                report.passed &= check.dimensionsMatch && check.rigPresent && check.materialsAssigned;
                instance.transform.position += Placement(asset.id);
            }
            var floor = GameObject.Find("G1 Diagnostic Floor"); if (floor != null) UnityEngine.Object.DestroyImmediate(floor);
            var marker = GameObject.Find("G1 Diagnostic Scale Marker"); if (marker != null) UnityEngine.Object.DestroyImmediate(marker);
            foreach (var rig in UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
            {
                rig.transform.position = Map(7, -9, 7);
                rig.transform.rotation = Quaternion.LookRotation(Map(0, 0, .7f) - rig.transform.position, Vector3.up);
                var lens = rig.Lens; lens.OrthographicSize = 4.7f; rig.Lens = lens;
                var camera = Camera.main; camera.transform.SetPositionAndRotation(rig.transform.position, rig.transform.rotation);
            }
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            var path = Path.GetFullPath("../outputs/G1-QA/art-import-report.json");
            Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, JsonUtility.ToJson(report, true));
            if (!report.passed) throw new InvalidOperationException("G1 import checks failed; inspect art-import-report.json");
            Debug.Log("G1_ART_IMPORT_PASS " + report.assets.Count);
        }

        static Vector3 Placement(string id)
        {
            switch (id)
            {
                case "fridge": return Map(-2, 1.5f, 0);
                case "prep-counter": return Map(-2, -.5f, 0);
                case "single-stove": return Map(0, 1.5f, 0);
                case "assembly-counter": return Map(.25f, -1, 0);
                case "serving-hatch": return Map(1.5f, 2.075f, 0);
                case "chef-prep": return Map(-1.25f, -.75f, 0);
                case "chef-cook": return Map(-.25f, .75f, 0);
                default: return Vector3.zero;
            }
        }

        static void Calibrate()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "coordinate-calibration.fbx");
            if (model == null) throw new InvalidOperationException("Coordinate calibration import missing");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            var transforms = instance.GetComponentsInChildren<Transform>(true);
            Vector3 P(string name) => transforms.Single(t => t.name == name).position;
            var origin = P("BlenderOrigin"); bx = P("BlenderX") - origin; by = P("BlenderY") - origin; bz = P("BlenderZ") - origin;
            UnityEngine.Object.DestroyImmediate(instance);
            if (Mathf.Abs(bx.magnitude - 1) > .001f || Mathf.Abs(by.magnitude - 1) > .001f || Vector3.Distance(bz, Vector3.up) > .001f) throw new InvalidOperationException("FBX metre/Y-up calibration failed");
        }

        static string MaterialPath(string id,string name)
        {
            var safeName=string.Concat((id+"_"+name).Select(c=>char.IsLetterOrDigit(c)||c=='-'||c=='_'?c:'_'));
            return Root+"Materials/"+safeName+".mat";
        }
        static Color SourceLinearColor(float[] rgba)
        {
            if(rgba==null||rgba.Length!=4)throw new InvalidOperationException("Missing source-linear material color.");
            // Blender Principled Base Color floats are scene-linear. Unity Color shader
            // properties accept Gamma/sRGB values (and convert on Linear projects).
            return new Color(rgba[0],rgba[1],rgba[2],rgba[3]).gamma;
        }
        public static void ApplySourceMaterialColors()
        {
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Root+"source-import-manifest.json"));int changed=0;
            foreach(var asset in manifest.assets)foreach(var source in asset.materials)
            {
                if(source.images!=null&&source.images.Length>0)continue;
                var material=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(asset.id,source.name));
                if(material==null)throw new InvalidOperationException("Missing imported material "+asset.id+"/"+source.name);
                // Always derive from the immutable manifest, never convert a prior material twice.
                material.color=SourceLinearColor(source.color);EditorUtility.SetDirty(material);changed++;
            }
            AssetDatabase.SaveAssets();Debug.Log("G1_SOURCE_LINEAR_MATERIAL_COLORS_APPLIED "+changed);
        }

        static void Prepare(Asset asset)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Root + asset.file);
            importer.importAnimation = asset.animated;
            if (asset.animated) importer.animationType = ModelImporterAnimationType.Generic;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var source in asset.materials)
            {
                var path = MaterialPath(asset.id,source.name);
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) { material = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(material, path); }
                material.color = source.images.Length > 0 ? Color.white : SourceLinearColor(source.color);
                material.SetFloat("_Glossiness", .13f); material.SetFloat("_Metallic", 0);
                foreach (var image in source.images)
                {
                    var texturePath = Root + image.file;
                    var textureImporter = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                    if (textureImporter == null) throw new InvalidOperationException("Missing texture " + texturePath);
                    var normal = image.color_space == "Non-Color";
                    textureImporter.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    textureImporter.sRGBTexture = !normal; textureImporter.isReadable = false; textureImporter.maxTextureSize = 1024;
                    textureImporter.SaveAndReimport();
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                    if (normal) { material.SetTexture("_BumpMap", texture); material.EnableKeyword("_NORMALMAP"); }
                    else material.mainTexture = texture;
                }
                EditorUtility.SetDirty(material);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source.name), material);
            }
            importer.SaveAndReimport();
        }
    }
}
