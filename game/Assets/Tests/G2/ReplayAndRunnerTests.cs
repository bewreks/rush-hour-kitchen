using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;

namespace RHK.Tests.G2
{
    public sealed class ReplayAndRunnerTests
    {
        [Test]
        public void G2_DEMAND_001_SeededGeneratorHasAnExplicitVersionAndFrozenSmallGoldenSchedule()
        {
            Assert.That(DemandSchedule.Version, Is.EqualTo("technical-uniform-buckets-v1"));
            // Independently calculated six successive LCG states for seed1:
            // 1015568748,1586005467,2165703038,3027450565,217083232,1587069247.
            var schedule = DemandSchedule.Generate(1, SimulationFixture.Menu, 3);
            CollectionAssert.AreEqual(new[] { "1:348:burger", "2:1038:salad", "3:2032:salad" },
                schedule.Select(request => request.Id + ":" + request.AtTick + ":" + request.RecipeId));
            CollectionAssert.AreEqual(schedule.Select(Format), DemandSchedule.Generate(1, SimulationFixture.Menu.Reverse(), 3).Select(Format));
            CollectionAssert.AreNotEqual(schedule.Select(Format), DemandSchedule.Generate(2, SimulationFixture.Menu, 3).Select(Format));
            Assert.That(schedule.All(request => request.AtTick >= 0 && request.AtTick < 2100), Is.True);
        }

        [Test]
        public void G2_DEMAND_002_CutoffIsStrictAndTickZeroAdmissionStartsWithoutAnExtraTick()
        {
            using (var simulation = SimulationFixture.Create(new[] { new DemandRequest(1, 0, "salad"), new DemandRequest(2, 2099, "salad"),
                new DemandRequest(3, 2100, "salad"), new DemandRequest(4, 2101, "salad") }))
            {
                SimulationFixture.Start(simulation);
                Assert.That(simulation.Snapshot.Tick, Is.Zero);
                Assert.That(simulation.Snapshot.Orders.Single().ArrivalTick, Is.Zero);
                Assert.That(simulation.Snapshot.Tasks.Single().EndTick, Is.EqualTo(10));
                SimulationFixture.ToTick(simulation, 2101);
                CollectionAssert.AreEqual(new long[] { 1, 2 }, simulation.Snapshot.Orders.Select(order => order.Id));
                Assert.That(simulation.Snapshot.PotentialDemand, Is.EqualTo(2));
                Assert.That(simulation.Snapshot.Missed, Is.Zero);
            }
        }

        [Test]
        public void G2_REPLAY_001_CollectionPermutationDoesNotChangeTheCanonicalResultOrTaskOwnership()
        {
            var demand = Schedule();
            var layout = SimulationFixture.BaselineLayout();
            var reversed = new KitchenLayout(layout.Width, layout.Height, layout.Zones.Reverse(), layout.Stations.Reverse(), layout.Blocked.Reverse());
            using (var first = SimulationFixture.Create(demand))
            using (var second = SimulationFixture.Create(demand.Reverse(), layout: reversed, crew: SimulationFixture.Crew().Reverse(), menu: SimulationFixture.Menu.Reverse(), stock: SimulationFixture.AmpleStock().Reverse()))
            {
                SimulationFixture.Start(first); SimulationFixture.Start(second);
                SimulationFixture.Finish(first); SimulationFixture.Finish(second);
                Assert.That(second.Snapshot.ToCanonicalString(), Is.EqualTo(first.Snapshot.ToCanonicalString()));
            }
        }

        [Test]
        public void G2_REPLAY_002_ViewReadsUnrelatedRandomAndWallClockDelaysDoNotAdvanceTheGameRandomStream()
        {
            using (var first = SimulationFixture.Create(Schedule()))
            using (var second = SimulationFixture.Create(Schedule()))
            {
                SimulationFixture.Start(first); SimulationFixture.Start(second);
                var unrelated = new Random(777);
                for (int tick = 0; tick < 2400; tick++)
                {
                    first.Step();
                    for (int noise = 0; noise < 3; noise++) { unrelated.Next(); var snapshot = second.Snapshot; }
                    if (tick % 120 == 0) Thread.Sleep(1);
                    second.Step();
                }
                Assert.That(second.Snapshot.ToCanonicalString(), Is.EqualTo(first.Snapshot.ToCanonicalString()));
            }
        }

