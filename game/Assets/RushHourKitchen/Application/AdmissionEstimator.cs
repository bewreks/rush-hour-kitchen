using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;
namespace RHK.Application
{
 /// <summary>Read-only hypothetical arrival now, appended to each eligible chef's queue. No demand/RNG/commands.</summary>
 public sealed class AdmissionEstimator
 {
  readonly ShiftDecisionEstimator queue;readonly Dictionary<string,RecipeDefinition> recipes;readonly SimulationRules rules;
  string key;IReadOnlyList<RecipeAdmissionEstimate> cached;
  public AdmissionEstimator(ShiftDecisionEstimator queue,IEnumerable<RecipeDefinition> recipes,SimulationRules rules=null){this.queue=queue;this.recipes=recipes.ToDictionary(r=>r.Id);this.rules=rules??new SimulationRules();}
  public IReadOnlyList<RecipeAdmissionEstimate> Estimate(ShiftSnapshot s)
  {
   string next=s.Tick/10+"|"+s.Upgrades+"|"+string.Join(";",s.Orders.Where(o=>o.Status==OrderStatus.Active).Select(o=>o.Id+":"+o.Stage+":"+o.AssignedChefId+":"+o.QueueIndex))+"|"+string.Join(";",s.Stock.Select(x=>x.ZoneId+":"+x.IngredientId+":"+x.Available));
   if(next==key)return cached;key=next;var result=new List<RecipeAdmissionEstimate>();
   foreach(var id in s.Menu)
   {
    var recipe=recipes[id];int accepted=s.Orders.Count(o=>o.Status==OrderStatus.Active&&o.RecipeId==id);
    var zones=s.Chefs.Select(c=>c.ZoneId).Distinct().Select(zone=>new{zone,portions=recipe.Ingredients.Min(i=>s.Stock.Where(x=>x.ZoneId==zone&&x.IngredientId==i.IngredientId).Sum(x=>x.Available)/i.Quantity),count=s.Orders.Count(o=>o.Status==OrderStatus.Active&&o.ZoneId==zone)}).Where(z=>z.portions>0).OrderBy(z=>z.count).ThenBy(z=>z.zone,StringComparer.Ordinal).ToArray();
    int portions=zones.Sum(z=>z.portions);string chef=null;int? finish=null;string reason=portions==0?"Нет свободных продуктов":"Не завершится до предела/закрытия";
    foreach(var zone in zones)
    {
     bool reachable=false;
     foreach(var worker in s.Chefs.Where(c=>c.ZoneId==zone.zone))
     {
      long hypothetical=s.Orders.Select(o=>o.Id).DefaultIfEmpty(0).Max()+1;
      int deadline=checked(s.Tick+rules.PatienceTicks),position=s.Orders.Count(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==worker.Id);
      var probe=new OrderSnapshot(hypothetical,id,zone.zone,s.Tick,deadline,-1,-1,OrderStatus.Active,assignedChefId:worker.Id,queueIndex:position,fullPrice:recipe.Price,terminationTick:rules.TerminationTick(deadline));
      var snapshot=new ShiftSnapshot(s.AttemptId,s.Version,s.Tick,s.Phase,s.PauseReasons,s.Money,s.Revenue,s.PurchaseCost,s.FixedCosts,s.Fines,s.Missed,s.PotentialDemand,s.PriorityOrderId,s.Orders.Concat(new[]{probe}),s.Products.Concat(new[]{new ProductSnapshot(hypothetical,ProductLocation.ReservedRaw,null,null,0)}),s.Chefs,s.Tasks,s.Stock,s.Stations,s.Events,s.Goal,s.Menu,s.ClosedRecipes,s.CrewAssignments,s.Upgrades,closeTick:s.CloseTick);
      var estimate=queue.Estimate(snapshot).Orders.Single(o=>o.OrderId==hypothetical);
      if(estimate.Risk==DecisionRisk.Unavailable)continue;reachable=true;
      if(estimate.EstimatedFinishTick.HasValue&&estimate.EstimatedFinishTick<=rules.TerminationTick(deadline)&&(!finish.HasValue||estimate.EstimatedFinishTick<finish)){finish=estimate.EstimatedFinishTick;chef=worker.Id;reason=null;}
     }
     if(reachable)break; // Admission chooses the least-loaded feasible stocked zone, never imports stock.
    }
    result.Add(new RecipeAdmissionEstimate(id,accepted,portions,chef,finish,finish.HasValue?rules.Payment(recipe.Price,s.Tick+rules.PatienceTicks,finish.Value):(int?)null,recipe.Price,s.Tick,reason));
   }
   return cached=Array.AsReadOnly(result.ToArray());
  }
 }
}
