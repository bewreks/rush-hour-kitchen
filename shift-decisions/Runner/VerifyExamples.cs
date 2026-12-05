#if !BASELINE
using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;
using RHK.Kitchen.Contracts;
namespace RHK.ShiftDecisions;
public static class VerifyExamples
{
 public static void Run(string output)
 {
  int count=0;
  foreach(string file in Directory.GetFiles(output+"/examples","priority-*.json"))
  {
   using var doc=JsonDocument.Parse(File.ReadAllText(file));var d=doc.RootElement;var input=JsonSerializer.Deserialize<InputCase>(d.GetProperty("input").GetRawText(),DataJson.Options);int tick=d.GetProperty("tick").GetInt32();long target=d.GetProperty("target").GetInt64();
   ShiftSnapshot Run(bool priority){using var s=new ShiftSimulation(input.Setup());s.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:input.cart.Select(x=>new StockItem(x.zone,x.ingredient,x.quantity))));if(!s.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start)).Succeeded)throw new Exception("start");while(s.CanAdvance){if(priority&&s.Snapshot.Tick==tick)s.Execute(new ShiftCommand(1,3,ShiftCommandKind.TogglePriority,target.ToString()));s.Step();}return s.Snapshot;}
   var a=Run(false);var b=Run(true);if(a.Orders.Single(o=>o.Id==target).Status!=OrderStatus.Lost||b.Orders.Single(o=>o.Id==target).Status!=OrderStatus.Delivered||a.Money!=d.GetProperty("control").GetProperty("Money").GetInt32()||b.Money!=d.GetProperty("alternative").GetProperty("Money").GetInt32())throw new Exception("counterfactual mismatch "+file);
   if(!a.Orders.Any(o=>o.Id!=target&&o.Status==OrderStatus.Delivered&&b.Orders.Single(x=>x.Id==o.Id).CompletedTick>o.CompletedTick))throw new Exception("missing cost of rescue");count++;
  }
  if(count<3)throw new Exception("missing examples");Console.WriteLine("COUNTERFACTUAL PASS "+count);
 }
}
#endif
