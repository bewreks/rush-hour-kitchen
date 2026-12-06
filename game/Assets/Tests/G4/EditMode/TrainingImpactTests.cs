using System;
using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff.Contracts;
namespace RHK.Tests.G4
{
 public sealed class TrainingImpactTests
 {
  static KitchenLayout Layout()=>new KitchenLayout(10,8,new[]{new ZoneDefinition("kitchen",Enumerable.Range(0,8).SelectMany(y=>Enumerable.Range(0,10).Select(x=>new Cell(x,y))),new Cell(2,0))},new[]{new StationPlacement("serving-hatch","kitchen",StationKind.Hatch,new Cell(6,8)),new StationPlacement("fridge","kitchen",StationKind.Fridge,new Cell(6,3),2),new StationPlacement("prep","kitchen",StationKind.Prep,new Cell(1,2)),new StationPlacement("stove","kitchen",StationKind.Stove,new Cell(8,2),3),new StationPlacement("assembly","kitchen",StationKind.Assembly,new Cell(3,5),1)});
  static ShiftSimulation Start()
  {
   var menu=new[]{"salad","burger","soup"};var demand=CampaignScenarios.Generate(1,1,menu);var stock=demand.SelectMany(d=>PlanningRecipes.All.Single(r=>r.Id==d.RecipeId).Ingredients).GroupBy(i=>i.IngredientId).Select(g=>new StockItem("kitchen",g.Key,g.Sum(i=>i.Quantity)));
   var sim=new ShiftSimulation(new ShiftSetup(1,Layout(),menu,new[]{new ChefAssignment("anya","kitchen",new Cell(2,0)),new ChefAssignment("timur","kitchen",new Cell(3,0))},new AttemptCheckpoint(220),demand,recipes:PlanningRecipes.All,catalogVersion:PlanningRecipes.Version,goal:6,demandVersion:CampaignScenarios.Version));Assert.That(sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:stock)).Succeeded,Is.True);Assert.That(sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start)).Succeeded,Is.True);return sim;
  }
  [Test] public void AuthoredFirstShiftHasTwoPressuresAndAnActualCustomerAfterReopening()
  {
   var d=CampaignScenarios.Generate(1,1,new[]{"salad","soup","burger"});CollectionAssert.AreEqual(new[]{100,149,188,192,241,900,932,964,1017,1600},d.Select(x=>x.AtTick));Assert.That(d.Count,Is.EqualTo(10));Assert.That(d.Last().RecipeId,Is.EqualTo("soup"));Assert.That(FirstShiftDemand.Generate(new[]{"salad","soup","burger"}).Select(x=>x.RecipeId),Is.EqualTo(d.Select(x=>x.RecipeId)));Assert.That(d.SelectMany(x=>PlanningRecipes.All.Single(r=>r.Id==x.RecipeId).Ingredients).Sum(i=>i.Quantity*RHK.Economy.EconomyRules.Prices[i.IngredientId]),Is.EqualTo(75));
  }
  [Test] public void FourIdenticalInputBranchesProvePriorityRescueAndStopListRelief()
  {
   var plan=new List<(int tick,ShiftCommandKind kind,string target,bool flag)>();long rescued=0;int opened=0;
   using(var sim=Start())
   {
    var teacher=new ShiftDecisionLesson();var estimator=new ShiftDecisionEstimator(Layout(),PlanningRecipes.All);long sequence=3;
    while(sim.CanAdvance)
    {
     var s=sim.Snapshot;teacher.Observe(new GameSnapshot(GamePage.Service,s,decisions:estimator.Estimate(s)),id=>estimator.Estimate(s,id));var v=teacher.View;
     if(v!=null)
     {
      if(v.Step==DecisionLessonStep.Priority){rescued=v.OrderId;Assert.That(v.BeforeSlack,Is.LessThan(0));Assert.That(v.AfterSlack,Is.GreaterThanOrEqualTo(20));plan.Add((s.Tick,ShiftCommandKind.TogglePriority,v.OrderId.ToString(),false));sim.Execute(new ShiftCommand(1,sequence++,ShiftCommandKind.TogglePriority,v.OrderId.ToString()));}
      else if(v.Step==DecisionLessonStep.StopAdmission||v.Step==DecisionLessonStep.ReopenAdmission){bool close=v.Step==DecisionLessonStep.StopAdmission;plan.Add((s.Tick,ShiftCommandKind.SetRecipeClosed,v.RecipeId,close));sim.Execute(new ShiftCommand(1,sequence++,ShiftCommandKind.SetRecipeClosed,v.RecipeId,close));if(!close){Assert.That(v.Declined,Is.GreaterThan(0));Assert.That(v.QueueNow,Is.LessThan(v.QueueBefore));opened=s.Tick;}}
      else if(v.Step==DecisionLessonStep.PriorityApplied){Assert.That(s.Orders.Single(o=>o.Id==rescued).Status,Is.EqualTo(OrderStatus.Delivered));teacher.Continue();}
      else if(v.Step==DecisionLessonStep.Complete)teacher.Continue();
     }
     sim.Step();
    }
   }
   Assert.That(rescued,Is.GreaterThan(0));Assert.That(opened,Is.LessThan(1600));var results=new Dictionary<string,ShiftSnapshot>();var areas=new Dictionary<string,long>();string beforePin=null;
   foreach(string branch in new[]{"none","priority","stop","both"})using(var sim=Start())
   {
    long sequence=3,area=0;while(sim.CanAdvance){var state=sim.Snapshot;if(state.Tick==plan.First(a=>a.kind==ShiftCommandKind.TogglePriority).tick){if(beforePin==null)beforePin=state.ToCanonicalString();else Assert.That(state.ToCanonicalString(),Is.EqualTo(beforePin),"Identical state before the only priority intervention.");}foreach(var a in plan.Where(a=>a.tick==state.Tick&&(branch=="both"||branch=="priority"&&a.kind==ShiftCommandKind.TogglePriority||branch=="stop"&&a.kind==ShiftCommandKind.SetRecipeClosed)))Assert.That(sim.Execute(new ShiftCommand(1,sequence++,a.kind,a.target,a.flag)).Succeeded,Is.True);if(state.Tick>=900&&state.Tick<1400)area+=state.Orders.Count(o=>o.Status==OrderStatus.Active);sim.Step();}results.Add(branch,sim.Snapshot);areas.Add(branch,area);
   }
   Assert.That(results["none"].Orders.Single(o=>o.Id==rescued).Status,Is.EqualTo(OrderStatus.Lost));Assert.That(results["priority"].Orders.Single(o=>o.Id==rescued).Status,Is.EqualTo(OrderStatus.Delivered));Assert.That(results["priority"].Delivered,Is.GreaterThan(results["none"].Delivered));Assert.That(areas["both"],Is.LessThan(areas["priority"]*.75));Assert.That(results["both"].Orders.Any(o=>o.Status==OrderStatus.Delivered&&results["priority"].Orders.Any(p=>p.Id==o.Id&&p.Status==OrderStatus.Delivered&&p.CompletedTick-o.CompletedTick>=50)),Is.True,"A shared accepted order must actually be served at least5s earlier.");Assert.That(results["both"].StopListDeclined,Is.GreaterThan(0));Assert.That(results["both"].Orders.Single(o=>o.Id==10).Status,Is.EqualTo(OrderStatus.Delivered));Assert.That(results["both"].GoalReached,Is.True);Assert.That(results["both"].Money,Is.GreaterThanOrEqualTo(0));Assert.That(results["priority"].Orders.Select(o=>o.Id).Except(results["both"].Orders.Select(o=>o.Id)).Count(),Is.EqualTo(results["both"].StopListDeclined));
  }
  [Test] public void PreviousWaveSaveMigratesWithoutLosingWalletEquipmentOrHistoricalResults()
  {
   var old=CampaignFixtures.Closed();old.ScenarioVersion="campaign-waves-v1";old.CurrentResult.DemandVersion="campaign-waves-v1";Assert.That(CampaignSaveValidator.TryMigrate(old,out var migrated,out var reason),Is.True,reason);Assert.That(migrated.ScenarioVersion,Is.EqualTo(CampaignScenarios.Version));Assert.That(migrated.Checkpoint.Money,Is.EqualTo(old.Checkpoint.Money));CollectionAssert.AreEqual(old.Checkpoint.Equipment.Select(e=>e.Id),migrated.Checkpoint.Equipment.Select(e=>e.Id));Assert.That(migrated.CurrentResult.DemandVersion,Is.EqualTo("campaign-waves-v1"));Assert.That(migrated.CurrentResult.Money,Is.EqualTo(old.CurrentResult.Money));
  }
 }
}
