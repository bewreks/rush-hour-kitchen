using RHK.Application;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Economy;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff.Contracts;

static class PackageTests
{
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static ShiftSimulation Start(ShiftSetup setup){var s=new ShiftSimulation(setup);Check(SelfTests.Command(s,ShiftCommandKind.Start).Succeeded,"start");return s;}
 static ShiftSetup Hybrid(params DemandRequest[] requests)
 {
  var f=SelfTests.Fixture();var recipes=f.Recipes.Select(r=>r.Id=="c"?new RecipeDefinition("c","Cold",20,r.Ingredients,new[]{new RecipeStep(StationKind.Prep,ChefSkill.Prep,30)}):r).ToArray();
  return new ShiftSetup(1,f.Layout,f.Menu,f.Crew,f.Checkpoint,requests,rules:f.Rules,recipes:recipes,catalogVersion:f.CatalogVersion,demandVersion:f.DemandVersion);
 }
 public static void Run(Action<string,Action> test)
 {
  test("symmetric-net-linear-monotonic-and-capped",()=>{
   var rules=new SimulationRules(lateWindowTicks:400);int prior=25;
   for(int t=0;t<=500;t++){int payment=rules.Payment(24,0,t);Check(payment<=prior&&payment>=-24,"monotonic and bounded");Check(payment==(int)Math.Floor(24*(400-2*Math.Min(t,400))/400.0),"linear before integer rounding");prior=payment;}
   Check(rules.Payment(24,100,100)==24&&rules.Payment(24,100,300)==0&&rules.Payment(24,100,500)==-24,"three agreed landmarks");
   var wallet=new WalletLedger(100);Check(wallet.Deliver(1,-24)&&!wallet.Deliver(1,24)&&!wallet.Lose(1),"single negative receipt");Check(wallet.Money==76&&wallet.Revenue==0&&wallet.Fines==24,"one penalty, no negative revenue");
  });
  test("late-penalty-result-persists-with-balanced-ledger",()=>{
   int finish;using(var probe=Start(SelfTests.Fixture())){SelfTests.Command(probe,ShiftCommandKind.AssignOrder,1,"anya");while(probe.Step()){}finish=probe.Snapshot.Orders.Single().CompletedTick;}
   using var sim=Start(SelfTests.Fixture(patience:finish-75,window:100,count:10));SelfTests.Command(sim,ShiftCommandKind.AssignOrder,1,"anya");while(sim.Step()){}
   var source=CampaignRules.NewCampaign("late-result");source.Checkpoint.Money=500;var decision=CampaignRules.RecordResult(source,sim.Snapshot,sim.Report);
   Check(decision.Succeeded,"record signed result "+decision.Result.Detail);var result=decision.Candidate.CurrentResult;
   Check(result.LateFines==10&&result.Revenue==0&&result.Fines==28&&result.Money==422,"split receipt and all loss penalties exactly once");Check(RHK.Campaign.Contracts.CampaignSaveCopy.Clone(decision.Candidate).CurrentResult.LateFines==10,"copy keeps late fines");
  });
  test("hybrid-only-substitutes-category-and-reserves-once",()=>{
   var setup=Hybrid(new DemandRequest(1,5,"a"),new DemandRequest(2,5,"a",preference:GuestPreference.Hot),new DemandRequest(3,5,"c",preference:GuestPreference.Cold));
   using var s=Start(setup);s.Execute(new ShiftCommand(1,2,ShiftCommandKind.SetRecipeClosed,"a",true));while(s.Snapshot.Tick<5)s.Step();
   Check(s.Snapshot.Missed==1&&s.Snapshot.StopListDeclined==1,"specific closed dish declined");Check(s.Snapshot.Orders.Single(o=>o.Id==2).RecipeId=="b"&&s.Snapshot.Orders.Single(o=>o.Id==3).RecipeId=="c","hot fallback and cold actual dish");Check(s.Snapshot.Stock.Sum(i=>i.Reserved)==2,"resolved dishes reserve once");Check(s.Snapshot.Orders.Single(o=>o.Id==2).Preference==GuestPreference.Hot,"preference retained");
   using var replay=ShiftReplay.Run(setup,s.ReplayTrace,5);Check(replay.Snapshot.ToCanonicalString()==s.Snapshot.ToCanonicalString(),"hybrid canonical replay");
  });
  test("hybrid-never-crosses-category-or-invents-closed-dish",()=>{
   using var s=Start(Hybrid(new DemandRequest(1,5,"a",preference:GuestPreference.Hot),new DemandRequest(2,5,"c",preference:GuestPreference.Cold)));
   s.Execute(new ShiftCommand(1,2,ShiftCommandKind.SetRecipeClosed,"a",true));s.Execute(new ShiftCommand(1,3,ShiftCommandKind.SetRecipeClosed,"b",true));while(s.Snapshot.Tick<5)s.Step();
   Check(s.Snapshot.Orders.Count==1&&s.Snapshot.Orders[0].RecipeId=="c"&&s.Snapshot.Missed==1,"hot guest cannot buy cold fallback");
  });
  test("hybrid-preserves-open-favourite",()=>{using var s=Start(Hybrid(new DemandRequest(1,0,"a",preference:GuestPreference.Hot)));Check(s.Snapshot.Orders.Single().RecipeId=="a","no queue/revenue auto optimization");});
  test("campaign-first-three-minutes-and-hybrid-second",()=>{
   var menu=new[]{"burger","salad","soup"};var first=CampaignScenarios.Generate(1,1,menu);var second=CampaignScenarios.Generate(2,2,menu);
   Check(first.Count==10&&first.All(q=>q.Preference==GuestPreference.Exact)&&first.Max(q=>q.AtTick)==1350,"first guests and cooking tail");Check(ShiftDemandProfiles.Rules(1).CloseTick==1800&&ShiftDemandProfiles.Rules(2).CloseTick==2400,"only first duration changes");Check(second.Any(q=>q.Preference==GuestPreference.Exact)&&second.Any(q=>q.Preference==GuestPreference.Hot),"hybrid campaign");Check(second.Count(q=>PlanningRecipes.All.Single(r=>r.Id==q.RecipeId).Steps.Any(st=>st.Station==StationKind.Stove))>second.Count/2,"hot demand predominates");
   var f=SelfTests.Fixture();using var empty=Start(new ShiftSetup(1,f.Layout,f.Menu,f.Crew,f.Checkpoint,Array.Empty<DemandRequest>(),rules:ShiftDemandProfiles.Rules(1),recipes:f.Recipes,catalogVersion:f.CatalogVersion));while(empty.Step()){}Check(empty.Snapshot.Tick==1800,"no premature end for no guests");
  });
  test("last-cookable-dish-is-never-a-stop-tutorial-target",()=>{
   using var s=Start(SelfTests.Fixture(count:4));var lesson=new ShiftDecisionLesson();GameSnapshot View(bool warning)=>new GameSnapshot(GamePage.Service,s.Snapshot,decisions:new DecisionForecast(0,Array.Empty<OrderDecisionEstimate>(),Array.Empty<StationWorkload>(),admissions:new[]{new RecipeAdmissionEstimate("a",1,8,"anya",600,20,20,0),new RecipeAdmissionEstimate("b",0,0,"timur",null,null,20,0)}),demandOutlook:warning?CampaignScenarios.Outlook(1,800):null);
   lesson.Observe(View(false));SelfTests.Command(s,ShiftCommandKind.AssignOrder,1,"anya");lesson.Observe(View(false));lesson.Continue();SelfTests.Command(s,ShiftCommandKind.AssignOrder,2,"timur");SelfTests.Command(s,ShiftCommandKind.AssignOrder,3,"anya");SelfTests.Command(s,ShiftCommandKind.AssignOrder,4,"timur");while(s.Snapshot.Orders.Count(o=>o.StartedTick>=0)<2)s.Step();lesson.Observe(View(true));Check(lesson.View?.Step!=DecisionLessonStep.AdmissionHint&&lesson.View?.RecipeId==null,"no forced closure or arrow on only dish");
  });
  test("future-wave-alone-never-teaches-stop-list",()=>{
   foreach(int count in new[]{1,3})
   {
    using var sim=Start(SelfTests.Fixture(count:count));var lesson=new ShiftDecisionLesson();
    GameSnapshot View(bool risk)=>new GameSnapshot(GamePage.Service,sim.Snapshot,decisions:new DecisionForecast(sim.Snapshot.Tick,risk?new[]{new OrderDecisionEstimate(1,100,2000,-500,DecisionRisk.AtRisk)}:Array.Empty<OrderDecisionEstimate>(),Array.Empty<StationWorkload>(),admissions:new[]{new RecipeAdmissionEstimate("a",count,8,"anya",2000,-20,20,0),new RecipeAdmissionEstimate("b",0,8,"timur",300,20,20,0)}),demandOutlook:new DemandOutlook(500,800,false,false,DemandBias.Balanced,800,DemandBias.Hot,150,700,1400));
    lesson.Observe(View(false));SelfTests.Command(sim,ShiftCommandKind.AssignOrder,1,"anya");lesson.Observe(View(false));lesson.Continue();sim.Step();lesson.Observe(View(true));Check(lesson.View?.Step!=DecisionLessonStep.AdmissionHint,"one busy chef and a future burst do not justify stop-list teaching");
    lesson.Skip();
   }
   using var both=Start(SelfTests.Fixture(count:3));var guide=new ShiftDecisionLesson();
   GameSnapshot Comfortable()=>new GameSnapshot(GamePage.Service,both.Snapshot,decisions:new DecisionForecast(both.Snapshot.Tick,new[]{new OrderDecisionEstimate(3,200,900,200,DecisionRisk.Comfortable)},Array.Empty<StationWorkload>(),admissions:new[]{new RecipeAdmissionEstimate("a",3,8,"anya",2000,-20,20,0),new RecipeAdmissionEstimate("b",0,8,"timur",300,20,20,0)}),demandOutlook:new DemandOutlook(500,800,false,false,DemandBias.Balanced,800,DemandBias.Hot,150,700,1400));
   guide.Observe(Comfortable());SelfTests.Command(both,ShiftCommandKind.AssignOrder,1,"anya");guide.Observe(Comfortable());guide.Continue();SelfTests.Command(both,ShiftCommandKind.AssignOrder,2,"timur");SelfTests.Command(both,ShiftCommandKind.AssignOrder,3,"anya");both.Step();guide.Observe(Comfortable());Check(guide.View==null,"both busy but accepted queue still on time: no stop-list popup");
  });
  test("two-waiting-orders-then-first-delivery-reopens-despite-new-arrivals",()=>{
   var original=SelfTests.Fixture(count:4);
   int firstTick;using(var probe=Start(original)){for(int id=1;id<=4;id++)SelfTests.Command(probe,ShiftCommandKind.AssignOrder,id,id%2==1?"anya":"timur");while(probe.Snapshot.Delivered==0)probe.Step();firstTick=probe.Snapshot.Tick;}
   var setup=new ShiftSetup(1,original.Layout,original.Menu,original.Crew,original.Checkpoint,original.Demand.Concat(new[]{new DemandRequest(5,firstTick,"b"),new DemandRequest(6,firstTick,"b")}),rules:original.Rules,recipes:original.Recipes,catalogVersion:original.CatalogVersion,demandVersion:original.DemandVersion);
   using var sim=Start(setup);var lesson=new ShiftDecisionLesson();
   GameSnapshot View(bool risk=false)=>new GameSnapshot(GamePage.Service,sim.Snapshot,decisions:new DecisionForecast(sim.Snapshot.Tick,new[]{new OrderDecisionEstimate(3,100,500,risk?-200:700,risk?DecisionRisk.AtRisk:DecisionRisk.Comfortable)},Array.Empty<StationWorkload>(),admissions:new[]{new RecipeAdmissionEstimate("a",4,8,"anya",null,null,20,0),new RecipeAdmissionEstimate("b",0,8,"timur",300,20,20,0)}),demandOutlook:CampaignScenarios.Outlook(1,800));
   lesson.Observe(View());SelfTests.Command(sim,ShiftCommandKind.AssignOrder,1,"anya");lesson.Observe(View());lesson.Continue();SelfTests.Command(sim,ShiftCommandKind.AssignOrder,2,"timur");SelfTests.Command(sim,ShiftCommandKind.AssignOrder,3,"anya");
   while(sim.Snapshot.Orders.Count(o=>o.StartedTick>=0)<2)sim.Step();lesson.Observe(View());Check(lesson.View==null,"one waiting order is not enough; unassigned fourth and current heads do not count");
   SelfTests.Command(sim,ShiftCommandKind.AssignOrder,4,"timur");lesson.Observe(View());Check(lesson.View?.Step==DecisionLessonStep.AdmissionHint,"two waiting orders trigger even when another such dish has no completion forecast");
   sim.Execute(new ShiftCommand(1,sim.ReplayTrace.Count+1,ShiftCommandKind.SetRecipeClosed,"a",true));lesson.Observe(View());Check(lesson.View?.Step==DecisionLessonStep.AdmissionStopped,"real close confirmed");int before=sim.Snapshot.Orders.Count(o=>o.Status==OrderStatus.Active);lesson.Continue();lesson.Observe(View(true));Check(lesson.View==null,"wait for one delivery without another lesson interrupting the cycle");
   while(sim.Snapshot.Delivered==0)sim.Step();Check(sim.Snapshot.Delivered==1&&sim.Snapshot.Orders.Count(o=>o.Status==OrderStatus.Active)>=before,"one completion and replacement arrivals preserve active count");lesson.Observe(View());Check(lesson.View?.Step==DecisionLessonStep.ReopenReady,"first delivered order enables reopening regardless of new arrivals");Check(!lesson.Continue(),"reopening is a real action");
   var state=new GameSnapshot(GamePage.Service,sim.Snapshot,campaign:new CampaignSnapshot(1,"","",10,6,decisionLesson:lesson.View));Check(TutorialInteractionPolicy.Allows(state,new GameAction(GameActionKind.SetRecipeClosed,"a",flag:false)),"allow indicated reopen");Check(!TutorialInteractionPolicy.Allows(state,new GameAction(GameActionKind.ContinueDecisionLesson)),"cannot skip action with acknowledgement");
   sim.Execute(new ShiftCommand(1,sim.ReplayTrace.Count+1,ShiftCommandKind.SetRecipeClosed,"a",false));lesson.Observe(View());Check(lesson.View==null,"real reopen finishes the step");
  });
  test("first-wave-penalties-and-last-wave-stop-only",()=>{
   using var sim=Start(SelfTests.Fixture(count:4));var lesson=new ShiftDecisionLesson();
   GameSnapshot View(int tick,bool risk=false)=>new GameSnapshot(GamePage.Service,sim.Snapshot,decisions:new DecisionForecast(sim.Snapshot.Tick,risk?new[]{new OrderDecisionEstimate(3,100,2000,-200,DecisionRisk.AtRisk)}:Array.Empty<OrderDecisionEstimate>(),Array.Empty<StationWorkload>(),admissions:new[]{new RecipeAdmissionEstimate("a",4,8,"anya",null,null,20,0),new RecipeAdmissionEstimate("b",0,8,"timur",300,20,20,0)}),demandOutlook:CampaignScenarios.Outlook(1,tick));
   lesson.Observe(View(100));SelfTests.Command(sim,ShiftCommandKind.AssignOrder,1,"anya");lesson.Observe(View(100));lesson.Continue();for(int id=2;id<=4;id++)SelfTests.Command(sim,ShiftCommandKind.AssignOrder,id,id%2==1?"anya":"timur");while(sim.Snapshot.Orders.Count(o=>o.StartedTick>=0)<2)sim.Step();
   lesson.Observe(View(100));Check(lesson.View==null,"first burst never teaches stop even with two waiting orders");lesson.Observe(View(650,true));Check(lesson.View?.Step==DecisionLessonStep.PaymentRisk,"first-wave risk teaches payment and penalties");lesson.Continue();lesson.Observe(View(799));Check(lesson.View==null,"countdown before last burst is still too early for stop");
   sim.Execute(new ShiftCommand(1,sim.ReplayTrace.Count+1,ShiftCommandKind.SetRecipeClosed,"a",true));lesson.Observe(View(799));Check(lesson.View==null,"manual early closure must not start stop-list teaching");sim.Execute(new ShiftCommand(1,sim.ReplayTrace.Count+1,ShiftCommandKind.SetRecipeClosed,"a",false));lesson.Observe(View(800));Check(lesson.View?.Step==DecisionLessonStep.AdmissionHint,"last burst with two waiting orders starts stop lesson");
   using var last=Start(SelfTests.Fixture(count:3));var guide=new ShiftDecisionLesson();GameSnapshot Last(bool risky=false)=>new GameSnapshot(GamePage.Service,last.Snapshot,decisions:new DecisionForecast(last.Snapshot.Tick,risky?new[]{new OrderDecisionEstimate(3,100,2000,-200,DecisionRisk.AtRisk)}:Array.Empty<OrderDecisionEstimate>(),Array.Empty<StationWorkload>(),admissions:new[]{new RecipeAdmissionEstimate("a",3,8,"anya",null,null,20,0),new RecipeAdmissionEstimate("b",0,8,"timur",300,20,20,0)}),demandOutlook:CampaignScenarios.Outlook(1,800));
   guide.Observe(Last());SelfTests.Command(last,ShiftCommandKind.AssignOrder,1,"anya");guide.Observe(Last());guide.Continue();SelfTests.Command(last,ShiftCommandKind.AssignOrder,2,"timur");SelfTests.Command(last,ShiftCommandKind.AssignOrder,3,"anya");while(last.Snapshot.Orders.Count(o=>o.StartedTick>=0)<2)last.Step();guide.Observe(Last(true));Check(guide.View==null,"last wave does not start a new penalties lesson and one waiting order does not start stop");
  });
  test("second-crew-tutorial-rejects-cold-and-keeps-timur",()=>{
   using var core=new PlayableSession(GamePage.Kitchen);var source=core.Snapshot;
   GameSnapshot View(string[] chosen,bool active=true)=>new GameSnapshot(GamePage.Kitchen,source.Shift,crew:source.Crew,draftCrew:chosen,campaign:new CampaignSnapshot(2,"","",14,9,tutorial:TutorialStep.ChooseCrew,tutorialVisible:active));
   var initial=View(new[]{"anya","timur"});Check(TutorialInteractionPolicy.Allows(initial,new GameAction(GameActionKind.ToggleChef,"anya")),"remove cold");Check(!TutorialInteractionPolicy.Allows(initial,new GameAction(GameActionKind.ToggleChef,"timur")),"retain hot anchor");
   var pick=View(new[]{"timur"});foreach(var chef in source.Crew)Check(TutorialInteractionPolicy.Allows(pick,new GameAction(GameActionKind.ToggleChef,chef.Id))==(chef.Id!="timur"&&(chef.Specialization==ChefSkill.Stove||chef.Specialization==ChefSkill.Universal)),"eligible choice "+chef.Id);
   Check(TutorialInteractionPolicy.Allows(View(new[]{"timur"},false),new GameAction(GameActionKind.ToggleChef,"anya")),"skip releases restriction");
  });
 }
}
