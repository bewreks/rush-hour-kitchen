using System.Linq;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;

namespace RHK.Tests.G2
{
    public sealed class EventTimingTests
    {
        [Test]
        public void G2_EVENT_001_OneSaladHasAnIndependentPhysicalGoldenTimelineAndFinancialResult()
        {
            // Fixture: pickup 10, fridge→prep 4 cells/20 ticks, prep 70,
            // prep→assembly 5 cells/25 ticks, assembly 30, assembly→hatch
            // 9 cells/45 ticks, serving 10: 210 ticks after arrival at tick 1.
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad") }))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.ToTick(simulation, 1);
                var pickup = simulation.Snapshot.Tasks.Single();
                Assert.That(pickup.Kind, Is.EqualTo(TaskKind.Pickup));
                Assert.That(pickup.EndTick, Is.EqualTo(11));
                SimulationFixture.ToTick(simulation, 31);
                var prep = simulation.Snapshot.Tasks.Single();
                Assert.That(prep.Kind, Is.EqualTo(TaskKind.Work));
                Assert.That(prep.StationId, Is.EqualTo("prep"));
                Assert.That(prep.Phase, Is.EqualTo(TaskPhase.Working));
                Assert.That(prep.EndTick, Is.EqualTo(101));
                SimulationFixture.ToTick(simulation, 126);
                Assert.That(simulation.Snapshot.Tasks.Single().StationId, Is.EqualTo("assembly"));
                Assert.That(simulation.Snapshot.Tasks.Single().EndTick, Is.EqualTo(156));
                SimulationFixture.ToTick(simulation, 201);
                Assert.That(simulation.Snapshot.Tasks.Single().Kind, Is.EqualTo(TaskKind.Serve));
                Assert.That(simulation.Snapshot.Tasks.Single().EndTick, Is.EqualTo(211));
                SimulationFixture.ToTick(simulation, 211);
                Assert.That(simulation.Snapshot.Orders.Single().CompletedTick, Is.EqualTo(211));
                Assert.That(simulation.Snapshot.Delivered, Is.EqualTo(1));
                Assert.That(simulation.Snapshot.Revenue, Is.EqualTo(14));
                Assert.That(SimulationFixture.Consumed(simulation, "vegetables"), Is.EqualTo(1));
                Assert.That(SimulationFixture.Consumed(simulation, "greens"), Is.EqualTo(1));
                SimulationFixture.Finish(simulation);
                Assert.That(simulation.Snapshot.Tick, Is.EqualTo(2400));
                Assert.That(simulation.Snapshot.Money, Is.EqualTo(184));
                Assert.That(simulation.Snapshot.FixedCosts, Is.EqualTo(50));
                Assert.That(simulation.Snapshot.GoalReached, Is.True);
                Assert.That(simulation.Snapshot.Stars, Is.EqualTo(3));
            }
        }

