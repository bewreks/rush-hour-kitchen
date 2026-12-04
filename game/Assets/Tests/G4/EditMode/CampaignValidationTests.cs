using System;
using System.Linq;
using NUnit.Framework;
using RHK.Application;
using RHK.Campaign.Contracts;
using RHK.Persistence;

namespace RHK.Tests.G4
{
    public sealed class CampaignValidationTests
    {
        [Test] public void G4_SAVE_001_ARealInitialCampaignAndIndependentPartialDraftRemainValid()
        {
            var state = CampaignFixtures.Initial();
            Assert.That(state.Checkpoint.Money, Is.EqualTo(220)); Assert.That(state.ShiftNumber, Is.EqualTo(1));
            state.Plan.Menu = new[] { "salad", "soup" }; state.Plan.Crew = new[] { state.Plan.Crew[0] };
            Assert.That(CampaignSaveValidator.TryValidate(state, out var reason), Is.True, reason);
            CollectionAssert.AreEquivalent(new[] { "salad", "burger", "soup" }, state.Plan.ConfirmedMenu);
            Assert.That(state.Plan.ConfirmedCrew.Length, Is.EqualTo(2));
        }
        [Test] public void G4_SAVE_002_NegativeClosedResultIsValidWhileItsFinancialCheckpointRemainsNonnegative()
        {
            var state = CampaignFixtures.NegativeResult();
            Assert.That(CampaignSaveValidator.TryValidate(state, out var reason), Is.True, reason);
            Assert.That(state.CurrentResult.Money, Is.EqualTo(-70)); Assert.That(state.CurrentResult.GoalReached, Is.False);
            Assert.That(state.Checkpoint.Money, Is.EqualTo(220));
        }
        [TestCase("schema")] [TestCase("catalog")] [TestCase("scenario")] [TestCase("grid")]
        [TestCase("revision")] [TestCase("attempt")] [TestCase("nextAttempt")] [TestCase("shift0")] [TestCase("shift7")]
        [TestCase("phase")] [TestCase("seed")] [TestCase("checkpointMoney")] [TestCase("upgradeBits")] [TestCase("uncommittedUpgrade")]
        [TestCase("duplicateStock")] [TestCase("unknownStock")] [TestCase("negativeStock")] [TestCase("nullCheckpoint")] [TestCase("nullPlan")]
        [TestCase("nullCrew")] [TestCase("unknownRecipe")] [TestCase("lockedRecipe")] [TestCase("duplicateCrew")]
        [TestCase("stationKind")] [TestCase("outsideFloor")] [TestCase("fixedHatch")] [TestCase("fixedFlag")]
        [TestCase("tutorialBits")] [TestCase("missingPrefix")] [TestCase("nullBest")]
        public void G4_SAVE_003_InvalidVersionContextIdsRangesAndGeometryAreRejectedWithoutMutatingSource(string fault)
        {
            var state = CampaignFixtures.Initial();
            switch (fault)
            {
                case "schema": state.SchemaVersion = 999; break; case "catalog": state.CatalogVersion = "unknown"; break;
                case "scenario": state.ScenarioVersion = "unknown"; break; case "grid": state.GridVersion = 7; break;
                case "revision": state.Revision = -1; break; case "attempt": state.AttemptId = 0; break; case "nextAttempt": state.NextAttemptId = state.AttemptId; break;
                case "shift0": state.ShiftNumber = 0; break; case "shift7": state.ShiftNumber = 7; break; case "phase": state.Phase = 3; break; case "seed": state.Seed = 777; break;
                case "checkpointMoney": state.Checkpoint.Money = -1; break; case "upgradeBits": state.Checkpoint.Upgrades = 16; break; case "uncommittedUpgrade": state.Checkpoint.IntershiftChoiceCommitted = false; break;
                case "duplicateStock": state.Checkpoint.Stock = new[] { CampaignFixtures.Stock("meat",1), CampaignFixtures.Stock("meat",1) }; break;
                case "unknownStock": state.Checkpoint.Stock = new[] { CampaignFixtures.Stock("nonexistent",1) }; break;
                case "negativeStock": state.Checkpoint.Stock = new[] { CampaignFixtures.Stock("meat",-1) }; break;
                case "nullCheckpoint": state.Checkpoint = null; break; case "nullPlan": state.Plan = null; break; case "nullCrew": state.Plan.Crew[0] = null; break;
                case "unknownRecipe": state.Plan.Menu[0] = "unknown"; break; case "lockedRecipe": state.Plan.Menu[0] = "sandwich"; break;
                case "duplicateCrew": state.Plan.Crew[1].ChefId = state.Plan.Crew[0].ChefId; break;
                case "stationKind": state.Plan.Stations[0].Kind = 999; break; case "outsideFloor": state.Plan.Stations[0].X = 999; break;
                case "fixedHatch": state.Plan.Stations.Single(s => s.IsFixed).X--; break; case "fixedFlag": state.Plan.Stations.Single(s => s.IsFixed).IsFixed = false; break;
                case "tutorialBits": state.TutorialCompleted = 64; break; case "missingPrefix": state.ShiftNumber = 2; state.Seed = 2; break; case "nullBest": state.BestResults = null; break;
                default: Assert.Fail("Unknown QA mutation"); break;
            }
            var codec = new JsonCampaignSaveCodec(); string before = codec.Encode(state);
            Assert.That(CampaignSaveValidator.TryValidate(state, out var reason), Is.False); Assert.That(reason, Is.Not.Null.And.Not.Empty);
            Assert.That(codec.Encode(state), Is.EqualTo(before));
        }
        [Test] public void G4_SAVE_004_Grid3MigrationResetsOnlyPlacementAndDefensivelyCopiesEconomyCrewAndCart()
        {
            var state = CampaignFixtures.LegacyInitial(); state.GridVersion = 3; state.Checkpoint.Money = 123; state.Checkpoint.Upgrades = 1;
            state.Checkpoint.Stock = new[] { CampaignFixtures.Stock("vegetables",5), CampaignFixtures.Stock("meat",1) };
            state.Plan.Crew[0].ChefId = "lev"; state.Plan.ConfirmedCrew[0].ChefId = "lev";
            state.Plan.Cart = new[] { CampaignFixtures.Stock("vegetables",2) }; state.Plan.Stations[0].X = 999;
            Assert.That(CampaignSaveValidator.TryMigrate(state, out var migrated, out var reason), Is.True, reason);
            Assert.That(migrated.GridVersion, Is.EqualTo(6)); Assert.That(migrated.Checkpoint.Money, Is.EqualTo(123)); Assert.That(migrated.Checkpoint.Upgrades, Is.EqualTo(1));
            Assert.That(migrated.Checkpoint.Stock.Single(s => s.IngredientId == "vegetables").Quantity, Is.EqualTo(5));
            Assert.That(migrated.Plan.Crew[0].ChefId, Is.EqualTo("lev")); Assert.That(migrated.Plan.Cart[0].Quantity, Is.EqualTo(2));
            var fridge = migrated.Plan.Stations.Single(s => s.Id == "fridge"); Assert.That(fridge.X, Is.Zero); Assert.That(fridge.Y, Is.EqualTo(6)); Assert.That(fridge.Rotation, Is.Zero);
            migrated.Checkpoint.Stock[0].Quantity = 800; migrated.Plan.Crew[0].ChefId = "misha"; migrated.Plan.Cart[0].Quantity = 900;
            Assert.That(state.Checkpoint.Stock[0].Quantity, Is.EqualTo(5)); Assert.That(state.Plan.Crew[0].ChefId, Is.EqualTo("lev")); Assert.That(state.Plan.Cart[0].Quantity, Is.EqualTo(2));
            Assert.That(state.GridVersion, Is.EqualTo(3)); Assert.That(state.Plan.Stations[0].X, Is.EqualTo(999));
        }
        [Test] public void G4_SAVE_005_MigrationDoesNotLaunderInvalidEconomyOrUnsupportedSchema()
        {
            var state = CampaignFixtures.LegacyInitial(); state.GridVersion = 3; state.Checkpoint.Stock = new[] { CampaignFixtures.Stock("unknown",1) };
            Assert.That(CampaignSaveValidator.TryMigrate(state, out var invalid, out _), Is.False); Assert.That(invalid, Is.Null);
            state.Checkpoint.Stock = Array.Empty<StockSave>(); state.SchemaVersion = 999;
            Assert.That(CampaignSaveValidator.TryMigrate(state, out invalid, out _), Is.False); Assert.That(invalid, Is.Null);
        }
        [Test] public void G4_SAVE_006_HugePositiveCountersCannotWrapIntoAValidSmallDemandOrStars()
        {
            var state = CampaignFixtures.Closed(); var result = state.CurrentResult;
            result.Delivered = int.MaxValue; result.Missed = int.MaxValue; result.Lost = 12;
            result.Revenue = 0; result.PurchaseCost = 0; result.Fines = 24; result.Money = 146; result.GoalReached = true; result.Stars = 3; result.DeliveredElapsedTicks = 0;
            Assert.That(CampaignSaveValidator.TryValidate(state, out _), Is.False);
        }
        [TestCase("stars")] [TestCase("ledger")] [TestCase("context")] [TestCase("phase")] [TestCase("fines")] [TestCase("nonprepPaid")]
        public void G4_SAVE_007_AResultCannotForgeStarsMoneyAttemptOrPendingPhase(string fault)
        {
            var state = CampaignFixtures.Closed(); Assert.That(CampaignSaveValidator.TryValidate(state, out var baseline), Is.True, baseline);
            if (fault == "stars") state.CurrentResult.Stars = 3;
            if (fault == "ledger") state.CurrentResult.Money++;
            if (fault == "context") state.CurrentResult.AttemptId++;
            if (fault == "phase") state.Phase = 0;
            if (fault == "fines") state.CurrentResult.Fines = 2;
            if (fault == "nonprepPaid") state.Plan.CartPaid = true;
            Assert.That(CampaignSaveValidator.TryValidate(state, out _), Is.False);
        }
    }
}
