using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Staff;
using RHK.Staff.Contracts;
using RHK.Orders;
using RHK.BalanceLab;
namespace RHK.BalanceLab.Runner;
public static class DispatchAudit
{
 public static void Run(BalanceRegistry registry)
 {
    string output="outputs/DISPATCH-INVESTIGATION";Directory.CreateDirectory(output);
    var originals=File.ReadLines("outputs/CHEF-BALANCE-LAB/campaign-results.jsonl").Select(s=>JsonSerializer.Deserialize<CampaignOutcome>(s,DataJson.Options)).ToArray();
    var source=originals.Single(c=>c.profile=="baseline"&&c.id=="campaign-anya+timur-compact-ordinal-seed1").preparations.Single(p=>p.shift==2);
    File.WriteAllText(output+"/same-input.json",DataJson.Write(source));
    foreach(var profile in registry.Profiles)
      Inspect(source,profile,profile.Id,registry,output);
    Inspect(source,new WithoutColdStove(registry.Get("variant-3")),"variant-3-without-cold-stove",registry,output);
#if DISPATCH_ETA
    DispatchChecks.Run(source,registry,(Environment.GetEnvironmentVariable("RHK_DISPATCH_PROBE")??"eta")+"-",output);
#else
    DispatchChecks.Run(source,registry,"current-",output);
#endif
#if DISPATCH_ETA
    if(Environment.GetEnvironmentVariable("RHK_DISPATCH_RUN_CAMPAIGNS")=="0")return;
    var jobs=(from p in registry.Profiles from pair in Inputs.Pairs() from layout in new[]{"compact","dispersed"} from swapped in new[]{false,true} select new{p,pair,layout,swapped}).ToArray();
    var results=new System.Collections.Concurrent.ConcurrentBag<CampaignOutcome>();
    Parallel.ForEach(jobs,new ParallelOptions{MaxDegreeOfParallelism=8},j=>results.Add(CampaignStrategy.Run(j.p.Id,j.p.Version,registry.Hash,j.pair,j.layout,j.swapped,1,(r,c)=>new CampaignController(r,c,j.p))));
    File.WriteAllLines(output+"/"+(Environment.GetEnvironmentVariable("RHK_DISPATCH_PROBE")??"eta")+"-campaigns.jsonl",results.OrderBy(c=>c.profile).ThenBy(c=>c.id).Select(c=>JsonSerializer.Serialize(c,new JsonSerializerOptions(DataJson.Options){WriteIndented=false})));
#endif
 }
 private static void Inspect(InputCase input,IChefWorkPolicy policy,string name,BalanceRegistry registry,string output)
 {
    using var sim=new ShiftSimulation(input.Setup(),policy);
    var purchase=sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:input.cart.Select(s=>new StockItem(s.zone,s.ingredient,s.quantity))));
    var start=sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start));if(!purchase.Succeeded||!start.Succeeded)throw new InvalidOperationException("Probe failed to start");
    var assignments=new List<object>();long lastTask=0;
    while(sim.CanAdvance)
    {
      sim.Step();var snap=sim.Snapshot;
      foreach(var task in snap.Tasks.Where(t=>t.Id>lastTask).OrderBy(t=>t.Id))
      {
        var order=snap.Orders.Single(o=>o.Id==task.OrderId);var recipe=PlanningRecipes.All.Single(r=>r.Id==order.RecipeId);
        var station=snap.Stations.Single(s=>s.Id==task.StationId);
        var sourceAccess=task.Kind==TaskKind.Pickup?station.Access:task.Path[task.SourcePathIndex];
        var skill=task.Kind==TaskKind.Work?recipe.Steps[order.Stage].RequiredSkill:ChefSkill.None;
        int Duration(ChefDefinition c)=>task.Kind==TaskKind.Pickup?10:task.Kind==TaskKind.Serve?5:OperationTiming.WorkTicks(recipe.Steps[order.Stage].BaseTicks,policy.DurationTenths(c,skill,recipe.Steps.Any(s=>s.Station==StationKind.Stove)),false);
        var alternatives=snap.Chefs.Where(c=>c.ZoneId==order.ZoneId&&(c.TaskId==0||c.TaskId>=task.Id)).Select(c=>new{c,def=StaffRoster.All.Single(d=>d.Id==c.Id)})
          .Where(c=>policy.CanWork(c.def,skill,recipe.Steps.Any(s=>s.Station==StationKind.Stove)))
          .Select(c=>new{chef=c.c.Id,path=KitchenNavigation.FindPath(input.Layout(),order.ZoneId,c.c.Position,sourceAccess).Count-1+(task.Kind==TaskKind.Pickup?0:KitchenNavigation.FindPath(input.Layout(),order.ZoneId,sourceAccess,station.Access).Count-1),work=Duration(c.def)})
          .Where(a=>a.path>=0).Select(a=>new{a.chef,pathCells=a.path,workTicks=a.work,estimatedFinishTick=snap.Tick+a.path*5+a.work}).ToArray();
        assignments.Add(new{tick=snap.Tick,task=task.Id,order=order.Id,recipe=recipe.Id,stage=order.Stage,deadline=order.DeadlineTick,chef=task.ChefId,station=task.StationId,kind=task.Kind.ToString(),alternatives});
        lastTask=task.Id;
      }
    }
#if DISPATCH_ETA
    string prefix=(Environment.GetEnvironmentVariable("RHK_DISPATCH_PROBE")??"eta")+"-";
#else
    string prefix="current-";
#endif
    File.WriteAllText(output+"/"+prefix+name+".json",DataJson.Write(new{dispatchPolicy=prefix.TrimEnd('-'),profile=name,profileVersion=policy.Version,configurationHash=registry.Hash,inputHash=input.Fingerprint(),delivered=sim.Snapshot.Delivered,goal=sim.Snapshot.Goal,money=sim.Snapshot.Money,assignments,events=sim.Snapshot.Events}));
    Console.WriteLine(prefix+name+" "+sim.Snapshot.Delivered+"/"+sim.Snapshot.Goal);
 }
 private sealed class WithoutColdStove:IChefWorkPolicy
 {
    private readonly IChefWorkPolicy source;
    public WithoutColdStove(IChefWorkPolicy source){this.source=source;}
    public string Version=>source.Version+"-diagnostic-no-cold-stove";
    public bool CanWork(ChefDefinition c,ChefSkill op,bool hot)=>!(c.Skills==ChefSkill.Cold&&op==ChefSkill.Stove)&&source.CanWork(c,op,hot);
    public int DurationTenths(ChefDefinition c,ChefSkill op,bool hot)=>source.DurationTenths(c,op,hot);
 }
}
