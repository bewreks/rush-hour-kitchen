using System;
using System.Linq;
using NUnit.Framework;
using RHK.Application;
using RHK.Core;
using RHK.Kitchen.Contracts;

namespace RHK.Tests.G4
{
    public sealed class CampaignScenarioTests
    {
        [TestCase(1,10)] [TestCase(2,14)] [TestCase(3,16)] [TestCase(4,17)] [TestCase(5,18)] [TestCase(6,20)]
        public void G4_SCENARIO_001_EachFullScenarioKeepsItsApprovedCountCutoffAndReplayAcrossMenuPermutations(int shift, int count)
        {
            var menu = new[] { "salad", "burger", "soup" };
            var a = CampaignScenarios.Generate(shift, CampaignScenarios.Seed(shift), menu);
            var b = CampaignScenarios.Generate(shift, CampaignScenarios.Seed(shift), menu.Reverse());
            Assert.That(a.Count, Is.EqualTo(count)); Assert.That(a.Select(d => d.Id), Is.Unique);
            Assert.That(a.All(d => d.AtTick >= 0 && d.AtTick < 2100 && menu.Contains(d.RecipeId)), Is.True);
            CollectionAssert.AreEqual(a.Select(d => d.Id + "/" + d.AtTick + "/" + d.RecipeId), b.Select(d => d.Id + "/" + d.AtTick + "/" + d.RecipeId));
        }
        [Test] public void G4_SCENARIO_002_DeclaredTechnicalBurstVersionHasOneAndTwoConcentratedWindows()
        {
            Assert.That(CampaignScenarios.Version, Is.EqualTo("campaign-technical-v1"));
            var second = CampaignScenarios.Generate(2, 2, new[] { "salad", "burger", "soup" });
            CollectionAssert.AreEqual(new[] { 3, 7, 4 }, new[] { second.Count(d => d.AtTick < 700), second.Count(d => d.AtTick >= 700 && d.AtTick < 1050), second.Count(d => d.AtTick >= 1050) });
            var sixth = CampaignScenarios.Generate(6, 6, new[] { "salad", "burger", "soup" });
            CollectionAssert.AreEqual(new[] { 3, 6, 3, 6, 2 }, new[] { sixth.Count(d => d.AtTick < 400), sixth.Count(d => d.AtTick >= 400 && d.AtTick < 700), sixth.Count(d => d.AtTick >= 700 && d.AtTick < 1200), sixth.Count(d => d.AtTick >= 1200 && d.AtTick < 1500), sixth.Count(d => d.AtTick >= 1500) });
        }
        [Test] public void G4_SCENARIO_003_ThirdShiftMatchesItsFrozenWeightedTechnicalDemandGolden()
        {
            // campaign-technical-v1, seed3, weights Stove=2 / other=1. This is
            // technical versioning evidence, not approval of subjective campaign balance.
            var expected = new[] { "salad", "salad", "soup", "salad", "salad", "burger", "burger", "soup", "salad", "salad", "soup", "burger", "burger", "soup", "soup", "burger" };
            var actual = CampaignScenarios.Generate(3, 3, new[] { "salad", "burger", "soup" });
            CollectionAssert.AreEqual(expected, actual.Select(d => d.RecipeId));
        }
        [Test] public void G4_SCENARIO_004_AnOrdinaryCustomWallIsNotDeletedWhenApplyingAnotherShift()
        {
            var original = Layout(new Cell(3,4), new Cell(6,6));
            var ordinary = CampaignScenarios.ApplyLayout(5, original);
            CollectionAssert.AreEquivalent(new[] { new Cell(3,4), new Cell(6,6) }, ordinary.Blocked);
            var ownedTransition = CampaignScenarios.ApplyLayout(5, original, removePreviousScenarioRestriction: true);
            CollectionAssert.AreEquivalent(new[] { new Cell(6,6) }, ownedTransition.Blocked);
            CollectionAssert.AreEquivalent(new[] { new Cell(3,4), new Cell(6,6) }, original.Blocked, "A scenario does not mutate its input layout.");
        }
        [Test] public void G4_SCENARIO_005_FourthShiftAddsOnlyItsAuthoredRestrictionAndFifthCapsPurchasesNotCarryover()
        {
            var fourth = CampaignScenarios.ApplyLayout(4, Layout(new Cell(6,6)));
            CollectionAssert.AreEquivalent(new[] { new Cell(3,4), new Cell(6,6) }, fourth.Blocked);
            Assert.That(CampaignScenarios.MeatPurchaseLimit(5), Is.EqualTo(5));
            Assert.That(CampaignScenarios.MeatPurchaseLimit(4), Is.GreaterThan(5));
            Assert.That(CampaignScenarios.MeatPurchaseLimit(6), Is.GreaterThan(5));
        }
        [TestCase(0)] [TestCase(7)]
        public void G4_SCENARIO_006_ThereIsNoZerothOrSeventhCampaignShift(int shift)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CampaignScenarios.Generate(shift, 1, new[] { "salad", "burger", "soup" }));
        }
        private static KitchenLayout Layout(params Cell[] blocked)
        {
            var cells = Enumerable.Range(0,8).SelectMany(y => Enumerable.Range(0,10).Select(x => new Cell(x,y)));
            return new KitchenLayout(10,8,new[] { new ZoneDefinition("qa",cells,new Cell(0,0)) }, Array.Empty<StationPlacement>(), blocked);
        }
    }
}
