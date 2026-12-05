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
        [Test] public void G4_SCENARIO_002_VersionedPhasesMatchAuthoredCountsAndLeaveSeventySecondsForCompletion()
        {
            Assert.That(CampaignScenarios.Version,Is.EqualTo("campaign-waves-v1"));
            foreach(int shift in new[]{1,2,3,4,5,6})
            {
                var requests=CampaignScenarios.Generate(shift,(uint)shift,new[]{"salad","burger","soup"});var phases=ShiftDemandProfiles.Phases(shift);
                foreach(var phase in phases)Assert.That(requests.Count(r=>r.AtTick>=phase.FromTick&&r.AtTick<phase.UntilTick),Is.EqualTo(phase.Count));
                Assert.That(requests.All(r=>r.AtTick<1700),Is.True);
            }
        }
        [Test] public void G4_SCENARIO_003_ThirdShiftMatchesItsFrozenWeightedTechnicalDemandGolden()
        {
            // campaign-technical-v1, seed3, weights Stove=2 / other=1. This is
            // technical versioning evidence, not approval of subjective campaign balance.
            var expected = new[] { "salad", "salad", "soup", "salad", "salad", "burger", "burger", "soup", "salad", "salad", "soup", "burger", "burger", "soup", "soup", "burger" };
            var actual = CampaignScenarios.Generate(3, 3, new[] { "salad", "burger", "soup" });
            CollectionAssert.AreEquivalent(expected, actual.Select(d => d.RecipeId),"Only temporal composition changes; total recipe demand is conserved.");
        }
        [Test] public void G4_SCENARIO_004_RoomTransitionUsesTheAuthoredRoomInsteadOfCarryingPreviousScenarioWalls()
        {
            var original=Layout(new Cell(3,4),new Cell(6,6));
            var fourth=CampaignScenarios.ApplyLayout(4,original);
            CollectionAssert.AreEquivalent(new[]{new Cell(4,3),new Cell(5,3),new Cell(4,4),new Cell(5,4)},fourth.Blocked);
            CollectionAssert.AreEquivalent(new[]{new Cell(3,4),new Cell(6,6)},original.Blocked,"The authored-room transition must not mutate its input.");
            var fifth=CampaignScenarios.ApplyLayout(5,fourth,removePreviousScenarioRestriction:true);
            Assert.That(fifth.Stations.Count(s=>s.Kind==StationKind.Hatch),Is.EqualTo(2));
            Assert.That(fifth.Blocked.Contains(new Cell(4,3)),Is.False);
        }
        [Test] public void G4_SCENARIO_005_ColdMenuRemainsValidAndMeatCapEnablesMixedFifthShiftWithoutConfiscatingStock()
        {
            Assert.That(CampaignScenarios.MeatPurchaseLimit(5),Is.EqualTo(3));
            Assert.That(CampaignScenarios.MenuAllowed(5,new[]{"salad","sandwich","cheese-salad"}),Is.True);
            Assert.That(CampaignScenarios.MenuAllowed(5,new[]{"salad","burger","sandwich"}),Is.True);
            foreach(int shift in new[]{3,4})
            {
                Assert.That(CampaignScenarios.MenuAllowed(shift,new[]{"salad","burger","soup"}),Is.True);
                Assert.That(CampaignScenarios.MenuAllowed(shift,new[]{"salad","burger","sandwich"}),Is.False);
            }
            Assert.That(CampaignScenarios.MenuAllowed(6,new[]{"salad","burger","sandwich"}),Is.True);
            Assert.That(CampaignScenarios.MenuAllowed(6,new[]{"burger","soup","stew"}),Is.False);
            Assert.That(CampaignScenarios.MenuAllowed(6,new[]{"salad","sandwich","cheese-salad"}),Is.False);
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
