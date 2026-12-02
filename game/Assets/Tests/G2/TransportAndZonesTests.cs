using System;
using System.Linq;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff.Contracts;

namespace RHK.Tests.G2
{
    public sealed class TransportAndZonesTests
    {
        [Test]
        public void G2_TRANSPORT_001_InstantBufferPickupPreservesTheRemainderAcrossBothLegsAndDoesNotTeleportTheProduct()
        {
            var layout = SimulationFixture.BaselineLayout().Replace(new StationPlacement("stove", "zone", StationKind.Stove, new Cell(3, 3)));
            var crew = new[] { new ChefAssignment("anya", "zone", new Cell(2, 6)), new ChefAssignment("timur", "zone", new Cell(2, 1)) };
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "burger") }, layout: layout, crew: crew, upgrades: UpgradeFlags.Training))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.ToTick(simulation, 59); // pickup10 + trained4-cell route18 + prep30, from arrival1.
                var transport = simulation.Snapshot.Tasks.Single(task => task.StationId == "stove");
                Assert.That(transport.ChefId, Is.EqualTo("timur"));
                Assert.That(transport.SourcePathIndex, Is.EqualTo(1));
                CollectionAssert.AreEqual(new[] { new Cell(2, 1), new Cell(2, 2), new Cell(3, 2) }, transport.Path);
                SimulationFixture.ToTick(simulation, 63);
                Assert.That(simulation.Snapshot.Products.Single().Location, Is.EqualTo(ProductLocation.Buffer));
                Assert.That(simulation.Snapshot.Products.Single().StationId, Is.EqualTo("prep"));
                SimulationFixture.ToTick(simulation, 64);
                Assert.That(simulation.Snapshot.Products.Single().Location, Is.EqualTo(ProductLocation.Carried));
                Assert.That(simulation.Snapshot.Products.Single().ChefId, Is.EqualTo("timur"));
                Assert.That(simulation.Snapshot.Tasks.Single(task => task.Id == transport.Id).ProgressUnits, Is.EqualTo(115));
                SimulationFixture.ToTick(simulation, 68);
                var cooking = simulation.Snapshot.Tasks.Single(task => task.Id == transport.Id);
                Assert.That(cooking.Phase, Is.EqualTo(TaskPhase.Working));
                Assert.That(cooking.StartTick, Is.EqualTo(68), "Two one-cell legs take ceil(200/23)=9 ticks, not 5+5 with a reset.");
                Assert.That(cooking.EndTick, Is.EqualTo(168));
            }
        }

        [Test]
        public void G2_TRANSPORT_002_ARecipeWithoutPrepCannotTrapItsRawBundleOnAColdChefOrMakeThatChefCook()
        {
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "sandwich") },
                menu: new[] { "salad", "burger", "sandwich" }, completed: 2))
            {
                SimulationFixture.Start(simulation);
                bool cooked = false;
                for (int tick = 0; tick < 600 && simulation.Snapshot.Delivered == 0; tick++)
                {
                    simulation.Step();
                    foreach (var task in simulation.Snapshot.Tasks.Where(task => task.Kind == TaskKind.Work && task.StationId == "stove"))
                    {
                        Assert.That(task.ChefId, Is.EqualTo("timur"));
                        if (task.Phase == TaskPhase.Working) cooked = true;
                    }
                }
                Assert.That(cooked, Is.True);
                Assert.That(simulation.Snapshot.Delivered, Is.EqualTo(1));
                Assert.That(SimulationFixture.Consumed(simulation, "bun"), Is.EqualTo(1));
                Assert.That(SimulationFixture.Consumed(simulation, "cheese"), Is.EqualTo(1));
            }
        }

        [Test]
        public void G2_NAV_008_OneZoneIdDoesNotMakeDisconnectedColdAndHotSkillsAValidRecipeChain()
        {
            var cells = Enumerable.Range(0, 8).SelectMany(y => Enumerable.Range(0, 20).Select(x => new Cell(x, y))).ToArray();
            var blocked = Enumerable.Range(0, 8).Select(y => new Cell(9, y));
            var layout = new KitchenLayout(20, 8, new[] { new ZoneDefinition("zone", cells, new Cell(2, 6)) },
                SimulationFixture.Stations("zone").Concat(SimulationFixture.Stations("zone", 10, "-right")), blocked);
            var split = new[] { new ChefAssignment("anya", "zone", new Cell(2, 6)), new ChefAssignment("timur", "zone", new Cell(14, 5)) };
            using (var simulation = SimulationFixture.Create(layout: layout, crew: split))
            {
                Assert.That(simulation.ValidatePreparation().Any(issue => issue.BlocksStart), Is.True);
                string before = simulation.Snapshot.ToCanonicalString();
                Assert.That(SimulationFixture.Command(simulation, 1, ShiftCommandKind.Start).Succeeded, Is.False);
                Assert.That(simulation.Snapshot.ToCanonicalString(), Is.EqualTo(before));
                var connected = new[] { new ChefAssignment("sonya", "zone", new Cell(12, 6)), new ChefAssignment("timur", "zone", new Cell(14, 5)) };
                Assert.That(SimulationFixture.Command(simulation, 2, ShiftCommandKind.SetCrew, crew: connected).Succeeded, Is.True);
                SimulationFixture.Start(simulation, 3);
            }
        }

        [Test]
        public void G2_STOCK_005_AdmissionTriesAFeasibleOtherZoneBeforeDeclaringMissingRawAndNeverPartiallyReservesARefusal()
        {
            var layout = TwoZones();
            var stock = Minimum("right");
            var crew = new[] { new ChefAssignment("sonya", "left", new Cell(2, 6)), new ChefAssignment("lev", "right", new Cell(12, 6)) };
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad"), new DemandRequest(2, 1, "salad") },
                layout: layout, stock: stock, crew: crew))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.ToTick(simulation, 1);
                Assert.That(simulation.Snapshot.Orders.Count, Is.EqualTo(1));
                Assert.That(simulation.Snapshot.Orders.Single().ZoneId, Is.EqualTo("right"));
                Assert.That(simulation.Snapshot.Missed, Is.EqualTo(1));
                Assert.That(simulation.Snapshot.Fines, Is.Zero);
                Assert.That(SimulationFixture.Available(simulation, "vegetables", "right"), Is.EqualTo(2));
                Assert.That(SimulationFixture.Reserved(simulation, "vegetables", "right"), Is.EqualTo(1));
                Assert.That(SimulationFixture.Reserved(simulation, "vegetables", "left"), Is.Zero);
            }
        }

        [Test]
        public void G2_ZONES_001_TwoIndependentUniversalChefsDeliverToTheirLocalHatchesWithoutAnyCrossZoneClaims()
        {
            var layout = TwoZones();
            var crew = new[] { new ChefAssignment("sonya", "left", new Cell(2, 6)), new ChefAssignment("lev", "right", new Cell(12, 6)) };
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "salad"), new DemandRequest(2, 1, "salad") },
                layout: layout, crew: crew, stock: Minimum("left").Concat(Minimum("right"))))
            {
                SimulationFixture.Start(simulation);
                while (simulation.Snapshot.Phase != ShiftPhase.Closed)
                {
                    Assert.That(simulation.Step(), Is.True);
                    var snapshot = simulation.Snapshot;
                    foreach (var chef in snapshot.Chefs)
                        Assert.That(layout.Zones.Single(zone => zone.Id == chef.ZoneId).Contains(chef.Position), Is.True);
                    foreach (var task in snapshot.Tasks)
                    {
                        string zone = snapshot.Orders.Single(order => order.Id == task.OrderId).ZoneId;
                        Assert.That(snapshot.Chefs.Single(chef => chef.Id == task.ChefId).ZoneId, Is.EqualTo(zone));
                        Assert.That(snapshot.Stations.Single(station => station.Id == task.StationId).ZoneId, Is.EqualTo(zone));
                    }
                    foreach (var product in snapshot.Products.Where(product => product.Location == ProductLocation.Buffer))
                        Assert.That(snapshot.Stations.Single(station => station.Id == product.StationId).ZoneId,
                            Is.EqualTo(snapshot.Orders.Single(order => order.Id == product.OrderId).ZoneId));
                }
                Assert.That(simulation.Snapshot.Delivered, Is.EqualTo(2));
                Assert.That(simulation.Snapshot.Orders.Select(order => order.ZoneId), Is.Unique);
                Assert.That(simulation.Snapshot.Money, Is.EqualTo(198));
            }
        }

        [Test]
        public void G2_TASK_002_UnlimitedStationBufferKeepsTwoDifferentProductsWithoutOverwritingEither()
        {
            var custom = BaselineRecipes.All.Take(3).Select(recipe => recipe.Id == "salad"
                ? new RecipeDefinition("salad", "buffer fixture", 14, recipe.Ingredients,
                    new[] { new RecipeStep(StationKind.Prep, ChefSkill.Prep, 10), new RecipeStep(StationKind.Assembly, ChefSkill.Assembly, 500) })
                : recipe).ToArray();
            var demand = new[] { new DemandRequest(1, 1, "salad"), new DemandRequest(2, 2, "salad"), new DemandRequest(3, 3, "salad") };
            using (var simulation = SimulationFixture.Create(demand, new SimulationRules(patienceTicks: 2100),
                crew: SimulationFixture.Crew("sonya", "lev"), recipes: custom))
            {
                SimulationFixture.Start(simulation);
                int largestBuffer = 0;
                for (int tick = 0; tick < 650; tick++)
                {
                    simulation.Step();
                    var buffered = simulation.Snapshot.Products.Where(product => product.Location == ProductLocation.Buffer && product.StationId == "prep").ToArray();
                    Assert.That(buffered.Select(product => product.OrderId), Is.Unique);
                    largestBuffer = Math.Max(largestBuffer, buffered.Length);
                    Assert.That(simulation.Snapshot.Tasks.Select(task => task.ChefId), Is.Unique);
                    Assert.That(simulation.Snapshot.Tasks.Select(task => task.StationId), Is.Unique);
                    Assert.That(simulation.Snapshot.Tasks.Select(task => task.OrderId), Is.Unique);
                }
                Assert.That(largestBuffer, Is.GreaterThanOrEqualTo(2));
                SimulationFixture.Finish(simulation);
                Assert.That(simulation.Snapshot.Delivered, Is.EqualTo(3));
            }
        }

        [Test]
        public void G2_IDLE_001_CompatibleColdChefCannotReachAnotherComponentBufferAndReportsUnreachableInsteadOfStationBusy()
        {
            var cells = Enumerable.Range(0, 8).SelectMany(y => Enumerable.Range(0, 20).Select(x => new Cell(x, y)));
            var layout = new KitchenLayout(20, 8, new[] { new ZoneDefinition("zone", cells, new Cell(2, 6)) },
                SimulationFixture.Stations("zone").Concat(SimulationFixture.Stations("zone", 10, "-right")),
                Enumerable.Range(0, 8).Select(y => new Cell(9, y)));
            var crew = new[] { new ChefAssignment("anya", "zone", new Cell(2, 6)), new ChefAssignment("lev", "zone", new Cell(12, 6)) };
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 1, "burger"), new DemandRequest(2, 2, "burger") },
                layout: layout, crew: crew))
            {
                SimulationFixture.Start(simulation);
                SimulationFixture.ToTick(simulation, 2);
                SimulationFixture.Command(simulation, 2, ShiftCommandKind.TogglePriority, target: "2");
                SimulationFixture.ToTick(simulation, 12);
                var buffered = simulation.Snapshot.Products.Single(product => product.OrderId == 1);
                Assert.That(buffered.Location, Is.EqualTo(ProductLocation.Buffer));
                Assert.That(buffered.StationId, Is.EqualTo("fridge-right"));
                Assert.That(buffered.OwnerTaskId, Is.Zero);
                Assert.That(simulation.Snapshot.Tasks.Any(task => task.StationId == "prep-right"), Is.False);
                var cold = simulation.Snapshot.Chefs.Single(chef => chef.Id == "anya");
                Assert.That(cold.TaskId, Is.Zero);
                Assert.That(cold.IdleReason, Is.EqualTo(IdleReason.Unreachable));
                Assert.That(simulation.Snapshot.Tasks.Single().OrderId, Is.EqualTo(2));
                Assert.That(simulation.Snapshot.Tasks.Single().ChefId, Is.EqualTo("lev"));
            }
        }

        private static KitchenLayout TwoZones() => new KitchenLayout(20, 8,
            new[] { SimulationFixture.Zone("left", 0, 10, 8), SimulationFixture.Zone("right", 10, 10, 8) },
            SimulationFixture.Stations("left").Concat(SimulationFixture.Stations("right", 10, "-right")));
        private static StockItem[] Minimum(string zone) => new[]
        {
            new StockItem(zone, "vegetables", 3), new StockItem(zone, "greens", 1), new StockItem(zone, "bun", 1),
            new StockItem(zone, "meat", 1), new StockItem(zone, "broth", 1)
        };
    }
}
