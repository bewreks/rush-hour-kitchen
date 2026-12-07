using System;
using System.Collections.Generic;
using RHK.Application.Contracts;
using UnityEngine;

namespace RHK.Presentation
{
    /// <summary>Presentation-only arrival; never owns a chef, task or simulation pause.</summary>
    public sealed class ChefArrivalEffect : IDisposable
    {
        const float Duration=1.6f,RevealAt=.3f;
        sealed class Cloud
        {
            public GameObject Root;public Transform[] Puffs;public Renderer[] Renderers;public Vector3[] Offsets;public float Age;
        }
        readonly Transform owner;readonly Func<bool> reduceMotion;
        readonly HashSet<string> arrived=new HashSet<string>();
        readonly Dictionary<string,Cloud> clouds=new Dictionary<string,Cloud>();
        readonly Material smoke;readonly MaterialPropertyBlock tint=new MaterialPropertyBlock();
        long attempt=-1;bool disposed;
        public ChefArrivalEffect(Transform owner,Func<bool> reduceMotion=null)
        {
            this.owner=owner;this.reduceMotion=reduceMotion;
            var shader=Resources.Load<Shader>("ChefSmoke");if(shader==null)throw new InvalidOperationException("Chef smoke shader missing.");
            smoke=new Material(shader){name="Chef arrival smoke (owned)"};
        }
        Cloud Create(string id,Vector3 position)
        {
            var cloud=new Cloud{Root=new GameObject("Chef arrival "+id),Puffs=new Transform[9],Renderers=new Renderer[9],Offsets=new Vector3[9]};
            cloud.Root.transform.SetParent(owner,false);cloud.Root.transform.position=position;
            cloud.Root.layer=owner.gameObject.layer;
            for(int i=0;i<9;i++)
            {
                float angle=i*Mathf.PI*2/7;
                var offset=i<7?new Vector3(Mathf.Cos(angle)*.23f,.25f+(i%3)*.17f,Mathf.Sin(angle)*.23f):new Vector3((i==7?-.16f:.16f),.97f,.03f);
                var puff=GameObject.CreatePrimitive(PrimitiveType.Sphere);puff.name="Smoke puff "+i;puff.transform.SetParent(cloud.Root.transform,false);
                puff.layer=owner.gameObject.layer;
                // Clouds are decoration and cannot intercept placement or movement.
                var collider=puff.GetComponent<Collider>();collider.enabled=false;UnityEngine.Object.Destroy(collider);
                var renderer=puff.GetComponent<Renderer>();renderer.sharedMaterial=smoke;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
                cloud.Offsets[i]=offset;cloud.Puffs[i]=puff.transform;cloud.Renderers[i]=renderer;
            }
            return cloud;
        }
        public void Render(GameSnapshot snapshot,IReadOnlyDictionary<string,GameObject> chefs,float deltaSeconds,bool ready=true)
        {
            if(disposed)return;
            if(attempt!=snapshot.Shift.AttemptId){Clear();arrived.Clear();attempt=snapshot.Shift.AttemptId;}
            bool service=snapshot.Page==GamePage.Service;
            if(!service){Clear();foreach(var chef in chefs.Values)chef.SetActive(false);return;}
            if(!ready)
            {
                foreach(var pair in chefs)pair.Value.SetActive(arrived.Contains(pair.Key)&&(!clouds.TryGetValue(pair.Key,out var cloud)||cloud.Age>=RevealAt));
                return;
            }
            var created=new HashSet<string>();
            foreach(var pair in chefs)if(arrived.Add(pair.Key)&&reduceMotion?.Invoke()!=true){clouds[pair.Key]=Create(pair.Key,pair.Value.transform.position);created.Add(pair.Key);}
            var finished=new List<string>();
            foreach(var pair in clouds)
            {
                // The incoming delta predates creation. A loading hitch must never consume
                // an unseen effect, and later hitches must still leave visible animation frames.
                var cloud=pair.Value;cloud.Age+=created.Contains(pair.Key)?0:Mathf.Clamp(deltaSeconds,0,.1f);float t=Mathf.Clamp01(cloud.Age/Duration);
                if(t>=1){cloud.Root.SetActive(false);UnityEngine.Object.Destroy(cloud.Root);finished.Add(pair.Key);continue;}
                float swell=.26f+.48f*Mathf.Sin(t*Mathf.PI);
                for(int i=0;i<cloud.Puffs.Length;i++)
                {
                    var offset=cloud.Offsets[i];var outward=new Vector3(offset.x,0,offset.z).normalized;
                    cloud.Puffs[i].localPosition=offset+outward*(t*.38f)+Vector3.up*(t*.22f);
                    cloud.Puffs[i].localScale=Vector3.one*swell*(.9f+(i%3)*.12f);
                    var color=i%3==0?new Color(.94f,.87f,.73f,1):new Color(1,.96f,.86f,1);color.a=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,1,t));
                    tint.SetColor("_Color",color);cloud.Renderers[i].SetPropertyBlock(tint);
                }
            }
            foreach(var id in finished)clouds.Remove(id);
            foreach(var pair in chefs)pair.Value.SetActive(!clouds.TryGetValue(pair.Key,out var cloud)||cloud.Age>=RevealAt);
        }
        void Clear(){foreach(var cloud in clouds.Values){cloud.Root.SetActive(false);UnityEngine.Object.Destroy(cloud.Root);}clouds.Clear();}
        public void Dispose(){if(disposed)return;disposed=true;Clear();UnityEngine.Object.Destroy(smoke);}
    }
}
