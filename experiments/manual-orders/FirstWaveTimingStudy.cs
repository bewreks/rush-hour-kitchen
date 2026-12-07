using System.Text.Json;
using RHK.Application;
using RHK.Orders;
using RHK.Campaign.Contracts;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using RHK.Staff.Contracts;
static class FirstWaveTimingStudy
{
 public static void Run(string folder)
 {
  var menu=new[]{"burger","salad","soup"};var original=FirstShiftDemand.Generate(menu);var firstSoup=original.First(q=>q.RecipeId=="soup");var rows=new List<object>();
  var room=TutorialKitchen.Create(new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly}.Select(k=>TutorialKitchen.Slots(k.ToString(),k)[0]));
  foreach(int tick in new[]{490,400,350,300})
  {
   var requests=original.Where(q=>q.Id!=firstSoup.Id).Append(new DemandRequest(firstSoup.Id,tick,"soup","serving-hatch")).OrderBy(q=>q.AtTick).ThenBy(q=>q.Id).Select((q,i)=>new DemandRequest(i+1,q.AtTick,q.RecipeId,q.ServingTargetId)).ToArray();
   var stock=requests.Select(q=>PlanningRecipes.All.Single(r=>r.Id==q.RecipeId)).SelectMany(r=>r.Ingredients).GroupBy(i=>i.IngredientId).Select(g=>new StockItem("kitchen",g.Key,g.Sum(i=>i.Quantity))).ToArray();
   var rules=ShiftDemandProfiles.Rules(1);using var sim=new ShiftSimulation(new ShiftSetup(1,room,menu,new[]{new ChefAssignment("anya","kitchen",new Cell(2,0)),new ChefAssignment("timur","kitchen",new Cell(3,0))},new AttemptCheckpoint(500,stock),requests,rules:rules,recipes:PlanningRecipes.All,catalogVersion:PlanningRecipes.Version,demandVersion:ShiftDemandProfiles.Version,goal:6));
   if(!SelfTests.Command(sim,ShiftCommandKind.Start).Succeeded)throw new Exception("Timing start failed");var estimator=new ShiftDecisionEstimator(room,PlanningRecipes.All,rules:rules);var journal=new List<Research.CommandLog>();int? firstRisk=null;
   while(sim.Snapshot.Phase!=ShiftPhase.Closed)
   {
    Research.Decide(sim,sim.Snapshot,0,"manual",journal);var s=sim.Snapshot;
    if(!firstRisk.HasValue&&s.Tick<800&&s.Tick%10==0&&estimator.Estimate(s).Orders.Any(e=>e.SlackTicks<0&&s.Orders.Any(o=>o.Id==e.OrderId&&o.AssignedChefId!=null&&o.Status==OrderStatus.Active)))firstRisk=s.Tick;
    if(!sim.Step())throw new Exception("Timing pause");
   }
   var result=sim.Snapshot;rows.Add(new{soupAtSeconds=tick/10.0,firstRiskSeconds=firstRisk/10.0,result.OnTimeDelivered,result.AfterHoursDelivered,result.LateDelivered,result.LateFines,result.Lost,result.GoalReached,firstSoup=result.Orders.Where(o=>o.ArrivalTick==tick&&o.RecipeId=="soup").Select(o=>new{o.Id,o.DeadlineTick,o.CompletedTick,o.Paid,o.Status})});
  }
  File.WriteAllText(Path.Combine(folder,"first-wave-timing.json"),JsonSerializer.Serialize(new{version=FirstShiftDemand.Version,lateWindowTicks=SimulationRules.DefaultLateWindowTicks,closeTick=ShiftDemandProfiles.CloseTick(1),finishAfterClose=ShiftDemandProfiles.Rules(1).FinishAcceptedAfterClose,appliedSoupSeconds=firstSoup.AtTick/10.0,policy="immediate manual assignment, price/work queue priority; no stop-list; forecast reads accepted work only",rows},new JsonSerializerOptions{WriteIndented=true}));
  Console.WriteLine(JsonSerializer.Serialize(rows));
 }
}
