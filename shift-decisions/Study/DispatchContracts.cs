using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.ShiftDecisions;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
namespace RHK.DecisionStudy;
public static class DispatchContracts
{
 public static void Run(string folder)
 {
  var results=new List<object>();
  foreach(string file in Directory.GetFiles("outputs/SHIFT-DECISIONS-QA/inputs","*shift-1-s1-*-sonya+timur-ordinal.json"))
  {
   var original=JsonSerializer.Deserialize<InputCase>(File.ReadAllText(file),DataJson.Options);
   foreach(bool swap in new[]{false,true})
   {
    var input=original.Clone();if(swap){var a=input.crew[0];var b=input.crew[1];input.crew=new[]{a with{x=b.x,y=b.y},b with{x=a.x,y=a.y}};}
    input.demand=CampaignScenarios.Generate(input.shift,input.seed,input.menu).Select(d=>new DemandInput(d.Id,d.AtTick,d.RecipeId,d.ServingTargetId)).ToArray();
    using var sim=new ShiftSimulation(input.Setup());sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:input.cart.Select(s=>new StockItem(s.zone,s.ingredient,s.quantity))));if(!sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start)).Succeeded)throw new Exception("start");
    while(sim.CanAdvance&&sim.Snapshot.Tasks.Count==0)sim.Step();var s0=sim.Snapshot;var task=s0.Tasks.First();
    var routes=input.crew.Select(c=>new{c.id,spawn=new[]{c.x,c.y},paths=s0.Stations.Where(st=>st.Kind==StationKind.Fridge).Select(st=>new{station=st.Id,cells=KitchenNavigation.FindPath(input.Layout(),c.zone,new RHK.Core.Cell(c.x,c.y),st.Access).Count-1})});
    results.Add(new{input=input.id,swap,firstRecipe=s0.Orders.First().RecipeId,firstChef=task.ChefId,operation=task.Kind.ToString(),routes});
   }
  }
  if(results.Count!=4)throw new Exception("expected two layouts and position swaps");File.WriteAllText(folder+"/first-assignment.json",DataJson.Write(results));Console.WriteLine(DataJson.Write(results));
 }
}
