using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Persistence;

namespace RHK.Tests.G4
{
    /// <summary>Actual campaign transactions, not UI doubles or a reimplementation of inventory rules.</summary>
    public sealed class PlanningV2EquipmentTests
    {
        private static readonly CancellationToken None=CancellationToken.None;
        [Test] public async Task V2_001_NewCampaignStartsWithCapitalButNoOwnedOrDeployedMovableEquipment()
        {
            var repository=new MemoryCampaignRepository();using(var controller=await Fresh(repository))
            {
                var view=controller.CurrentSession.Snapshot;
                Assert.That(view.Shift.Money,Is.EqualTo(500));Assert.That(view.Equipment.Owned,Is.Empty);
                Assert.That(view.Shift.Stations.Count(s=>!s.IsFixed),Is.Zero);
                Assert.That(view.Shift.Stations.Count(s=>s.Kind==StationKind.Hatch),Is.EqualTo(1));
                Assert.That(view.KitchenConfigurationId,Is.EqualTo("A"));Assert.That(view.CanStart,Is.False);
                CollectionAssert.AreEquivalent(new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly},view.Equipment.Catalog.Select(e=>e.Kind));
                var start=await controller.ExecuteAsync(new GameAction(GameActionKind.Start),None);Assert.That(start.Succeeded,Is.False);
                Assert.That(controller.CurrentSession.Snapshot.Shift.Phase,Is.EqualTo(ShiftPhase.Preparation));
            }
        }
        [Test] public async Task V2_002_TwoIdenticalPurchasesGetIndependentStableIdsAndStorageIsNotPlacement()
        {
            var repository=new MemoryCampaignRepository();using(var controller=await Fresh(repository))
            {
                string first=await Buy(controller,StationKind.Prep),second=await Buy(controller,StationKind.Prep);
                Assert.That(first,Is.Not.EqualTo(second));Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(380));
                Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned.All(e=>!e.IsDeployed),Is.True);
                Assert.That(controller.CurrentSession.Snapshot.Shift.Stations.Any(s=>s.Kind==StationKind.Prep),Is.False);
                await Act(controller,new GameAction(GameActionKind.DeployEquipment,first,anchor:new Cell(0,2)));
                await Act(controller,new GameAction(GameActionKind.DeployEquipment,second,anchor:new Cell(3,2)));
                var placed=controller.CurrentSession.Snapshot.Shift.Stations.Where(s=>s.Kind==StationKind.Prep).ToArray();
                Assert.That(placed.Length,Is.EqualTo(2));CollectionAssert.AreEquivalent(new[]{first,second},placed.Select(s=>s.Id));
                await Act(controller,new GameAction(GameActionKind.StoreEquipment,first));
                Assert.That(controller.CurrentSession.Snapshot.Shift.Stations.Any(s=>s.Id==first),Is.False);
                Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned.Single(e=>e.Id==first).IsDeployed,Is.False);
                Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned.Single(e=>e.Id==second).IsDeployed,Is.True);
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(380),"Store/deploy cannot charge another purchase.");
                using(var reload=new CampaignController(repository,new JsonCampaignSaveCodec()))
                {
                    Assert.That((await reload.InitializeAsync(None)).Succeeded,Is.True);
                    CollectionAssert.AreEquivalent(new[]{first,second},reload.CurrentSession.Snapshot.Equipment.Owned.Select(e=>e.Id));
                    Assert.That(reload.CurrentSession.Snapshot.Equipment.Owned.Single(e=>e.Id==second).IsDeployed,Is.True);
                    Assert.That(reload.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(380));
                }
            }
        }
        [Test] public async Task V2_003_ReserveRejectsAnAffordableButStrandingPurchaseWithoutChangingStateOrWriting()
        {
            var repository=new MemoryCampaignRepository();using(var controller=await Fresh(repository))
            {
                for(int i=0;i<4;i++)await Buy(controller,StationKind.Prep);
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(260));int writes=repository.Writes;string wire=repository.Primary;
                var denied=await controller.ExecuteAsync(new GameAction(GameActionKind.BuyEquipment,value:(int)StationKind.Prep),None);
                Assert.That(denied.Succeeded,Is.False);Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned.Count,Is.EqualTo(4));
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(260));Assert.That(repository.Writes,Is.EqualTo(writes));Assert.That(repository.Primary,Is.EqualTo(wire));
                Assert.That(controller.CurrentSession.Snapshot.Equipment.Catalog.Single(e=>e.Kind==StationKind.Prep).CanBuy,Is.False);
            }
        }
        [TestCase(-1)] [TestCase((int)StationKind.Hatch)] [TestCase(999)]
        public async Task V2_004_UnknownOrArchitecturalEquipmentCannotBePurchased(int kind)
        {
            var repository=new MemoryCampaignRepository();using(var controller=await Fresh(repository))
            {
                int writes=repository.Writes;var denied=await controller.ExecuteAsync(new GameAction(GameActionKind.BuyEquipment,value:kind),None);
                Assert.That(denied.Succeeded,Is.False);Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned,Is.Empty);
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(500));Assert.That(repository.Writes,Is.EqualTo(writes));
            }
        }
        [Test] public async Task V2_005_FailedAndDeferredPersistenceCannotPublishOwnershipOrSpendBeforeAcknowledgement()
        {
            var repository=new MemoryCampaignRepository();using(var controller=await Fresh(repository))
            {
                repository.FailWrites=true;string wire=repository.Primary;
                Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.BuyEquipment,value:(int)StationKind.Prep),None)).Succeeded,Is.False);
                Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned,Is.Empty);Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(500));Assert.That(repository.Primary,Is.EqualTo(wire));
                repository.FailWrites=false;repository.HoldWrite=true;
                var pending=controller.ExecuteAsync(new GameAction(GameActionKind.RetrySave),None);Assert.That(pending.IsCompleted,Is.False);
                int writes=repository.Writes;Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned,Is.Empty);
                Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.BuyEquipment,value:(int)StationKind.Prep),None)).Succeeded,Is.False);
                Assert.That(repository.Writes,Is.EqualTo(writes));repository.CompleteWrite();Assert.That((await pending).Succeeded,Is.True);
                Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned.Count,Is.EqualTo(1));Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(440));
                repository.HoldWrite=false;await controller.ExecuteAsync(new GameAction(GameActionKind.RetrySave),None);
                Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned.Count,Is.EqualTo(1));Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(440));
            }
        }
        [TestCase(false)] [TestCase(true)]
        public async Task V2_006_CancelledPurchaseCannotProduceFreeEquipmentAndDurableWinnerIsAdoptedExactlyOnce(bool durableBeforeCancel)
        {
            var repository=new MemoryCampaignRepository();using(var controller=await Fresh(repository))
            {
                repository.HoldWrite=true;repository.CommitBeforeAcknowledgement=durableBeforeCancel;string before=repository.Primary;
                using(var cancellation=new CancellationTokenSource())
                {
                    var pending=controller.ExecuteAsync(new GameAction(GameActionKind.BuyEquipment,value:(int)StationKind.Prep),cancellation.Token);
                    Assert.That(pending.IsCompleted,Is.False);cancellation.Cancel();
                    if(durableBeforeCancel)repository.CompleteWrite();else repository.Writing.TrySetCanceled(cancellation.Token);
                    Assert.That((await pending).Succeeded,Is.EqualTo(durableBeforeCancel));
                    Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned.Count,Is.EqualTo(durableBeforeCancel?1:0));
                    Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(durableBeforeCancel?440:500));
                    if(!durableBeforeCancel)Assert.That(repository.Primary,Is.EqualTo(before));
                }
            }
        }
        [Test] public async Task V2_007_DisposedPurchaseOwnerDoesNotAdoptALateDurableWriteOrPublishFurtherEvents()
        {
            var repository=new MemoryCampaignRepository();var controller=await Fresh(repository);
            repository.HoldWrite=true;repository.CommitBeforeAcknowledgement=true;
            var old=controller.CurrentSession;var pending=controller.ExecuteAsync(new GameAction(GameActionKind.BuyEquipment,value:(int)StationKind.Prep),None);
            controller.Dispose();int events=0;controller.Changed+=()=>events++;repository.CompleteWrite();
            Assert.That((await pending).Failure,Is.EqualTo(FailureCode.Disposed));Assert.That(events,Is.Zero);
            Assert.That(old.Execute(new GameAction(GameActionKind.Navigate,page:GamePage.Menu)).Failure,Is.EqualTo(FailureCode.Disposed));
            using(var reload=new CampaignController(repository,new JsonCampaignSaveCodec()))
            {Assert.That((await reload.InitializeAsync(None)).Succeeded,Is.True);Assert.That(reload.CurrentSession.Snapshot.Equipment.Owned.Count,Is.EqualTo(1));Assert.That(reload.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(440));}
        }
        [Test] public async Task V2_008_PaidIngredientsReloadRefundsOnlyFoodButKeepsPurchasedEquipmentAndStableIds()
        {
            var repository=new MemoryCampaignRepository();using(var controller=await Fresh(repository))
            {
                await BuildLine(controller);var ids=controller.CurrentSession.Snapshot.Equipment.Owned.Select(e=>e.Id).ToArray();
                await Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));await Act(controller,new GameAction(GameActionKind.ForecastCart));
                await Act(controller,new GameAction(GameActionKind.BuyCart));Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(153));
                using(var reload=new CampaignController(repository,new JsonCampaignSaveCodec()))
                {
                    Assert.That((await reload.InitializeAsync(None)).Succeeded,Is.True);var view=reload.CurrentSession.Snapshot;
                    Assert.That(view.Shift.Money,Is.EqualTo(220));Assert.That(view.CartPaid,Is.False);Assert.That(view.Shift.Stock.Sum(s=>s.Available),Is.Zero);
                    CollectionAssert.AreEquivalent(ids,view.Equipment.Owned.Select(e=>e.Id));Assert.That(view.Shift.Stations.Count(s=>!s.IsFixed),Is.EqualTo(4));
                    Assert.That(view.Cart.Sum(line=>line.Price*line.Quantity),Is.EqualTo(67));
                }
            }
        }
        [Test] public async Task V2_009_RetryKeepsCapitalPurchasesButCannotKeepTheirRefundOrAccumulateRevenue()
        {
            var repository=new MemoryCampaignRepository();using(var controller=await Fresh(repository))
            {
                await BuildLine(controller);var ids=controller.CurrentSession.Snapshot.Equipment.Owned.Select(e=>e.Id).ToArray();
                await Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));await Act(controller,new GameAction(GameActionKind.ForecastCart));await Act(controller,new GameAction(GameActionKind.BuyCart));
                await Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));await Act(controller,new GameAction(GameActionKind.Start));
                controller.CurrentSession.AdvanceElapsedMilliseconds(0);for(int i=0;i<2400;i++)controller.CurrentSession.AdvanceElapsedMilliseconds(100);
                await controller.WaitForPendingAsync(None);Assert.That(controller.CurrentSession.Snapshot.Shift.Phase,Is.EqualTo(ShiftPhase.Closed));
                await Act(controller,new GameAction(GameActionKind.RetryCampaign));var retry=controller.CurrentSession.Snapshot;
                Assert.That(retry.Shift.Money,Is.EqualTo(220));Assert.That(retry.CartPaid,Is.False);CollectionAssert.AreEquivalent(ids,retry.Equipment.Owned.Select(e=>e.Id));
                Assert.That(retry.Shift.Stations.Count(s=>!s.IsFixed),Is.EqualTo(4));
            }
        }
        [Test] public async Task V2_010_UnownedCollidingOutsideAndArchitecturalEditsCannotChangeLayoutOrOwnership()
        {
            var repository=new MemoryCampaignRepository();using(var controller=await Fresh(repository))
            {
                string id=await Buy(controller,StationKind.Prep);int money=controller.CurrentSession.Snapshot.Shift.Money;
                foreach(var command in new[]{new GameAction(GameActionKind.DeployEquipment,"forged-id",anchor:new Cell(3,3)),new GameAction(GameActionKind.DeployEquipment,id,anchor:new Cell(10,8)),new GameAction(GameActionKind.DeployEquipment,id,anchor:new Cell(7,6)),new GameAction(GameActionKind.StoreEquipment,"serving-hatch")})
                    Assert.That((await controller.ExecuteAsync(command,None)).Succeeded,Is.False,command.Kind+" "+command.TargetId);
                Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned.Count,Is.EqualTo(1));Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned[0].IsDeployed,Is.False);
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(money));Assert.That(controller.CurrentSession.Snapshot.Shift.Stations.Count,Is.EqualTo(1));
                await Act(controller,new GameAction(GameActionKind.DeployEquipment,id,anchor:new Cell(3,2)));
                for(int rotation=0;rotation<4;rotation++)
                {await Act(controller,new GameAction(GameActionKind.PlaceStation,id,value:rotation,anchor:new Cell(3,2)));Assert.That(controller.CurrentSession.Snapshot.Shift.Stations.Single(s=>s.Id==id).Rotation,Is.EqualTo(rotation));}
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(money));
            }
        }
        [Test] public void V2_011_ArchivedCanonicalV1WireDecodesAndMigratesIdempotentlyWithoutGrantingMoneyOrCloningEquipment()
        {
            var wire=File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,"Tests/G4/Fixtures/legacy-v1-complete.json"));var codec=new JsonCampaignSaveCodec();
            Assert.That(codec.TryDecode(wire,out var old),Is.True,"Archived wire was created by the original Unity codec, not the current Encode method.");
            Assert.That(old.SchemaVersion,Is.EqualTo(1));Assert.That(old.ScenarioVersion,Is.EqualTo("campaign-technical-v1"));
            int money=old.Checkpoint.Money;var oldIds=old.Plan.Stations.Where(s=>!s.IsFixed).Select(s=>s.Id).ToArray();
            Assert.That(CampaignSaveValidator.TryMigrate(old,out var migrated,out var reason),Is.True,reason);
            Assert.That(migrated.SchemaVersion,Is.EqualTo(2));Assert.That(migrated.Checkpoint.Money,Is.EqualTo(money));
            CollectionAssert.AreEquivalent(oldIds,migrated.Checkpoint.Equipment.Select(e=>e.Id));Assert.That(old.SchemaVersion,Is.EqualTo(1));
            Assert.That(codec.TryDecode(codec.Encode(migrated),out var transported),Is.True);
            Assert.That(CampaignSaveValidator.TryMigrate(transported,out var again,out reason),Is.True,reason);
            CollectionAssert.AreEquivalent(oldIds,again.Checkpoint.Equipment.Select(e=>e.Id));Assert.That(again.Checkpoint.Money,Is.EqualTo(money));
        }
        [Test] public async Task V2_012_RuntimeRecipeCatalogReallyMakesSandwichColdWithoutAddingASeventhRecipe()
        {
            using(var controller=await Fresh(new MemoryCampaignRepository()))
            {
                var recipes=controller.CurrentSession.Snapshot.Recipes;Assert.That(recipes.Count,Is.EqualTo(6));
                var sandwich=recipes.Single(r=>r.Id=="sandwich");CollectionAssert.AreEqual(new[]{StationKind.Prep,StationKind.Assembly},sandwich.Stations);
                CollectionAssert.AreEqual(new[]{70,30},sandwich.Operations.Select(o=>o.BaseTicks));Assert.That(sandwich.Name,Does.Not.Contain("Горячий"));
                CollectionAssert.AreEqual(new[]{StationKind.Prep,StationKind.Assembly},PlanningRecipes.All.Single(r=>r.Id=="sandwich").Steps.Select(s=>s.Station));
                CollectionAssert.AreEqual(new[]{StationKind.Stove,StationKind.Assembly},BaselineRecipes.All.Single(r=>r.Id=="sandwich").Steps.Select(s=>s.Station),"Legacy recipe baseline remains separately reproducible.");
            }
        }
        [Test] public async Task V2_013_BuyingAfterPaidFoodReloadsAtEquipmentCostWithoutCapitalizingRefundedFood()
        {
            var repository=new MemoryCampaignRepository();using(var controller=await Fresh(repository))
            {
                await BuildLine(controller);await Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));
                await Act(controller,new GameAction(GameActionKind.ForecastCart));await Act(controller,new GameAction(GameActionKind.BuyCart));
                await Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));
                string extra=await Buy(controller,StationKind.Prep);
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(93));Assert.That(controller.CurrentSession.Snapshot.CartPaid,Is.True);
                using(var reload=new CampaignController(repository,new JsonCampaignSaveCodec()))
                {
                    Assert.That((await reload.InitializeAsync(None)).Succeeded,Is.True);
                    Assert.That(reload.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(160),"500 - permanent equipment340; only the67 food receipt is refunded.");
                    Assert.That(reload.CurrentSession.Snapshot.Equipment.Owned.Count,Is.EqualTo(5));Assert.That(reload.CurrentSession.Snapshot.Equipment.Owned.Any(e=>e.Id==extra),Is.True);
                    Assert.That(reload.CurrentSession.Snapshot.CartPaid,Is.False);Assert.That(reload.CurrentSession.Snapshot.Shift.Stock.Sum(s=>s.Available),Is.Zero);
                }
            }
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void V2_014_ValidatorRejectsForgedOwnershipAndIdentityCounterWithoutChangingTheInput(int defect)
        {
            var state=CampaignRules.NewCampaign("forged-ownership");
            state.Checkpoint.Equipment=new[]{new EquipmentSave{Id="equipment-1",Kind=(int)StationKind.Prep}};state.Checkpoint.NextEquipmentId=2;
            if(defect==0)state.Checkpoint.Equipment=new[]{state.Checkpoint.Equipment[0],new EquipmentSave{Id="equipment-1",Kind=(int)StationKind.Stove}};
            if(defect==1)state.Checkpoint.Equipment[0].Kind=(int)StationKind.Hatch;
            if(defect==2)state.Checkpoint.NextEquipmentId=1;
            if(defect==3)state.Plan.Stations=state.Plan.Stations.Concat(new[]{new StationSave{Id="unowned",ZoneId="kitchen",Kind=(int)StationKind.Prep,X=0,Y=2}}).ToArray();
            if(defect==4)state.Checkpoint.Equipment[0].Id="equipment-invalid";
            string before=new JsonCampaignSaveCodec().Encode(state);
            Assert.That(CampaignSaveValidator.TryValidate(state,out _),Is.False);
            Assert.That(new JsonCampaignSaveCodec().Encode(state),Is.EqualTo(before));
            Assert.That(CampaignSaveValidator.TryMigrate(state,out var migrated,out _),Is.False);Assert.That(migrated,Is.Null);
        }
        [TestCase(2,"B",1)] [TestCase(4,"C",2)]
        public async Task V2_015_ClosedRoomBoundaryCanAdvanceDirectlyWithoutOpeningPreviewOrLosingWarehouse(int completed,string room,int hatches)
        {
            var state=CampaignFixtures.Initial();
            for(int shift=1;shift<=completed;shift++)
            {
                var definition=ShiftDefinition.Baseline[shift-1];int delivered=definition.Goal;
                state=CampaignProgression.ReplaceResult(state,new ResultSave{ShiftNumber=shift,AttemptId=state.AttemptId,Seed=(uint)shift,Delivered=delivered,
                    Missed=definition.DemandCount-delivered,PotentialDemand=definition.DemandCount,Revenue=delivered*14,FixedCosts=50,
                    Money=state.Checkpoint.Money+delivered*14-50,GoalReached=true,Stars=1,DeliveredElapsedTicks=500L*delivered});
                if(shift<completed){var decision=CampaignRules.ConfirmAdvance(state,state.Plan,RHK.Economy.Contracts.UpgradeFlags.None);Assert.That(decision.Succeeded,Is.True,decision.Result.Detail);state=decision.Candidate;}
            }
            var expected=state.Checkpoint.Equipment.Select(e=>e.Id).ToArray();int money=state.CurrentResult.Money;
            var repository=new MemoryCampaignRepository{Primary=new JsonCampaignSaveCodec().Encode(state)};
            using(var controller=new CampaignController(repository,new JsonCampaignSaveCodec()))
            {
                Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.True);
                Assert.That(controller.CurrentSession.Snapshot.Campaign.IsEditingNextPlan,Is.False);
                await Act(controller,new GameAction(GameActionKind.ConfirmAdvance));
                var view=controller.CurrentSession.Snapshot;
                Assert.That(view.KitchenConfigurationId,Is.EqualTo(room));Assert.That(view.Shift.Money,Is.EqualTo(money));
                CollectionAssert.AreEquivalent(expected,view.Equipment.Owned.Select(e=>e.Id));Assert.That(view.Equipment.Owned.All(e=>!e.IsDeployed),Is.True);
                Assert.That(view.Shift.Stations.Count,Is.EqualTo(hatches));Assert.That(view.Shift.Stations.All(s=>s.IsFixed),Is.True);
            }
        }
        [TestCase(false)] [TestCase(true)]
        public async Task V2_016_IncompleteMenuDraftsRemainReadableAndCannotBuyOrStartDuringEverySelectionStep(bool nextPlanEditor)
        {
            var repository=new MemoryCampaignRepository();
            if(nextPlanEditor)repository.Primary=new JsonCampaignSaveCodec().Encode(ClosedFixture(4));
            var controller=nextPlanEditor?new CampaignController(repository,new JsonCampaignSaveCodec()):await Fresh(repository);
            using(controller)
            {
                if(nextPlanEditor){Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.True);await Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));}
                await Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Menu));
                var original=controller.CurrentSession.Snapshot;var originalIds=original.Equipment.Owned.Select(e=>e.Id).ToArray();int money=original.Shift.Money;
                var remove=original.DraftMenu.ToArray();var add=nextPlanEditor?new[]{"salad","sandwich","cheese-salad"}:remove;
                var steps=remove.Concat(add).ToArray();
                for(int index=0;index<steps.Length;index++)
                {
                    await Act(controller,new GameAction(GameActionKind.ToggleRecipe,steps[index]));
                    var view=controller.CurrentSession.Snapshot; // This read previously threw for a partial menu.
                    int expected=index<3?2-index:index-2;
                    Assert.That(view.DraftMenu.Count,Is.EqualTo(expected));Assert.That(view.Shift.Money,Is.EqualTo(money));
                    CollectionAssert.AreEquivalent(originalIds,view.Equipment.Owned.Select(e=>e.Id));
                    if(view.DraftMenu.Count<3)
                    {
                        Assert.That(view.Equipment.Catalog.All(e=>!e.CanBuy),Is.True,"An incomplete selection cannot authorize equipment spending.");
                        Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen),None)).Succeeded,Is.False);
                        Assert.That((await controller.ExecuteAsync(new GameAction(GameActionKind.Start),None)).Succeeded,Is.False);
                    }
                }
                CollectionAssert.AreEquivalent(add,controller.CurrentSession.Snapshot.DraftMenu);
                await Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));
                Assert.That(controller.CurrentSession.Snapshot.Campaign.IsEditingNextPlan,Is.EqualTo(nextPlanEditor));
                Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(money));
            }
        }
        [TestCase(0)] [TestCase(2)] [TestCase(4)]
        public async Task PlacementPreviewAndDurableCommitAgreeForEveryTileRotationAndOwnedStation(int completed)
        {
            var state=completed==0?CampaignFixtures.Initial():ClosedFixture(completed);var repository=new MemoryCampaignRepository{Primary=new JsonCampaignSaveCodec().Encode(state)};
            using(var controller=new CampaignController(repository,new JsonCampaignSaveCodec()))
            {
                await Act(controller,new GameAction(GameActionKind.InitializeCampaign));if(completed==0)await Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Menu));
                await Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));await Act(controller,new GameAction(GameActionKind.ResetLayout));
                int money=controller.CurrentSession.Snapshot.Shift.Money;var ids=controller.CurrentSession.Snapshot.Equipment.Owned.Select(e=>e.Id).ToArray();
                foreach(var id in ids)for(int rotation=0;rotation<4;rotation++)for(int y=0;y<8;y++)for(int x=0;x<10;x++)
                {
                    var before=controller.Export();var preview=controller.CurrentSession.PreviewPlacement(id,new Cell(x,y),rotation);
                    Assert.That(controller.Export().Revision,Is.EqualTo(before.Revision),"Preview is read-only.");
                    bool deployed=controller.CurrentSession.Snapshot.Shift.Stations.Any(st=>st.Id==id);
                    var result=await controller.ExecuteAsync(new GameAction(deployed?GameActionKind.PlaceStation:GameActionKind.DeployEquipment,id,value:rotation,anchor:new Cell(x,y)),None);
                    Assert.That(result.Succeeded,Is.EqualTo(preview.Allowed),"room="+controller.CurrentSession.Snapshot.KitchenConfigurationId+" id="+id+" cell="+x+","+y+" rotation="+rotation+" preview="+preview.Reason+" commit="+result.Failure+":"+result.Detail);
                    Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(money));CollectionAssert.AreEquivalent(ids,controller.CurrentSession.Snapshot.Equipment.Owned.Select(e=>e.Id));
                    if(!preview.Allowed)Assert.That(controller.Export().Revision,Is.EqualTo(before.Revision),"Denied placement cannot commit a save.");
                }
            }
        }

        private static CampaignSave ClosedFixture(int count)
        {
            var state=CampaignFixtures.Initial();
            for(int shift=1;shift<=count;shift++)
            {
                var definition=ShiftDefinition.Baseline[shift-1];int delivered=definition.Goal;
                state=CampaignProgression.ReplaceResult(state,new ResultSave{ShiftNumber=shift,AttemptId=state.AttemptId,Seed=(uint)shift,Delivered=delivered,
                    Missed=definition.DemandCount-delivered,PotentialDemand=definition.DemandCount,Revenue=delivered*14,FixedCosts=50,
                    Money=state.Checkpoint.Money+delivered*14-50,GoalReached=true,Stars=1,DeliveredElapsedTicks=500L*delivered});
                if(shift<count){var decision=CampaignRules.ConfirmAdvance(state,state.Plan,RHK.Economy.Contracts.UpgradeFlags.None);Assert.That(decision.Succeeded,Is.True,decision.Result.Detail);state=decision.Candidate;}
            }
            return state;
        }
        private static async Task<CampaignController> Fresh(MemoryCampaignRepository repository)
        {
            var controller=new CampaignController(repository,new JsonCampaignSaveCodec());Assert.That((await controller.InitializeAsync(None)).Succeeded,Is.True);
            await Act(controller,new GameAction(GameActionKind.NewCampaign));await Act(controller,new GameAction(GameActionKind.SkipTutorial));
            await Act(controller,new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));return controller;
        }
        private static async Task<string> Buy(CampaignController controller,StationKind kind)
        {
            var before=controller.CurrentSession.Snapshot.Equipment.Owned.Select(e=>e.Id).ToArray();await Act(controller,new GameAction(GameActionKind.BuyEquipment,value:(int)kind));
            return controller.CurrentSession.Snapshot.Equipment.Owned.Single(e=>!before.Contains(e.Id)).Id;
        }
        private static async Task BuildLine(CampaignController controller)
        {
            var kinds=new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly};var anchors=new[]{new Cell(0,6),new Cell(0,2),new Cell(4,6),new Cell(4,1)};
            for(int i=0;i<kinds.Length;i++){string id=await Buy(controller,kinds[i]);await Act(controller,new GameAction(GameActionKind.DeployEquipment,id,anchor:anchors[i]));}
            Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(220));
        }
        private static async Task Act(CampaignController controller,GameAction action)
        {var result=await controller.ExecuteAsync(action,None);Assert.That(result.Succeeded,Is.True,action.Kind+" "+action.TargetId+": "+result.Failure+" "+result.Detail);}
    }
}
