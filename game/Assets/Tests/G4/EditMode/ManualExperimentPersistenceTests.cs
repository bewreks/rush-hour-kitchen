using System.Reflection;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Persistence;
namespace RHK.Tests.G4
{
 public sealed class ManualExperimentPersistenceTests
 {
  [TestCase(RHK.Kitchen.Contracts.StationKind.Fridge,0,4)]
  [TestCase(RHK.Kitchen.Contracts.StationKind.Fridge,3,0)]
  [TestCase(RHK.Kitchen.Contracts.StationKind.Prep,0,4)]
  [TestCase(RHK.Kitchen.Contracts.StationKind.Assembly,0,6)]
  [TestCase(RHK.Kitchen.Contracts.StationKind.Assembly,2,0)]
  [TestCase(RHK.Kitchen.Contracts.StationKind.Assembly,1,0)]
  public async System.Threading.Tasks.Task PlacementHighlightCoversWholeAllowedBody(RHK.Kitchen.Contracts.StationKind kind,int rotation,int expectedCells)
  {
   using var controller=new CampaignController(new MemoryCampaignRepository(),new JsonCampaignSaveCodec());var token=System.Threading.CancellationToken.None;
   await controller.InitializeAsync(token);await controller.ExecuteAsync(new GameAction(GameActionKind.NewCampaign),token);
   await controller.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen),token);
   await controller.ExecuteAsync(new GameAction(GameActionKind.DismissTutorial),token);
   Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.BuyEquipment,value:(int)kind),token)).Succeeded,Is.True);
   var item=controller.Export().Checkpoint.Equipment[0];var session=controller.CurrentSession;
   var cells=RHK.Presentation.PlacementHighlight.ValidFootprints(session.Snapshot.Layout.Width,session.Snapshot.Layout.Height,anchor=>session.PreviewPlacement(item.Id,anchor,rotation));
   Assert.That(cells.Count,Is.EqualTo(expectedCells));
   foreach(var slot in TutorialKitchen.Slots(item.Id,kind))if(slot.Rotation==rotation)
   {
    for(int y=0;y<slot.Height;y++)for(int x=0;x<slot.Width;x++)Assert.That(cells.Contains(new RHK.Core.Cell(slot.Anchor.X+x,slot.Anchor.Y+y)),Is.True);
    Assert.That(cells.Contains(slot.Access),Is.False,"Working approach has its own blue marker");
   }
  }
  [Test] public async System.Threading.Tasks.Task BuyingEquipmentDoesNotReenableAcknowledgedLessonAndDeploymentShowsNextStep()
  {
   using var controller=new CampaignController(new MemoryCampaignRepository(),new JsonCampaignSaveCodec());
   var token=System.Threading.CancellationToken.None;
   Assert.That((await controller.InitializeAsync(token)).Succeeded,Is.True);
   Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.NewCampaign),token)).Succeeded,Is.True);
   Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen),token)).Succeeded,Is.True);
   Assert.That(controller.CurrentSession.Snapshot.Campaign.TutorialVisible,Is.True);
   Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.DismissTutorial),token)).Succeeded,Is.True);
   bool ghostLesson=false;controller.CurrentSession.Changed+=s=>ghostLesson|=s.Campaign.TutorialVisible;
   Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.BuyEquipment,value:(int)RHK.Kitchen.Contracts.StationKind.Fridge),token)).Succeeded,Is.True);
   Assert.That(ghostLesson,Is.False,"Neither intermediate nor final purchase publications may resurrect the acknowledged step");
   var bought=controller.Export().Checkpoint.Equipment[0];
   Assert.That(controller.CurrentSession.Snapshot.Campaign.TutorialVisible,Is.False);
   Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned.Count,Is.EqualTo(1));
   Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.DeployEquipment,bought.Id,anchor:new RHK.Core.Cell(0,4)),token)).Succeeded,Is.True);
   Assert.That(controller.CurrentSession.Snapshot.Campaign.Tutorial,Is.EqualTo(TutorialStep.StartShift));
   Assert.That(controller.CurrentSession.Snapshot.Campaign.TutorialVisible,Is.True,"A genuinely new step must still appear");
  }
  [Test] public async System.Threading.Tasks.Task PreviousTeachingPositionMigratesToSingleSlotWithoutLosingEquipmentOrCash()
  {
   using var controller=new CampaignController(new MemoryCampaignRepository(),new JsonCampaignSaveCodec());var token=System.Threading.CancellationToken.None;
   await controller.InitializeAsync(token);await controller.ExecuteAsync(new GameAction(GameActionKind.NewCampaign),token);await controller.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen),token);await controller.ExecuteAsync(new GameAction(GameActionKind.SkipTutorial),token);
   await controller.ExecuteAsync(new GameAction(GameActionKind.BuyEquipment,value:(int)RHK.Kitchen.Contracts.StationKind.Prep),token);
   var saved=controller.Export();var item=saved.Checkpoint.Equipment[0];saved.ScenarioVersion="campaign-hybrid-net-v5";
   saved.Plan.Stations=new[]{saved.Plan.Stations[0],new RHK.Campaign.Contracts.StationSave{Id=item.Id,ZoneId="kitchen",Kind=item.Kind,X=0,Y=2}};
   int cash=saved.Checkpoint.Money;Assert.That(CampaignSaveValidator.TryMigrate(saved,out var migrated,out var reason),Is.True,reason);
   Assert.That(migrated.Plan.Stations[1].Y,Is.EqualTo(1));Assert.That(migrated.Plan.Stations[1].Id,Is.EqualTo(item.Id));Assert.That(migrated.Checkpoint.Money,Is.EqualTo(cash));Assert.That(migrated.Checkpoint.Equipment.Length,Is.EqualTo(1));Assert.That(migrated.ScenarioVersion,Is.EqualTo(CampaignScenarios.Version));
   Assert.That(saved.Plan.Stations[1].Y,Is.EqualTo(2),"Migration must leave source untouched");
  }
  [Test] public void AnimationDefaultsOnAndExplicitReducedMotionSurvivesSettingsSave()
  {
   const string key="rhk.experiment.manual.reduce-motion";const string flash="rhk.experiment.manual.reduce-flashes";const string scale="rhk.experiment.manual.ui-scale";
   bool had=UnityEngine.PlayerPrefs.HasKey(key),hadFlash=UnityEngine.PlayerPrefs.HasKey(flash),hadScale=UnityEngine.PlayerPrefs.HasKey(scale);int prior=UnityEngine.PlayerPrefs.GetInt(key),priorFlash=UnityEngine.PlayerPrefs.GetInt(flash);float priorScale=UnityEngine.PlayerPrefs.GetFloat(scale);
   try
   {
    UnityEngine.PlayerPrefs.DeleteKey(key);var repo=new PlayerPrefsSettingsRepository();Assert.That(repo.LoadAccessibility().ReduceMotion,Is.False,"Requested arrow and smoke animations must work in the actual adapter");
    repo.SaveAccessibility(new AccessibilityPreferences(1,true,true));Assert.That(repo.LoadAccessibility().ReduceMotion,Is.True,"Respect an explicit reduced-motion preference");
    repo.SaveAccessibility(new AccessibilityPreferences(1,false,true));Assert.That(repo.LoadAccessibility().ReduceMotion,Is.False);
   }
   finally
   {
    if(had)UnityEngine.PlayerPrefs.SetInt(key,prior);else UnityEngine.PlayerPrefs.DeleteKey(key);
    if(hadFlash)UnityEngine.PlayerPrefs.SetInt(flash,priorFlash);else UnityEngine.PlayerPrefs.DeleteKey(flash);
    if(hadScale)UnityEngine.PlayerPrefs.SetFloat(scale,priorScale);else UnityEngine.PlayerPrefs.DeleteKey(scale);UnityEngine.PlayerPrefs.Save();
   }
  }
  [Test] public void KeysAreIsolatedFromPublishedCampaign()
  {
   var key=typeof(WebCampaignTextStorage).GetMethod("Key",BindingFlags.Static|BindingFlags.NonPublic);
   Assert.That((string)key.Invoke(null,new object[]{"primary"}),Is.EqualTo("rhk.experiment.manual."+SimulationRules.DefaultLateWindowTicks+".v1.primary"));
   Assert.That((string)key.Invoke(null,new object[]{"backup"}),Does.Not.StartWith("rhk.campaign.v1."));
  }
  [Test] public void PaymentOutcomesAndMetadataSurviveCodecAndEveryCopy()
  {
   var save=CampaignRules.NewCampaign("manual-codec");var result=new ResultSave{Delivered=3,AfterHoursDelivered=2,OnTimeDelivered=1,LateDelivered=2,GoalDelivered=1,LateDiscount=17,LateFines=8,LateWindowTicks=400,ExperimentVersion="manual-symmetric-v1/manual-whole-order-v1/floor/symmetric-net-v2/on-time-goal-v1",SourceCommit="587a56f6c46218132d6de882a5a932a7f36a1b9d"};
   save.CurrentResult=result;save.CompletedResults=new[]{result};save.BestResults=new[]{result};save.PreviousAttempts=new[]{result};
   var codec=new JsonCampaignSaveCodec();Assert.That(codec.TryDecode(codec.Encode(save),out var decoded),Is.True);
   var copy=CampaignSaveCopy.Clone(decoded);
   foreach(var row in new[]{copy.CurrentResult,copy.CompletedResults[0],copy.BestResults[0],copy.PreviousAttempts[0]})
   {Assert.That(row.AfterHoursDelivered,Is.EqualTo(2));Assert.That(row.LateFines,Is.EqualTo(8));Assert.That(row.OnTimeDelivered,Is.EqualTo(1));Assert.That(row.LateDelivered,Is.EqualTo(2));Assert.That(row.GoalDelivered,Is.EqualTo(1));Assert.That(row.LateDiscount,Is.EqualTo(17));Assert.That(row.SourceCommit,Is.EqualTo(result.SourceCommit));Assert.That(row.ExperimentVersion,Is.EqualTo(result.ExperimentVersion));}
  }
 }
}
