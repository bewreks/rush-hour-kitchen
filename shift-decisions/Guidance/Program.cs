using System.Diagnostics;
using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Economy.Contracts;
using RHK.Orders;
using RHK.ShiftDecisions;
if(args.Contains("--accuracy"))
{
 var accuracyRows=new List<object>();int projected=0,exact=0,delivered=0,falseImpossible=0,falseGreen=0;
 foreach(var file in Directory.GetFiles("outputs/SHIFT-DECISIONS-QA/inputs","*.json").OrderBy(x=>x))
 {
  var source=JsonSerializer.Deserialize<InputCase>(File.ReadAllText(file),DataJson.Options);
  foreach(int tick in new[]{400,800,1100,1500})
  {
   var input=source.Clone();input.demand=input.demand.Where(d=>d.tick<=tick).ToArray();using var sim=new ShiftSimulation(input.Setup());sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:input.cart.Select(s=>new StockItem(s.zone,s.ingredient,s.quantity))));if(!sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start)).Succeeded)throw new Exception("start");while(sim.Snapshot.Tick<tick)sim.Step();var f=new ShiftDecisionEstimator(input.Layout(),PlanningRecipes.All).Estimate(sim.Snapshot);while(sim.CanAdvance)sim.Step();
   foreach(var estimate in f.Orders)
   {
    var actual=sim.Snapshot.Orders.Single(o=>o.Id==estimate.OrderId);bool served=actual.Status==RHK.Orders.Contracts.OrderStatus.Delivered;projected++;if(served){delivered++;if(estimate.EstimatedFinishTick==actual.CompletedTick)exact++;if(estimate.Risk==DecisionRisk.Impossible||estimate.Risk==DecisionRisk.Unavailable)falseImpossible++;}else if(estimate.SlackTicks>=0)falseGreen++;
    accuracyRows.Add(new{source=source.id,tick,order=estimate.OrderId,risk=estimate.Risk.ToString(),estimate.EstimatedFinishTick,estimate.SlackTicks,actual=actual.Status.ToString(),completed=actual.CompletedTick});
   }
  }
 }
 var accuracyResult=new{version=DecisionForecast.Version,scope="Accepted prefix only; all future arrivals removed; no player commands",projected,delivered,exact,falseImpossible,falseGreen,orders=accuracyRows};File.WriteAllText("outputs/DECISION-GUIDANCE-QA/forecast-accuracy.json",DataJson.Write(accuracyResult));Console.WriteLine(DataJson.Write(new{accuracyResult.projected,accuracyResult.delivered,accuracyResult.exact,accuracyResult.falseImpossible,accuracyResult.falseGreen}));if(falseImpossible>0)throw new Exception("False definite impossibility");return;
}
var rows=new List<object>();var times=new List<double>();int forecasts=0,events=0,active=0;long allocated=0;
foreach(var file in Directory.GetFiles("outputs/SHIFT-DECISIONS-QA/inputs","*.json").OrderBy(x=>x))
{
 var input=JsonSerializer.Deserialize<InputCase>(File.ReadAllText(file),DataJson.Options);
 ShiftSimulation Start(){var sim=new ShiftSimulation(input.Setup());var purchase=sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:input.cart.Select(s=>new StockItem(s.zone,s.ingredient,s.quantity))));var start=sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start));if(!purchase.Succeeded||!start.Succeeded)throw new Exception(input.id+":"+purchase.Failure+":"+start.Failure);return sim;}
 using var baseline=Start();while(baseline.CanAdvance)baseline.Step();string expected=DataJson.Hash(baseline.Snapshot.ToCanonicalString());
 using var observed=Start();var estimator=new ShiftDecisionEstimator(input.Layout(),PlanningRecipes.All);
 while(observed.CanAdvance)
 {
  observed.Step();if(observed.Snapshot.Tick%10!=0)continue;var s=observed.Snapshot;string before=s.ToCanonicalString();long memory=GC.GetAllocatedBytesForCurrentThread();var watch=Stopwatch.StartNew();var f=estimator.Estimate(s);watch.Stop();allocated+=GC.GetAllocatedBytesForCurrentThread()-memory;times.Add(watch.Elapsed.TotalMilliseconds);forecasts++;events=Math.Max(events,f.EventsProcessed);active=Math.Max(active,f.Orders.Count);
  if(before!=observed.Snapshot.ToCanonicalString())throw new Exception("Forecast mutated kernel "+input.id);
  if(f.Orders.Any(o=>o.SlackTicks>=0&&o.Risk==DecisionRisk.Impossible))throw new Exception("Invalid risk sign");
 }
 var hash=DataJson.Hash(observed.Snapshot.ToCanonicalString());if(hash!=expected)throw new Exception("Final result changed "+input.id);rows.Add(new{input=input.id,inputHash=input.Fingerprint(),finalHash=hash,delivered=observed.Snapshot.Delivered,money=observed.Snapshot.Money});
}
times.Sort();var result=new{version=DecisionForecast.Version,cases=rows.Count,forecasts,maxEvents=events,maxActiveOrders=active,unchangedFinalStates=true,timing=new{runtime=".NET 8 local powerful desktop; not Web/VM",meanMs=times.Average(),p95Ms=times[(int)(times.Count*.95)],maxMs=times.Max(),meanAllocatedBytes=allocated/forecasts},inputs=rows};Directory.CreateDirectory("outputs/DECISION-GUIDANCE-QA");File.WriteAllText("outputs/DECISION-GUIDANCE-QA/read-only-audit.json",DataJson.Write(result));Console.WriteLine(DataJson.Write(new{result.cases,result.forecasts,result.maxEvents,result.maxActiveOrders,result.unchangedFinalStates,result.timing}));
