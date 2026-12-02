using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;

namespace RHK.Tests.G2
{
    public sealed class CommandAndRetryTests
    {
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(4)]
        public void G2_COMMAND_001_ExactlyThreeMenuEntriesAreRequiredAndRejectionDoesNotMutateThePlan(int count)
        {
            using (var simulation = SimulationFixture.Create())
            {
                string before = simulation.Snapshot.ToCanonicalString();
                var menu = new[] { "salad", "burger", "soup", "sandwich" }.Take(count);
                var result = SimulationFixture.Command(simulation, 1, ShiftCommandKind.SetMenu, menu: menu);
                Assert.That(result.Succeeded, Is.False);
                Assert.That(result.Failure, Is.EqualTo(FailureCode.InvalidMenu));
                Assert.That(simulation.Snapshot.ToCanonicalString(), Is.EqualTo(before));
            }
        }

        [Test]
        public void G2_COMMAND_002_LockedRecipesAndDuplicateChefIdsCannotBeInjectedByDirectCommands()
        {
            using (var simulation = SimulationFixture.Create())
            {
                string before = simulation.Snapshot.ToCanonicalString();
                Assert.That(SimulationFixture.Command(simulation, 1, ShiftCommandKind.SetMenu,
                    menu: new[] { "salad", "burger", "sandwich" }).Failure, Is.EqualTo(FailureCode.LockedRecipe));
                var anya = SimulationFixture.Crew()[0];
                Assert.That(SimulationFixture.Command(simulation, 2, ShiftCommandKind.SetCrew, crew: new[] { anya, anya }).Succeeded, Is.False);
                Assert.That(simulation.Snapshot.ToCanonicalString(), Is.EqualTo(before));
            }
        }

        [TestCase(ShiftCommandKind.SetMenu)] [TestCase(ShiftCommandKind.SetCrew)]
        [TestCase(ShiftCommandKind.PlaceStation)] [TestCase(ShiftCommandKind.ConfirmPurchase)] [TestCase(ShiftCommandKind.EditCart)]
        public void G2_COMMAND_003_PreparationMutationsAreForbiddenDuringService(ShiftCommandKind kind)
        {
            using (var simulation = SimulationFixture.Create())
            {
                SimulationFixture.Start(simulation);
                string before = simulation.Snapshot.ToCanonicalString();
                var result = SimulationFixture.Command(simulation, 2, kind, menu: SimulationFixture.Menu,
                    crew: SimulationFixture.Crew(), station: simulation.Snapshot.Stations.First(),
                    cart: new[] { new StockItem("zone", "vegetables", 1) });
                Assert.That(result.Failure, Is.EqualTo(FailureCode.InvalidPhase));
                Assert.That(simulation.Snapshot.ToCanonicalString(), Is.EqualTo(before));
            }
        }

        [Test]
        public void G2_COMMAND_004_DuplicateReceiptIsIdempotentButConflictingPayloadIsRejected()
        {
            using (var simulation = SimulationFixture.Create(stock: new[] { new StockItem("zone", "vegetables", 5) }))
            {
                var cart = new[] { new StockItem("zone", "vegetables", 4) };
                Assert.That(SimulationFixture.Command(simulation, 1, ShiftCommandKind.ConfirmPurchase, cart: cart).Succeeded, Is.True);
                Assert.That(SimulationFixture.Command(simulation, 1, ShiftCommandKind.ConfirmPurchase, cart: cart).Succeeded, Is.True);
                Assert.That(simulation.Snapshot.Money, Is.EqualTo(208));
                Assert.That(SimulationFixture.Available(simulation, "vegetables"), Is.EqualTo(9));
                string before = simulation.Snapshot.ToCanonicalString();
                Assert.That(SimulationFixture.Command(simulation, 1, ShiftCommandKind.ConfirmPurchase,
                    cart: new[] { new StockItem("zone", "vegetables", 6) }).Failure, Is.EqualTo(FailureCode.SequenceConflict));
                Assert.That(simulation.Snapshot.ToCanonicalString(), Is.EqualTo(before));
                Assert.That(SimulationFixture.Command(simulation, 2, ShiftCommandKind.EditCart).Succeeded, Is.True);
                SimulationFixture.Command(simulation, 2, ShiftCommandKind.EditCart);
                Assert.That(simulation.Snapshot.Money, Is.EqualTo(220));
                Assert.That(SimulationFixture.Available(simulation, "vegetables"), Is.EqualTo(5));
                Assert.That(simulation.Snapshot.PurchaseCost, Is.Zero);
                Assert.That(SimulationFixture.Command(simulation, 3, ShiftCommandKind.ConfirmPurchase,
                    cart: new[] { new StockItem("zone", "vegetables", 2) }).Succeeded, Is.True);
                Assert.That(simulation.Snapshot.Money, Is.EqualTo(214));
            }
        }

