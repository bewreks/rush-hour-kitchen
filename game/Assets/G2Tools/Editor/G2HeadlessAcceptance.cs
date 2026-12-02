using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using RHK.Staff.Contracts;
using UnityEngine;

namespace RHK.G2.Editor
{
    /// <summary>Independent analytic acceptance fixture. Does not load a scene or render UI.</summary>
    public static class G2HeadlessAcceptance
    {
        [Serializable] private sealed class EventRow
        {
            public int tick, amount;
            public long order, task;
            public string kind, entity;
        }
        [Serializable] private sealed class UsageRow
        {
            public string station;
            public long reservedTicks, workTicks;
        }
        [Serializable] private sealed class Result
        {
            public string result, fixture, editor, note, stateSha256;
            public int ticks, deliveryTick, money, revenue, procurement, fixedCosts, fines, consumedCost, stars;
            public long orderTransportTicks, orderWorkingTicks, orderWaitingTicks, orderTotalTicks;
            public bool replayMatches, elapsedPartitionsMatch;
            public double stepLoopMilliseconds;
            public UsageRow[] stationUsage;
            public EventRow[] events;
        }

        public static void Run()
        {
            var setup = CreateSetup();
            using (var simulation = new ShiftSimulation(setup))
            {
                Prepare(simulation);
                var timer = Stopwatch.StartNew();
                while (simulation.Step()) { }
                timer.Stop();
                var state = simulation.Snapshot;
                var report = simulation.Report;
                Require(state.Phase == ShiftPhase.Closed && state.Tick == 2400, "Complete 2400-tick shift required.");
                Require(state.Delivered == 1 && state.Lost == 0 && state.Missed == 0, "One declared guest must be served exactly once.");
                Require(state.Orders.Single().CompletedTick == 370, "Independent burger timeline is 370 ticks (37 seconds).");
                Require(state.Money == 172 && state.Revenue == 24 && state.PurchaseCost == 22 && state.FixedCosts == 50 && state.Fines == 0, "Cash reconciliation must be 220-22+24-50=172.");
                Require(report.ConsumedIngredientCost == 10, "Ingredient-use cost is 10, not a second cash deduction.");
                var delay = report.OrderDelays.Single();
                Require(delay.TransportTicks == 180 && delay.WorkingTicks == 190 && delay.WaitingStationTicks + delay.WaitingChefTicks == 0 && delay.TotalTicks == 370, "Order intervals must partition its 370-tick lifetime without overlaps.");
                var expected = new[] { ("fridge", 10L, 10L), ("prep", 50L, 30L), ("stove", 150L, 100L), ("assembly", 105L, 40L), ("hatch", 55L, 10L) };
                foreach (var item in expected)
                {
                    var usage = report.StationUsage.Single(u => u.StationId == item.Item1);
                    Require(usage.ReservationTicks == item.Item2 && usage.WorkTicks == item.Item3, "Reservation/work mismatch: " + item.Item1);
                }
                var canonical = state.ToCanonicalString();
                bool replayMatches;
                using (var replay = ShiftReplay.Run(setup, simulation.ReplayTrace, 2400))
                    replayMatches = replay.Snapshot.ToCanonicalString() == canonical;
                bool elapsedMatches;
                using (var partitioned = new ShiftSimulation(setup))
                {
                    Prepare(partitioned);
                    using (var runner = new FixedStepRunner(partitioned))
                    {
                        int[] chunks = { 16, 17, 33, 250, 1, 83, 40, 100 };
                        long elapsed = 0;
                        for (int i = 0; elapsed < 240000; i++)
                        {
                            long next = Math.Min(chunks[i % chunks.Length], 240000 - elapsed);
                            runner.AdvanceElapsedMilliseconds(next); elapsed += next;
                        }
                        elapsedMatches = partitioned.Snapshot.ToCanonicalString() == canonical && runner.RemainderMilliseconds == 0;
                    }
                }
                Require(replayMatches && elapsedMatches, "Replay and actual elapsed partitions must produce identical canonical state.");
                var result = new Result
                {
                    result = "PASS", fixture = "one-burger-procurement-replay-v1", editor = UnityEngine.Application.unityVersion,
                    note = "Technical one-guest fixture with goal=1; not a campaign-balance or renderer/FPS/4GB-VM acceptance. Stopwatch measures the headless Step loop only.",
                    ticks = state.Tick, deliveryTick = state.Orders.Single().CompletedTick, money = state.Money, revenue = state.Revenue,
                    procurement = state.PurchaseCost, fixedCosts = state.FixedCosts, fines = state.Fines, consumedCost = report.ConsumedIngredientCost,
                    stars = state.Stars, orderTransportTicks = delay.TransportTicks, orderWorkingTicks = delay.WorkingTicks,
                    orderWaitingTicks = delay.WaitingStationTicks + delay.WaitingChefTicks, orderTotalTicks = delay.TotalTicks,
                    replayMatches = replayMatches, elapsedPartitionsMatch = elapsedMatches, stateSha256 = Hash(canonical), stepLoopMilliseconds = timer.Elapsed.TotalMilliseconds,
                    stationUsage = report.StationUsage.Select(u => new UsageRow { station = u.StationId, reservedTicks = u.ReservationTicks, workTicks = u.WorkTicks }).ToArray(),
                    events = state.Events.Select(e => new EventRow { tick = e.Tick, kind = e.Kind.ToString(), order = e.OrderId, task = e.TaskId, entity = e.EntityId, amount = e.Amount }).ToArray()
                };
                var destination = Path.GetFullPath("../outputs/G2-QA/headless-acceptance.json");
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.WriteAllText(destination, JsonUtility.ToJson(result, true));
                UnityEngine.Debug.Log("G2_HEADLESS_ACCEPTANCE_PASS " + destination);
            }
        }

