using System.Linq;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;
using RHK.Staff;
using RHK.Staff.Contracts;

namespace RHK.Tests.G2
{
    public sealed class StaffSpecializationTests
    {
        [TestCase("anya",ChefSkill.Prep,10,6)]
        [TestCase("anya",ChefSkill.Assembly,10,6)]
        [TestCase("timur",ChefSkill.Prep,11,7)]
        [TestCase("timur",ChefSkill.Assembly,14,8)]
        [TestCase("timur",ChefSkill.Stove,10,6)]
        [TestCase("sonya",ChefSkill.Prep,12,7)]
        [TestCase("sonya",ChefSkill.Stove,12,7)]
        public void SpecializationAndUpgradeUseOneIntegerCeiling(string id,ChefSkill skill,int tenths,int expected)
        {
            var chef=StaffRoster.All.Single(c=>c.Id==id);
            Assert.That(StaffRoster.CanWork(chef,skill),Is.True);
            Assert.That(StaffRoster.OperationTenths(chef,skill),Is.EqualTo(tenths));
            // 7 ticks × 1.4 × .8 = 7.84 -> 8, not ceil(9.8) × .8 by accident.
            Assert.That(OperationTiming.WorkTicks(7,tenths,true),Is.EqualTo(expected));
        }
        [Test] public void HotPrepUsesOneRoundingAfterUpgrade()
        {Assert.That(OperationTiming.WorkTicks(70,StaffRoster.OperationTenths(StaffRoster.All.Single(c=>c.Id=="timur"),ChefSkill.Prep),true),Is.EqualTo(62));}
        [Test] public void ColdCannotCookButBothHotChefsCanFinishWholeRecipes()
        {
            Assert.That(StaffRoster.CanWork(StaffRoster.All.Single(c=>c.Id=="anya"),ChefSkill.Stove),Is.False);
            using(var sim=SimulationFixture.Create(new[]{new DemandRequest(1,1,"burger")},crew:SimulationFixture.Crew("timur","vera")))
            {
                SimulationFixture.Start(sim);SimulationFixture.Finish(sim);
                Assert.That(sim.Snapshot.Delivered,Is.EqualTo(1));
                Assert.That(sim.Snapshot.Lost,Is.Zero);
                Assert.That(sim.Report.WorkingPersonTicks,Is.EqualTo(10+33+100+56+5));
            }
        }
        [TestCase(204,OrderStatus.Lost)]
        [TestCase(205,OrderStatus.Delivered)]
        [TestCase(206,OrderStatus.Delivered)]
        public void FiveTickServingKeepsInclusiveDeadline(int patience,OrderStatus expected)
        {
            Assert.That(new SimulationRules().DeliveryTicks,Is.EqualTo(5));
            using(var sim=SimulationFixture.Create(new[]{new DemandRequest(1,1,"salad")},rules:new SimulationRules(patienceTicks:patience)))
            {
                SimulationFixture.Start(sim);SimulationFixture.Finish(sim);
                Assert.That(sim.Snapshot.Orders.Single().Status,Is.EqualTo(expected));
                Assert.That(sim.Snapshot.Events.Count(e=>e.Kind==SimulationEventKind.Delivered||e.Kind==SimulationEventKind.Lost),Is.EqualTo(1));
            }
        }
    }
}
