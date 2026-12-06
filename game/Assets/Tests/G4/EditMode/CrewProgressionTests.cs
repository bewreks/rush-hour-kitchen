using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Persistence;
namespace RHK.Tests.G4
{
 public sealed class CrewProgressionTests
 {
  static readonly CancellationToken None=CancellationToken.None;
  [Test] public async Task FirstCrewIsFixedAcrossCommandsReloadAndOldSaveMigration()
  {
   var old=CampaignFixtures.Initial();old.ScenarioVersion="campaign-training-v2";old.TutorialCompleted=1;old.Plan.Crew[0].ChefId="sonya";old.Plan.ConfirmedCrew[0].ChefId="sonya";var codec=new JsonCampaignSaveCodec();var repo=new MemoryCampaignRepository{Primary=codec.Encode(old)};
   using(var c=new CampaignController(repo,codec))
   {
    Assert.That((await c.InitializeAsync(None)).Succeeded,Is.True);await c.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Menu),None);await c.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen),None);
    var s=c.CurrentSession.Snapshot;CollectionAssert.AreEquivalent(new[]{"anya","timur"},s.DraftCrew);CollectionAssert.AreEquivalent(new[]{"anya","timur"},s.Crew.Select(x=>x.Id));Assert.That(s.Campaign.Tutorial,Is.EqualTo(TutorialStep.StartShift));
    int writes=repo.Writes;foreach(var id in new[]{"anya","timur","misha","vera","sonya","lev"})Assert.That((await c.ExecuteAsync(new GameAction(GameActionKind.ToggleChef,id),None)).Succeeded,Is.False);Assert.That(repo.Writes,Is.EqualTo(writes));CollectionAssert.AreEquivalent(new[]{"anya","timur"},c.CurrentSession.Snapshot.DraftCrew);Assert.That(c.Export().Checkpoint.Money,Is.EqualTo(old.Checkpoint.Money));
   }
   using(var c=new CampaignController(repo,codec)){await c.InitializeAsync(None);CollectionAssert.AreEquivalent(new[]{"anya","timur"},c.CurrentSession.Snapshot.DraftCrew);}
  }
  [Test] public async Task SecondPreparationUnlocksRosterAndPersistsActualSelectionLesson()
  {
   var codec=new JsonCampaignSaveCodec();var save=CampaignFixtures.Closed();save.TutorialCompleted=5;var repo=new MemoryCampaignRepository{Primary=codec.Encode(save)};
   using(var c=new CampaignController(repo,codec))
   {
    await c.InitializeAsync(None);Assert.That((await c.ExecuteAsync(new GameAction(GameActionKind.ConfirmAdvance),None)).Succeeded,Is.True);await c.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen),None);
    var s=c.CurrentSession.Snapshot;Assert.That(s.Campaign.ShiftNumber,Is.EqualTo(2));Assert.That(s.Crew.Count,Is.EqualTo(6));Assert.That(s.Campaign.Tutorial,Is.EqualTo(TutorialStep.ChooseCrew));Assert.That(s.Campaign.TutorialVisible,Is.True);
    Assert.That((await c.ExecuteAsync(new GameAction(GameActionKind.ToggleChef,"anya"),None)).Succeeded,Is.True);Assert.That(c.Export().TutorialCompleted,Is.EqualTo(5));Assert.That((await c.ExecuteAsync(new GameAction(GameActionKind.ToggleChef,"sonya"),None)).Succeeded,Is.True);Assert.That(c.Export().TutorialCompleted,Is.EqualTo(6));Assert.That(c.CurrentSession.Snapshot.Campaign.TutorialVisible,Is.False);
   }
   using(var c=new CampaignController(repo,codec)){await c.InitializeAsync(None);await c.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen),None);Assert.That(c.CurrentSession.Snapshot.Campaign.TutorialVisible,Is.False);CollectionAssert.AreEquivalent(new[]{"sonya","timur"},c.CurrentSession.Snapshot.DraftCrew);}
  }
  [Test] public async Task PreviewOfShiftTwoUsesUnlockedRosterWithoutUnlockingCurrentReplay()
  {
   var codec=new JsonCampaignSaveCodec();var save=CampaignFixtures.Closed();save.TutorialCompleted=5;var repo=new MemoryCampaignRepository{Primary=codec.Encode(save)};using(var c=new CampaignController(repo,codec))
   {
    await c.InitializeAsync(None);await c.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen),None);Assert.That(c.CurrentSession.Snapshot.Campaign.IsEditingNextPlan,Is.True);Assert.That(c.CurrentSession.Snapshot.Crew.Count,Is.EqualTo(6));Assert.That((await c.ExecuteAsync(new GameAction(GameActionKind.ToggleChef,"anya"),None)).Succeeded,Is.True);Assert.That((await c.ExecuteAsync(new GameAction(GameActionKind.ToggleChef,"sonya"),None)).Succeeded,Is.True);Assert.That(c.Export().TutorialCompleted,Is.EqualTo(6));await c.ExecuteAsync(new GameAction(GameActionKind.RetryCampaign),None);CollectionAssert.AreEquivalent(new[]{"anya","timur"},c.CurrentSession.Snapshot.DraftCrew);Assert.That(c.CurrentSession.Snapshot.Crew.Count,Is.EqualTo(2));
   }
  }
 }
}