        [Test]
        public void G2_COMMAND_005_InsufficientMoneyAndStaleAttemptHaveNoPartialEffects()
        {
            using (var simulation = SimulationFixture.Create(money: 3))
            {
                string before = simulation.Snapshot.ToCanonicalString();
                Assert.That(SimulationFixture.Command(simulation, 1, ShiftCommandKind.ConfirmPurchase,
                    cart: new[] { new StockItem("zone", "meat", 1) }).Failure, Is.EqualTo(FailureCode.InsufficientMoney));
                Assert.That(SimulationFixture.Command(simulation, 2, ShiftCommandKind.Start, attempt: 99).Failure, Is.EqualTo(FailureCode.StaleContext));
                Assert.That(simulation.Snapshot.ToCanonicalString(), Is.EqualTo(before));
            }
        }

        [Test]
        public void G2_COMMAND_006_PlaceCannotCreateAStationOrChangeItsKindOrZone()
        {
            using (var simulation = SimulationFixture.Create())
            {
                string before = simulation.Snapshot.ToCanonicalString();
                var candidates = new[]
                {
                    new StationPlacement("unknown", "zone", StationKind.Prep, new Cell(7, 1)),
                    new StationPlacement("fridge", "zone", StationKind.Prep, new Cell(0, 6)),
                    new StationPlacement("fridge", "other", StationKind.Fridge, new Cell(0, 6))
                };
                for (int i = 0; i < candidates.Length; i++)
                {
                    Assert.That(SimulationFixture.Command(simulation, i + 1, ShiftCommandKind.PlaceStation, station: candidates[i]).Succeeded, Is.False);
                    Assert.That(simulation.Snapshot.ToCanonicalString(), Is.EqualTo(before));
                }
            }
        }

        [Test]
        public void G2_START_001_ActualOnePortionOfEveryMenuRecipeIsRequiredWithoutRelyingOnAPaidFlag()
        {
            var minimum = new[] { new StockItem("zone", "vegetables", 3), new StockItem("zone", "greens", 1), new StockItem("zone", "bun", 1), new StockItem("zone", "meat", 1), new StockItem("zone", "broth", 1) };
            using (var enough = SimulationFixture.Create(stock: minimum))
            {
                SimulationFixture.Start(enough);
                Assert.That(enough.Snapshot.PurchaseCost, Is.Zero);
                Assert.That(enough.Snapshot.Money, Is.EqualTo(220));
                Assert.That(SimulationFixture.Available(enough, "vegetables"), Is.EqualTo(3));
                Assert.That(SimulationFixture.Reserved(enough, "vegetables"), Is.Zero,
                    "The actual-stock guard validates a minimum; it must not pre-reserve three orders at Start.");
            }
            minimum[0] = new StockItem("zone", "vegetables", 2);
            using (var shortByOne = SimulationFixture.Create(stock: minimum))
            {
                string before = shortByOne.Snapshot.ToCanonicalString();
                Assert.That(SimulationFixture.Command(shortByOne, 1, ShiftCommandKind.Start).Failure, Is.EqualTo(FailureCode.InsufficientStock));
                Assert.That(shortByOne.Snapshot.ToCanonicalString(), Is.EqualTo(before));
            }
        }

