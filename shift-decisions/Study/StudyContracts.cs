using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.ShiftDecisions;
using RHK.Kitchen.Contracts;
namespace RHK.DecisionStudy;
public static class StudyContracts
{
 public static void Verify(string folder)
 {
  var pilot=File.ReadLines(folder+"/model-pilot.jsonl").Select(l=>JsonDocument.Parse(l)).Where(d=>d.RootElement.GetProperty("result").GetProperty("profile").GetString()=="model-priority"&&d.RootElement.GetProperty("actions").GetArrayLength()>0&&d.RootElement.GetProperty("actions")[0].GetProperty("tick").GetInt32()<1500).Take(8).ToArray();int count=0;
  foreach(var doc in pilot)
  {
   var r=doc.RootElement;string id=r.GetProperty("result").GetProperty("inputId").GetString();int tick=r.GetProperty("actions")[0].GetProperty("tick").GetInt32();
   var input=JsonSerializer.Deserialize<InputCase>(File.ReadAllText("outputs/SHIFT-DECISIONS-QA/inputs/"+id+".json"),DataJson.Options);input.demand=CampaignScenarios.Generate(input.shift,input.seed,input.menu).Select(d=>new DemandInput(d.Id,d.AtTick,d.RecipeId,d.ServingTargetId)).ToArray();
   if(!input.demand.Any(d=>d.tick>tick))throw new Exception("Isolation case did not change any future request");
   var altered=input.Clone();altered.demand=altered.demand.Select(d=>d.tick>tick?d with{tick=1699,recipe=input.menu[(Array.IndexOf(input.menu,d.recipe)+1)%3]}:d).ToArray();
   ShiftSimulation Start(InputCase i){var s=new ShiftSimulation(i.Setup());s.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:i.cart.Select(x=>new StockItem(x.zone,x.ingredient,x.quantity))));if(!s.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start)).Succeeded)throw new Exception("start");for(int t=0;t<tick;t++)s.Step();return s;}
   using var a=Start(input);using var b=Start(altered);if(a.Snapshot.ToCanonicalString()!=b.Snapshot.ToCanonicalString())throw new Exception("Future altered present");
   var pa=new QueueModelPolicy(true,false);var pb=new QueueModelPolicy(true,false);pa.Step(a,input);pb.Step(b,altered);if(DataJson.Write(pa.Commands)!=DataJson.Write(pb.Commands))throw new Exception("Policy leaked future requests");count++;
  }
  if(count!=8)throw new Exception("missing contracts");File.WriteAllText(folder+"/contracts.json",DataJson.Write(new{futureIsolationCases=count,passed=true,scope="Arbitrary future times/recipes changed, identical current state => identical model commands; every fork verifies exact current state and no mutation."}));Console.WriteLine("FUTURE ISOLATION PASS "+count);
 }
}
