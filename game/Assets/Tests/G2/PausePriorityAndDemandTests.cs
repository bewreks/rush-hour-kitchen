using System.Linq;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Orders.Contracts;

namespace RHK.Tests.G2
{
    public sealed class PausePriorityAndDemandTests
    {
        [Test]
        public void G2_PAUSE_001_IndependentPauseReasonsStopAllTimeButAllowPriorityAndResumeOnlyRemovesManualAndFocus()
        {
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad"), new DemandRequest(2, 3, "burger") }))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.ToTick(simulation, 2);
                int end = simulation.Snapshot.Tasks.Single().EndTick;
                SimulationFixture.Command(simulation, 2, ShiftCommandKind.SetPause, flag: true, pause: PauseReason.Manual);
                SimulationFixture.Command(simulation, 3, ShiftCommandKind.SetPause, flag: true, pause: PauseReason.Settings);
                SimulationFixture.Command(simulation, 4, ShiftCommandKind.SetPause, flag: true, pause: PauseReason.Focus);
                Assert.That(SimulationFixture.Command(simulation, 5, ShiftCommandKind.TogglePriority, target: "1").Succeeded, Is.True);
                for (int i = 0; i < 100; i++) Assert.That(simulation.Step(), Is.False);
                Assert.That(simulation.Snapshot.Tick, Is.EqualTo(2));
                Assert.That(simulation.Snapshot.Orders.Count, Is.EqualTo(1));
                Assert.That(simulation.Snapshot.Tasks.Single().EndTick, Is.EqualTo(end));
                Assert.That(simulation.Snapshot.PriorityOrderId, Is.EqualTo(1));
                Assert.That(SimulationFixture.Command(simulation, 6, ShiftCommandKind.Resume).Failure, Is.EqualTo(FailureCode.InvalidPhase));
                Assert.That(simulation.Snapshot.PauseReasons, Is.EqualTo(PauseReason.Manual | PauseReason.Settings | PauseReason.Focus));
                Assert.That(simulation.Step(), Is.False);
                SimulationFixture.Command(simulation, 7, ShiftCommandKind.SetPause, flag: false, pause: PauseReason.Settings);
                Assert.That(simulation.Snapshot.PauseReasons, Is.EqualTo(PauseReason.Manual | PauseReason.Focus));
                Assert.That(SimulationFixture.Command(simulation, 8, ShiftCommandKind.Resume).Succeeded, Is.True);
                Assert.That(simulation.Snapshot.PauseReasons, Is.EqualTo(PauseReason.None));
                Assert.That(simulation.Step(), Is.True);
                Assert.That(simulation.Snapshot.Tick, Is.EqualTo(3), "Resuming does not catch up the hundred paused calls.");
                Assert.That(simulation.Snapshot.Orders.Count, Is.EqualTo(2));
            }
        }

