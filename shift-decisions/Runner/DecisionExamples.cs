#if !BASELINE
using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;
namespace RHK.ShiftDecisions;
public static class DecisionExamples
{
 static ShiftSimulation Start(InputCase input){var s=new ShiftSimulation(input.Setup());s.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:input.cart.Select(x=>new RHK.Kitchen.Contracts.StockItem(x.zone,x.ingredient,x.quantity))));if(!s.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start)).Succeeded)throw new Exception("invalid example input");return s;}
 public static void Run(string output,string only)
 {
  Directory.CreateDirectory(output+"/examples");int found=0,trials=0;
  foreach(var file in Directory.GetFiles(output+"/inputs","*.json").OrderBy(x=>x))
  {
   var input=JsonSerializer.Deserialize<InputCase>(File.ReadAllText(file),DataJson.Options);if(only!=null&&!input.id.Contains(only))continue;
   if(only==null&&input.shift!=4&&input.shift!=6)continue;
   input.demand=CampaignScenarios.Generate(input.shift,input.seed,input.menu).Select(d=>new DemandInput(d.Id,d.AtTick,d.RecipeId,d.ServingTargetId)).ToArray();
   using var control=Start(input);var decisions=new List<(int tick,long target,ShiftSnapshot snapshot)>();var queue=new List<object>();
   while(control.CanAdvance){var s=control.Snapshot;if(s.Tick%100==0){var active=s.Orders.Where(o=>o.Status==OrderStatus.Active).ToArray();queue.Add(new{tick=s.Tick,active=active.Length,unclaimed=active.Count(o=>!s.Tasks.Any(t=>t.OrderId==o.Id))});if(active.Length>=2)foreach(var o in active.Where(o=>!s.Tasks.Any(t=>t.OrderId==o.Id)&&o.WaitReason!=OrderWaitReason.Deadline&&o.WaitReason!=OrderWaitReason.Unavailable))decisions.Add((s.Tick,o.Id,s));}control.Step();}
   foreach(var d in decisions.Where(d=>control.Snapshot.Orders.Single(o=>o.Id==d.target).Status==OrderStatus.Lost))
   {
    trials++;using var alternative=Start(input);while(alternative.Snapshot.Tick<d.tick)alternative.Step();if(alternative.Snapshot.ToCanonicalString()!=d.snapshot.ToCanonicalString())throw new Exception("Replay before decision mismatch");alternative.Execute(new ShiftCommand(1,3,ShiftCommandKind.TogglePriority,d.target.ToString()));while(alternative.CanAdvance)alternative.Step();
    if(alternative.Snapshot.Orders.Single(o=>o.Id==d.target).Status!=OrderStatus.Delivered)continue;
    var effects=control.Snapshot.Orders.Select(o=>{var a=alternative.Snapshot.Orders.Single(x=>x.Id==o.Id);return new{order=o.Id,recipe=o.RecipeId,before=o.Status.ToString(),after=a.Status.ToString(),beforeTick=o.CompletedTick,afterTick=a.CompletedTick,delayTicks=a.CompletedTick-o.CompletedTick};}).ToArray();
    if(!effects.Any(e=>e.order!=d.target&&(e.after=="Lost"&&e.before=="Delivered"||e.after=="Delivered"&&e.before=="Delivered"&&e.delayTicks>0)))continue;
    found++;File.WriteAllText(output+"/examples/priority-"+found+".json",DataJson.Write(new{input,tick=d.tick,target=d.target,before=d.snapshot,command=new{kind="TogglePriority",target=d.target},control=new{control.Snapshot.Delivered,control.Snapshot.Lost,control.Snapshot.Money},alternative=new{alternative.Snapshot.Delivered,alternative.Snapshot.Lost,alternative.Snapshot.Money},effects,queue,controlEvents=control.Snapshot.Events,alternativeEvents=alternative.Snapshot.Events}));Console.WriteLine("EXAMPLE "+found+" "+input.id+" tick "+d.tick+" order "+d.target);if(found>=3)return;
   }
   Console.WriteLine("SEARCH "+input.id+" trials="+trials);
  }
  Console.WriteLine("FOUND "+found+" trials="+trials);
 }
}
#endif



