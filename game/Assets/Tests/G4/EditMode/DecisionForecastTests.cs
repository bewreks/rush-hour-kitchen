using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Persistence;
using RHK.Staff.Contracts;
namespace RHK.Tests.G4
{
 public sealed class DecisionForecastTests
 {
  static KitchenLayout Layout()=>new KitchenLayout(10,8,new[]{new ZoneDefinition("zone",Enumerable.Range(0,8).SelectMany(y=>Enumerable.Range(0,10).Select(x=>new Cell(x,y))),new Cell(2,6))},new[]{new StationPlacement("fridge","zone",StationKind.Fridge,new Cell(0,6)),new StationPlacement("prep","zone",StationKind.Prep,new Cell(0,2)),new StationPlacement("stove","zone",StationKind.Stove,new Cell(4,6)),new StationPlacement("assembly","zone",StationKind.Assembly,new Cell(4,1)),new StationPlacement("hatch","zone",StationKind.Hatch,new Cell(6,8))});
  static ShiftSimulation Kernel(string recipe,UpgradeFlags upgrades=UpgradeFlags.None)=>new ShiftSimulation(new ShiftSetup(1,Layout(),new[]{"salad","burger","soup"},new[]{new ChefAssignment("timur","zone",new Cell(4,5)),new ChefAssignment("vera","zone",new Cell(3,5))},new AttemptCheckpoint(220,new[]{"vegetables","greens","bun","meat","broth","cheese"}.Select(id=>new StockItem("zone",id,20)),upgrades),new[]{new DemandRequest(1,1,recipe)},recipes:PlanningRecipes.All,catalogVersion:PlanningRecipes.Version,goal:1,demandVersion:CampaignScenarios.Version));
  static ShiftSnapshot Queue(KitchenLayout layout,OrderSnapshot[] orders,ChefSnapshot[] chefs=null,TaskSnapshot[] tasks=null,int tick=0,uint seed=1)=>new ShiftSnapshot(1,"forecast-test",tick,ShiftPhase.Running,PauseReason.None,220,0,0,0,0,0,orders.Length,0,orders,orders.Select(o=>new ProductSnapshot(o.Id,ProductLocation.Buffer,"fridge",null,0)),chefs??new[]{new ChefSnapshot("timur","zone",layout.Stations.Single(s=>s.Id=="fridge").Access,0,IdleReason.None)},tasks??Array.Empty<TaskSnapshot>(),Array.Empty<StockBalance>(),layout.Stations,Array.Empty<SimulationEvent>(),1,menu:new[]{"salad","burger","soup"},seed:seed);
  static string Canonical(DecisionForecast f)=>string.Join(";",f.Orders.Select(o=>$"{o.OrderId}:{o.MinimumRemainingTicks}:{o.EstimatedFinishTick}:{o.SlackTicks}:{o.Risk}"))+"/"+string.Join(";",f.Workloads.Select(w=>$"{w.ZoneId}:{w.Kind}:{w.WorkTicks}:{w.PendingOperations}:{w.MinimumDrainTicks}"));
  [TestCase("salad",UpgradeFlags.None)] [TestCase("burger",UpgradeFlags.None)] [TestCase("soup",UpgradeFlags.SharpKnife|UpgradeFlags.PowerfulBurner|UpgradeFlags.Assembly|UpgradeFlags.Training)]
  public void SingleOrderForecastMatchesRealNoFutureDeliveryFromMovingAndWorkingSnapshots(string recipe,UpgradeFlags flags)
  {
   using(var sim=Kernel(recipe,flags))
   {
    var start=sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.Start));Assert.That(start.Succeeded,Is.True,start.Failure+":"+start.Detail);var estimator=new ShiftDecisionEstimator(Layout(),PlanningRecipes.All);var predictions=new System.Collections.Generic.List<OrderDecisionEstimate>();bool moving=false,working=false;
    while(sim.CanAdvance&&sim.Snapshot.Delivered==0){sim.Step();var s=sim.Snapshot;if(s.Orders.All(o=>o.Status!=OrderStatus.Active))continue;if(s.Tick%7!=0&&s.Tick!=1)continue;string before=s.ToCanonicalString();var f=estimator.Estimate(s);Assert.That(Canonical(estimator.Estimate(s)),Is.EqualTo(Canonical(f)));Assert.That(sim.Snapshot.ToCanonicalString(),Is.EqualTo(before));predictions.Add(f.Orders.Single());moving|=s.Tasks.Any(t=>t.Phase!=TaskPhase.Working);working|=s.Tasks.Any(t=>t.Phase==TaskPhase.Working);Assert.That(f.EventsProcessed,Is.LessThan(256));}
    Assert.That(sim.Snapshot.Delivered,Is.EqualTo(1));int finish=sim.Snapshot.Orders.Single().CompletedTick;Assert.That(moving&&working,Is.True);Assert.That(predictions,Is.Not.Empty);foreach(var p in predictions){Assert.That(p.EstimatedFinishTick,Is.EqualTo(finish));Assert.That(p.MinimumRemainingTicks,Is.LessThanOrEqualTo(finish));}
   }
  }
  [Test] public void PriorityChangesForecastButNeverMutatesOrdersOrAssignedWorkAndDoesNotReadSeed()
  {
   var layout=Layout();var orders=new[]{new OrderSnapshot(1,"salad","zone",0,650,0,0,OrderStatus.Active),new OrderSnapshot(2,"salad","zone",1,651,0,0,OrderStatus.Active)};var s=Queue(layout,orders);var estimator=new ShiftDecisionEstimator(layout,PlanningRecipes.All);string before=s.ToCanonicalString();var normal=estimator.Estimate(s);var pin=estimator.Estimate(s,2);Assert.That(pin.Orders.Single(o=>o.OrderId==2).EstimatedFinishTick,Is.LessThan(normal.Orders.Single(o=>o.OrderId==2).EstimatedFinishTick));Assert.That(s.ToCanonicalString(),Is.EqualTo(before));Assert.That(Canonical(estimator.Estimate(Queue(layout,orders,seed:999))),Is.EqualTo(Canonical(normal)));
  }
  [Test] public void CurrentTaskIsNotPreemptedAndItsRemainingTimeAppearsInWorkload()
  {
   var layout=Layout();var order=new OrderSnapshot(1,"soup","zone",0,650,0,1,OrderStatus.Active);var chef=new ChefSnapshot("timur","zone",layout.Stations.Single(s=>s.Id=="stove").Access,1,IdleReason.None);var task=new TaskSnapshot(1,1,"timur","stove",TaskKind.Work,TaskPhase.Working,10,130,0,0,new[]{chef.Position});var s=Queue(layout,new[]{order},new[]{chef},new[]{task},tick:100);var estimator=new ShiftDecisionEstimator(layout,PlanningRecipes.All);var a=estimator.Estimate(s);Assert.That(a.Workloads.Single(w=>w.Kind==StationKind.Stove).WorkTicks,Is.EqualTo(30));Assert.That(Canonical(estimator.Estimate(s,1)),Is.EqualTo(Canonical(a)));
  }
  [Test] public void ExpiredButNonPreemptibleWorkStillOccupiesStation()
  {
   var layout=Layout();var chef=new ChefSnapshot("timur","zone",layout.Stations.Single(s=>s.Id=="stove").Access,1,IdleReason.None);var task=new TaskSnapshot(1,1,"timur","stove",TaskKind.Work,TaskPhase.Working,10,130,0,0,new[]{chef.Position});var s=Queue(layout,new[]{new OrderSnapshot(1,"soup","zone",0,90,90,1,OrderStatus.Lost)},new[]{chef},new[]{task},100);var f=new ShiftDecisionEstimator(layout,PlanningRecipes.All).Estimate(s);Assert.That(f.Orders,Is.Empty);Assert.That(f.Workloads.Single(w=>w.Kind==StationKind.Stove).WorkTicks,Is.EqualTo(30));
  }
  [Test] public void MinimumLowerBoundMarksImpossibleButExactDeadlineRemainsSuccess()
  {
   var layout=Layout();var hatch=layout.Stations.Single(s=>s.Id=="hatch");var chef=new ChefSnapshot("timur","zone",hatch.Access,1,IdleReason.None);var task=new TaskSnapshot(1,1,"timur","hatch",TaskKind.Serve,TaskPhase.Working,95,105,0,0,new[]{chef.Position});
   foreach(int deadline in new[]{104,105}){var s=Queue(layout,new[]{new OrderSnapshot(1,"salad","zone",0,deadline,0,2,OrderStatus.Active)},new[]{chef},new[]{task},100);var f=new ShiftDecisionEstimator(layout,PlanningRecipes.All).Estimate(s).Orders.Single();Assert.That(f.Risk,Is.EqualTo(deadline==105?DecisionRisk.Tight:DecisionRisk.Impossible));Assert.That(f.SlackTicks,Is.EqualTo(deadline-105));}
  }
  [Test] public void AnotherZonesChefOrStationCannotSupplyMissingChain()
  {
   var layout=Layout();var s=Queue(layout,new[]{new OrderSnapshot(1,"soup","zone",0,650,0,1,OrderStatus.Active)},new[]{new ChefSnapshot("timur","other",new Cell(2,6),0,IdleReason.None)});Assert.That(new ShiftDecisionEstimator(layout,PlanningRecipes.All).Estimate(s).Orders.Single().Risk,Is.EqualTo(DecisionRisk.Unavailable));
  }
  [TestCase(2,1,240,240)] [TestCase(2,2,288,144)] [TestCase(1,2,288,288)] public void WorkloadCapacityRequiresBothStationsAndCompatibleChefs(int stations,int chefs,int work,int drain)
  {var load=new StationWorkload("zone",StationKind.Stove,stations,chefs,2,work);Assert.That(load.MinimumDrainTicks,Is.EqualTo(drain));}
  [Test] public void LessonDemonstratesDeadlineVersusSlackAndStopListTradeoffWithoutCampaignCommands()
  {var lesson=DecisionLessonExample.Create();Assert.That(lesson.SoupWorkTicks,Is.EqualTo(120));Assert.That(lesson.BurgerWorkTicks,Is.EqualTo(100));Assert.That(lesson.DefaultServed,Is.EqualTo(1));Assert.That(lesson.PriorityServed,Is.EqualTo(2));Assert.That(lesson.SoupDeadlineTicks,Is.LessThan(lesson.BurgerDeadlineTicks));Assert.That(lesson.ExistingWorkTicks,Is.EqualTo(220));Assert.That(lesson.OpenWorkTicks,Is.EqualTo(340));Assert.That(lesson.FutureSoupPrice,Is.EqualTo(20));}
  [TestCase(false)] [TestCase(true)] public async Task FirstShiftLessonPausesAt35SecondsAndDismissalPreservesOtherPauseReasons(bool skip)
  {
   var save=CampaignFixtures.Initial();save.TutorialCompleted=5;var codec=new JsonCampaignSaveCodec();var repo=new MemoryCampaignRepository{Primary=codec.Encode(save)};
   using(var c=new CampaignController(repo,codec))
   {
    Assert.That((await c.InitializeAsync(CancellationToken.None)).Succeeded,Is.True);
    async Task Act(GameActionKind kind,GamePage page=GamePage.MainMenu){var r=await c.ExecuteAsync(new GameAction(kind,page:page),CancellationToken.None);Assert.That(r.Succeeded,Is.True,kind+":"+r.Detail);}
    await Act(GameActionKind.Navigate,GamePage.Menu);if(skip)await Act(GameActionKind.SkipTutorial);await Act(GameActionKind.Navigate,GamePage.Shopping);await Act(GameActionKind.ForecastCart);await Act(GameActionKind.BuyCart);await Act(GameActionKind.Navigate,GamePage.Kitchen);await Act(GameActionKind.Start);
    c.CurrentSession.AdvanceElapsedMilliseconds(0);for(int i=1;i<=350;i++)c.CurrentSession.AdvanceElapsedMilliseconds(100);
    var s=c.CurrentSession.Snapshot;if(skip){Assert.That(s.Campaign.DecisionLesson,Is.Null);Assert.That(s.Shift.PauseReasons.HasFlag(PauseReason.Tutorial),Is.False);return;}Assert.That(s.Shift.Tick,Is.EqualTo(350));Assert.That(s.Campaign.DecisionLesson,Is.Not.Null);Assert.That(s.Shift.PauseReasons.HasFlag(PauseReason.Tutorial),Is.True);c.CurrentSession.AdvanceElapsedMilliseconds(40000);Assert.That(c.CurrentSession.Snapshot.Shift.Tick,Is.EqualTo(350));
    await Act(GameActionKind.LoseFocus);await Act(GameActionKind.OpenSettings);int money=s.Shift.Money;await Act(GameActionKind.DismissDecisionLesson);Assert.That(c.CurrentSession.Snapshot.Shift.PauseReasons,Is.EqualTo(PauseReason.Focus|PauseReason.Settings));Assert.That(c.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(money));Assert.That(c.CurrentSession.Snapshot.Campaign.DecisionLesson,Is.Null);
    await Act(GameActionKind.CloseSettings);await Act(GameActionKind.Resume);c.CurrentSession.AdvanceElapsedMilliseconds(40100);Assert.That(c.CurrentSession.Snapshot.Campaign.DecisionLesson,Is.Null);
   }
  }
 }
}
