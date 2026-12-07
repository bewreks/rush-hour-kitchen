using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff.Contracts;
using System.Text.Json;
static class TrainingRoomStudy
{
 public static void Run(string folder)
 {
  var results=new List<object>();int legal=0;var kinds=new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly};
  if(kinds.Any(k=>TutorialKitchen.Slots(k.ToString(),k).Count!=1))throw new Exception("Each teaching station must have exactly one placement and rotation");
  for(int mask=0;mask<1;mask++)
  {
   var tools=kinds.Select((k,i)=>TutorialKitchen.Slots(k.ToString(),k)[0]).ToArray();var room=TutorialKitchen.Create(tools);
   if(room.Stations.Any(s=>!PlacementRules.Validate(room,s).Allowed))continue;
   legal++;var menu=new[]{"burger","salad","soup"};var demand=CampaignScenarios.Generate(1,1,menu);
   var stock=demand.Select(q=>PlanningRecipes.All.Single(r=>r.Id==q.RecipeId)).SelectMany(r=>r.Ingredients).GroupBy(i=>i.IngredientId).Select(g=>new StockItem("kitchen",g.Key,g.Sum(i=>i.Quantity))).ToArray();
   using var sim=new ShiftSimulation(new ShiftSetup(1,room,menu,new[]{new ChefAssignment("anya","kitchen",new Cell(2,0)),new ChefAssignment("timur","kitchen",new Cell(3,0))},new AttemptCheckpoint(500,stock),demand,rules:ShiftDemandProfiles.Rules(1),recipes:PlanningRecipes.All,catalogVersion:PlanningRecipes.Version,demandVersion:ShiftDemandProfiles.Version));
   var start=SelfTests.Command(sim,ShiftCommandKind.Start);if(!start.Succeeded)throw new Exception("Training layout "+mask+" cannot start "+start.Failure+":"+start.Detail);
   var journal=new List<Research.CommandLog>();int guard=0;
   while(sim.Snapshot.Phase!=ShiftPhase.Closed&&guard++<2500){Research.Decide(sim,sim.Snapshot,0,"manual",journal);if(!sim.Step())throw new Exception("unexpected pause");}
   var s=sim.Snapshot;int onTime=s.Orders.Count(o=>o.Status==OrderStatus.Delivered&&o.CompletedTick<=o.DeadlineTick);
   results.Add(new{mask,onTime,s.Delivered,s.Lost,s.Tick,orders=s.Orders.Count,placements=tools.Select(t=>new{id=t.Id,x=t.Anchor.X,y=t.Anchor.Y,r=t.Rotation})});
   if(s.Phase!=ShiftPhase.Closed||onTime<6||s.Orders.Count!=10||s.Tick<demand.Max(d=>d.AtTick)||(s.Tick<1800||s.Tick>2400))throw new Exception("Training room "+mask+" failed: onTime="+onTime+" tick="+s.Tick);
  }
  if(legal!=1)throw new Exception("No legal training layouts");File.WriteAllText(Path.Combine(folder,"training-room-layouts-"+(SimulationRules.DefaultLateWindowTicks==0?"ordinary":"linear")+".json"),JsonSerializer.Serialize(new{legal,policy="immediate manual assignment, price/work queue priority; no stop-list",results},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("Training legal layouts passed: "+legal);
 }
}
