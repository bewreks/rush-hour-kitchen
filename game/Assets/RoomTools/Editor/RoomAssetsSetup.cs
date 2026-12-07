using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RHK.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RHK.RoomsV2.Editor
{
    /// <summary>Imports source-authored rooms without changing source FBX materials or scenes.</summary>
    public static class RoomAssetsSetup
    {
        const string Original="Assets/Art/G1Import/room.fbx";
        const string Art="Assets/Art/KitchenConfigurations/";
        const string CatalogPath="Assets/RushHourKitchen/Presentation/Resources/PlayableKitchenRoomCatalog.asset";
        const string Previews="Assets/RushHourKitchen/UI/Resources/UIReference/RoomPreviews/";
        [Serializable] sealed class Check {public string id,path;public Vector3 dimensions;public int renderers,materials,clearRays,obstacleCells;public bool boundsMatch,materialsAssigned,openingsClear,lintelsPresent,obstaclesMatch;}
        [Serializable] sealed class Report {public string editor;public bool passed;public List<Check> rooms=new List<Check>();}
        [MenuItem("Rush Hour Kitchen/Planning v2/Import verified room assets")]
        public static void Configure()
        {
            var original=AssetImporter.GetAtPath(Original) as ModelImporter;if(original==null)throw new InvalidOperationException("Original calibrated room import missing.");
            foreach(string id in new[]{"b","c"})
            {
                string path=Art+"kitchen-"+id+".fbx";
                if(!File.Exists(path))throw new FileNotFoundException("Generate v2 rooms first",path);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                var importer=(ModelImporter)AssetImporter.GetAtPath(path);
                importer.globalScale=original.globalScale;importer.useFileScale=original.useFileScale;importer.bakeAxisConversion=original.bakeAxisConversion;
                importer.importAnimation=false;importer.importCameras=false;importer.importLights=false;importer.addCollider=false;
                foreach(var pair in original.GetExternalObjectMap())if(pair.Key.type==typeof(Material))importer.AddRemap(pair.Key,pair.Value);
                importer.SaveAndReimport();
            }
            var catalog=AssetDatabase.LoadAssetAtPath<PlayableKitchenRoomCatalog>(CatalogPath);
            if(catalog==null){catalog=ScriptableObject.CreateInstance<PlayableKitchenRoomCatalog>();AssetDatabase.CreateAsset(catalog,CatalogPath);}
            catalog.Entries=new[]{new PlayableKitchenRoomCatalog.Entry{Id="A",Room=AssetDatabase.LoadAssetAtPath<GameObject>(Original)},new PlayableKitchenRoomCatalog.Entry{Id="B",Room=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"kitchen-b.fbx")},new PlayableKitchenRoomCatalog.Entry{Id="C",Room=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"kitchen-c.fbx")}};
            foreach(var entry in catalog.Entries)
            {
                string path=Previews+"kitchen-"+entry.Id.ToLowerInvariant()+".png";
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                if(importer==null)throw new FileNotFoundException("Room preview missing",path);
                importer.textureType=TextureImporterType.Default;importer.sRGBTexture=true;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.maxTextureSize=512;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Compressed;importer.SaveAndReimport();
                entry.Preview=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
            var report=new Report{editor=UnityEngine.Application.unityVersion,passed=true};Vector3? baseSize=null;
            foreach(var entry in catalog.Entries)
            {
                var preview=EditorSceneManager.NewPreviewScene();GameObject instance=null;
                try
                {
                    instance=(GameObject)PrefabUtility.InstantiatePrefab(entry.Room,preview);
                    var renderers=instance.GetComponentsInChildren<Renderer>(true);if(renderers.Length==0)throw new InvalidOperationException("Room has no renderers "+entry.Id);
                    var bounds=renderers[0].bounds;foreach(var renderer in renderers.Skip(1))bounds.Encapsulate(renderer.bounds);
                    if(!baseSize.HasValue)baseSize=bounds.size;
                    var colliders=new List<MeshCollider>();foreach(var filter in instance.GetComponentsInChildren<MeshFilter>(true)){var c=filter.gameObject.AddComponent<MeshCollider>();c.sharedMesh=filter.sharedMesh;colliders.Add(c);}Physics.SyncTransforms();
                    bool Hit(Vector3 origin,Vector3 direction,float distance,out RaycastHit result)
                    {result=default;bool hit=false;float nearest=float.MaxValue;foreach(var collider in colliders)if(collider.Raycast(new Ray(origin,direction),out var next,distance)&&next.distance<nearest){hit=true;nearest=next.distance;result=next;}return hit;}
                    int[] anchors=entry.Id=="A"?new[]{6}:entry.Id=="B"?new[]{0}:new[]{0,6};bool clear=true,lintels=true;int rays=0;
                    foreach(int anchor in anchors)
                    {
                        float mount=2.5f-(anchor+2)*.5f;
                        for(int x=0;x<5;x++)for(int y=0;y<5;y++){rays++;clear&=!Hit(new Vector3(mount-.58f+x*.29f,.48f+y*.1375f,-1.80f),Vector3.back,.55f,out _);}
                        lintels&=Hit(new Vector3(mount,1.8f,-1.80f),Vector3.back,.55f,out _);
                    }
                    bool obstacles=true;int count=0;
                    if(entry.Id!="A")for(int x=4;x<=5;x++)for(int y=entry.Id=="B"?3:5;y<= (entry.Id=="B"?4:7);y++)
                    {count++;var origin=new Vector3(2.5f-(x+.5f)*.5f,3,2-(y+.5f)*.5f);obstacles&=Hit(origin,Vector3.down,5,out var hit)&&hit.point.y>.8f;}
                    var check=new Check{id=entry.Id,path=AssetDatabase.GetAssetPath(entry.Room),dimensions=bounds.size,renderers=renderers.Length,materials=renderers.Sum(v=>v.sharedMaterials.Length),clearRays=rays,obstacleCells=count,boundsMatch=Vector3.Distance(bounds.size,baseSize.Value)<.025f,materialsAssigned=renderers.All(v=>v.sharedMaterials.All(m=>m!=null)),openingsClear=clear,lintelsPresent=lintels,obstaclesMatch=obstacles};
                    report.rooms.Add(check);report.passed&=check.boundsMatch&&check.materialsAssigned&&clear&&lintels&&obstacles;
                }
                finally{if(instance!=null)UnityEngine.Object.DestroyImmediate(instance);EditorSceneManager.ClosePreviewScene(preview);}
            }
            string output=Path.GetFullPath(UnityEngine.Application.dataPath+"/../../outputs/3d-assets-v2/kitchens/unity-import-verification.json");Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllText(output,JsonUtility.ToJson(report,true));
            if(!report.passed)throw new InvalidOperationException("V2 room import verification failed; see "+output);
            Debug.Log("KITCHEN_V2_ROOM_IMPORT_PASS 3 rooms; compatible dimensions, open sockets, exact blocked cells");
        }
        [MenuItem("Rush Hour Kitchen/Experiment/Import tutorial kitchen")]
        public static void ConfigureTutorial()
        {
            string path=Art+"kitchen-t.fbx";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            var original=(ModelImporter)AssetImporter.GetAtPath(Original);var importer=(ModelImporter)AssetImporter.GetAtPath(path);importer.globalScale=original.globalScale;importer.useFileScale=original.useFileScale;importer.bakeAxisConversion=original.bakeAxisConversion;importer.importAnimation=false;importer.importCameras=false;importer.importLights=false;importer.addCollider=false;
            foreach(var pair in original.GetExternalObjectMap())if(pair.Key.type==typeof(Material))importer.AddRemap(pair.Key,pair.Value);importer.SaveAndReimport();
            string preview=Previews+"kitchen-t.png";File.Copy(Path.GetFullPath(UnityEngine.Application.dataPath+"/../../outputs/tutorial-kitchen/front.png"),preview,true);AssetDatabase.ImportAsset(preview,ImportAssetOptions.ForceSynchronousImport);
            var texture=(TextureImporter)AssetImporter.GetAtPath(preview);texture.mipmapEnabled=false;texture.alphaIsTransparency=true;texture.maxTextureSize=512;texture.SaveAndReimport();
            var catalog=AssetDatabase.LoadAssetAtPath<PlayableKitchenRoomCatalog>(CatalogPath);catalog.Entries=catalog.Entries.Where(e=>e.Id!="T").Concat(new[]{new PlayableKitchenRoomCatalog.Entry{Id="T",Room=AssetDatabase.LoadAssetAtPath<GameObject>(path),Preview=AssetDatabase.LoadAssetAtPath<Texture2D>(preview)}}).ToArray();EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
            var instance=UnityEngine.Object.Instantiate(catalog.Resolve("T"));instance.transform.position+=new Vector3(.5f,0,.5f);
            try
            {
                var colliders=instance.GetComponentsInChildren<MeshFilter>().Select(f=>{var c=f.gameObject.AddComponent<MeshCollider>();c.sharedMesh=f.sharedMesh;return c;}).ToArray();Physics.SyncTransforms();bool Hit(Vector3 origin,Vector3 direction,float distance)=>colliders.Any(c=>c.Raycast(new Ray(origin,direction),out _,distance));
                for(int x=0;x<5;x++)for(int z=0;z<5;z++)if(Hit(new Vector3(-.5f-.58f+x*.29f,.48f+z*.1375f,-.8f),Vector3.back,.55f))throw new InvalidOperationException("Tutorial serving opening blocked.");
                if(!Hit(new Vector3(-.5f,1.8f,-.8f),Vector3.back,.55f))throw new InvalidOperationException("Tutorial lintel missing.");
                for(int x=0;x<8;x++)for(int y=0;y<6;y++)if(!Hit(new Vector3(2.5f-(x+.5f)*.5f,2,2-(y+.5f)*.5f),Vector3.down,3))throw new InvalidOperationException("Tutorial floor tile missing.");
                File.WriteAllText(Path.GetFullPath(UnityEngine.Application.dataPath+"/../../outputs/tutorial-kitchen/unity-verification.json"),"{\"passed\":true,\"clearOpeningRays\":25,\"floorCells\":48,\"tileM\":0.5}");
            }
            finally{UnityEngine.Object.DestroyImmediate(instance);}
        }

    }
}
