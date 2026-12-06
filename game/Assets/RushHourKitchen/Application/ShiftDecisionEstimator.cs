using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff;
using RHK.Staff.Contracts;
using RHK.Economy.Contracts;
namespace RHK.Application
{
 /// <summary>Read-only, bounded event forecast of accepted work. No demand schedule, seed, RNG, wallet or commands.</summary>
 public sealed class ShiftDecisionEstimator
 {
  const int Infinite=1000000;
  readonly SimulationRules rules;readonly KitchenLayout layout;readonly Dictionary<string,RecipeDefinition> recipes;readonly IChefWorkPolicy policy;
  readonly Dictionary<(string,Cell,Cell),int> paths=new Dictionary<(string,Cell,Cell),int>();
  public ShiftDecisionEstimator(KitchenLayout layout,IEnumerable<RecipeDefinition> recipes,IChefWorkPolicy policy=null,SimulationRules rules=null){this.rules=rules??new SimulationRules();this.layout=layout;this.recipes=recipes.ToDictionary(r=>r.Id);this.policy=policy??new ChefWorkPolicy();}
  sealed class Worker {public ChefSnapshot Original;public ChefDefinition Definition;public Cell Position;public bool Busy;}
  sealed class Job {public OrderSnapshot Original;public RecipeDefinition Recipe;public int Stage;public StationPlacement Source;public bool Busy,Done;public int? Finish,Minimum;public DecisionRisk Risk;}
  sealed class Event {public int End;public Job Job;public Worker Worker;public StationPlacement Station;}
  sealed class Candidate {public Job Job;public Worker Worker;public StationPlacement Station;public int Duration;public TaskPriorityKey Key;}
  int Distance(string zone,Cell a,Cell b){var key=(zone,a,b);if(paths.TryGetValue(key,out var n))return n;var p=KitchenNavigation.FindPath(layout,zone,a,b);return paths[key]=p.Count==0?Infinite:p.Count-1;}
  static bool Hot(RecipeDefinition r)=>r.Steps.Any(s=>s.Station==StationKind.Stove);
  static ChefSkill Skill(RecipeDefinition r,int stage)=>stage<0||stage>=r.Steps.Count?ChefSkill.None:r.Steps[stage].RequiredSkill;
  bool Can(Worker w,RecipeDefinition r,int stage)=>Skill(r,stage)==ChefSkill.None||policy.CanWork(w.Definition,Skill(r,stage),Hot(r));
  static bool Upgraded(StationKind kind,UpgradeFlags flags)=>kind==StationKind.Prep&&(flags&UpgradeFlags.SharpKnife)!=0||kind==StationKind.Stove&&(flags&UpgradeFlags.PowerfulBurner)!=0||kind==StationKind.Assembly&&(flags&UpgradeFlags.Assembly)!=0;
  int Work(RecipeDefinition r,int stage,Worker w,UpgradeFlags flags)=>stage<0?rules.PickupTicks:stage>=r.Steps.Count?rules.DeliveryTicks:OperationTiming.WorkTicks(r.Steps[stage].BaseTicks,policy.DurationTenths(w.Definition,Skill(r,stage),Hot(r)),Upgraded(r.Steps[stage].Station,flags));
  static StationKind Kind(RecipeDefinition r,int stage)=>stage<0?StationKind.Fridge:stage>=r.Steps.Count?StationKind.Hatch:r.Steps[stage].Station;
  IEnumerable<StationPlacement> Targets(Job j,int stage)=>layout.Stations.Where(st=>st.ZoneId==j.Original.ZoneId&&st.Kind==Kind(j.Recipe,stage)&&(st.Kind!=StationKind.Hatch||j.Original.ServingTargetId==null||st.Id==j.Original.ServingTargetId));
  public DecisionForecast Estimate(ShiftSnapshot s,long? priorityOverride=null)
  {
   int speed=(s.Upgrades&UpgradeFlags.Training)!=0?23:20;int Walk(int cells)=>cells>=Infinite?Infinite:(cells*100+speed-1)/speed;
   var workers=s.Chefs.Select(c=>new Worker{Original=c,Position=c.Position,Definition=StaffRoster.All.Single(d=>d.Id==c.Id)}).ToArray();
   var jobs=s.Orders.Where(o=>o.Status==OrderStatus.Active).Select(o=>new Job{Original=o,Recipe=recipes[o.RecipeId],Stage=o.Stage,Source=layout.Stations.FirstOrDefault(st=>st.Id==s.Products.FirstOrDefault(p=>p.OrderId==o.Id)?.StationId)}).ToArray();
   var bounds=new Dictionary<(long,string,int),int>();
   int Tail(Job j,StationPlacement from,int stage)
   {
    if(stage>j.Recipe.Steps.Count)return 0;var key=(j.Original.Id,from.Id,stage);if(bounds.TryGetValue(key,out var cached))return cached;int best=Infinite;
    var compatible=workers.Where(w=>w.Original.ZoneId==j.Original.ZoneId&&Can(w,j.Recipe,stage)&&(j.Original.AssignedChefId==null||j.Original.AssignedChefId==w.Original.Id)).ToArray();
    if(compatible.Length>0)foreach(var st in Targets(j,stage)){int walk=Walk(Distance(j.Original.ZoneId,from.Access,st.Access));if(walk>=Infinite)continue;int rest=Tail(j,st,stage+1);best=Math.Min(best,walk+compatible.Min(w=>Work(j.Recipe,stage,w,s.Upgrades))+rest);}
    return bounds[key]=Math.Min(best,Infinite);
   }
   int Route(Worker w,Job j,StationPlacement st)=>j.Stage<0?Distance(j.Original.ZoneId,w.Position,st.Access):j.Source==null?Infinite:Math.Min(Infinite,Distance(j.Original.ZoneId,w.Position,j.Source.Access)+Distance(j.Original.ZoneId,j.Source.Access,st.Access));
   int Minimum(Job j)=>Targets(j,j.Stage).Select(st=>{var compatible=workers.Where(w=>w.Original.ZoneId==j.Original.ZoneId&&Can(w,j.Recipe,j.Stage)&&(j.Original.AssignedChefId==null||j.Original.AssignedChefId==w.Original.Id)).ToArray();int walk=j.Stage<0?0:j.Source==null?Infinite:Walk(Distance(j.Original.ZoneId,j.Source.Access,st.Access));return compatible.Length==0?Infinite:Math.Min(Infinite,walk+compatible.Min(w=>Work(j.Recipe,j.Stage,w,s.Upgrades))+Tail(j,st,j.Stage+1));}).DefaultIfEmpty(Infinite).Min();
   var events=new List<Event>();var busyStations=new HashSet<string>();
   foreach(var task in s.Tasks)
   {
    var j=jobs.FirstOrDefault(o=>o.Original.Id==task.OrderId);var w=workers.FirstOrDefault(c=>c.Original.Id==task.ChefId);var st=layout.Stations.Single(x=>x.Id==task.StationId);if(w==null)continue;
    // Expired work can still occupy a chef/station until its non-preemptible operation finishes.
    var recipe=j?.Recipe??recipes[s.Orders.Single(o=>o.Id==task.OrderId).RecipeId];int stage=j?.Stage??s.Orders.Single(o=>o.Id==task.OrderId).Stage;
    int remaining=task.Phase==TaskPhase.Working?Math.Max(0,task.EndTick-s.Tick):0;
    if(task.Phase!=TaskPhase.Working){int units=Math.Max(0,(task.Path.Count-1)*100-task.ProgressUnits);remaining=(units+speed-1)/speed+Work(recipe,stage,w,s.Upgrades);}
    events.Add(new Event{End=s.Tick+remaining,Job=j,Worker=w,Station=st});busyStations.Add(st.Id);w.Busy=true;if(j!=null){j.Busy=true;j.Minimum=Math.Min(Infinite,remaining+Tail(j,st,j.Stage+1));}
   }
   foreach(var j in jobs){if(!j.Minimum.HasValue)j.Minimum=Minimum(j);int limit=rules.TerminationTick(j.Original.DeadlineTick);if(j.Minimum>=Infinite){j.Risk=DecisionRisk.Unavailable;j.Done=true;}else if(s.Tick+j.Minimum>limit){j.Risk=DecisionRisk.Impossible;j.Finish=s.Tick+j.Minimum;}}
   int now=s.Tick,processed=0;
   while(processed<256&&jobs.Any(j=>!j.Done))
   {
    foreach(var j in jobs.Where(j=>!j.Done&&rules.TerminationTick(j.Original.DeadlineTick)<=now)){j.Done=true;j.Risk=DecisionRisk.Impossible;}
    foreach(var e in events.Where(e=>e.End<=now).OrderBy(e=>e.Worker.Original.Id,StringComparer.Ordinal).ToArray())
    {events.Remove(e);busyStations.Remove(e.Station.Id);e.Worker.Busy=false;e.Worker.Position=e.Station.Access;if(e.Job!=null&&!e.Job.Done){e.Job.Busy=false;e.Job.Source=e.Station;e.Job.Stage++;if(e.Job.Stage>e.Job.Recipe.Steps.Count){e.Job.Done=true;e.Job.Finish=now;}}processed++;}
    while(workers.Any(w=>!w.Busy))
    {
     var candidates=new List<Candidate>();
     foreach(var j in jobs.Where(j=>!j.Done&&!j.Busy&&j.Original.AssignedChefId!=null&&!jobs.Any(other=>!other.Done&&other.Original.AssignedChefId==j.Original.AssignedChefId&&other.Original.QueueIndex<j.Original.QueueIndex)))foreach(var w in workers.Where(w=>!w.Busy&&w.Original.ZoneId==j.Original.ZoneId&&Can(w,j.Recipe,j.Stage)&&(j.Original.AssignedChefId==null||j.Original.AssignedChefId==w.Original.Id)))foreach(var st in Targets(j,j.Stage).Where(st=>!busyStations.Contains(st.Id)))
     {int distance=Route(w,j,st);if(distance>=Infinite)continue;int duration=Walk(distance)+Work(j.Recipe,j.Stage,w,s.Upgrades);if(Tail(j,st,j.Stage+1)>=Infinite)continue;candidates.Add(new Candidate{Job=j,Worker=w,Station=st,Duration=duration,Key=new TaskPriorityKey(false,j.Original.DeadlineTick,j.Original.ArrivalTick,distance,j.Original.Id,j.Stage,st.Id,w.Original.Id)});}
     var onTime=candidates.Where(x=>now+x.Duration+Tail(x.Job,x.Station,x.Job.Stage+1)<=rules.TerminationTick(x.Job.Original.DeadlineTick)).ToArray();
     if(onTime.Length==0)break;var c=onTime.OrderBy(x=>x.Key).First();
     c.Job.Busy=true;c.Worker.Busy=true;busyStations.Add(c.Station.Id);events.Add(new Event{End=now+c.Duration,Job=c.Job,Worker=c.Worker,Station=c.Station});
    }
    var pending=jobs.Where(j=>!j.Done&&j.Original.AssignedChefId!=null).ToArray();
    if(pending.Length==0&&events.Count==0)break;
    int nextExpiry=pending.Select(j=>rules.TerminationTick(j.Original.DeadlineTick)).DefaultIfEmpty(Infinite).Min();
    now=Math.Min(events.Select(e=>e.End).DefaultIfEmpty(Infinite).Min(),nextExpiry);
    if(now>=Infinite)break;processed++;

   }
   var estimates=jobs.Select(j=>{int limit=Math.Min(j.Original.DeadlineTick,rules.CloseTick);int? slack=j.Original.AssignedChefId!=null&&j.Finish.HasValue?limit-j.Finish:null;var risk=j.Risk;if(risk!=DecisionRisk.Impossible&&risk!=DecisionRisk.Unavailable)risk=!slack.HasValue||slack<0?DecisionRisk.AtRisk:slack<=100?DecisionRisk.Tight:DecisionRisk.Comfortable;return new OrderDecisionEstimate(j.Original.Id,j.Minimum<Infinite?j.Minimum:null,j.Original.AssignedChefId==null?null:j.Finish,slack,risk);}).ToArray();
   var loads=new List<StationWorkload>();
   foreach(var group in layout.Stations.GroupBy(st=>(st.ZoneId,st.Kind)))
   {
    int work=0,count=0;var eligible=new HashSet<string>();
    foreach(var w in workers.Where(w=>w.Original.ZoneId==group.Key.ZoneId))foreach(var id in s.Menu){var r=recipes[id];for(int stage=-1;stage<=r.Steps.Count;stage++)if(Kind(r,stage)==group.Key.Kind&&Can(w,r,stage))eligible.Add(w.Original.Id);}
    foreach(var j in jobs.Where(j=>j.Original.ZoneId==group.Key.ZoneId&&j.Risk!=DecisionRisk.Impossible&&j.Risk!=DecisionRisk.Unavailable))
    {
     for(int stage=Math.Max(-1,j.Original.Stage);stage<=j.Recipe.Steps.Count;stage++)
     {
      if(Kind(j.Recipe,stage)!=group.Key.Kind)continue;var compatible=workers.Where(w=>w.Original.ZoneId==group.Key.ZoneId&&Can(w,j.Recipe,stage)&&(j.Original.AssignedChefId==null||j.Original.AssignedChefId==w.Original.Id)).ToArray();if(compatible.Length==0)continue;foreach(var w in compatible)eligible.Add(w.Original.Id);
      var owned=s.Tasks.FirstOrDefault(t=>t.OrderId==j.Original.Id&&stage==j.Original.Stage);work+=owned?.Phase==TaskPhase.Working?Math.Max(0,owned.EndTick-s.Tick):owned==null?compatible.Min(w=>Work(j.Recipe,stage,w,s.Upgrades)):Work(j.Recipe,stage,workers.Single(w=>w.Original.Id==owned.ChefId),s.Upgrades);count++;
     }
    }
    // Already-started operations remain non-preemptible, even if their order expired or became impossible.
    foreach(var task in s.Tasks.Where(t=>t.Phase==TaskPhase.Working&&group.Any(st=>st.Id==t.StationId)))
    {var j=jobs.FirstOrDefault(x=>x.Original.Id==task.OrderId);if(j==null||j.Risk==DecisionRisk.Impossible||j.Risk==DecisionRisk.Unavailable){work+=Math.Max(0,task.EndTick-s.Tick);count++;eligible.Add(task.ChefId);}}
    loads.Add(new StationWorkload(group.Key.ZoneId,group.Key.Kind,group.Count(),eligible.Count,count,work));
   }
   return new DecisionForecast(s.Tick,estimates,loads,processed);
  }
 }
}
