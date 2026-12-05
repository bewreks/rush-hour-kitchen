using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Orders.Contracts;

namespace RHK.Orders
{
    /// <summary>Technical uniform-bucket generator v1, not final authored campaign burst balance.</summary>
    public static class DemandSchedule
    {
        public const string Version="technical-uniform-buckets-v1";
        public static IReadOnlyList<DemandRequest> GeneratePhased(uint seed,IEnumerable<string> menu,IReadOnlyList<DemandPhase> phases,ISet<string> hot,IReadOnlyDictionary<string,int> weights=null)
        {
            if(phases==null||phases.Count==0||phases[0].FromTick!=0||phases.Skip(1).Where((p,i)=>p.FromTick!=phases[i].UntilTick).Any())throw new ArgumentException("Phases must be contiguous");
            int count=phases.Sum(p=>p.Count);var pool=Generate(seed,menu,count,weights:weights).Select(r=>r.RecipeId).ToList();var result=new List<DemandRequest>();uint state=seed^0x9e3779b9u;
            uint Next(){state=unchecked(state*1664525u+1013904223u);return state;}
            foreach(var phase in phases)for(int i=0;i<phase.Count;i++)
            {
                int begin=phase.FromTick+(phase.UntilTick-phase.FromTick)*i/phase.Count,end=phase.FromTick+(phase.UntilTick-phase.FromTick)*(i+1)/phase.Count;
                int index=phase.Bias==DemandBias.Balanced?0:pool.FindIndex(id=>hot.Contains(id)==(phase.Bias==DemandBias.Hot));if(index<0)index=0;
                string recipe=pool[index];pool.RemoveAt(index);result.Add(new DemandRequest(result.Count+1,begin+(int)(Next()%(uint)(end-begin)),recipe));
            }
            return result.AsReadOnly();
        }
        public static IReadOnlyList<DemandRequest> Generate(uint seed,IEnumerable<string> menu,int count,int acceptUntilTick=2100,IReadOnlyDictionary<string,int> weights=null)
        {
            var ids=menu.OrderBy(s=>s,StringComparer.Ordinal).ToArray();
            if(ids.Length!=3||ids.Distinct().Count()!=3||count<0||acceptUntilTick<0||count>acceptUntilTick)throw new ArgumentException("Invalid demand parameters.");
            if(count==0)return Array.Empty<DemandRequest>();
            int Weight(string id)=>weights==null?1:weights.TryGetValue(id,out var n)?n:0;
            if(ids.Any(i=>Weight(i)<0))throw new ArgumentException("Negative demand weight.");
            int total=ids.Sum(Weight);if(total<=0)throw new ArgumentException("No positive selected demand.");
            uint state=seed;uint Next(){state=unchecked(state*1664525u+1013904223u);return state;}
            var result=new List<DemandRequest>();
            for(int i=0;i<count;i++)
            {
                int begin=(int)((long)i*acceptUntilTick/count),end=(int)((long)(i+1)*acceptUntilTick/count);
                int tick=Math.Min(acceptUntilTick-1,begin+(int)(Next()%(uint)Math.Max(1,end-begin)));int pick=(int)(Next()%(uint)total);string selected=ids[ids.Length-1];
                foreach(var id in ids){pick-=Weight(id);if(pick<0){selected=id;break;}}
                result.Add(new DemandRequest(i+1,tick,selected));
            }
            return result.AsReadOnly();
        }
    }
    public readonly struct TaskPriorityKey : IComparable<TaskPriorityKey>
    {
        private readonly bool pinned;
        private readonly int deadline,arrival,distance,stage;
        private readonly long order;
        private readonly string station,chef;
        public TaskPriorityKey(bool pinned,int deadline,int arrival,int distance,long order,int stage,string station,string chef)
        {this.pinned=pinned;this.deadline=deadline;this.arrival=arrival;this.distance=distance;this.order=order;this.stage=stage;this.station=station;this.chef=chef;}
        public int CompareTo(TaskPriorityKey b)
        {
            int n=b.pinned.CompareTo(pinned);if(n!=0)return n;n=deadline.CompareTo(b.deadline);if(n!=0)return n;n=arrival.CompareTo(b.arrival);if(n!=0)return n;
            n=distance.CompareTo(b.distance);if(n!=0)return n;n=order.CompareTo(b.order);if(n!=0)return n;n=stage.CompareTo(b.stage);if(n!=0)return n;
            n=StringComparer.Ordinal.Compare(station,b.station);return n!=0?n:StringComparer.Ordinal.Compare(chef,b.chef);
        }
    }
}
