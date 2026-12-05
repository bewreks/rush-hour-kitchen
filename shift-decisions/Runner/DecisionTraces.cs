#if !BASELINE
using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
namespace RHK.ShiftDecisions;
public static class DecisionTraces
{
 public static void Run(string output)
 {
  var ids=new[]{"official-shift-4-s4-dispersed-lev+sonya-ordinal","official-shift-6-s6-dispersed-anya+sonya-ordinal","official-shift-3-s19-dispersed-anya+timur-ordinal"};
  foreach(string id in ids)
  {
   var input=JsonSerializer.Deserialize<InputCase>(File.ReadAllText(output+"/inputs/"+id+".json"),DataJson.Options);input.demand=CampaignScenarios.Generate(input.shift,input.seed,input.menu).Select(d=>new DemandInput(d.Id,d.AtTick,d.RecipeId,d.ServingTargetId)).ToArray();
   foreach(string tacticName in new[]{"none","reactive","close-hot"})
   {
    var frames=new List<object>();var tactic=new Tactic(tacticName);
    using var sim=new ShiftSimulation(input.Setup());sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:input.cart.Select(s=>new StockItem(s.zone,s.ingredient,s.quantity))));if(!sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start)).Succeeded)throw new Exception("invalid trace input");
    while(sim.CanAdvance)
    {
     var s=sim.Snapshot;
     if(s.Tick%50==0){var active=s.Orders.Where(o=>o.Status==OrderStatus.Active).ToArray();frames.Add(new{tick=s.Tick,active=active.Length,unclaimed=active.Count(o=>!s.Tasks.Any(t=>t.OrderId==o.Id)),delivered=s.Delivered,lost=s.Lost,stopDeclined=s.StopListDeclined,otherMissed=s.OtherMissed,remainingMeat=s.Stock.Where(x=>x.IngredientId=="meat").Sum(x=>x.Available),prep=active.Count(o=>o.Stage>=0&&o.Stage<PlanningRecipes.All.Single(r=>r.Id==o.RecipeId).Steps.Count&&PlanningRecipes.All.Single(r=>r.Id==o.RecipeId).Steps[o.Stage].Station==StationKind.Prep),stove=active.Count(o=>o.Stage>=0&&o.Stage<PlanningRecipes.All.Single(r=>r.Id==o.RecipeId).Steps.Count&&PlanningRecipes.All.Single(r=>r.Id==o.RecipeId).Steps[o.Stage].Station==StationKind.Stove)});}
     tactic.Step(sim,input);sim.Step();
    }
    Directory.CreateDirectory(output+"/examples");File.WriteAllText(output+"/examples/"+id+"-"+tacticName+".json",DataJson.Write(new{input,tactic=tacticName,frames,interventions=tactic.Commands,final=sim.Snapshot,events=sim.Snapshot.Events}));
   }
  }
  Console.WriteLine("TRACES 9");
 }
}
#endif
