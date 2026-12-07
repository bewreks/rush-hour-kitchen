using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.ShiftDecisions;
static class Continuous
{
 sealed class Codec:ICampaignSaveCodec
 {
  static JsonSerializerOptions Opt=new(){IncludeFields=true};
  public string Encode(CampaignSave s){if(!CampaignSaveValidator.TryValidate(s,out var why))throw new Exception(why);return JsonSerializer.Serialize(s,Opt);}
  public bool TryDecode(string text,out CampaignSave save){try{save=JsonSerializer.Deserialize<CampaignSave>(text,Opt);return CampaignSaveValidator.TryValidate(save,out _);}catch{save=null;return false;}}
 }
 sealed class Repository:ISaveRepository
 {
  public string primary,backup;
  public Task<SaveReadResult> ReadAsync(CancellationToken t)=>Task.FromResult(new SaveReadResult(true,primary,backup));
  public Task<SaveWriteResult> WriteAsync(string p,string b,CancellationToken t){primary=p;if(b!=null)backup=b;return Task.FromResult(new SaveWriteResult(true));}
 }
 static void Act(CampaignController c,GameAction a){var r=c.ExecuteAsync(a,CancellationToken.None).GetAwaiter().GetResult();if(!r.Succeeded)throw new Exception(a.Kind+":"+r.Failure+":"+r.Detail);}
 static void Nav(CampaignController c,GamePage p)=>Act(c,new GameAction(GameActionKind.Navigate,page:p));
 static string[] Menu(int n)=>n==5?new[]{"salad","sandwich","cheese-salad"}:n==6?new[]{"salad","sandwich","burger"}:new[]{"salad","burger","soup"};
 static void MenuAndCrew(CampaignController c,int n,string[] pair)
 {
  Nav(c,GamePage.Menu);foreach(var id in c.CurrentSession.Snapshot.DraftMenu.Except(Menu(n)).ToArray())Act(c,new GameAction(GameActionKind.ToggleRecipe,id));foreach(var id in Menu(n).Except(c.CurrentSession.Snapshot.DraftMenu).ToArray())Act(c,new GameAction(GameActionKind.ToggleRecipe,id));
  Nav(c,GamePage.Kitchen);
  if(n>1){foreach(var id in c.CurrentSession.Snapshot.DraftCrew.ToArray())Act(c,new GameAction(GameActionKind.ToggleChef,id));foreach(var id in pair)Act(c,new GameAction(GameActionKind.ToggleChef,id));}
 }
 static void Deploy(CampaignController c,int n,string arrangement)
 {
  foreach(var item in c.CurrentSession.Snapshot.Equipment.Owned.Where(i=>i.IsDeployed).ToArray())Act(c,new GameAction(GameActionKind.StoreEquipment,item.Id));
  var template=Research.Case(n,(uint)n,new[]{"anya","timur"},arrangement);
  foreach(var station in template.stations.Where(s=>s.kind!=StationKind.Hatch))
  {var id=c.CurrentSession.Snapshot.Equipment.Owned.First(e=>e.Kind==station.kind&&!e.IsDeployed).Id;Act(c,new GameAction(GameActionKind.DeployEquipment,id,station.rotation,anchor:new Cell(station.x,station.y)));}
 }
 public static void VerifyPackagePath(string folder)
 {
  var repository=new Repository();var codec=new Codec();using var c=new CampaignController(repository,codec);
  Act(c,new GameAction(GameActionKind.InitializeCampaign));Act(c,new GameAction(GameActionKind.NewCampaign));Nav(c,GamePage.Kitchen);Act(c,new GameAction(GameActionKind.SkipTutorial));
  foreach(var kind in new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly})
  {
   Act(c,new GameAction(GameActionKind.BuyEquipment,value:(int)kind));var item=c.CurrentSession.Snapshot.Equipment.Owned.Last(i=>i.Kind==kind);var slot=TutorialKitchen.Slots(item.Id,kind)[0];Act(c,new GameAction(GameActionKind.DeployEquipment,item.Id,slot.Rotation,anchor:slot.Anchor));
  }
  Nav(c,GamePage.Shopping);Act(c,new GameAction(GameActionKind.ForecastCart));Act(c,new GameAction(GameActionKind.BuyCart));Nav(c,GamePage.Kitchen);Act(c,new GameAction(GameActionKind.Start));
  c.CurrentSession.AdvanceElapsedMilliseconds(0);int steps=0;
  while(c.CurrentSession.Snapshot.Shift.Phase==ShiftPhase.Running&&steps++<1900)
  {
   foreach(var o in c.CurrentSession.Snapshot.Shift.Orders.Where(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==null).ToArray())
   {var best=((IOrderAssignmentPreview)c.CurrentSession).PreviewAssignment(o.Id).Where(x=>x.Failure==FailureCode.None&&x.FinishTick.HasValue).OrderBy(x=>x.FinishTick).ThenBy(x=>x.ChefId,StringComparer.Ordinal).FirstOrDefault();if(best!=null)Act(c,new GameAction(GameActionKind.AssignOrder,o.Id.ToString(),chefId:best.ChefId));}
   c.CurrentSession.AdvanceElapsedMilliseconds(100);
  }
  c.WaitForPendingAsync(CancellationToken.None).GetAwaiter().GetResult();var first=c.Export().CurrentResult;
  if(first==null||!first.GoalReached||c.CurrentSession.Snapshot.Shift.Tick!=1800)throw new Exception("Real campaign first shift failed");
  Nav(c,GamePage.Upgrades);Act(c,new GameAction(GameActionKind.ConfirmAdvance));Nav(c,GamePage.Kitchen);
  if(c.CurrentSession.Snapshot.Campaign.Tutorial!=TutorialStep.ChooseCrew||!c.CurrentSession.Snapshot.Campaign.TutorialVisible)throw new Exception("Second crew lesson absent");
  bool Reject(GameAction a)=>!c.ExecuteAsync(a,CancellationToken.None).GetAwaiter().GetResult().Succeeded&&!c.CurrentSession.Execute(a).Succeeded;
  if(!Reject(new GameAction(GameActionKind.ToggleChef,"timur")))throw new Exception("Timur removable during lesson");
  Act(c,new GameAction(GameActionKind.ToggleChef,"anya"));if(!Reject(new GameAction(GameActionKind.ToggleChef,"misha"))||!Reject(new GameAction(GameActionKind.ToggleChef,"anya")))throw new Exception("Cold selectable through a command port");
  Act(c,new GameAction(GameActionKind.ToggleChef,"vera"));if(c.CurrentSession.Snapshot.Campaign.Tutorial!=TutorialStep.SecondStove||!c.CurrentSession.Snapshot.Campaign.TutorialVisible||c.Export().TutorialCompleted!=6)throw new Exception("Optional second stove lesson absent");
  Act(c,new GameAction(GameActionKind.DismissTutorial));if(c.CurrentSession.Snapshot.Campaign.TutorialVisible||c.Export().TutorialCompleted!=7)throw new Exception("Second lesson cannot finish");
  using var reload=new CampaignController(repository,codec);Act(reload,new GameAction(GameActionKind.InitializeCampaign));Nav(reload,GamePage.Kitchen);if(reload.CurrentSession.Snapshot.Campaign.TutorialVisible||!reload.CurrentSession.Snapshot.DraftCrew.OrderBy(x=>x).SequenceEqual(new[]{"timur","vera"}))throw new Exception("Second crew/lesson progress not persisted");
  File.WriteAllText(Path.Combine(folder,"package-campaign-"+(SimulationRules.DefaultLateWindowTicks==0?"ordinary":"linear")+".json"),JsonSerializer.Serialize(new{first,steps,secondCrew=reload.CurrentSession.Snapshot.DraftCrew,progress=reload.Export().TutorialCompleted},new JsonSerializerOptions{IncludeFields=true,WriteIndented=true}));
 }
 public static void RunAll(string folder)
 {
  var outcomes=new List<object>();
  foreach(var pair in new[]{new[]{"anya","timur"},new[]{"anya","sonya"},new[]{"timur","sonya"},new[]{"sonya","lev"},new[]{"anya","misha"},new[]{"timur","vera"}})foreach(var arrangement in new[]{"compact","dispersed"})foreach(bool upgrades in new[]{false,true})
  {
   var codec=new Codec();var repo=new Repository{primary=codec.Encode(CampaignRules.NewCampaign("manual-study"))};using var controller=new CampaignController(repo,codec);int shift=1;string status="complete";var shifts=new List<object>();var commands=new List<object>();
   try
   {
    Act(controller,new GameAction(GameActionKind.InitializeCampaign));Nav(controller,GamePage.Menu);Act(controller,new GameAction(GameActionKind.SkipTutorial));Nav(controller,GamePage.Kitchen);
    foreach(var k in new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly})Act(controller,new GameAction(GameActionKind.BuyEquipment,value:(int)k));
    for(shift=1;shift<=6;shift++)
    {
     MenuAndCrew(controller,shift,pair);Deploy(controller,shift,arrangement);Nav(controller,GamePage.Shopping);Act(controller,new GameAction(GameActionKind.ForecastCart));Act(controller,new GameAction(GameActionKind.BuyCart));Nav(controller,GamePage.Kitchen);
     Act(controller,new GameAction(GameActionKind.Start));controller.CurrentSession.AdvanceElapsedMilliseconds(0);
     for(int tick=0;tick<2400;tick++)
     {
      var s=controller.CurrentSession.Snapshot.Shift;
      foreach(var o in s.Orders.Where(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==null))
      {
       var chef=s.Chefs.Where(c=>c.ZoneId==o.ZoneId).OrderBy(c=>s.Orders.Count(q=>q.Status==OrderStatus.Active&&q.AssignedChefId==c.Id)).ThenBy(c=>c.Id,StringComparer.Ordinal).First();
       var command=new GameAction(GameActionKind.AssignOrder,o.Id.ToString(),chefId:chef.Id);var result=controller.CurrentSession.Execute(command);commands.Add(new{shift,tick,o.Id,chef=chef.Id,result.Failure});
      }
      if(controller.CurrentSession.AdvanceElapsedMilliseconds(100)!=1)throw new Exception("Unexpected pause");
     }
     var saved=controller.WaitForPendingAsync(CancellationToken.None).GetAwaiter().GetResult();if(!saved.Succeeded)throw new Exception("persist "+saved.Detail);
     shifts.Add(controller.Export().CurrentResult);if(!controller.CurrentSession.Snapshot.Shift.GoalReached){status="FAILED_GOAL";break;}
     if(shift==6)break;
     Nav(controller,GamePage.Upgrades);Nav(controller,GamePage.Kitchen);MenuAndCrew(controller,shift+1,pair);Deploy(controller,shift+1,arrangement);Nav(controller,GamePage.Upgrades);Act(controller,new GameAction(GameActionKind.SelectUpgrade,value:upgrades?(int)(shift==1?UpgradeFlags.SharpKnife:shift==2?UpgradeFlags.PowerfulBurner:shift==3?UpgradeFlags.Assembly:shift==4?UpgradeFlags.Training:UpgradeFlags.None):0));Act(controller,new GameAction(GameActionKind.ConfirmAdvance));
    }
   }
   catch(Exception e){status="BLOCKED:"+e.Message;}
   outcomes.Add(new{pair,arrangement,upgrades,window=SimulationRules.DefaultLateWindowTicks,status,stopShift=shift,shifts,commands,finalState=controller.Export()});Console.WriteLine("Campaign "+string.Join("+",pair)+" "+arrangement+": "+status+" at "+shift);
  }
  File.WriteAllText(Path.Combine(folder,"campaign-L"+SimulationRules.DefaultLateWindowTicks+".json"),JsonSerializer.Serialize(outcomes,new JsonSerializerOptions{IncludeFields=true,WriteIndented=true}));
 }
}
