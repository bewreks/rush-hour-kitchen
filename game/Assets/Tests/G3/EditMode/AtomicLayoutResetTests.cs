using System;
using System.Linq;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;

namespace RHK.Tests.G3
{
    public sealed class AtomicLayoutResetTests
    {
        [Test]
        public void G3_RESET_001_AWholeLayoutSwapSucceedsEvenWhenEitherFirstIndividualMoveWouldCollide()
        {
            using (var source = new PlayableSession(GamePage.Kitchen))
            {
                var baseline = source.Snapshot.Layout;
                var fridge = baseline.Stations.Single(station => station.Id == "fridge");
                var prep = baseline.Stations.Single(station => station.Id == "prep-counter");
                var swapped = baseline.Stations.Select(station => station.Id == fridge.Id ? fridge.WithAnchor(prep.Anchor)
                    : station.Id == prep.Id ? prep.WithAnchor(fridge.Anchor) : station).ToArray();
                var layout = new KitchenLayout(baseline.Width, baseline.Height, baseline.Zones, swapped, baseline.Blocked);
                using (var kernel = Kernel(source.Snapshot, layout))
                {
                    Assert.That(kernel.Execute(new ShiftCommand(1, 1, ShiftCommandKind.PlaceStation, station: fridge)).Succeeded, Is.False);
                    Assert.That(kernel.Execute(new ShiftCommand(1, 2, ShiftCommandKind.ReplaceLayout, layout: baseline.Stations)).Succeeded, Is.True);
                    Assert.That(kernel.Snapshot.Stations.Single(station => station.Id == fridge.Id).Anchor, Is.EqualTo(fridge.Anchor));
                    Assert.That(kernel.Snapshot.Stations.Single(station => station.Id == prep.Id).Anchor, Is.EqualTo(prep.Anchor));
                    Assert.That(kernel.Snapshot.Money, Is.EqualTo(220));
                    Assert.That(kernel.Snapshot.PurchaseCost, Is.Zero);
                }
            }
        }

        [Test]
        public void G3_RESET_002_ACompositeFailureRetainsEveryConfirmedStationAndFinancialValue()
        {
            using (var source = new PlayableSession(GamePage.Kitchen))
            using (var kernel = Kernel(source.Snapshot, source.Snapshot.Layout))
            {
                string before = kernel.Snapshot.ToCanonicalString();
                var prep = kernel.Snapshot.Stations.Single(station => station.Id == "prep-counter");
                var proposal = kernel.Snapshot.Stations.Select(station => station.Id == "fridge" ? station.WithAnchor(prep.Anchor) : station).ToArray();
                Assert.That(kernel.Execute(new ShiftCommand(1, 1, ShiftCommandKind.ReplaceLayout, layout: proposal)).Succeeded, Is.False);
                Assert.That(kernel.Snapshot.ToCanonicalString(), Is.EqualTo(before));
            }
        }

        [Test]
        public void G3_RESET_003_ResetCannotAlterAServiceLayout()
        {
            using (var source = new PlayableSession(GamePage.Kitchen))
            using (var kernel = Kernel(source.Snapshot, source.Snapshot.Layout))
            {
                Assert.That(kernel.Execute(new ShiftCommand(1, 1, ShiftCommandKind.Start)).Succeeded, Is.True);
                string before = kernel.Snapshot.ToCanonicalString();
                Assert.That(kernel.Execute(new ShiftCommand(1, 2, ShiftCommandKind.ReplaceLayout, layout: source.Snapshot.Layout.Stations)).Failure,
                    Is.EqualTo(FailureCode.InvalidPhase));
                Assert.That(kernel.Snapshot.ToCanonicalString(), Is.EqualTo(before));
            }
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void G3_RESET_004_WholeLayoutResetCannotInjectAnUnknownIdKindZoneOrMoveTheFixedHatch(int invalid)
        {
            using (var source = new PlayableSession(GamePage.Kitchen))
            using (var kernel = Kernel(source.Snapshot, source.Snapshot.Layout))
            {
                var candidate = source.Snapshot.Layout.Stations.ToArray();
                var old = candidate[0];
                if (invalid == 0) candidate[0] = new StationPlacement("unknown-id", old.ZoneId, old.Kind, old.Anchor, old.Rotation);
                if (invalid == 1) candidate[0] = new StationPlacement(old.Id, old.ZoneId, old.Kind == StationKind.Prep ? StationKind.Fridge : StationKind.Prep, old.Anchor, old.Rotation);
                if (invalid == 2) candidate[0] = new StationPlacement(old.Id, "other-zone", old.Kind, old.Anchor, old.Rotation);
                if (invalid == 3)
                {
                    int index = Array.FindIndex(candidate, station => station.IsFixed);
                    candidate[index] = candidate[index].WithAnchor(new RHK.Core.Cell(5, 8));
                }
                string before = kernel.Snapshot.ToCanonicalString();
                Assert.That(kernel.Execute(new ShiftCommand(1, 1, ShiftCommandKind.ReplaceLayout, layout: candidate)).Succeeded, Is.False);
                Assert.That(kernel.Snapshot.ToCanonicalString(), Is.EqualTo(before));
            }
        }

        private static ShiftSimulation Kernel(GameSnapshot initial, KitchenLayout layout)
            => new ShiftSimulation(new ShiftSetup(1, layout, initial.Shift.Menu, initial.Shift.CrewAssignments,
                new AttemptCheckpoint(stock: initial.Cart.Select(line => new StockItem("kitchen", line.IngredientId, 20))),
                Array.Empty<DemandRequest>()));
    }
}