        private static ShiftSetup CreateSetup()
        {
            const string zone = "zone";
            var cells = Enumerable.Range(0, 8).SelectMany(y => Enumerable.Range(0, 10).Select(x => new Cell(x, y)));
            var layout = new KitchenLayout(10, 8, new[] { new ZoneDefinition(zone, cells, new Cell(2, 6)) }, new[]
            {
                new StationPlacement("fridge", zone, StationKind.Fridge, new Cell(0, 6)),
                new StationPlacement("prep", zone, StationKind.Prep, new Cell(0, 2)),
                new StationPlacement("stove", zone, StationKind.Stove, new Cell(4, 6)),
                new StationPlacement("assembly", zone, StationKind.Assembly, new Cell(4, 1)),
                new StationPlacement("hatch", zone, StationKind.Hatch, new Cell(6, 8))
            });
            var crew = new[] { new ChefAssignment("anya", zone, new Cell(2, 6)), new ChefAssignment("timur", zone, new Cell(4, 5)) };
            return new ShiftSetup(1, layout, new[] { "salad", "burger", "soup" }, crew, new AttemptCheckpoint(220), new[] { new DemandRequest(1, 0, "burger") }, seed: 912345, goal: 1);
        }
        private static void Prepare(ShiftSimulation simulation)
        {
            var cart = new[] { new StockItem("zone", "vegetables", 3), new StockItem("zone", "greens", 1), new StockItem("zone", "bun", 1), new StockItem("zone", "meat", 1), new StockItem("zone", "broth", 1) };
            Require(simulation.Execute(new ShiftCommand(1, 1, ShiftCommandKind.EditCart, cart: cart)).Succeeded, "Draft cart must be accepted.");
            Require(simulation.Execute(new ShiftCommand(1, 2, ShiftCommandKind.ConfirmPurchase)).Succeeded, "Procurement must succeed.");
            Require(simulation.Execute(new ShiftCommand(1, 3, ShiftCommandKind.Start)).Succeeded, "Valid supplied plan must start.");
        }
        private static string Hash(string value)
        { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant(); }
        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
