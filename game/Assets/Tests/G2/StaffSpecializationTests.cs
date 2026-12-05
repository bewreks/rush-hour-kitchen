using System.Linq;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;
using RHK.Orders;
using RHK.Staff;
using RHK.Staff.Contracts;
using RHK.Kitchen.Contracts;

namespace RHK.Tests.G2
{
    public sealed class StaffSpecializationTests
    {
        [TestCase("anya",ChefSkill.Prep,false,10,6)]
        [TestCase("misha",ChefSkill.Assembly,true,10,6)]
        [TestCase("timur",ChefSkill.Prep,true,10,6)]
        [TestCase("timur",ChefSkill.Assembly,true,10,6)]
        [TestCase("timur",ChefSkill.Prep,false,13,8)]
        [TestCase("timur",ChefSkill.Assembly,false,13,8)]
        [TestCase("vera",ChefSkill.Prep,true,10,6)]
        [TestCase("vera",ChefSkill.Assembly,false,13,8)]
        [TestCase("timur",ChefSkill.Stove,true,10,6)]
        [TestCase("sonya",ChefSkill.Prep,false,12,7)]
        [TestCase("sonya",ChefSkill.Stove,true,12,7)]
        [TestCase("lev",ChefSkill.Assembly,true,12,7)]
        public void SpecializationAndUpgradeUseOneIntegerCeiling(string id,ChefSkill skill,bool hot,int tenths,int expected)
        {
            var chef=StaffRoster.All.Single(c=>c.Id==id);
            Assert.That(StaffRoster.CanWork(chef,skill),Is.True);
            Assert.That(new ChefWorkPolicy().DurationTenths(chef,skill,hot),Is.EqualTo(tenths));
            // 7 ticks × 1.3 × .8 = 7.28 -> 8 after a single rounding.
            Assert.That(OperationTiming.WorkTicks(7,tenths,true),Is.EqualTo(expected));
        }
        [Test] public void HotPrepUsesOneRoundingAfterUpgrade()
        {var chef=StaffRoster.All.Single(c=>c.Id=="timur");Assert.That(OperationTiming.WorkTicks(70,new ChefWorkPolicy().DurationTenths(chef,ChefSkill.Prep,true),true),Is.EqualTo(56));Assert.That(OperationTiming.WorkTicks(70,new ChefWorkPolicy().DurationTenths(chef,ChefSkill.Prep,false),true),Is.EqualTo(73));}
        [Test] public void ColdCannotCookButBothHotChefsCanFinishWholeRecipes()
        {
            Assert.That(StaffRoster.CanWork(StaffRoster.All.Single(c=>c.Id=="anya"),ChefSkill.Stove),Is.False);
            using(var sim=SimulationFixture.Create(new[]{new DemandRequest(1,1,"burger")},crew:SimulationFixture.Crew("timur","vera")))
            {
                SimulationFixture.Start(sim);SimulationFixture.Finish(sim);
                Assert.That(sim.Snapshot.Delivered,Is.EqualTo(1));
                Assert.That(sim.Snapshot.Lost,Is.Zero);
                Assert.That(sim.Report.WorkingPersonTicks,Is.EqualTo(10+30+100+40+5));
            }
        }
        [TestCase("salad",true,10)]
        [TestCase("burger",false,13)]
        public void ActualRecipeStepsDetermineHotChefTimingRegardlessOfRecipeName(string id,bool hot,int ticks)
        {
            var recipes=BaselineRecipes.All.Select(r=>r.Id!=id?r:new RecipeDefinition(r.Id,hot?"Hot salad":"Cold burger",r.Price,r.Ingredients,
                hot?new[]{new RecipeStep(StationKind.Prep,ChefSkill.Prep,10),new RecipeStep(StationKind.Stove,ChefSkill.Stove,10),new RecipeStep(StationKind.Assembly,ChefSkill.Assembly,10)}:
                new[]{new RecipeStep(StationKind.Prep,ChefSkill.Prep,10),new RecipeStep(StationKind.Assembly,ChefSkill.Assembly,10)})).ToArray();
            using(var sim=SimulationFixture.Create(new[]{new DemandRequest(1,1,id)},crew:SimulationFixture.Crew("timur","vera"),recipes:recipes))
            {
                SimulationFixture.Start(sim);SimulationFixture.Finish(sim);
                Assert.That(sim.Snapshot.Delivered,Is.EqualTo(1));
                var operations=sim.Snapshot.Events.Where(e=>e.Kind==SimulationEventKind.OperationStarted&&(e.EntityId=="prep"||e.EntityId=="stove"||e.EntityId=="assembly")).ToArray();
                Assert.That(operations.Length,Is.EqualTo(hot?3:2));Assert.That(operations.All(e=>e.Amount==ticks),Is.True);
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
