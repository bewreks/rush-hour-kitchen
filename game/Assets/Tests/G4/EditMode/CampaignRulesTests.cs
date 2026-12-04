using System;
using System.Linq;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign;
using RHK.Campaign.Contracts;
using RHK.Economy.Contracts;
using RHK.Orders;
using RHK.Persistence;

namespace RHK.Tests.G4
{
    public sealed class CampaignRulesTests
    {
        [Test] public void G4_ADVANCE_001_ExactReserveBoundary74Pays60Keeps14AndCreatesThePostUpgradeCheckpoint()
        {
            var state = CampaignFixtures.Closed(74, CampaignFixtures.Stock("vegetables",1), CampaignFixtures.Stock("meat",1));
            var decision = CampaignRules.ConfirmAdvance(state, state.Plan, UpgradeFlags.SharpKnife);
            Assert.That(decision.Succeeded, Is.True, decision.Result.Detail);
            Assert.That(decision.Quote.MinimumCost, Is.EqualTo(14)); Assert.That(decision.Quote.RemainingMoney, Is.EqualTo(14)); Assert.That(decision.Quote.WarnForecast, Is.True);
            var next = decision.Candidate; Assert.That(next.ShiftNumber, Is.EqualTo(2)); Assert.That(next.Checkpoint.Money, Is.EqualTo(14));
            Assert.That(next.Checkpoint.Upgrades, Is.EqualTo((int)UpgradeFlags.SharpKnife)); Assert.That(next.Checkpoint.IntershiftChoiceCommitted, Is.True);
            Assert.That(next.CompletedResults.Length, Is.EqualTo(1)); Assert.That(next.CurrentResult, Is.Null); Assert.That(CampaignProgression.CanReplay(next), Is.False);
            Assert.That(next.AttemptId, Is.EqualTo(state.NextAttemptId)); Assert.That(next.Plan.CartPaid, Is.False);
            Assert.That(state.CurrentResult.Money, Is.EqualTo(74)); Assert.That(state.Checkpoint.Money, Is.EqualTo(220)); Assert.That(CampaignProgression.CanReplay(state), Is.True);
        }
        [Test] public void G4_ADVANCE_002_OneBelowReserveRejectsEveryPartOfTheTransitionAndKeepsReplay()
        {
            var state = CampaignFixtures.Closed(73, CampaignFixtures.Stock("vegetables",1), CampaignFixtures.Stock("meat",1));
            var codec = new JsonCampaignSaveCodec(); string before = codec.Encode(state);
            var decision = CampaignRules.ConfirmAdvance(state, state.Plan, UpgradeFlags.SharpKnife);
            Assert.That(decision.Succeeded, Is.False); Assert.That(decision.Result.Failure, Is.EqualTo(FailureCode.InsufficientMoney)); Assert.That(decision.Candidate, Is.Null);
            Assert.That(codec.Encode(state), Is.EqualTo(before)); Assert.That(CampaignProgression.CanReplay(state), Is.True);
        }
        [TestCase(21,false)] [TestCase(22,true)]
        public void G4_ADVANCE_003_ExplicitNoPurchaseStillChecksMinimumResources(int money,bool allowed)
        {
            var state = CampaignFixtures.Closed(money);
            var decision = CampaignRules.ConfirmAdvance(state,state.Plan,UpgradeFlags.None);
            Assert.That(decision.Succeeded, Is.EqualTo(allowed)); Assert.That(decision.Quote.MinimumCost, Is.EqualTo(22));
            if (allowed) { Assert.That(decision.Candidate.Checkpoint.Money, Is.EqualTo(22)); Assert.That(decision.Candidate.Checkpoint.Upgrades, Is.Zero); }
            else { Assert.That(state.ShiftNumber, Is.EqualTo(1)); Assert.That(state.ResultPending, Is.True); }
        }
        [Test] public void G4_ADVANCE_004_OwnedOrCombinedUpgradeAndRepeatedConfirmationCannotBuyAgain()
        {
            var state = CampaignFixtures.Closed(); state.Checkpoint.Upgrades = (int)UpgradeFlags.SharpKnife;
            Assert.That(CampaignRules.ConfirmAdvance(state,state.Plan,UpgradeFlags.SharpKnife).Succeeded, Is.False);
            Assert.That(CampaignRules.ConfirmAdvance(state,state.Plan,UpgradeFlags.Assembly|UpgradeFlags.Training).Succeeded, Is.False);
            var accepted = CampaignRules.ConfirmAdvance(state,state.Plan,UpgradeFlags.Assembly); Assert.That(accepted.Succeeded, Is.True);
            var next = accepted.Candidate; int money = next.Checkpoint.Money;
            Assert.That(CampaignRules.ConfirmAdvance(next,next.Plan,UpgradeFlags.Training).Result.Failure, Is.EqualTo(FailureCode.InvalidPhase));
            Assert.That(next.Checkpoint.Money, Is.EqualTo(money));
        }
        [Test] public void G4_ADVANCE_005_DecisionAndSourceArraysCannotAliasCallerEdits()
        {
            var state = CampaignFixtures.Closed(74,CampaignFixtures.Stock("vegetables",1),CampaignFixtures.Stock("meat",1));
            var plan = CampaignSaveCopy.Clone(state.Plan); var decision = CampaignRules.ConfirmAdvance(state,plan,UpgradeFlags.SharpKnife); Assert.That(decision.Succeeded, Is.True);
            plan.Menu[0] = "unknown"; plan.Crew[0].ChefId = "unknown"; state.CurrentResult.AvailableStock[0].Quantity = 800;
            var one = decision.Candidate; one.Plan.Menu[0] = "unknown"; one.Checkpoint.Stock[0].Quantity = 900;
            var two = decision.Candidate; Assert.That(two.Plan.Menu, Does.Not.Contain("unknown")); Assert.That(two.Plan.Crew[0].ChefId, Is.Not.EqualTo("unknown"));
            Assert.That(two.Checkpoint.Stock[0].Quantity, Is.EqualTo(1));
        }
        [Test] public void G4_RETRY_001_PostUpgradeCheckpointSurvivesRetryAndCannotBecomeResultPlusAnotherReward()
        {
            var state = CampaignFixtures.Closed(74,CampaignFixtures.Stock("vegetables",1),CampaignFixtures.Stock("meat",1));
            var next = CampaignRules.ConfirmAdvance(state,state.Plan,UpgradeFlags.SharpKnife).Candidate;
            var retry = CampaignProgression.Retry(next);
            Assert.That(retry.Checkpoint.Money, Is.EqualTo(14)); Assert.That(retry.Checkpoint.Upgrades, Is.EqualTo((int)UpgradeFlags.SharpKnife));
            Assert.That(retry.Checkpoint.IntershiftChoiceCommitted, Is.True); Assert.That(retry.Checkpoint.Stock.Single(s=>s.IngredientId=="meat").Quantity, Is.EqualTo(1));
            Assert.That(retry.Seed, Is.EqualTo(next.Seed)); Assert.That(retry.AttemptId, Is.GreaterThan(next.AttemptId));
            Assert.That(retry.CurrentResult, Is.Null); Assert.That(retry.ResultPending, Is.False); Assert.That(retry.Plan.CartPaid, Is.False);
            Assert.That(CampaignRules.ConfirmAdvance(retry,retry.Plan,UpgradeFlags.Training).Succeeded, Is.False);
        }
        [Test] public void G4_RETRY_002_ReplayedCompletedResultReplacesRevenueAndBestDoesNotUnlockProgress()
        {
            var old = CampaignFixtures.Closed(); old.BestResults = new[] { CampaignSaveCopy.Clone(old.CurrentResult) };
            var retry = CampaignProgression.Retry(old);
            Assert.That(CampaignProgression.CompletedCount(retry), Is.Zero, "An archived best score is not a committed completion.");
            var replacement = CampaignSaveCopy.Clone(old.CurrentResult); replacement.AttemptId = retry.AttemptId;
            replacement.Delivered = 7; replacement.Missed = 3; replacement.Revenue = 98; replacement.PurchaseCost = 0;
            replacement.Money = 268; replacement.DeliveredElapsedTicks = 3500;
            var replayed = CampaignProgression.ReplaceResult(retry,replacement);
            Assert.That(CampaignSaveValidator.TryValidate(replayed,out var reason), Is.True, reason);
            var advance = CampaignRules.ConfirmAdvance(replayed,replayed.Plan,UpgradeFlags.None); Assert.That(advance.Succeeded, Is.True);
            Assert.That(advance.Candidate.Checkpoint.Money, Is.EqualTo(268), "220 +98 -50, with no old84 added.");
            Assert.That(advance.Candidate.CompletedResults.Length, Is.EqualTo(1)); Assert.That(advance.Candidate.CompletedResults[0].Revenue, Is.EqualTo(98));
            Assert.That(old.CurrentResult.Revenue, Is.EqualTo(84));
        }
        [Test] public void G4_CAMPAIGN_001_SixPureTransitionsUnlockOnlyTheConfirmedThresholdsAndNeverCreateASeventhShift()
        {
            var state = CampaignFixtures.Initial();
            var counts = new[] {10,14,16,17,18,20}; var goals = new[] {6,9,10,11,12,14};
            var ownedIds=state.Checkpoint.Equipment.Select(e=>e.Id).ToArray();
            for (int shift = 1; shift <= 6; shift++)
            {
                Assert.That(state.ShiftNumber, Is.EqualTo(shift));
                int delivered = goals[shift-1]; int revenue = delivered*14;
                var result = new ResultSave { ShiftNumber=shift,AttemptId=state.AttemptId,Seed=(uint)shift,Delivered=delivered,Missed=counts[shift-1]-delivered,PotentialDemand=counts[shift-1],Revenue=revenue,FixedCosts=50,Money=state.Checkpoint.Money+revenue-50,GoalReached=true,Stars=1,DeliveredElapsedTicks=500L*delivered };
                state = CampaignProgression.ReplaceResult(state,result);
                Assert.That(CampaignSaveValidator.TryValidate(state,out var reason), Is.True, reason);
                var unlocked = BaselineRecipes.All.Where(recipe=>CampaignProgression.IsRecipeUnlocked(recipe.UnlockedAfterShift,state)).Select(recipe=>recipe.Id).ToArray();
                Assert.That(unlocked.Contains("sandwich"), Is.EqualTo(shift>=2)); Assert.That(unlocked.Contains("stew"), Is.EqualTo(shift>=3)); Assert.That(unlocked.Contains("cheese-salad"), Is.EqualTo(shift>=4));
                Assert.That(CampaignProgression.CompletedCount(state), Is.EqualTo(shift));
                var nextPlan=CampaignSaveCopy.Clone(state.Plan);
                // The fifth shift is a cold-only brief; preparation must follow its real menu contract.
                if(shift==4)nextPlan.Menu=new[]{"salad","sandwich","cheese-salad"};
                if(shift==5)nextPlan.Menu=new[]{"salad","burger","soup"};
                var decision = CampaignRules.ConfirmAdvance(state,nextPlan,UpgradeFlags.None);
                if (shift<6)
                {
                    Assert.That(decision.Succeeded, Is.True, decision.Result.Detail); state=decision.Candidate;
                    CollectionAssert.AreEquivalent(ownedIds,state.Checkpoint.Equipment.Select(e=>e.Id),"Changing physical rooms preserves purchased ownership.");
                    if(shift==2||shift==4)Assert.That(state.Plan.Stations.All(s=>s.IsFixed),Is.True,"A new room returns movable objects to the permanent store.");
                    Assert.That(CampaignKitchenConfigurations.Id(state.ShiftNumber),Is.EqualTo(shift<2?"A":shift<4?"B":"C"));
                }
                else { Assert.That(state.CampaignComplete, Is.True); Assert.That(decision.Result.Failure, Is.EqualTo(FailureCode.InvalidPhase)); }
            }
        }
    }
}
