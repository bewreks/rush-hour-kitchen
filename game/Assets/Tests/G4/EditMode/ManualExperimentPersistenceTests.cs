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
  [Test] public void KeysAreIsolatedFromPublishedCampaign()
  {
   var key=typeof(WebCampaignTextStorage).GetMethod("Key",BindingFlags.Static|BindingFlags.NonPublic);
   Assert.That((string)key.Invoke(null,new object[]{"primary"}),Is.EqualTo("rhk.experiment.manual."+SimulationRules.DefaultLateWindowTicks+".v1.primary"));
   Assert.That((string)key.Invoke(null,new object[]{"backup"}),Does.Not.StartWith("rhk.campaign.v1."));
  }
  [Test] public void PaymentOutcomesAndMetadataSurviveCodecAndEveryCopy()
  {
   var save=CampaignRules.NewCampaign("manual-codec");var result=new ResultSave{Delivered=3,OnTimeDelivered=1,LateDelivered=2,GoalDelivered=1,LateDiscount=17,LateWindowTicks=400,ExperimentVersion="manual-symmetric-v1/manual-whole-order-v1/floor/zero-window-end/on-time-goal-v1",SourceCommit="587a56f6c46218132d6de882a5a932a7f36a1b9d"};
   save.CurrentResult=result;save.CompletedResults=new[]{result};save.BestResults=new[]{result};save.PreviousAttempts=new[]{result};
   var codec=new JsonCampaignSaveCodec();Assert.That(codec.TryDecode(codec.Encode(save),out var decoded),Is.True);
   var copy=CampaignSaveCopy.Clone(decoded);
   foreach(var row in new[]{copy.CurrentResult,copy.CompletedResults[0],copy.BestResults[0],copy.PreviousAttempts[0]})
   {Assert.That(row.OnTimeDelivered,Is.EqualTo(1));Assert.That(row.LateDelivered,Is.EqualTo(2));Assert.That(row.GoalDelivered,Is.EqualTo(1));Assert.That(row.LateDiscount,Is.EqualTo(17));Assert.That(row.SourceCommit,Is.EqualTo(result.SourceCommit));Assert.That(row.ExperimentVersion,Is.EqualTo(result.ExperimentVersion));}
  }
 }
}
