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
  static ShiftSnapshot Queue(KitchenLayout layout,OrderSnapshot[] orders,ChefSnapshot[] chefs=null,TaskSnapshot[] tasks=null,int tick=0,uint seed=1,long priority=0)=>new ShiftSnapshot(1,"forecast-test",tick,ShiftPhase.Running,PauseReason.None,220,0,0,0,0,0,orders.Length,priority,orders,orders.Select(o=>new ProductSnapshot(o.Id,ProductLocation.Buffer,"fridge",null,0)),chefs??new[]{new ChefSnapshot("timur","zone",layout.Stations.Single(s=>s.Id=="fridge").Access,0,IdleReason.None)},tasks??Array.Empty<TaskSnapshot>(),Array.Empty<StockBalance>(),layout.Stations,Array.Empty<SimulationEvent>(),1,menu:new[]{"salad","burger","soup"},seed:seed);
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
  [Test] public void ComfortableOrdersDoNotPretendToNeedARescue()
  {
   var layout=Layout();var orders=new[]{new OrderSnapshot(1,"salad","zone",0,650,0,0,OrderStatus.Active),new OrderSnapshot(2,"soup","zone",0,650,0,0,OrderStatus.Active)};var state=Queue(layout,orders,priority:1);string before=state.ToCanonicalString();var lesson=new ShiftDecisionLesson();lesson.Observe(new GameSnapshot(GamePage.Service,state,decisions:new ShiftDecisionEstimator(layout,PlanningRecipes.All).Estimate(state)));Assert.That(lesson.View,Is.Null);Assert.That(state.ToCanonicalString(),Is.EqualTo(before));
  }
  static CampaignSave LessonSave()
  {
   var save=CampaignFixtures.Initial();foreach(var st in save.Plan.Stations){if(st.Kind==0){st.X=6;st.Y=3;st.Rotation=2;}if(st.Kind==1){st.X=1;st.Y=2;st.Rotation=0;}if(st.Kind==2){st.X=8;st.Y=2;st.Rotation=3;}if(st.Kind==3){st.X=3;st.Y=5;st.Rotation=1;}}return save;
  }
  [TestCase("anya")] public async Task LessonUsesRealOrdersPriorityAndAdmissionAndFinishesWithRecipeOpen(string chef)
  {
   var save=LessonSave();save.TutorialCompleted=5;save.Plan.Crew[0].ChefId=chef;save.Plan.ConfirmedCrew[0].ChefId=chef;var codec=new JsonCampaignSaveCodec();var repo=new MemoryCampaignRepository{Primary=codec.Encode(save)};
   using(var c=new CampaignController(repo,codec))
   {
    Assert.That((await c.InitializeAsync(CancellationToken.None)).Succeeded,Is.True);
    async Task Act(GameAction action){var r=await c.ExecuteAsync(action,CancellationToken.None);Assert.That(r.Succeeded,Is.True,action.Kind+":"+r.Failure+":"+r.Detail);}
    await Act(new GameAction(GameActionKind.Navigate,page:GamePage.Menu));await Act(new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));await Act(new GameAction(GameActionKind.ForecastCart));await Act(new GameAction(GameActionKind.BuyCart));await Act(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));await Act(new GameAction(GameActionKind.Start));c.CurrentSession.AdvanceElapsedMilliseconds(0);
    var seen=new System.Collections.Generic.HashSet<DecisionLessonStep>();int priorityTick=-1,closedTick=-1;string recipe=null;
    for(int count=0;count<2600&&c.CurrentSession.Snapshot.Shift.Phase==ShiftPhase.Running;count++)
    {
     var game=c.CurrentSession.Snapshot;var lesson=game.Campaign.DecisionLesson;
     if(lesson!=null)
     {
      seen.Add(lesson.Step);
      if(lesson.Step==DecisionLessonStep.Priority)
      {
       Assert.That(game.Shift.Orders.Count(o=>o.Status==OrderStatus.Active),Is.GreaterThanOrEqualTo(2));Assert.That(game.Shift.PauseReasons.HasFlag(PauseReason.Tutorial),Is.True);var owned=game.Shift.Tasks.Select(t=>t.Id).ToArray();priorityTick=game.Shift.Tick;
       await Act(new GameAction(GameActionKind.TogglePriority,lesson.OrderId.ToString()));Assert.That(c.CurrentSession.Snapshot.Shift.PriorityOrderId,Is.EqualTo(lesson.OrderId));CollectionAssert.AreEquivalent(owned,c.CurrentSession.Snapshot.Shift.Tasks.Select(t=>t.Id));
      }
      else if(lesson.Step==DecisionLessonStep.PriorityApplied||lesson.Step==DecisionLessonStep.Complete){if(lesson.Step==DecisionLessonStep.PriorityApplied){Assert.That(game.Shift.Orders.Single(o=>o.Id==lesson.OrderId).Status,Is.EqualTo(OrderStatus.Delivered));Assert.That(lesson.AfterSlack,Is.GreaterThanOrEqualTo(0));}await Act(new GameAction(GameActionKind.ContinueDecisionLesson));}
      else if(lesson.Step==DecisionLessonStep.StopAdmission)
      {
       Assert.That(game.Shift.Tick,Is.GreaterThanOrEqualTo(priorityTick+50));closedTick=game.Shift.Tick;recipe=lesson.RecipeId;var orders=game.Shift.Orders.Select(o=>o.Id).ToArray();await Act(new GameAction(GameActionKind.SetRecipeClosed,recipe,flag:true));Assert.That(c.CurrentSession.Snapshot.Shift.ClosedRecipes,Does.Contain(recipe));CollectionAssert.AreEquivalent(orders,c.CurrentSession.Snapshot.Shift.Orders.Select(o=>o.Id));Assert.That(c.CurrentSession.Snapshot.Shift.PauseReasons.HasFlag(PauseReason.Tutorial),Is.False);
      }
      else if(lesson.Step==DecisionLessonStep.ReopenAdmission){Assert.That(lesson.Declined,Is.GreaterThan(0));Assert.That(lesson.QueueNow,Is.LessThan(lesson.QueueBefore));Assert.That(game.Shift.Tick,Is.GreaterThanOrEqualTo(closedTick+30));await Act(new GameAction(GameActionKind.SetRecipeClosed,recipe,flag:false));Assert.That(c.CurrentSession.Snapshot.Shift.ClosedRecipes,Does.Not.Contain(recipe));Assert.That(c.CurrentSession.Snapshot.Campaign.DecisionLesson,Is.Null);Assert.That((c.CurrentSession.Snapshot.Shift.PauseReasons&RHK.Core.PauseReason.Tutorial),Is.EqualTo(RHK.Core.PauseReason.None));}
     }
     c.CurrentSession.AdvanceElapsedMilliseconds(100);
    }
    CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(DecisionLessonStep)).Cast<DecisionLessonStep>().Where(x=>x!=DecisionLessonStep.Complete),seen);Assert.That(c.CurrentSession.Snapshot.Shift.Phase,Is.EqualTo(ShiftPhase.Closed));Assert.That(c.CurrentSession.Snapshot.Campaign.DecisionLesson,Is.Null);
   }
  }
  [TestCase(false)] [TestCase(true)] public async Task SkipClearsOnlyLessonPauseAndExplicitSkipPreventsLiveLesson(bool skipAtStart)
  {
   var save=LessonSave();save.TutorialCompleted=5;var codec=new JsonCampaignSaveCodec();var repo=new MemoryCampaignRepository{Primary=codec.Encode(save)};
   using(var c=new CampaignController(repo,codec))
   {
    await c.InitializeAsync(CancellationToken.None);
    async Task Act(GameActionKind kind,GamePage page=GamePage.MainMenu){var r=await c.ExecuteAsync(new GameAction(kind,page:page),CancellationToken.None);Assert.That(r.Succeeded,Is.True,kind+":"+r.Detail);}
    await Act(GameActionKind.Navigate,GamePage.Menu);if(skipAtStart)await Act(GameActionKind.SkipTutorial);await Act(GameActionKind.Navigate,GamePage.Shopping);await Act(GameActionKind.ForecastCart);await Act(GameActionKind.BuyCart);await Act(GameActionKind.Navigate,GamePage.Kitchen);await Act(GameActionKind.Start);c.CurrentSession.AdvanceElapsedMilliseconds(0);
    int notifications=0;Action<GameSnapshot> changed=_=>notifications++;c.CurrentSession.Changed+=changed;for(int frame=0;frame<60;frame++)c.CurrentSession.AdvanceElapsedMilliseconds(0);c.CurrentSession.Changed-=changed;Assert.That(notifications,Is.Zero,"Unchanged frames must not invalidate the UI read model.");
    for(int tick=0;tick<2400&&c.CurrentSession.Snapshot.Campaign.DecisionLesson==null;tick++)c.CurrentSession.AdvanceElapsedMilliseconds(100);
    var game=c.CurrentSession.Snapshot;if(skipAtStart){Assert.That(game.Campaign.DecisionLesson,Is.Null);Assert.That(game.Shift.Phase,Is.EqualTo(ShiftPhase.Closed));return;}
    Assert.That(game.Campaign.DecisionLesson.Step,Is.EqualTo(DecisionLessonStep.Priority));await Act(GameActionKind.LoseFocus);await Act(GameActionKind.OpenSettings);int money=game.Shift.Money;await Act(GameActionKind.DismissDecisionLesson);Assert.That(c.CurrentSession.Snapshot.Shift.PauseReasons,Is.EqualTo(PauseReason.Focus|PauseReason.Settings));Assert.That(c.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(money));Assert.That(c.CurrentSession.Snapshot.Campaign.DecisionLesson,Is.Null);
   }
  }
 }
}
