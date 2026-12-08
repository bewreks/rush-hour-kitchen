using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Persistence;

namespace RHK.Tests.G4
{
    public sealed class CampaignControllerTests
    {
        private static readonly CancellationToken None=CancellationToken.None;
        [Test] public async Task EmptyStorageDoesNotCreateAResumableCampaignButAValidatedSaveDoes()
        {
            var repository=new MemoryCampaignRepository();
            using(var controller=new CampaignController(repository,new JsonCampaignSaveCodec()))
            {
                Assert.That(controller.CurrentSession.Snapshot.HasCampaign,Is.False);
                Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.True);
                Assert.That(controller.CurrentSession.Snapshot.HasCampaign,Is.False);Assert.That(repository.Writes,Is.Zero);
                Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.NewCampaign),None)).Succeeded,Is.True);
                Assert.That(controller.CurrentSession.Snapshot.HasCampaign,Is.True);
            }
            using(var restored=new CampaignController(repository,new JsonCampaignSaveCodec()))
            {
                Assert.That(restored.CurrentSession.Snapshot.HasCampaign,Is.False);
                Assert.That((await restored.InitializeAsync(None)).Succeeded,Is.True);
                Assert.That(restored.CurrentSession.Snapshot.HasCampaign,Is.True);
            }
        }
        [TestCase(GamePage.Menu)] [TestCase(GamePage.Shopping)] [TestCase(GamePage.Kitchen)]
        public async Task CurrentCampaignCardReallyLeavesTheMapAndResumesPreparation(GamePage target)
        {
            using(var controller=await Fresh(new MemoryCampaignRepository()))
            {
                await Act(controller,GameActionKind.Navigate,page:target);
                await Act(controller,GameActionKind.Navigate,page:GamePage.MainMenu);
                await Act(controller,GameActionKind.Navigate,page:GamePage.Campaign);
                await Act(controller,GameActionKind.Navigate,page:controller.CurrentSession.Snapshot.ContinuePage);
                Assert.That(controller.CurrentSession.Snapshot.Page,Is.EqualTo(target));
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(220));
            }
        }

        [TestCase(GamePage.Results)] [TestCase(GamePage.Upgrades)] [TestCase(GamePage.Kitchen)]
        public async Task HomeAndCampaignMapRoundTripRestoresTheResultOrNextPlanWithoutSpending(GamePage previous)
        {
            var repository=new MemoryCampaignRepository{Primary=new JsonCampaignSaveCodec().Encode(CampaignFixtures.Closed())};
            using(var controller=new CampaignController(repository,new JsonCampaignSaveCodec()))
            {
                Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.True);
                await Act(controller,GameActionKind.Navigate,page:previous);
                var before=controller.CurrentSession.Snapshot;int writes=repository.Writes;
                await Act(controller,GameActionKind.Navigate,page:GamePage.MainMenu);
                await Act(controller,GameActionKind.Navigate,page:GamePage.Campaign);
                await Act(controller,GameActionKind.Navigate,page:GamePage.MainMenu);
                await Act(controller,GameActionKind.Navigate,page:controller.CurrentSession.Snapshot.ContinuePage);
                Assert.That(controller.CurrentSession.Snapshot.Page,Is.EqualTo(previous));
                if(previous==GamePage.Kitchen)
                {
                    await Act(controller,GameActionKind.Navigate,page:GamePage.Menu);
                    Assert.That(controller.CurrentSession.Snapshot.Page,Is.EqualTo(GamePage.Menu),"The restored editor must not be masked by a stale owned-page override.");
                    await Act(controller,GameActionKind.Navigate,page:GamePage.Kitchen);
                }
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(before.Shift.Money));
                Assert.That(repository.Writes,Is.EqualTo(writes),"Navigation must not purchase, replay or advance a shift.");
            }
        }

        [Test] public async Task CampaignMapExposesAllEightRealDemandCountsThroughTheReadModel()
        {
            using(var controller=await Fresh(new MemoryCampaignRepository()))
            {
                var shifts=controller.CurrentSession.Snapshot.Campaign.Shifts;
                CollectionAssert.AreEqual(new[]{1,2,3,4,5,6,7,8},shifts.Select(s=>s.Number));
                CollectionAssert.AreEqual(new[]{10,14,16,17,18,20,20,22},shifts.Select(s=>s.DemandCount));
                CollectionAssert.AreEqual(new[]{6,9,10,11,12,14,14,16},shifts.Select(s=>s.Goal));
            }
        }

        [Test] public async Task G4_FLOW_001_ActualPaidStartTransfersTheLiveKernelButReloadRestoresTheUnpaidCheckpoint()
        {
            var repository=new MemoryCampaignRepository();
            using(var controller=await Fresh(repository))
            {
                await Act(controller,GameActionKind.SkipTutorial);
                await Shopping(controller);await Act(controller,GameActionKind.ForecastCart);await Act(controller,GameActionKind.BuyCart);
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(145));
                await Act(controller,GameActionKind.Navigate,page:GamePage.Kitchen);await Act(controller,GameActionKind.Start);
                var live=controller.CurrentSession.Snapshot;
                Assert.That(live.Page,Is.EqualTo(GamePage.Service));Assert.That(live.Shift.Phase,Is.EqualTo(ShiftPhase.Running));
                Assert.That(live.Shift.Money,Is.EqualTo(145));Assert.That(live.Shift.PurchaseCost,Is.EqualTo(75));
                controller.CurrentSession.AdvanceElapsedMilliseconds(0);controller.CurrentSession.AdvanceElapsedMilliseconds(100);
                Assert.That(controller.CurrentSession.Snapshot.Shift.Tick,Is.EqualTo(1));
                using(var restored=new CampaignController(repository,new JsonCampaignSaveCodec()))
                {
                    Assert.That((await restored.InitializeAsync(None)).Succeeded,Is.True);
                    var reload=restored.CurrentSession.Snapshot;
                    Assert.That(reload.Shift.Phase,Is.EqualTo(ShiftPhase.Preparation));Assert.That(reload.Shift.Money,Is.EqualTo(220));
                    Assert.That(reload.Shift.PurchaseCost,Is.Zero);Assert.That(reload.CartPaid,Is.False);
                    Assert.That(reload.Cart.Sum(line=>line.Price*line.Quantity),Is.EqualTo(75));
                    Assert.That(reload.Shift.Orders,Is.Empty);Assert.That(reload.Shift.Tasks,Is.Empty);
                }
            }
        }
        [Test] public async Task G4_FLOW_002_ConfirmedPreparationReloadPolicyRetainsDraftButRefundsItsCurrentReceipt()
        {
            var repository=new MemoryCampaignRepository();
            using(var original=await Fresh(repository))
            {
                await Shopping(original);await Act(original,GameActionKind.ForecastCart);await Act(original,GameActionKind.BuyCart);
                Assert.That(original.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(145));
                using(var reload=new CampaignController(repository,new JsonCampaignSaveCodec()))
                {
                    Assert.That((await reload.InitializeAsync(None)).Succeeded,Is.True);
                    var snapshot=reload.CurrentSession.Snapshot;
                    Assert.That(snapshot.Shift.Money,Is.EqualTo(220));Assert.That(snapshot.CartPaid,Is.False);
                    Assert.That(snapshot.Cart.Sum(line=>line.Quantity*line.Price),Is.EqualTo(75));
                    Assert.That(snapshot.Shift.Stock.Sum(stock=>stock.Available),Is.Zero);
                }
            }
        }
        [Test] public async Task G4_SAVE_FLOW_001_CorruptPrimaryOffersOnlyValidatedBackupAndDoesNotWriteUntilRestore()
        {
            var codec=new JsonCampaignSaveCodec();var good=CampaignFixtures.Initial();good.CampaignId="qa-backup";
            var repository=new MemoryCampaignRepository {Primary="broken primary bytes",Backup=codec.Encode(good)};
            using(var controller=new CampaignController(repository,codec))
            {
                Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.False);
                Assert.That(controller.CurrentSession.Snapshot.Campaign.SaveStatus,Is.EqualTo(CampaignSaveStatus.RecoveryOffered));
                Assert.That(controller.CurrentSession.Snapshot.Page,Is.EqualTo(GamePage.Recovery));
                Assert.That(repository.Writes,Is.Zero);Assert.That(repository.Primary,Is.EqualTo("broken primary bytes"));
                await Act(controller,GameActionKind.RestoreBackup);
                Assert.That(controller.Export().CampaignId,Is.EqualTo("qa-backup"));Assert.That(repository.Writes,Is.EqualTo(1));
                Assert.That(codec.TryDecode(repository.Primary,out var decoded),Is.True);Assert.That(decoded.CampaignId,Is.EqualTo("qa-backup"));
            }
        }
        [TestCase(false)] [TestCase(true)]
        public async Task G4_SAVE_FLOW_002_InvalidOrFutureCopiesNeverCreateOrOverwriteACampaignAutomatically(bool future)
        {
            var codec=new JsonCampaignSaveCodec();var bad=CampaignFixtures.Initial();bad.SchemaVersion=999;
            string primary=future?codec.Encode(bad):"bad primary";
            var repository=new MemoryCampaignRepository {Primary=primary,Backup="bad backup"};
            using(var controller=new CampaignController(repository,codec))
            {
                Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.False);
                Assert.That(controller.CurrentSession.Snapshot.Campaign.SaveStatus,Is.EqualTo(CampaignSaveStatus.InvalidData));
                Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.RestoreBackup),None)).Succeeded,Is.False);
                Assert.That(repository.Primary,Is.EqualTo(primary));Assert.That(repository.Backup,Is.EqualTo("bad backup"));Assert.That(repository.Writes,Is.Zero);
                await Act(controller,GameActionKind.AcceptNoSave);await Act(controller,GameActionKind.NewCampaign);
                Assert.That(controller.CurrentSession.Snapshot.Campaign.SaveStatus,Is.EqualTo(CampaignSaveStatus.Volatile));
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(500));Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned,Is.Empty);Assert.That(repository.Writes,Is.Zero);
            }
        }
        [Test] public async Task G4_SAVE_FLOW_003_FailedPurchaseLeavesWalletAndStockUnchangedUntilExplicitVolatileConsent()
        {
            var repository=new MemoryCampaignRepository();
            using(var controller=await Fresh(repository))
            {
                await Shopping(controller);await Act(controller,GameActionKind.ForecastCart);repository.FailWrites=true;
                Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.BuyCart),None)).Succeeded,Is.False);
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(220));Assert.That(controller.CurrentSession.Snapshot.Shift.Stock.Sum(s=>s.Available),Is.Zero);
                Assert.That(controller.CurrentSession.Snapshot.Campaign.SaveStatus,Is.EqualTo(CampaignSaveStatus.WriteBlocked));
                int attempts=repository.Writes;await Act(controller,GameActionKind.AcceptNoSave);await Act(controller,GameActionKind.BuyCart);
                Assert.That(repository.Writes,Is.EqualTo(attempts));Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(145));
                Assert.That(controller.CurrentSession.Snapshot.Campaign.SaveStatus,Is.EqualTo(CampaignSaveStatus.Volatile));
                await Act(controller,GameActionKind.Navigate,page:GamePage.Kitchen);
                Assert.That(controller.CurrentSession.Snapshot.Campaign.SaveMessage,Does.Contain("Без сохранения"));
            }
        }
        [Test] public async Task G4_FLOW_003_ActualPlacementRotationResetArePersistedAndInvalidPlacementHasVisibleFailure()
        {
            var repository=new MemoryCampaignRepository();
            using(var controller=await Fresh(repository))
            {
                await Act(controller,GameActionKind.SkipTutorial);await Act(controller,GameActionKind.Navigate,page:GamePage.Kitchen);
                await Act(controller,GameActionKind.PlaceStation,"prep-counter",anchor:new Cell(1,2));
                await Act(controller,GameActionKind.RotateStation,"prep-counter",value:1);
                using(var reload=new CampaignController(repository,new JsonCampaignSaveCodec()))
                {
                    Assert.That((await reload.InitializeAsync(None)).Succeeded,Is.True);
                    var prep=reload.CurrentSession.Snapshot.Shift.Stations.Single(s=>s.Id=="prep-counter");
                    Assert.That(prep.Anchor,Is.EqualTo(new Cell(1,2)));Assert.That(prep.Rotation,Is.EqualTo(1));
                }
                int writes=repository.Writes;
                Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.PlaceStation,"prep-counter",anchor:new Cell(9,7)),None)).Succeeded,Is.False);
                Assert.That(repository.Writes,Is.EqualTo(writes));Assert.That(controller.CurrentSession.Snapshot.Error,Is.Not.Null.And.Not.Empty);
                await Act(controller,GameActionKind.ResetLayout);
                Assert.That(controller.CurrentSession.Snapshot.Shift.Stations.All(s=>s.IsFixed),Is.True,"Reset returns movable equipment to the permanent store.");
                Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned.Count,Is.EqualTo(4));
                await Act(controller,GameActionKind.DeployEquipment,"prep-counter",anchor:new Cell(0,2));
                var baseline=controller.CurrentSession.Snapshot.Shift.Stations.Single(s=>s.Id=="prep-counter");Assert.That(baseline.Anchor,Is.EqualTo(new Cell(0,2)));Assert.That(baseline.Rotation,Is.Zero);
            }
        }
        [Test] public async Task G4_FLOW_004_TutorialStepAndSkipSurviveTheImmediateSaveBoundaryAndDoNotAdvanceFromQuantityOrPayment()
        {
            var repository=new MemoryCampaignRepository();
            using(var controller=await Fresh(repository))
            {
                await Act(controller,GameActionKind.Navigate,page:GamePage.Kitchen);
                await Act(controller,GameActionKind.PlaceStation,"prep-counter",anchor:new Cell(1,2));
                Assert.That(controller.CurrentSession.Snapshot.Campaign.Tutorial,Is.EqualTo(TutorialStep.StartShift));
                using(var reload=new CampaignController(repository,new JsonCampaignSaveCodec()))
                {
                    Assert.That((await reload.InitializeAsync(None)).Succeeded,Is.True);
                    Assert.That(reload.CurrentSession.Snapshot.Campaign.Tutorial,Is.EqualTo(TutorialStep.StartShift));
                }
                await Act(controller,GameActionKind.SkipTutorial);
                await Act(controller,GameActionKind.Navigate,page:GamePage.Shopping);await Act(controller,GameActionKind.ForecastCart);await Act(controller,GameActionKind.BuyCart);
                Assert.That(controller.CurrentSession.Snapshot.Campaign.Tutorial,Is.EqualTo(TutorialStep.Complete));
                using(var reload=new CampaignController(repository,new JsonCampaignSaveCodec()))
                {Assert.That((await reload.InitializeAsync(None)).Succeeded,Is.True);Assert.That(reload.CurrentSession.Snapshot.Campaign.Tutorial,Is.EqualTo(TutorialStep.Complete));}
            }
        }
        [Test] public async Task G4_SAVE_FLOW_004_ConcurrentPendingPaymentCannotCommitTwiceOrChangeTheLiveWalletBeforeAcknowledgement()
        {
            var repository=new MemoryCampaignRepository();
            using(var controller=await Fresh(repository))
            {
                await Shopping(controller);await Act(controller,GameActionKind.ForecastCart);repository.HoldWrite=true;
                var pending=controller.ExecuteAsync(new GameAction(GameActionKind.BuyCart),None);
                Assert.That(pending.IsCompleted,Is.False);Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(220));
                int writes=repository.Writes;
                Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.BuyCart),None)).Succeeded,Is.False);Assert.That(repository.Writes,Is.EqualTo(writes));
                repository.CompleteWrite();Assert.That((await pending).Succeeded,Is.True);
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(145));Assert.That(controller.CurrentSession.Snapshot.Shift.PurchaseCost,Is.EqualTo(75));
            }
        }
        [Test] public async Task G4_SAVE_FLOW_005_DisposedOwnerCancelsReadAndLateCompletionDoesNotPublishOrCreateCampaign()
        {
            var repository=new MemoryCampaignRepository {HoldRead=true};var controller=new CampaignController(repository,new JsonCampaignSaveCodec());
            var pending=controller.InitializeAsync(None);int events=0;controller.Changed+=()=>events++;
            controller.Dispose();Assert.That(repository.LastToken.IsCancellationRequested,Is.True);
            var codec=new JsonCampaignSaveCodec();repository.Reading.SetResult(new SaveReadResult(true,codec.Encode(CampaignFixtures.Initial())));
            Assert.That((await pending).Failure,Is.EqualTo(FailureCode.Disposed));Assert.That(events,Is.Zero);Assert.That(repository.Writes,Is.Zero);
        }
        [Test] public async Task G4_SAVE_FLOW_006_DisposedOwnerCannotAdoptALateDurableWriteAcknowledgement()
        {
            var repository=new MemoryCampaignRepository();var controller=await Fresh(repository);
            await Shopping(controller);await Act(controller,GameActionKind.ForecastCart);repository.HoldWrite=true;repository.CommitBeforeAcknowledgement=true;
            var oldSession=controller.CurrentSession;var pending=controller.ExecuteAsync(new GameAction(GameActionKind.BuyCart),None);
            controller.Dispose();Assert.That(repository.LastToken.IsCancellationRequested,Is.True);repository.CompleteWrite();
            Assert.That((await pending).Failure,Is.EqualTo(FailureCode.Disposed));
            Assert.That(oldSession.Execute(new GameAction(GameActionKind.Navigate,page:GamePage.Menu)).Failure,Is.EqualTo(FailureCode.Disposed));
        }
        [Test] public async Task G4_SAVE_FLOW_007_ResultSaveFailureThenVolatileConsentRetainsTheCompletedResultAndAllowsAdvance()
        {
            var repository=new MemoryCampaignRepository();
            using(var controller=await Fresh(repository))
            {
                await Act(controller,GameActionKind.SkipTutorial);await Shopping(controller);await Act(controller,GameActionKind.ForecastCart);await Act(controller,GameActionKind.BuyCart);
                await Act(controller,GameActionKind.Navigate,page:GamePage.Kitchen);await Act(controller,GameActionKind.Start);
                repository.FailWrites=true;controller.CurrentSession.AdvanceElapsedMilliseconds(0);controller.CurrentSession.AdvanceElapsedMilliseconds(240000);
                Assert.That((await controller.WaitForPendingAsync(None)).Succeeded,Is.False);Assert.That(controller.CurrentSession.Snapshot.Shift.Phase,Is.EqualTo(ShiftPhase.Closed));
                await Act(controller,GameActionKind.AcceptNoSave);
                Assert.That(controller.CurrentSession.Snapshot.Campaign.CurrentResult.Delivered,Is.EqualTo(controller.CurrentSession.Snapshot.Shift.Delivered));
                Assert.That(controller.CurrentSession.Snapshot.Campaign.CurrentResult.Money,Is.EqualTo(controller.CurrentSession.Snapshot.Shift.Money));
                await Act(controller,GameActionKind.ConfirmAdvance);
                Assert.That(controller.Export().ShiftNumber,Is.EqualTo(2));Assert.That(controller.CurrentSession.Snapshot.Campaign.SaveStatus,Is.EqualTo(CampaignSaveStatus.Volatile));
            }
        }
        [Test] public async Task G4_FLOW_005_EditingUnlockedFutureMenuAndLayoutCannotReplaceTheCompletedAttemptPlanOnReplay()
        {
            var state=ThroughThreeResults();string[] original=state.Plan.Menu.ToArray();var codec=new JsonCampaignSaveCodec();
            var repository=new MemoryCampaignRepository {Primary=codec.Encode(state)};
            using(var controller=new CampaignController(repository,codec))
            {
                Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.True);
                await Act(controller,GameActionKind.Navigate,page:GamePage.Kitchen);
                await Act(controller,GameActionKind.Navigate,page:GamePage.Menu);
                await Act(controller,GameActionKind.ToggleRecipe,"burger");await Act(controller,GameActionKind.ToggleRecipe,"stew");
                await Act(controller,GameActionKind.Navigate,page:GamePage.Kitchen);
                await Act(controller,GameActionKind.PlaceStation,"prep-counter",anchor:new Cell(1,2));
                Assert.That(controller.CurrentSession.Snapshot.DraftMenu,Does.Contain("stew"));
                await Act(controller,GameActionKind.RetryCampaign);
                Assert.That(controller.Export().ShiftNumber,Is.EqualTo(3));CollectionAssert.AreEquivalent(original,controller.CurrentSession.Snapshot.DraftMenu);
                Assert.That(controller.CurrentSession.Snapshot.DraftMenu,Does.Not.Contain("stew"));
                Assert.That(controller.CurrentSession.Snapshot.Shift.Stations.Single(s=>s.Id=="prep-counter").Anchor,Is.EqualTo(new Cell(0,2)));
            }
        }
        [Test] public async Task G4_SAVE_FLOW_008_FailedBackupWriteCanStillRestoreTheValidatedCopyAfterExplicitVolatileConsent()
        {
            var codec=new JsonCampaignSaveCodec();var good=CampaignFixtures.Initial();good.CampaignId="qa-recover-without-write";
            var repository=new MemoryCampaignRepository {Primary="corrupt",Backup=codec.Encode(good),FailWrites=true};
            using(var controller=new CampaignController(repository,codec))
            {
                Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.False);
                Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.RestoreBackup),None)).Succeeded,Is.False);
                Assert.That(repository.Primary,Is.EqualTo("corrupt"));int writes=repository.Writes;
                await Act(controller,GameActionKind.AcceptNoSave);await Act(controller,GameActionKind.RestoreBackup);
                Assert.That(controller.Export().CampaignId,Is.EqualTo("qa-recover-without-write"));
                Assert.That(controller.CurrentSession.Snapshot.Campaign.SaveStatus,Is.EqualTo(CampaignSaveStatus.Volatile));
                Assert.That(repository.Writes,Is.EqualTo(writes));Assert.That(repository.Primary,Is.EqualTo("corrupt"));
            }
        }
        [Test] public async Task G4_SAVE_FLOW_009_ExplicitRetryReadActuallyRetriesAfterStorageBecomesAvailable()
        {
            var codec=new JsonCampaignSaveCodec();var good=CampaignFixtures.Initial();good.CampaignId="qa-read-after-permission-restored";
            var repository=new MemoryCampaignRepository {FailRead=true};
            using(var controller=new CampaignController(repository,codec))
            {
                Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.False);Assert.That(repository.Reads,Is.EqualTo(1));
                repository.FailRead=false;repository.Primary=codec.Encode(good);
                Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.True);
                Assert.That(repository.Reads,Is.EqualTo(2));Assert.That(controller.Export().CampaignId,Is.EqualTo("qa-read-after-permission-restored"));
                Assert.That(controller.CurrentSession.Snapshot.Campaign.SaveStatus,Is.EqualTo(CampaignSaveStatus.Ready));
            }
        }
        [TestCase(false)] [TestCase(true)]
        public async Task G4_SAVE_FLOW_010_CancelBeforeCommitRetainsStateButCancellationAfterDurableCommitCannotDiscardTheWinner(bool durableBeforeCancel)
        {
            var repository=new MemoryCampaignRepository();
            using(var controller=await Fresh(repository))
            {
                await Shopping(controller);await Act(controller,GameActionKind.ForecastCart);
                repository.HoldWrite=true;repository.CommitBeforeAcknowledgement=durableBeforeCancel;
                var cancellation=new CancellationTokenSource();string before=repository.Primary;
                var pending=controller.ExecuteAsync(new GameAction(GameActionKind.BuyCart),cancellation.Token);
                Assert.That(pending.IsCompleted,Is.False);cancellation.Cancel();
                if(durableBeforeCancel)repository.CompleteWrite();
                else repository.Writing.TrySetCanceled(cancellation.Token);
                var result=await pending;
                Assert.That(result.Succeeded,Is.EqualTo(durableBeforeCancel));
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(durableBeforeCancel?145:220));
                Assert.That(controller.CurrentSession.Snapshot.Shift.PurchaseCost,Is.EqualTo(durableBeforeCancel?75:0));
                if(!durableBeforeCancel)Assert.That(repository.Primary,Is.EqualTo(before));
                cancellation.Dispose();
            }
        }
        [Test] public async Task G4_SAVE_FLOW_011_VolatileModeIsAnIndependentFactDuringEveryBusyNotification()
        {
            var repository=new MemoryCampaignRepository();
            using(var controller=await Fresh(repository))
            {
                await Act(controller,GameActionKind.AcceptNoSave);int writes=repository.Writes;
                var observed=new System.Collections.Generic.List<bool>();var statuses=new System.Collections.Generic.List<CampaignSaveStatus>();
                controller.Changed+=()=>{observed.Add(controller.CurrentSession.Snapshot.Campaign.IsVolatile);statuses.Add(controller.CurrentSession.Snapshot.Campaign.SaveStatus);};
                await Act(controller,GameActionKind.NewCampaign);
                Assert.That(observed.Count,Is.GreaterThan(1));Assert.That(observed.All(value=>value),Is.True);
                Assert.That(statuses,Does.Contain(CampaignSaveStatus.Busy));Assert.That(repository.Writes,Is.EqualTo(writes));
            }
        }
        [TestCase(3)] [TestCase(4)]
        public async Task G4_FLOW_007_UnfinishedFirstShiftTutorialNeverCreatesHiddenPauseOrAdvancesInShiftTwo(int tutorialProgress)
        {
            var codec=new JsonCampaignSaveCodec();var passed=CampaignFixtures.Closed();passed.TutorialCompleted=tutorialProgress;
            var repository=new MemoryCampaignRepository {Primary=codec.Encode(passed)};
            using(var controller=new CampaignController(repository,codec))
            {
                Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.True);
                await Act(controller,GameActionKind.ConfirmAdvance);
                Assert.That(controller.Export().ShiftNumber,Is.EqualTo(2));Assert.That(controller.Export().TutorialCompleted,Is.EqualTo(tutorialProgress));
                await Shopping(controller);await Act(controller,GameActionKind.ForecastCart);await Act(controller,GameActionKind.BuyCart);
                await Act(controller,GameActionKind.Navigate,page:GamePage.Kitchen);await Act(controller,GameActionKind.Start);
                var session=controller.CurrentSession;
                Assert.That(session.Snapshot.Shift.Phase,Is.EqualTo(ShiftPhase.Running));Assert.That(session.Snapshot.Page,Is.EqualTo(GamePage.Service));
                Assert.That(session.Snapshot.Campaign.TutorialVisible,Is.False);Assert.That(session.Snapshot.Shift.PauseReasons,Is.EqualTo(PauseReason.None));
                session.AdvanceElapsedMilliseconds(0);session.AdvanceElapsedMilliseconds(100);Assert.That(session.Snapshot.Shift.Tick,Is.EqualTo(1));
                for(int tick=0;tick<800&&!session.Snapshot.Shift.Tasks.Any(task=>task.StationId=="fridge");tick++)session.AdvanceElapsedMilliseconds(100);
                Assert.That(session.Snapshot.Shift.Tasks.Any(task=>task.StationId=="fridge"),Is.True,"Inspect a genuinely reserved/working station, not an idle fixture.");
                await Act(controller,GameActionKind.SelectStation,"fridge");
                Assert.That(controller.Export().TutorialCompleted,Is.EqualTo(tutorialProgress),"Inspection in shift two must not advance the old tutorial.");
                int beforePause=session.Snapshot.Shift.Tick;await Act(controller,GameActionKind.TogglePause);
                Assert.That(session.Snapshot.Shift.PauseReasons,Is.EqualTo(PauseReason.Manual));Assert.That(session.Snapshot.Campaign.TutorialVisible,Is.False);
                Assert.That(controller.Export().TutorialCompleted,Is.EqualTo(tutorialProgress),"Manual pause in shift two must not complete tutorial step four.");
                session.AdvanceElapsedMilliseconds(1000);Assert.That(session.Snapshot.Shift.Tick,Is.EqualTo(beforePause));
                await Act(controller,GameActionKind.TogglePause);session.AdvanceElapsedMilliseconds(0);session.AdvanceElapsedMilliseconds(100);
                Assert.That(session.Snapshot.Shift.Tick,Is.EqualTo(beforePause+1));Assert.That(session.Snapshot.Shift.PauseReasons,Is.EqualTo(PauseReason.None));
                await controller.WaitForPendingAsync(None);
                using(var restored=new CampaignController(repository,codec))
                {
                    Assert.That((await restored.InitializeAsync(None)).Succeeded,Is.True);
                    Assert.That(restored.Export().ShiftNumber,Is.EqualTo(2));Assert.That(restored.Export().TutorialCompleted,Is.EqualTo(tutorialProgress));
                    Assert.That(restored.CurrentSession.Snapshot.Campaign.TutorialVisible,Is.False);Assert.That(restored.CurrentSession.Snapshot.Shift.PauseReasons,Is.EqualTo(PauseReason.None));
                }
            }
        }
        [TestCase(false)] [TestCase(true)]
        public async Task G4_FLOW_006_SelectedNonFridgeAndChefSurvivePersistentCandidatesAndFailedAcknowledgement(bool nextPlanEditor)
        {
            var codec=new JsonCampaignSaveCodec();var repository=new MemoryCampaignRepository();
            repository.Primary=codec.Encode(nextPlanEditor?ThroughThreeResults():CampaignFixtures.Initial());
            using(var controller=new CampaignController(repository,codec))
            {
                Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.True);
                if(!nextPlanEditor)await Act(controller,GameActionKind.Navigate,page:GamePage.Menu);
                await Act(controller,GameActionKind.SkipTutorial);await Act(controller,GameActionKind.Navigate,page:GamePage.Kitchen);
                Assert.That(controller.CurrentSession.Snapshot.Campaign.IsEditingNextPlan,Is.EqualTo(nextPlanEditor));
                await Act(controller,GameActionKind.SelectStation,"prep-counter");await Act(controller,GameActionKind.SelectChef,"timur");
                var originalFridge=controller.CurrentSession.Snapshot.Shift.Stations.Single(s=>s.Id=="fridge");
                await Act(controller,GameActionKind.RotateStation,value:1);
                var rotated=controller.CurrentSession.Snapshot;
                Assert.That(rotated.SelectedStationId,Is.EqualTo("prep-counter"));Assert.That(rotated.SelectedChefId,Is.EqualTo("timur"));
                Assert.That(rotated.Shift.Stations.Single(s=>s.Id=="prep-counter").Rotation,Is.EqualTo(1));
                Assert.That(rotated.Shift.Stations.Single(s=>s.Id=="fridge").Rotation,Is.EqualTo(originalFridge.Rotation));
                Assert.That(rotated.Shift.Stations.Single(s=>s.Id=="fridge").Anchor,Is.EqualTo(originalFridge.Anchor));
                // Null target intentionally exercises the actual selected-station command path.
                await Act(controller,GameActionKind.PlaceStation,value:1,anchor:new Cell(1,2));
                var before=controller.CurrentSession.Snapshot;string canonical=before.Shift.ToCanonicalString(),persisted=repository.Primary;
                Assert.That(before.SelectedStationId,Is.EqualTo("prep-counter"));Assert.That(before.SelectedChefId,Is.EqualTo("timur"));
                Assert.That(before.Shift.Stations.Single(s=>s.Id=="prep-counter").Anchor,Is.EqualTo(new Cell(1,2)));
                repository.HoldWrite=true;var pending=controller.ExecuteAsync(new GameAction(GameActionKind.RotateStation,value:1),None);
                Assert.That(pending.IsCompleted,Is.False);Assert.That(repository.Writing,Is.Not.Null);
                Assert.That(controller.CurrentSession.Snapshot.SelectedStationId,Is.EqualTo("prep-counter"));Assert.That(controller.CurrentSession.Snapshot.SelectedChefId,Is.EqualTo("timur"));
                Assert.That(controller.CurrentSession.Snapshot.Shift.ToCanonicalString(),Is.EqualTo(canonical));
                repository.CompleteWrite(false);Assert.That((await pending).Succeeded,Is.False);
                Assert.That(controller.CurrentSession.Snapshot.SelectedStationId,Is.EqualTo("prep-counter"));Assert.That(controller.CurrentSession.Snapshot.SelectedChefId,Is.EqualTo("timur"));
                Assert.That(controller.CurrentSession.Snapshot.Shift.ToCanonicalString(),Is.EqualTo(canonical));Assert.That(repository.Primary,Is.EqualTo(persisted));
                Assert.That(before.Shift.ToCanonicalString(),Is.EqualTo(canonical),"An older published read model remains immutable.");
            }
        }
        private static CampaignSave ThroughThreeResults()
        {
            var state=CampaignFixtures.Initial();var goals=new[]{6,9,10};var demands=new[]{10,14,16};
            for(int i=0;i<3;i++)
            {
                if(i==2)
                {
                    // Fixture for selection/replay tests: explicitly install owned items in roomB,
                    // whose west hatch would be obstructed by the old roomA fridge position.
                    state.Plan.Stations=CampaignKitchenConfigurations.CreateLayout(3,new[]{
                        new RHK.Kitchen.Contracts.StationPlacement("fridge","kitchen",RHK.Kitchen.Contracts.StationKind.Fridge,new Cell(0,5)),
                        new RHK.Kitchen.Contracts.StationPlacement("prep-counter","kitchen",RHK.Kitchen.Contracts.StationKind.Prep,new Cell(0,2)),
                        new RHK.Kitchen.Contracts.StationPlacement("single-stove","kitchen",RHK.Kitchen.Contracts.StationKind.Stove,new Cell(6,6)),
                        new RHK.Kitchen.Contracts.StationPlacement("assembly-counter","kitchen",RHK.Kitchen.Contracts.StationKind.Assembly,new Cell(6,2))
                    }).Stations.Select(CampaignKitchenConfigurations.ToSave).ToArray();
                }
                int revenue=goals[i]*14;var result=new ResultSave {ShiftNumber=i+1,AttemptId=state.AttemptId,Seed=(uint)(i+1),Delivered=goals[i],Missed=demands[i]-goals[i],PotentialDemand=demands[i],Revenue=revenue,FixedCosts=50,Money=state.Checkpoint.Money+revenue-50,GoalReached=true,Stars=1,DeliveredElapsedTicks=500L*goals[i]};
                state=RHK.Campaign.CampaignProgression.ReplaceResult(state,result);
                if(i<2)state=CampaignRules.ConfirmAdvance(state,state.Plan,RHK.Economy.Contracts.UpgradeFlags.None).Candidate;
            }
            return state;
        }
        private static async Task<CampaignController> Fresh(MemoryCampaignRepository repository)
        {
            // Preserve the funded/equipped G4 integration baseline as an explicit imported campaign.
            // New planning tests separately exercise the real empty-kitchen NewCampaign path.
            var codec=new JsonCampaignSaveCodec();Assert.That((await repository.WriteAsync(codec.Encode(CampaignFixtures.Initial()),null,None)).Succeeded,Is.True);
            var controller=new CampaignController(repository,codec);Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.True);
            await Act(controller,GameActionKind.Navigate,page:GamePage.Menu);return controller;
        }
        private static Task Shopping(CampaignController c)=>Act(c,GameActionKind.Navigate,page:GamePage.Shopping);
        private static async Task Act(CampaignController c,GameActionKind kind,string id=null,int value=0,GamePage page=GamePage.MainMenu,Cell anchor=default)
        {var result=await c.ExecuteAsync(new GameAction(kind,id,value,page:page,anchor:anchor),None);Assert.That(result.Succeeded,Is.True,kind+": "+result.Failure+" "+result.Detail);}
    }
}