        [Test]
        public void G2_PAUSE_002_ClosingSettingsDoesNotClearANewerFocusOrAnExistingManualPause()
        {
            using (var simulation = SimulationFixture.Create())
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.Command(simulation, 2, ShiftCommandKind.SetPause, flag: true, pause: PauseReason.Manual);
                SimulationFixture.Command(simulation, 3, ShiftCommandKind.SetPause, flag: true, pause: PauseReason.Settings);
                SimulationFixture.Command(simulation, 4, ShiftCommandKind.SetPause, flag: true, pause: PauseReason.Focus);
                SimulationFixture.Command(simulation, 5, ShiftCommandKind.SetPause, flag: false, pause: PauseReason.Settings);
                Assert.That(simulation.Snapshot.PauseReasons, Is.EqualTo(PauseReason.Manual | PauseReason.Focus));
                Assert.That(simulation.Step(), Is.False);
            }
        }

        [Test]
        public void G2_PAUSE_003_CombinedMaskCannotBypassStickyFocusAndSilentlyResume()
        {
            using (var simulation = SimulationFixture.Create())
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.Command(simulation, 2, ShiftCommandKind.SetPause, flag: true, pause: PauseReason.Focus);
                string before = simulation.Snapshot.ToCanonicalString();
                Assert.That(SimulationFixture.Command(simulation, 3, ShiftCommandKind.SetPause, flag: false,
                    pause: PauseReason.Focus | PauseReason.Manual).Failure, Is.EqualTo(FailureCode.InvalidData));
                Assert.That(simulation.Snapshot.ToCanonicalString(), Is.EqualTo(before));
                Assert.That(simulation.Step(), Is.False);
            }
        }

        [Test]
        public void G2_ORDER_001_PrioritySelectsTheNextTaskWithoutInterruptingTheCurrentOne()
        {
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad"), new DemandRequest(2, 2, "salad") }))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.ToTick(simulation, 2);
                var active = simulation.Snapshot.Tasks.Single();
                SimulationFixture.Command(simulation, 2, ShiftCommandKind.TogglePriority, target: "1");
                SimulationFixture.Command(simulation, 3, ShiftCommandKind.TogglePriority, target: "2");
                Assert.That(simulation.Snapshot.PriorityOrderId, Is.EqualTo(2));
                Assert.That(simulation.Snapshot.Tasks.Single().Id, Is.EqualTo(active.Id));
                Assert.That(simulation.Snapshot.Tasks.Single().EndTick, Is.EqualTo(active.EndTick));
                SimulationFixture.Command(simulation, 4, ShiftCommandKind.TogglePriority, target: "2");
                Assert.That(simulation.Snapshot.PriorityOrderId, Is.Zero);
                SimulationFixture.Command(simulation, 5, ShiftCommandKind.TogglePriority, target: "2");
                SimulationFixture.ToTick(simulation, 11);
                Assert.That(simulation.Snapshot.Tasks.Single(task => task.ChefId == "anya").OrderId, Is.EqualTo(2));
            }
        }

        [Test]
        public void G2_ORDER_002_ClosingARecipeDoesNotCancelItsAcceptedOrderOrRedistributeItsFutureDemand()
        {
            var schedule = new[] { new DemandRequest(1, 1, "salad"), new DemandRequest(2, 2, "salad"), new DemandRequest(3, 3, "burger") };
            using (var simulation = SimulationFixture.Create(schedule))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.ToTick(simulation, 1);
                Assert.That(SimulationFixture.Command(simulation, 2, ShiftCommandKind.SetRecipeClosed, target: "salad", flag: true).Succeeded, Is.True);
                SimulationFixture.ToTick(simulation, 3);
                Assert.That(simulation.Snapshot.Missed, Is.EqualTo(1));
                CollectionAssert.AreEquivalent(new long[] { 1, 3 }, simulation.Snapshot.Orders.Select(order => order.Id));
                Assert.That(simulation.Snapshot.Orders.Single(order => order.Id == 1).Status, Is.EqualTo(OrderStatus.Active));
                Assert.That(simulation.Snapshot.Orders.Single(order => order.Id == 3).RecipeId, Is.EqualTo("burger"));
                SimulationFixture.Finish(simulation);
                Assert.That(simulation.Snapshot.Delivered, Is.EqualTo(2));
                Assert.That(simulation.Snapshot.Lost, Is.Zero);
                Assert.That(simulation.Snapshot.Fines, Is.Zero);
                Assert.That(simulation.Snapshot.PotentialDemand, Is.EqualTo(3));
            }
        }

        [Test]
        public void G2_ORDER_003_ClosingEveryRecipePreservesPotentialDemandAndNeverCreatesLostOrderFines()
        {
            var schedule = new[] { new DemandRequest(1, 1, "salad"), new DemandRequest(2, 2, "burger"), new DemandRequest(3, 3, "soup") };
            using (var simulation = SimulationFixture.Create(schedule))
            {
                SimulationFixture.Start(simulation);
                for (int i = 0; i < 3; i++)
                    Assert.That(SimulationFixture.Command(simulation, i + 2, ShiftCommandKind.SetRecipeClosed, target: SimulationFixture.Menu[i], flag: true).Succeeded, Is.True);
                SimulationFixture.Finish(simulation);
                Assert.That(simulation.Snapshot.PotentialDemand, Is.EqualTo(3));
                Assert.That(simulation.Snapshot.Missed, Is.EqualTo(3));
                Assert.That(simulation.Snapshot.Orders, Is.Empty);
                Assert.That(simulation.Snapshot.Fines, Is.Zero);
                Assert.That(simulation.Snapshot.Money, Is.EqualTo(170));
                Assert.That(simulation.Snapshot.Stars, Is.Zero, "No delivered orders cannot earn a zero-average-time bonus.");
            }
        }

        [TestCase(35, false, 2)]
        [TestCase(36, true, 3)]
        [TestCase(37, true, 3)]
        public void G2_GOAL_001_FirstStarAndSuccessUseTheInclusiveMoneyBoundary(int initialMoney, bool success, int stars)
        {
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad") }, money: initialMoney))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.Finish(simulation);
                Assert.That(simulation.Snapshot.Money, Is.EqualTo(initialMoney - 36));
                Assert.That(simulation.Snapshot.GoalReached, Is.EqualTo(success));
                Assert.That(simulation.Snapshot.Stars, Is.EqualTo(stars));
            }
        }
    }
}
