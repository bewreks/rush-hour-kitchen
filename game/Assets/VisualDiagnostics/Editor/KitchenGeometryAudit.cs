using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RHK.VisualDiagnostics.Editor
{
    /// <summary>Counts imported triangles per mesh instance, independently of camera/shadow passes.</summary>
    public static class KitchenGeometryAudit
    {
        [Serializable] public sealed class Entry { public string id; public long triangles; public int materials,vertices,bones; public string[] clips; }
        [Serializable] public sealed class Report { public string unity; public Entry[] assets; public long kitchenA,kitchenB,kitchenC; public string scope; }
        [MenuItem("Rush Hour Kitchen/Visual audit/Count imported kitchen triangles")]
        public static void Run()
        {
            string[] ids={"fridge","prep-counter","single-stove","assembly-counter","chef-prep","chef-cook","serving-hatch","kitchen-a","kitchen-b","kitchen-c"};
            var entries=ids.Select(id=>
            {
                string path="Assets/Art/"+(id.StartsWith("kitchen-")?"KitchenConfigurations/":"G1Import/")+id+".fbx";
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(asset==null)throw new InvalidOperationException("Missing model "+path);
                long count=asset.GetComponentsInChildren<MeshFilter>(true).Sum(m=>Triangles(m.sharedMesh))+
                    asset.GetComponentsInChildren<SkinnedMeshRenderer>(true).Sum(m=>Triangles(m.sharedMesh));
                var renderers=asset.GetComponentsInChildren<Renderer>(true);
                if(renderers.Any(r=>r.sharedMaterials.Any(m=>m==null)))throw new InvalidOperationException("Missing material "+id);
                var skins=asset.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).Select(c=>c.name).ToArray();
                if(id.StartsWith("chef-")&&(skins.Length!=1||skins[0].bones.Length!=20||clips.Length!=6))throw new InvalidOperationException("Chef rig/clips changed "+id);
                return new Entry{id=id,triangles=count,materials=renderers.SelectMany(r=>r.sharedMaterials).Distinct().Count(),vertices=asset.GetComponentsInChildren<MeshFilter>(true).Sum(m=>m.sharedMesh.vertexCount)+skins.Sum(m=>m.sharedMesh.vertexCount),bones=skins.Sum(m=>m.bones.Length),clips=clips};
            }).ToArray();
            long T(string id)=>entries.Single(e=>e.id==id).triangles;
            long common=ids.Take(6).Sum(T);
            var report=new Report{unity=UnityEngine.Application.unityVersion,assets=entries,kitchenA=common+T("kitchen-a")+T("serving-hatch"),kitchenB=common+T("kitchen-b")+T("serving-hatch"),kitchenC=common+T("kitchen-c")+2*T("serving-hatch"),scope="One room, one each of four movable stations, two chefs; A/B one hatch, C two. Excludes UI, overlays, transient products, culling and repeated shadow/light passes. Extra station instances add their own triangle count."};
            var hatch=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/G1Import/serving-hatch.fbx");
            var materials=hatch.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).ToArray();
            if(materials.Any(m=>m==null)||materials.Length!=3)throw new InvalidOperationException("Hatch needs three mapped materials.");
            var dir=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../outputs/GEOMETRY-QA"));Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir,"unity-triangles.json"),JsonUtility.ToJson(report,true));
            Debug.Log("KITCHEN_GEOMETRY_PASS "+JsonUtility.ToJson(report));
        }
        static long Triangles(Mesh mesh)
        {
            if(mesh==null)return 0;long sum=0;
            for(int i=0;i<mesh.subMeshCount;i++)if(mesh.GetTopology(i)==MeshTopology.Triangles)sum+=(long)mesh.GetIndexCount(i)/3;
            return sum;
        }
    }
}
