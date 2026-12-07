using RHK.Application;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;

static class AfterHoursTests
{
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static ShiftSetup Setup(int close,int patience=1200,int window=0,int count=1,IEnumerable<DemandRequest> demand=null,bool bound=true)
 {
  var f=SelfTests.Fixture(patience:patience,window:window,count:count,close:close,bound:bound);
  return new ShiftSetup(1,f.Layout,f.Menu,f.Crew,f.Checkpoint,demand??f.Demand,
   rules:new SimulationRules(close,close,patience,lateWindowTicks:window,finishAcceptedAfterClose:true),
   recipes:f.Recipes,catalogVersion:f.CatalogVersion,demandVersion:f.DemandVersion,goal:f.Goal);
 }
 static ShiftSimulation Start(ShiftSetup setup)
 {var s=new ShiftSimulation(setup);Check(SelfTests.Command(s,ShiftCommandKind.Start).Succeeded,"start");return s;}
 static void Finish(ShiftSimulation s)
 {int guard=0;while(s.Snapshot.Phase!=ShiftPhase.Closed&&guard++<10000)Check(s.Step(),"unexpected pause");Check(s.Snapshot.Phase==ShiftPhase.Closed,"finite completion");}
 public static void Run(Action<string,Action> test)
 {
  int finish;using(var probe=Start(SelfTests.Fixture())){SelfTests.Command(probe,ShiftCommandKind.AssignOrder,1,"anya");Finish(probe);finish=probe.Snapshot.Orders.Single().CompletedTick;}
  test("after-hours-finishes-physically-with-pay-without-issued-or-goal-credit",()=>{
   var setup=Setup(50);using var s=Start(setup);Check(SelfTests.Command(s,ShiftCommandKind.AssignOrder,1,"anya").Succeeded,"assignment predicts full personal window beyond closing");
   var eta=new ShiftDecisionEstimator(setup.Layout,setup.Recipes,rules:setup.Rules).Estimate(s.Snapshot).Orders.Single().EstimatedFinishTick;Check(eta.HasValue&&eta>setup.Rules.CloseTick,"forecast extends past closing: "+eta+" / "+setup.Rules.CloseTick);
   while(s.Snapshot.Tick<setup.Rules.CloseTick)s.Step();Check(s.Snapshot.IsFinishingAfterClose&&s.Snapshot.Lost==0&&s.Snapshot.Tasks.Count>0,"closing preserves accepted work");Finish(s);var end=s.Snapshot;
   Check(end.Tick==finish&&end.Delivered==0&&end.AfterHoursDelivered==1&&end.GoalDelivered==0&&!end.GoalReached,"physical finish is separate from shift credit");Check(end.Orders.Single().Status==OrderStatus.Delivered&&end.Revenue==20&&end.Money==470&&end.FixedCosts==50&&end.Fines==0,"normal receipt and salary exactly once");Check(end.Stock.All(i=>i.Reserved==0)&&end.Tasks.Count==0,"resources released");Check(!s.Step()&&s.Snapshot.Money==470,"no duplicate pay");
   using var replay=ShiftReplay.Run(setup,s.ReplayTrace,end.Tick);Check(replay.Snapshot.ToCanonicalString()==end.ToCanonicalString(),"after-hours deterministic replay");
  });
  test("closing-tick-delivery-counts-but-next-tick-does-not",()=>{
   using var s=Start(Setup(finish));SelfTests.Command(s,ShiftCommandKind.AssignOrder,1,"anya");Finish(s);Check(s.Snapshot.Tick==finish&&s.Snapshot.Delivered==1&&s.Snapshot.AfterHoursDelivered==0&&s.Snapshot.GoalDelivered==1,"delivery wins exact closing boundary");
  });
  test("after-hours-keeps-signed-payment-and-personal-expiry",()=>{
   using(var paid=Start(Setup(finish-1,finish-75,100))){SelfTests.Command(paid,ShiftCommandKind.AssignOrder,1,"anya");Finish(paid);Check(paid.Snapshot.AfterHoursDelivered==1&&paid.Snapshot.Delivered==0&&paid.Snapshot.LateFines==10&&paid.Snapshot.Revenue==0&&paid.Snapshot.Money==440,"late net charge remains separate from credit");}
   using var waiting=Start(Setup(50,100,50));Finish(waiting);Check(waiting.Snapshot.Tick==150&&waiting.Snapshot.Lost==1&&waiting.Snapshot.AfterHoursDelivered==0,"unassigned order expires at own finite window, not closing");
   int expiry;using(var probe=Start(Setup(2400,bound:false))){SelfTests.Command(probe,ShiftCommandKind.AssignOrder,1,"anya");while(!probe.Snapshot.Tasks.Any(t=>t.Phase==TaskPhase.Working&&t.Kind==TaskKind.Work))probe.Step();expiry=probe.Snapshot.Tasks.Single().EndTick-1;}
   using var working=Start(Setup(expiry-2,expiry,bound:false));SelfTests.Command(working,ShiftCommandKind.AssignOrder,1,"anya");while(working.Snapshot.Tick<expiry)working.Step();Check(working.Snapshot.Lost==1&&working.Snapshot.Tasks.Any(t=>t.Phase==TaskPhase.Working),"personal expiry after closing preserves noninterruptible work");Check(working.Snapshot.Events.Single(e=>e.Kind==SimulationEventKind.Lost).EntityId=="deadline","not mislabeled as shift closure");Finish(working);

  });
  test("after-hours-allows-assignment-of-accepted-work-but-no-new-arrivals",()=>{
   using var s=Start(Setup(50,demand:new[]{new DemandRequest(1,0,"a"),new DemandRequest(2,50,"b")}));while(s.Snapshot.Tick<60)s.Step();Check(s.Snapshot.IsFinishingAfterClose&&s.Snapshot.Orders.Count==1,"new guest not accepted at closing");Check(SelfTests.Command(s,ShiftCommandKind.AssignOrder,1,"anya").Succeeded,"accepted unassigned order can still be assigned");Finish(s);Check(s.Snapshot.AfterHoursDelivered==1&&s.Snapshot.Delivered==0&&s.Snapshot.PotentialDemand==1,"only previously accepted work completes");
  });
  test("after-hours-result-validates-with-exhaustive-outcomes-and-ledger",()=>{
   using var s=Start(Setup(50,window:SimulationRules.DefaultLateWindowTicks,count:10));SelfTests.Command(s,ShiftCommandKind.AssignOrder,1,"anya");Finish(s);var source=CampaignRules.NewCampaign("after-hours-save");source.Checkpoint.Money=500;
   var result=CampaignRules.RecordResult(source,s.Snapshot,s.Report);Check(result.Succeeded,"record result: "+result.Result.Detail);var saved=result.Candidate.CurrentResult;
   Check(saved.Delivered==0&&saved.AfterHoursDelivered==1&&saved.Lost==9&&saved.Revenue==20&&saved.Fines==18&&saved.Money==452,"all outcomes and money accounted for");Check(RHK.Campaign.Contracts.CampaignSaveCopy.Clone(result.Candidate).CurrentResult.AfterHoursDelivered==1,"copy preserves new counter");
  });
 }
}
