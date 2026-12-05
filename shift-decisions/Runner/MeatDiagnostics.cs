#if !BASELINE
using System.Text.Json;
using RHK.Application;
using RHK.Orders;
namespace RHK.ShiftDecisions;
public static class MeatDiagnostics
{
 public static void Run(string output)
 {
  var results=new List<object>();Directory.CreateDirectory(output+"/meat-inputs");
  foreach(var file in Directory.GetFiles(output+"/inputs","*.json").OrderBy(x=>x))
  {
   var original=JsonSerializer.Deserialize<InputCase>(File.ReadAllText(file),DataJson.Options);if(original.shift!=5)continue;
   foreach(int carry in new[]{0,3})
   {
    var input=original.Clone();input.id+="-mixed-meat-carry"+carry;input.kind="explicit-synthetic-meat-diagnostic";input.menu=new[]{"salad","sandwich","burger"};input.initialStock=input.initialStock.Where(s=>s.ingredient!="meat").Append(new StockInput("kitchen","meat",carry)).ToArray();
    input.demand=CampaignScenarios.Generate(5,input.seed,input.menu).Select(d=>new DemandInput(d.Id,d.AtTick,d.RecipeId,d.ServingTargetId)).ToArray();
    input.cart=input.demand.SelectMany(request=>PlanningRecipes.All.Single(r=>r.Id==request.recipe).Ingredients.Select(i=>new{i.IngredientId,i.Quantity})).GroupBy(x=>x.IngredientId).Select(g=>new StockInput("kitchen",g.Key,Math.Min(g.Key=="meat"?CampaignScenarios.MeatPurchaseLimit(5):int.MaxValue,Math.Max(0,g.Sum(x=>x.Quantity)-input.initialStock.Where(s=>s.ingredient==g.Key).Sum(s=>s.quantity))))).Where(s=>s.quantity>0).ToArray();
    File.WriteAllText(output+"/meat-inputs/"+input.id+".json",DataJson.Write(input));
    foreach(var name in new[]{"none","earliest","reactive","close-hot"}){var tactic=new Tactic(name);var result=Measurements.Independent(input,name,RHK.Staff.StaffRoster.BalanceVersion,"decision-experiment-final",s=>new ShiftSimulation(s),tactic:tactic.Step);results.Add(new{carryMeat=carry,result,interventions=tactic.Commands});}
   }
  }
  File.WriteAllLines(output+"/meat-results.jsonl",results.Select(x=>JsonSerializer.Serialize(x,new JsonSerializerOptions(DataJson.Options){WriteIndented=false})));Console.WriteLine("MEAT "+results.Count);
 }
}
#endif