        [TestCase(9, 0)]
        [TestCase(10, 0)]
        [TestCase(11, 1)]
        public void G2_EVENT_002_ExpiryBeforeOnOrAfterPickupConsumesOnlyAfterTheBoundary(int patience, int consumed)
        {
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad") },
                new SimulationRules(patienceTicks: patience)))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.ToTick(simulation, 13);
                Assert.That(simulation.Snapshot.Orders.Single().Status, Is.EqualTo(OrderStatus.Lost));
                Assert.That(SimulationFixture.Consumed(simulation, "vegetables"), Is.EqualTo(consumed));
                Assert.That(SimulationFixture.Reserved(simulation, "vegetables"), Is.Zero);
                Assert.That(SimulationFixture.Available(simulation, "vegetables"), Is.EqualTo(20 - consumed));
                Assert.That(simulation.Snapshot.Fines, Is.EqualTo(2));
                Assert.That(simulation.Snapshot.Revenue, Is.Zero);
                SimulationFixture.ToTick(simulation, 20);
                Assert.That(simulation.Snapshot.Fines, Is.EqualTo(2));
                Assert.That(SimulationFixture.Consumed(simulation, "vegetables"), Is.EqualTo(consumed));
            }
        }

        [TestCase(209, OrderStatus.Lost)]
        [TestCase(210, OrderStatus.Delivered)]
        [TestCase(211, OrderStatus.Delivered)]
        public void G2_EVENT_003_DeliveryAfterOnOrBeforeTheDeadlineHasOneTerminalOutcome(int patience, OrderStatus expected)
        {
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad") },
                new SimulationRules(patienceTicks: patience)))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.ToTick(simulation, 220);
                Assert.That(simulation.Snapshot.Orders.Single().Status, Is.EqualTo(expected));
                Assert.That(simulation.Snapshot.Revenue, Is.EqualTo(expected == OrderStatus.Delivered ? 14 : 0));
                Assert.That(simulation.Snapshot.Fines, Is.EqualTo(expected == OrderStatus.Delivered ? 0 : 2));
                Assert.That(simulation.Snapshot.Events.Count(e => e.Kind == SimulationEventKind.Delivered || e.Kind == SimulationEventKind.Lost), Is.EqualTo(1));
            }
        }

        [TestCase(210, OrderStatus.Lost)]
        [TestCase(211, OrderStatus.Delivered)]
        [TestCase(212, OrderStatus.Delivered)]
        public void G2_EVENT_004_DeliveryHasTheSameInclusiveBoundaryAtShiftClosure(int close, OrderStatus expected)
        {
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad") },
                new SimulationRules(closeTick: close, acceptUntilTick: 2)))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.Finish(simulation);
                Assert.That(simulation.Snapshot.Orders.Single().Status, Is.EqualTo(expected));
                Assert.That(simulation.Snapshot.Money, Is.EqualTo(expected == OrderStatus.Delivered ? 184 : 168));
                string final = simulation.Snapshot.ToCanonicalString();
                for (int i = 0; i < 10; i++) Assert.That(simulation.Step(), Is.False);
                Assert.That(simulation.Snapshot.ToCanonicalString(), Is.EqualTo(final));
                Assert.That(simulation.Snapshot.Tasks, Is.Empty);
                Assert.That(simulation.Snapshot.Events.Any(e => e.Tick >= close && e.Kind == SimulationEventKind.TaskAssigned), Is.False);
            }
        }

        [Test]
        public void G2_EVENT_005_OrdinaryTimeoutFinishesTheOwnedWorkButNeverStartsTheNextStage()
        {
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad") },
                new SimulationRules(patienceTicks: 50)))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.ToTick(simulation, 51);
                Assert.That(simulation.Snapshot.Lost, Is.EqualTo(1));
                var oldTask = simulation.Snapshot.Tasks.Single(t => t.OrderId == 1);
                Assert.That(oldTask.StationId, Is.EqualTo("prep"));
                Assert.That(oldTask.EndTick, Is.EqualTo(101));
                SimulationFixture.ToTick(simulation, 100);
                Assert.That(simulation.Snapshot.Tasks.Single(t => t.OrderId == 1).Id, Is.EqualTo(oldTask.Id));
                SimulationFixture.ToTick(simulation, 101);
                Assert.That(simulation.Snapshot.Tasks.Any(t => t.OrderId == 1), Is.False);
                Assert.That(simulation.Snapshot.Events.Any(e => e.OrderId == 1 && e.Kind == SimulationEventKind.TaskAssigned && e.Tick > 51), Is.False);
                Assert.That(simulation.Snapshot.Fines, Is.EqualTo(2));
                Assert.That(simulation.Snapshot.Revenue, Is.Zero);
                Assert.That(SimulationFixture.Consumed(simulation, "vegetables"), Is.EqualTo(1));
            }
        }

        [Test]
        public void G2_EVENT_006_ClosureAtAWorkCompletionDoesNotDispatchAConsequentTask()
        {
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad") },
                new SimulationRules(closeTick: 156, acceptUntilTick: 2)))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.Finish(simulation);
                Assert.That(simulation.Snapshot.Lost, Is.EqualTo(1));
                Assert.That(simulation.Snapshot.Events.Any(e => e.Kind == SimulationEventKind.TaskAssigned && e.Tick == 156), Is.False);
                Assert.That(simulation.Snapshot.Tasks, Is.Empty);
                Assert.That(simulation.Snapshot.Revenue, Is.Zero);
            }
        }
    }
}
