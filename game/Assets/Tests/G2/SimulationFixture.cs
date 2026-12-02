using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using RHK.Staff.Contracts;

namespace RHK.Tests.G2
{
    internal static class SimulationFixture
    {
        public static readonly string[] Menu = { "salad", "burger", "soup" };
        public static readonly string[] Ingredients = { "vegetables", "greens", "bun", "meat", "broth", "cheese" };
        public static KitchenLayout BaselineLayout()
        {
            var stations = Stations("zone");
            return new KitchenLayout(10, 8, new[] { Zone("zone", 0, 10, 8) }, stations);
        }
        public static ZoneDefinition Zone(string id, int startX, int width, int height)
            => new ZoneDefinition(id, Enumerable.Range(0, height).SelectMany(y => Enumerable.Range(startX, width).Select(x => new Cell(x, y))), new Cell(startX + 2, height - 2));
        public static StationPlacement[] Stations(string zone, int offset = 0, string suffix = "") => new[]
        {
            new StationPlacement("fridge" + suffix, zone, StationKind.Fridge, new Cell(offset, 6)),
            new StationPlacement("prep" + suffix, zone, StationKind.Prep, new Cell(offset, 2)),
            new StationPlacement("stove" + suffix, zone, StationKind.Stove, new Cell(offset + 4, 6)),
            new StationPlacement("assembly" + suffix, zone, StationKind.Assembly, new Cell(offset + 4, 1)),
            new StationPlacement("hatch" + suffix, zone, StationKind.Hatch, new Cell(offset + 6, 8))
        };
        public static ChefAssignment[] Crew(string cold = "anya", string hot = "timur") => new[]
        {
            new ChefAssignment(cold, "zone", new Cell(2, 6)), new ChefAssignment(hot, "zone", new Cell(4, 5))
        };
        public static StockItem[] AmpleStock(string zone = "zone") => Ingredients.Select(id => new StockItem(zone, id, 20)).ToArray();
        public static ShiftSimulation Create(IEnumerable<DemandRequest> demand = null, SimulationRules rules = null,
            IEnumerable<StockItem> stock = null, KitchenLayout layout = null, IEnumerable<ChefAssignment> crew = null,
            IEnumerable<string> menu = null, int money = 220, UpgradeFlags upgrades = UpgradeFlags.None, long attempt = 1,
            int completed = 0, int goal = 1, IEnumerable<RecipeDefinition> recipes = null)
        {
            return new ShiftSimulation(new ShiftSetup(attempt, layout ?? BaselineLayout(), menu ?? Menu, crew ?? Crew(),
                new AttemptCheckpoint(money, stock ?? AmpleStock(), upgrades), demand ?? Array.Empty<DemandRequest>(),
                seed: 912345, completedShifts: completed, rules: rules, recipes: recipes,
                catalogVersion: recipes == null ? "gdd-0.14-v1" : "qa-g2-fixture-v1", goal: goal));
        }
        public static CommandResult Command(ShiftSimulation simulation, long sequence, ShiftCommandKind kind, string target = null,
            bool flag = false, PauseReason pause = PauseReason.None, IEnumerable<string> menu = null,
            IEnumerable<ChefAssignment> crew = null, StationPlacement station = null, IEnumerable<StockItem> cart = null,
            long? attempt = null)
            => simulation.Execute(new ShiftCommand(attempt ?? simulation.Snapshot.AttemptId, sequence, kind, target, flag, pause, menu, crew, station, cart));
        public static void Start(ShiftSimulation simulation, long sequence = 1)
        {
            var result = Command(simulation, sequence, ShiftCommandKind.Start);
            Assert.That(result.Succeeded, Is.True, result.Failure + ": " + result.Detail);
        }
        public static void ToTick(ShiftSimulation simulation, int tick)
        {
            while (simulation.Snapshot.Tick < tick && simulation.Step()) { }
            Assert.That(simulation.Snapshot.Tick, Is.EqualTo(tick), "Simulation did not reach the requested unpaused tick.");
        }
        public static void Finish(ShiftSimulation simulation, int maximum = 3000)
        {
            for (int i = 0; i < maximum && simulation.Snapshot.Phase != ShiftPhase.Closed; i++)
                Assert.That(simulation.Step(), Is.True, "An unpaused running simulation must advance.");
            Assert.That(simulation.Snapshot.Phase, Is.EqualTo(ShiftPhase.Closed));
        }
        public static int Available(ShiftSimulation simulation, string ingredient, string zone = "zone")
            => simulation.Snapshot.Stock.Where(item => item.ZoneId == zone && item.IngredientId == ingredient).Sum(item => item.Available);
        public static int Consumed(ShiftSimulation simulation, string ingredient, string zone = "zone")
            => simulation.Snapshot.Stock.Where(item => item.ZoneId == zone && item.IngredientId == ingredient).Sum(item => item.Consumed);
        public static int Reserved(ShiftSimulation simulation, string ingredient, string zone = "zone")
            => simulation.Snapshot.Stock.Where(item => item.ZoneId == zone && item.IngredientId == ingredient).Sum(item => item.Reserved);
    }
}