        [Test]
        public void G2_RETRY_001_RetryRestoresThePostUpgradePrePurchaseCheckpointAndPreservesOnlyTheEditablePlan()
        {
            using (var first = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad") }, money: 160, upgrades: UpgradeFlags.SharpKnife))
            {
                Assert.That(SimulationFixture.Command(first, 1, ShiftCommandKind.PlaceStation,
                    station: first.Snapshot.Stations.Single(s => s.Id == "prep").WithAnchor(new Cell(1, 2))).Succeeded, Is.True);
                Assert.That(SimulationFixture.Command(first, 2, ShiftCommandKind.ConfirmPurchase,
                    cart: new[] { new StockItem("zone", "vegetables", 4) }).Succeeded, Is.True);
                SimulationFixture.Start(first, 3);
                SimulationFixture.Finish(first);
                Assert.That(first.Snapshot.Money, Is.EqualTo(112));
                Assert.Throws<ArgumentException>(() => first.Retry(1));
                Assert.Throws<ArgumentException>(() => first.Retry(0));
                using (var retry = first.Retry(2))
                {
                    Assert.That(retry.Snapshot.Money, Is.EqualTo(160));
                    Assert.That(retry.Snapshot.Upgrades, Is.EqualTo(UpgradeFlags.SharpKnife));
                    Assert.That(retry.Snapshot.Phase, Is.EqualTo(ShiftPhase.Preparation));
                    Assert.That(retry.Snapshot.Stations.Single(s => s.Id == "prep").Anchor, Is.EqualTo(new Cell(1, 2)));
                    Assert.That(SimulationFixture.Available(retry, "vegetables"), Is.EqualTo(20));
                    Assert.That(retry.Snapshot.PurchaseCost + retry.Snapshot.Revenue + retry.Snapshot.FixedCosts + retry.Snapshot.Fines, Is.Zero);
                    Assert.That(retry.Snapshot.Tasks, Is.Empty);
                    Assert.That(retry.Snapshot.Products, Is.Empty);
                    Assert.That(retry.Snapshot.Orders, Is.Empty);
                    SimulationFixture.Start(retry);
                    SimulationFixture.Finish(retry);
                    Assert.That(retry.Snapshot.Money, Is.EqualTo(124), "A new attempt does not accumulate the first payout or automatically pay its old cart.");
                    using (var again = retry.Retry(3)) Assert.That(again.Snapshot.Money, Is.EqualTo(160));
                }
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void G2_COMMAND_007_NullCrewEntryAndDefaultStockStructReturnTypedFailuresWithoutPoisoningTheNextCommand(bool nullCrew)
        {
            using (var simulation = SimulationFixture.Create())
            {
                string before = simulation.Snapshot.ToCanonicalString();
                var invalid = new ShiftCommand(1, 1, nullCrew ? ShiftCommandKind.SetCrew : ShiftCommandKind.ConfirmPurchase,
                    crew: nullCrew ? new RHK.Staff.Contracts.ChefAssignment[] { null } : null,
                    cart: nullCrew ? null : new[] { default(StockItem) });
                var result = simulation.Execute(invalid);
                Assert.That(result.Succeeded, Is.False);
                Assert.That(simulation.Execute(invalid).Failure, Is.EqualTo(result.Failure));
                Assert.That(simulation.Snapshot.ToCanonicalString(), Is.EqualTo(before));
                SimulationFixture.Start(simulation, 2);
            }
        }

        [Test]
        public void G2_COMMAND_008_UnrepresentableCartCostDoesNotPartiallyPayOrThrowAnUnhandledArithmeticFailure()
        {
            using (var simulation = SimulationFixture.Create())
            {
                string before = simulation.Snapshot.ToCanonicalString();
                Assert.That(SimulationFixture.Command(simulation, 1, ShiftCommandKind.ConfirmPurchase,
                    cart: new[] { new StockItem("zone", "vegetables", int.MaxValue) }).Succeeded, Is.False);
                Assert.That(simulation.Snapshot.ToCanonicalString(), Is.EqualTo(before));
                SimulationFixture.Start(simulation, 2);
            }
        }

        [Test]
        public void G2_LIFETIME_001_OldSnapshotsAreDeeplyImmutableAndDisposedAttemptCannotMutateANewAttempt()
        {
            var old = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad") });
            try
            {
                SimulationFixture.Start(old);
                SimulationFixture.ToTick(old, 1);
                var snapshot = old.Snapshot;
                string before = snapshot.ToCanonicalString();
                SimulationFixture.ToTick(old, 220);
                Assert.That(snapshot.ToCanonicalString(), Is.EqualTo(before));
                Assert.That(snapshot.Orders.Single().Status, Is.EqualTo(OrderStatus.Active));
                Assert.Throws<NotSupportedException>(() => ((IList<OrderSnapshot>)snapshot.Orders).Clear());
                using (var replacement = SimulationFixture.Create(attempt: 2))
                {
                    string replacementBefore = replacement.Snapshot.ToCanonicalString();
                    old.Dispose(); old.Dispose();
                    Assert.That(old.Step(), Is.False);
                    Assert.That(SimulationFixture.Command(old, 5, ShiftCommandKind.Start).Failure, Is.EqualTo(FailureCode.Disposed));
                    Assert.That(replacement.Snapshot.ToCanonicalString(), Is.EqualTo(replacementBefore));
                }
            }
            finally { old.Dispose(); }
        }
    }
}