        [Test]
        public void G2_REPLAY_003_RecordedCommandTraceIsImmutableAndReplaysTheSameAttempt()
        {
            var setup = new ShiftSetup(1, SimulationFixture.BaselineLayout(), SimulationFixture.Menu, SimulationFixture.Crew(),
                new RHK.Campaign.Contracts.AttemptCheckpoint(stock: SimulationFixture.AmpleStock()), Schedule());
            using (var original = new ShiftSimulation(setup))
            {
                SimulationFixture.Start(original);
                var earlyTrace = original.ReplayTrace;
                SimulationFixture.ToTick(original, 1);
                SimulationFixture.Command(original, 2, ShiftCommandKind.SetPause, flag: true, pause: PauseReason.Manual);
                SimulationFixture.Command(original, 3, ShiftCommandKind.TogglePriority, target: "1");
                SimulationFixture.Command(original, 4, ShiftCommandKind.Resume);
                Assert.That(earlyTrace.Count, Is.EqualTo(1));
                SimulationFixture.Finish(original);
                using (var replay = ShiftReplay.Run(setup, original.ReplayTrace, 2400))
                    Assert.That(replay.Snapshot.ToCanonicalString(), Is.EqualTo(original.Snapshot.ToCanonicalString()));
            }
        }

        [Test]
        public void G2_FRAME_001_RealElapsedAccumulatorProducesTheSameKernelResultForDifferentFrameChunks()
        {
            string expected;
            using (var simulation = SimulationFixture.Create(Schedule()))
            {
                SimulationFixture.Start(simulation);
                using (var runner = new FixedStepRunner(simulation)) RunChunks(runner, 240000, new[] { 100 });
                expected = simulation.Snapshot.ToCanonicalString();
                Assert.That(simulation.Snapshot.Tick, Is.EqualTo(2400));
            }
            foreach (var pattern in new[] { new[] { 16, 17 }, new[] { 1, 299, 41, 500, 7, 152 } })
            {
                using (var simulation = SimulationFixture.Create(Schedule()))
                {
                    SimulationFixture.Start(simulation);
                    using (var runner = new FixedStepRunner(simulation)) RunChunks(runner, 240000, pattern);
                    Assert.That(simulation.Snapshot.ToCanonicalString(), Is.EqualTo(expected));
                }
            }
        }

        [Test]
        public void G2_FRAME_002_AccumulatorCarriesMillisecondsAndDiscardsPausedElapsedEvenWhenPauseAndResumeHappenBetweenFrames()
        {
            using (var simulation = SimulationFixture.Create(Schedule()))
            {
                SimulationFixture.Start(simulation);
                using (var runner = new FixedStepRunner(simulation))
                {
                    Assert.That(runner.AdvanceElapsedMilliseconds(49), Is.Zero);
                    Assert.That(runner.AdvanceElapsedMilliseconds(50), Is.Zero);
                    Assert.That(runner.RemainderMilliseconds, Is.EqualTo(99));
                    Assert.That(runner.AdvanceElapsedMilliseconds(1), Is.EqualTo(1));
                    Assert.That(simulation.Snapshot.Tick, Is.EqualTo(1));
                    runner.AdvanceElapsedMilliseconds(75);
                    SimulationFixture.Command(simulation, 2, ShiftCommandKind.SetPause, flag: true, pause: PauseReason.Manual);
                    SimulationFixture.Command(simulation, 3, ShiftCommandKind.Resume);
                    Assert.That(runner.AdvanceElapsedMilliseconds(100000), Is.Zero);
                    Assert.That(runner.RemainderMilliseconds, Is.Zero);
                    Assert.That(simulation.Snapshot.Tick, Is.EqualTo(1));
                    Assert.That(runner.AdvanceElapsedMilliseconds(100), Is.EqualTo(1));
                    Assert.That(simulation.Snapshot.Tick, Is.EqualTo(2));
                    Assert.Throws<ArgumentOutOfRangeException>(() => runner.AdvanceElapsedMilliseconds(-1));
                }
                Assert.That(simulation.Step(), Is.True, "Runner borrows the kernel; disposing it does not dispose the attempt.");
            }
        }

        private static void RunChunks(FixedStepRunner runner, int total, int[] pattern)
        {
            int elapsed = 0, index = 0;
            while (elapsed < total)
            {
                int next = Math.Min(total - elapsed, pattern[index++ % pattern.Length]);
                runner.AdvanceElapsedMilliseconds(next); elapsed += next;
            }
        }
        private static string Format(DemandRequest request) => request.Id + ":" + request.AtTick + ":" + request.RecipeId;
        private static DemandRequest[] Schedule() => new[]
        {
            new DemandRequest(1, 0, "salad"), new DemandRequest(2, 17, "burger"),
            new DemandRequest(3, 500, "soup"), new DemandRequest(4, 2099, "salad")
        };
    }
}
