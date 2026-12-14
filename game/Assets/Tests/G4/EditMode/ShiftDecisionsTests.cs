using System;
using System.Linq;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Core;
using RHK.Campaign.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Staff.Contracts;
namespace RHK.Tests.G4
{
 public sealed class ShiftDecisionsTests
 {
  [TestCase(1,0,true)] [TestCase(1,99,true)] [TestCase(1,100,false)] [TestCase(1,649,false)] [TestCase(1,650,true)] [TestCase(2,149,false)] [TestCase(2,150,true)] [TestCase(2,399,true)] [TestCase(2,400,false)] [TestCase(6,849,false)] [TestCase(6,850,true)]
  public void WarningChangesAtExactPublicBoundary(int shift,int tick,bool warning)
  {Assert.That(CampaignScenarios.Outlook(shift,tick).IsWarning,Is.EqualTo(warning));}
  [Test] public void LastPhaseIsACompletionPeriodAndSixthWaveBiasChanges()
  {
   Assert.That(CampaignScenarios.Outlook(6,400).Bias,Is.EqualTo(DemandBias.Hot));Assert.That(CampaignScenarios.Outlook(6,1100).Bias,Is.EqualTo(DemandBias.Cold));
   Assert.That(CampaignScenarios.Outlook(6,1699).IsFinishing,Is.False);Assert.That(CampaignScenarios.Outlook(6,1700).IsFinishing,Is.True);
   Assert.That(CampaignScenarios.Outlook(6,2400).NextBurstTick,Is.Null);
  }
  [TestCase(3)] [TestCase(4)] [TestCase(6)] public void RecoveryPhaseIsABreatherAndNotTheEndOfAdmission(int shift)
  {var d=CampaignScenarios.Outlook(shift,800);Assert.That(ShiftDemandProfiles.Phases(shift).Single(p=>p.FromTick==800).Count,Is.LessThanOrEqualTo(2));Assert.That(d.IsFinishing,Is.False);Assert.That(d.IsBurst,Is.False);Assert.That(d.NextBurstTick,Is.EqualTo(1100));Assert.That(CampaignScenarios.Outlook(shift,1700).IsFinishing,Is.True);}
  [Test] public void GeneratorRejectsDiscontinuousPhases()
  {Assert.Throws<ArgumentException>(()=>DemandSchedule.GeneratePhased(1,new[]{"salad","burger","soup"},new[]{new DemandPhase(0,100,1),new DemandPhase(101,200,1)},new System.Collections.Generic.HashSet<string>{"burger","soup"}));}
  [Test] public void EditingAnIncompleteMenuKeepsThePublicOutlookAvailableWithoutInventingADishForecast()
  {foreach(var menu in new[]{Array.Empty<string>(),new[]{"salad"},new[]{"salad","burger"}})Assert.That(CampaignScenarios.Outlook(1,1,menu,0).NextBurstTick,Is.EqualTo(100));}
  [Test] public void StopListDoesNotChangeAcceptedWorkOrTransferRejectedRequestsAndRetryClearsIt()
  {
   using(var sim=Create(new[]{new DemandRequest(1,1,"salad"),new DemandRequest(2,2,"burger"),new DemandRequest(3,3,"salad"),new DemandRequest(4,4,"salad")}))
   {
    Start(sim);sim.Step();Assert.That(sim.Snapshot.Orders.Count,Is.EqualTo(1));
    Assert.That(sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.AssignOrder,"1",chefId:"anya")).Succeeded,Is.True);
    Assert.That(sim.Execute(new ShiftCommand(1,3,ShiftCommandKind.SetRecipeClosed,"salad",true)).Succeeded,Is.True);
    sim.Step();sim.Step();Assert.That(sim.Snapshot.Orders.Select(o=>o.Id),Is.EquivalentTo(new long[]{1,2}));Assert.That(sim.Snapshot.StopListDeclined,Is.EqualTo(1));
    sim.Execute(new ShiftCommand(1,4,ShiftCommandKind.SetRecipeClosed,"salad",false));sim.Step();Assert.That(sim.Snapshot.Orders.Select(o=>o.Id),Is.EquivalentTo(new long[]{1,2,4}));
    while(sim.CanAdvance)sim.Step();Assert.That(sim.Snapshot.Orders.Single(o=>o.Id==1).Status,Is.EqualTo(OrderStatus.Delivered));
    Assert.That(sim.Snapshot.Events.Count(e=>e.Kind==SimulationEventKind.StopListDeclined&&e.OrderId==3),Is.EqualTo(1));Assert.That(sim.Snapshot.OtherMissed,Is.Zero);
    Assert.That(sim.Snapshot.Fines,Is.EqualTo(sim.Snapshot.Lost*2));Assert.That(sim.Snapshot.Delivered+sim.Snapshot.Lost+sim.Snapshot.Missed,Is.EqualTo(4));
    using(var retry=sim.Retry(2)){Assert.That(retry.Snapshot.ClosedRecipes,Is.Empty);Assert.That(retry.Snapshot.StopListDeclined,Is.Zero);Assert.That(retry.Snapshot.DemandVersion,Is.EqualTo(CampaignScenarios.Version));}
   }
  }
  [TestCase(GuestPreference.Exact)][TestCase(GuestPreference.Hot)][TestCase(GuestPreference.Cold)]
  public void ClosingEntireMenuRejectsNextArrivalWithoutReservationOrPenaltyAndReopeningAcceptsOnlyFuture(GuestPreference preference)
  {
   string recipe=preference==GuestPreference.Hot?"burger":"salad";
   using(var sim=Create(new[]{new DemandRequest(1,1,"salad"),new DemandRequest(2,2,recipe,null,preference),new DemandRequest(3,3,recipe,null,preference)}))
   {
    Start(sim);sim.Step();var existing=sim.Snapshot.Orders.Select(o=>o.Id).ToArray();
    long sequence=2;foreach(var id in new[]{"salad","burger","soup"})Assert.That(sim.Execute(new ShiftCommand(1,sequence++,ShiftCommandKind.SetRecipeClosed,id,true)).Succeeded,Is.True);
    var before=sim.Snapshot.Stock.Sum(s=>s.Available+s.Reserved);sim.Step();
    CollectionAssert.AreEqual(existing,sim.Snapshot.Orders.Select(o=>o.Id));Assert.That(sim.Snapshot.StopListDeclined,Is.EqualTo(1));Assert.That(sim.Snapshot.Fines,Is.Zero);
    Assert.That(sim.Snapshot.Stock.Sum(s=>s.Available+s.Reserved),Is.EqualTo(before),"Rejected guests must not reserve a new portion.");
    Assert.That(sim.Execute(new ShiftCommand(1,sequence++,ShiftCommandKind.SetRecipeClosed,recipe,false)).Succeeded,Is.True);sim.Step();
    Assert.That(sim.Snapshot.Orders.Select(o=>o.Id),Is.EquivalentTo(new long[]{1,3}),"Reopening admits only the new arrival, not a previously rejected guest.");
   }
  }
  [Test] public void ReorderingWaitingOrdersDoesNotPreemptTheOwnedTask()
  {
   using(var sim=Create(new[]{new DemandRequest(1,1,"salad"),new DemandRequest(2,1,"burger"),new DemandRequest(3,1,"soup")}))
   {
    Start(sim);sim.Step();
    Assert.That(sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.AssignOrder,"1",chefId:"anya")).Succeeded,Is.True);
    sim.Step();var owned=sim.Snapshot.Tasks.Select(t=>t.Id).ToArray();Assert.That(owned,Is.Not.Empty);
    Assert.That(sim.Execute(new ShiftCommand(1,3,ShiftCommandKind.AssignOrder,"2",chefId:"anya")).Succeeded,Is.True);
    Assert.That(sim.Execute(new ShiftCommand(1,4,ShiftCommandKind.AssignOrder,"3",chefId:"anya")).Succeeded,Is.True);
    Assert.That(sim.Execute(new ShiftCommand(1,5,ShiftCommandKind.ReorderOrder,"3",queueIndex:0)).Succeeded,Is.True);
    Assert.That(sim.Snapshot.Tasks.Select(t=>t.Id),Is.EquivalentTo(owned));
    int from=sim.Snapshot.Tick;while(sim.CanAdvance&&!sim.Snapshot.Events.Any(e=>e.Kind==SimulationEventKind.TaskAssigned&&e.Tick>from&&e.OrderId!=1))sim.Step();
    Assert.That(sim.Snapshot.Events.First(e=>e.Kind==SimulationEventKind.TaskAssigned&&e.Tick>from&&e.OrderId!=1).OrderId,Is.EqualTo(3));
    Assert.That(sim.Snapshot.Tasks.Select(t=>t.ChefId),Is.Unique);Assert.That(sim.Snapshot.Tasks.Select(t=>t.StationId),Is.Unique);
   }
  }
  [Test] public void CampaignKernelDoesNotStartADefinitelyImpossibleChainAndExpiresWithoutConsumingRaw()
  {
   using(var sim=Create(new[]{new DemandRequest(1,1,"burger")},patience:5))
   {Start(sim);while(sim.CanAdvance)sim.Step();Assert.That(sim.Snapshot.Events.Any(e=>e.Kind==SimulationEventKind.TaskAssigned),Is.False);Assert.That(sim.Snapshot.Stock.Sum(s=>s.Consumed),Is.Zero);Assert.That(sim.Snapshot.Lost,Is.EqualTo(1));Assert.That(sim.Snapshot.StopListDeclined,Is.Zero);}
  }
  [Test] public void ReprioritizedShortOrdersDoNotLeaveOlderAssignedSoupIdleInsideItsLateWindow()
  {
   using(var sim=Create(new[]{new DemandRequest(1,1,"burger"),new DemandRequest(2,1,"soup"),new DemandRequest(3,100,"salad"),new DemandRequest(4,100,"salad")},patience:500,lateWindow:400))
   {
    Start(sim);sim.Step();long sequence=2;
    Assert.That(sim.Execute(new ShiftCommand(1,sequence++,ShiftCommandKind.AssignOrder,"1",chefId:"timur")).Succeeded,Is.True);
    Assert.That(sim.Execute(new ShiftCommand(1,sequence++,ShiftCommandKind.AssignOrder,"2",chefId:"timur")).Succeeded,Is.True);
    while(sim.Snapshot.Tick<100)sim.Step();
    Assert.That(sim.Execute(new ShiftCommand(1,sequence++,ShiftCommandKind.SetPause,flag:true,pause:PauseReason.Manual)).Succeeded,Is.True);
    Assert.That(sim.CanAdvance,Is.False,"Reordering is performed on active pause.");
    foreach(var id in new[]{3,4})Assert.That(sim.Execute(new ShiftCommand(1,sequence++,ShiftCommandKind.AssignOrder,id.ToString(),chefId:"timur")).Succeeded,Is.True);
    Assert.That(sim.Execute(new ShiftCommand(1,sequence++,ShiftCommandKind.ReorderOrder,"3",queueIndex:1)).Succeeded,Is.True);
    Assert.That(sim.Execute(new ShiftCommand(1,sequence++,ShiftCommandKind.ReorderOrder,"4",queueIndex:2)).Succeeded,Is.True);
    Assert.That(sim.Execute(new ShiftCommand(1,sequence++,ShiftCommandKind.Resume,pause:PauseReason.Manual)).Succeeded,Is.True);
    while(sim.CanAdvance&&sim.Snapshot.Orders.Count(o=>(o.Id==3||o.Id==4)&&o.Status==OrderStatus.Delivered)<2)sim.Step();
    Assert.That(sim.Snapshot.Orders.Where(o=>o.Id==3||o.Id==4).All(o=>o.Status==OrderStatus.Delivered),Is.True,"Both raised short orders finish first.");
    var soup=sim.Snapshot.Orders.Single(o=>o.Id==2);Assert.That(soup.Status,Is.EqualTo(OrderStatus.Active));Assert.That(sim.Snapshot.Tick,Is.LessThan(soup.DeadlineTick+400));
    for(int tick=0;tick<5;tick++)sim.Step();
    Assert.That(sim.Snapshot.Orders.Single(o=>o.Id==2).StartedTick,Is.GreaterThanOrEqualTo(0),"An assigned head must start while still active, even if a forecast says it cannot finish inside L.");
    int limit=soup.DeadlineTick+400;while(sim.Snapshot.Tick<limit-1)sim.Step();Assert.That(sim.Snapshot.Orders.Single(o=>o.Id==2).Status,Is.EqualTo(OrderStatus.Active));sim.Step();
    Assert.That(sim.Snapshot.Orders.Single(o=>o.Id==2).Status,Is.EqualTo(OrderStatus.Lost),"The original L40 termination still applies; accepting work is not an unlimited extension.");
   }
  }
  private static void Start(ShiftSimulation s){Assert.That(s.Execute(new ShiftCommand(1,1,ShiftCommandKind.Start)).Succeeded,Is.True);}
  private static ShiftSimulation Create(DemandRequest[] demand,int patience=650,int lateWindow=0)
  {
   var cells=Enumerable.Range(0,8).SelectMany(y=>Enumerable.Range(0,10).Select(x=>new Cell(x,y)));
   var stations=new[]{new StationPlacement("fridge","zone",StationKind.Fridge,new Cell(0,6)),new StationPlacement("prep","zone",StationKind.Prep,new Cell(0,2)),new StationPlacement("stove","zone",StationKind.Stove,new Cell(4,6)),new StationPlacement("assembly","zone",StationKind.Assembly,new Cell(4,1)),new StationPlacement("hatch","zone",StationKind.Hatch,new Cell(6,8))};
   var layout=new KitchenLayout(10,8,new[]{new ZoneDefinition("zone",cells,new Cell(2,6))},stations);
   var stock=new[]{"vegetables","greens","bun","meat","broth","cheese"}.Select(id=>new StockItem("zone",id,20));
   return new ShiftSimulation(new ShiftSetup(1,layout,new[]{"salad","burger","soup"},new[]{new ChefAssignment("anya","zone",new Cell(2,6)),new ChefAssignment("timur","zone",new Cell(4,5))},new AttemptCheckpoint(220,stock),demand,rules:new SimulationRules(patienceTicks:patience,lateWindowTicks:lateWindow),recipes:PlanningRecipes.All,catalogVersion:PlanningRecipes.Version,goal:1,demandVersion:CampaignScenarios.Version));
  }
 }
}
