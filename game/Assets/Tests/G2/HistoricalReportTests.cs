using System.Linq;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;

namespace RHK.Tests.G2
{
    public sealed class HistoricalReportTests
    {
        [Test]
        public void G2_REPORT_001_OneBurgerHasIndependentMovementWorkReservationAndMoneyOracles()
        {
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 0, "burger") }))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.Finish(simulation);
                var report = simulation.Report;
                // Movement20+50+40+45=155; work10+30+100+56+5=201; hot chef assembles after cooking.
                Assert.That(report.DeliveredElapsedTicks, Is.EqualTo(356));
                Assert.That(simulation.Snapshot.Orders.Single().CompletedTick, Is.EqualTo(356));
                Assert.That(report.MovementPersonTicks, Is.EqualTo(155));
                Assert.That(report.WorkingPersonTicks, Is.EqualTo(201));
                var delay = report.OrderDelays.Single();
                Assert.That(delay.TransportTicks, Is.EqualTo(155));
                Assert.That(delay.WorkingTicks, Is.EqualTo(201));
                Assert.That(delay.WaitingChefTicks + delay.WaitingStationTicks, Is.Zero);
                Assert.That(delay.TotalTicks, Is.EqualTo(356));
                var expected = new[] { "assembly:96:56", "fridge:10:10", "hatch:50:5", "prep:50:30", "stove:150:100" };
                CollectionAssert.AreEquivalent(expected, report.StationUsage.Select(usage => usage.StationId + ":" + usage.ReservationTicks + ":" + usage.WorkTicks));
                Assert.That(report.NetCashFlow, Is.EqualTo(-26));
                Assert.That(report.ConsumedIngredientCost, Is.EqualTo(10));
                Assert.That(simulation.Snapshot.Money, Is.EqualTo(194), "Consumed raw is already stock expenditure, not another cash debit at report time.");
                string final = report.Snapshot.ToCanonicalString();
                Assert.That(simulation.Report.Snapshot.ToCanonicalString(), Is.EqualTo(final));
            }
        }

        [Test]
        public void G2_REPORT_002_OverlappingNoCompatibleChefAndStationWaitIsClassifiedOnceAndPauseAddsNoIntervals()
        {
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad"), new DemandRequest(2, 2, "salad") }))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.ToTick(simulation, 40);
                var early = simulation.Report;
                long ticks = early.OrderDelays.Sum(delay => delay.TotalTicks);
                long work = early.WorkingPersonTicks, motion = early.MovementPersonTicks;
                SimulationFixture.Command(simulation, 2, ShiftCommandKind.SetPause, flag: true, pause: PauseReason.Manual);
                for (int i = 0; i < 100; i++) Assert.That(simulation.Step(), Is.False);
                Assert.That(simulation.Report.OrderDelays.Sum(delay => delay.TotalTicks), Is.EqualTo(ticks));
                Assert.That(simulation.Report.WorkingPersonTicks, Is.EqualTo(work));
                Assert.That(simulation.Report.MovementPersonTicks, Is.EqualTo(motion));
                SimulationFixture.Command(simulation, 3, ShiftCommandKind.Resume);
                SimulationFixture.Finish(simulation);
                var second = simulation.Report.OrderDelays.Single(delay => delay.OrderId == 2);
                // Order2: station wait2..11 and36..101 =74; hot chef now handles Prep/Assembly.
                // Transport15+20+25+45=105; work10+77+42+5=134; total313.
                Assert.That(second.WaitingStationTicks, Is.EqualTo(74));
                Assert.That(second.WaitingChefTicks, Is.Zero);
                Assert.That(second.TransportTicks, Is.EqualTo(105));
                Assert.That(second.WorkingTicks, Is.EqualTo(134));
                Assert.That(second.TotalTicks, Is.EqualTo(313));
                foreach (var order in simulation.Snapshot.Orders)
                    Assert.That(simulation.Report.OrderDelays.Single(delay => delay.OrderId == order.Id).TotalTicks,
                        Is.EqualTo(order.CompletedTick - order.ArrivalTick));
                Assert.That(early.OrderDelays.Sum(delay => delay.TotalTicks), Is.EqualTo(ticks), "Previously captured reports remain immutable.");
            }
        }

        [Test]
        public void G2_REPORT_003_FreeStationsInAnUnreachableComponentCannotReclassifyTheReachableBusyStationDelay()
        {
            var baseline = SimulationFixture.BaselineLayout();
            var cells = Enumerable.Range(0, 8).SelectMany(y => Enumerable.Range(0, 20).Select(x => new Cell(x, y)));
            var extended = new KitchenLayout(20, 8, new[] { new ZoneDefinition("zone", cells, new Cell(2, 6)) },
                baseline.Stations.Concat(new[]
                {
                    new StationPlacement("free-remote-prep", "zone", StationKind.Prep, new Cell(10, 2)),
                    new StationPlacement("free-remote-stove", "zone", StationKind.Stove, new Cell(14, 6))
                }), Enumerable.Range(0, 8).Select(y => new Cell(9, y)));
            var demand = new[] { new DemandRequest(1, 1, "salad"), new DemandRequest(2, 2, "salad") };
            using (var ordinary = SimulationFixture.Create(demand))
            using (var disconnected = SimulationFixture.Create(demand, layout: extended))
            {
                SimulationFixture.Start(ordinary); SimulationFixture.Start(disconnected);
                SimulationFixture.Finish(ordinary); SimulationFixture.Finish(disconnected);
                var report = disconnected.Report;
                var second = report.OrderDelays.Single(delay => delay.OrderId == 2);
                Assert.That(second.WaitingStationTicks, Is.EqualTo(74), "An unreachable free Prep cannot unblock the source component's occupied Prep.");
                Assert.That(second.WaitingChefTicks, Is.Zero);
                Assert.That(second.TransportTicks, Is.EqualTo(105));
                Assert.That(second.WorkingTicks, Is.EqualTo(134));
                Assert.That(second.TotalTicks, Is.EqualTo(313));
                Assert.That(report.DeliveredElapsedTicks, Is.EqualTo(ordinary.Report.DeliveredElapsedTicks));
                Assert.That(report.MovementPersonTicks, Is.EqualTo(ordinary.Report.MovementPersonTicks));
                Assert.That(report.WorkingPersonTicks, Is.EqualTo(ordinary.Report.WorkingPersonTicks));
                Assert.That(report.NetCashFlow, Is.EqualTo(ordinary.Report.NetCashFlow));
                Assert.That(report.StationUsage.Single(usage => usage.StationId == "free-remote-prep").ReservationTicks, Is.Zero);
                Assert.That(report.StationUsage.Single(usage => usage.StationId == "free-remote-stove").ReservationTicks, Is.Zero);
                foreach (var original in ordinary.Report.OrderDelays)
                {
                    var actual = report.OrderDelays.Single(delay => delay.OrderId == original.OrderId);
                    Assert.That(actual.WaitingStationTicks, Is.EqualTo(original.WaitingStationTicks));
                    Assert.That(actual.WaitingChefTicks, Is.EqualTo(original.WaitingChefTicks));
                }
            }
        }
    }
}
