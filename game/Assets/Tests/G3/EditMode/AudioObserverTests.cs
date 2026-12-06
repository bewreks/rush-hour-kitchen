using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Audio;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;

namespace RHK.Tests.G3
{
    public sealed class AudioObserverTests
    {
        [Test]
        public void G3_AUDIO_001_RepaintingTheSameConfirmedJournalDoesNotReplayOneShotSounds()
        {
            var audio = new AudioSpy();
            var observer = new GameAudioObserver(audio);
            var snapshot = Snapshot(1, events: new[]
            {
                new SimulationEvent(1, 1, SimulationEventKind.Accepted, order: 1),
                new SimulationEvent(2, 20, SimulationEventKind.Delivered, order: 1),
                new SimulationEvent(3, 2400, SimulationEventKind.Closed)
            }, phase: ShiftPhase.Closed);
            string before = snapshot.ToCanonicalString();
            for (int repeat = 0; repeat < 10; repeat++) observer.Render(snapshot);
            Assert.That(audio.Cues.Count(cue => cue == "order-new"), Is.EqualTo(1));
            Assert.That(audio.Cues.Count(cue => cue == "order-served"), Is.EqualTo(1));
            Assert.That(audio.Cues.Count(cue => cue == "shift-complete"), Is.EqualTo(1));
            Assert.That(snapshot.ToCanonicalString(), Is.EqualTo(before));
        }

        [Test]
        public void G3_AUDIO_002_NewerAttemptGetsFreshCuesButAStaleSnapshotCannotResetItsDeduplicationOrStage()
        {
            var audio = new AudioSpy();
            var observer = new GameAudioObserver(audio);
            var events = new[] { new SimulationEvent(1, 1, SimulationEventKind.Delivered, order: 1) };
            var old = Snapshot(1, events: events);
            var current = Snapshot(2, events: events, phase: ShiftPhase.Closed);
            observer.Render(old); observer.Render(current);
            Assert.That(audio.Cues.Count(cue => cue == "order-served"), Is.EqualTo(2));
            observer.Render(old); observer.Render(current);
            Assert.That(audio.Cues.Count(cue => cue == "order-served"), Is.EqualTo(2));
            Assert.That(audio.Stage, Is.EqualTo(GameAudioStage.Results));
        }

        [Test]
        public void G3_AUDIO_003_UrgencyWarnsOncePerOrderOnStrictThresholdCrossingAndResetsForANewAttempt()
        {
            var audio = new AudioSpy();
            var observer = new GameAudioObserver(audio);
            var order = new OrderSnapshot(7, "salad", "zone", 0, 650, 0, 0, OrderStatus.Active);
            observer.Render(Snapshot(1, 550, orders: new[] { order }));
            Assert.That(audio.Cues.Count(cue => cue == "order-urgent"), Is.Zero);
            observer.Render(Snapshot(1, 551, orders: new[] { order }));
            observer.Render(Snapshot(1, 600, orders: new[] { order }));
            Assert.That(audio.Cues.Count(cue => cue == "order-urgent"), Is.EqualTo(1));
            observer.Render(Snapshot(2, 551, orders: new[] { order }));
            Assert.That(audio.Cues.Count(cue => cue == "order-urgent"), Is.EqualTo(2));
        }

        [Test]
        public void G3_AUDIO_004_PauseAndResultsAreReadOnlyPresentationFacts()
        {
            var audio = new AudioSpy();
            var observer = new GameAudioObserver(audio);
            observer.Render(Snapshot(1, pause: PauseReason.Manual | PauseReason.Settings));
            Assert.That(audio.Suspended, Is.True);
            Assert.That(audio.Stage, Is.EqualTo(GameAudioStage.Service));
            observer.Render(Snapshot(1));
            Assert.That(audio.Suspended, Is.False);
            observer.Render(Snapshot(1, phase: ShiftPhase.Closed));
            Assert.That(audio.Stage, Is.EqualTo(GameAudioStage.Results));
        }

        [Test]
        public void G3_AUDIO_005_DisposedObserverStopsItsEffectsOnceAndCannotRepaintIntoTheNewAttempt()
        {
            var audio = new AudioSpy();
            var old = new GameAudioObserver(audio);
            old.Render(Snapshot(1));
            old.Dispose();
            Assert.That(audio.Stops, Is.EqualTo(1));
            var next = new GameAudioObserver(audio);
            next.Render(Snapshot(2, phase: ShiftPhase.Closed,
                events: new[] { new SimulationEvent(1, 20, SimulationEventKind.Delivered, order: 1) }));
            old.Render(Snapshot(1)); old.Dispose();
            Assert.That(audio.Stops, Is.EqualTo(1), "An old double-dispose cannot stop the replacement's active effects.");
            Assert.That(audio.Cues.Count(cue => cue == "order-served"), Is.EqualTo(1));
            Assert.That(audio.Stage, Is.EqualTo(GameAudioStage.Results));
        }

        [Test]
        public void G3_AUDIO_006_NativeFocusAndBusinessPauseAggregateWithoutRepaintOrLateDisposeOverrides()
        {
            var audio = new AudioSpy(); var observer = new GameAudioObserver(audio);
            var preparation = Snapshot(1, phase: ShiftPhase.Preparation);
            observer.Render(preparation); Assert.That(audio.Suspended, Is.False);
            observer.SetFocus(false); Assert.That(audio.Suspended, Is.True);
            for (int repaint = 0; repaint < 3; repaint++) observer.Render(preparation);
            Assert.That(audio.Suspended, Is.True, "An unpaused preparation snapshot does not imply browser focus.");
            observer.SetFocus(true); Assert.That(audio.Suspended, Is.False);
            observer.SetFocus(false);
            observer.Render(Snapshot(1, pause: PauseReason.Focus));
            observer.SetFocus(true);
            Assert.That(audio.Suspended, Is.True, "Returning to a running shift retains sticky Focus until explicit Resume.");
            observer.Render(Snapshot(1)); Assert.That(audio.Suspended, Is.False);
            observer.Dispose(); int calls = audio.SuspendCalls;
            observer.SetFocus(false); observer.Render(preparation);
            Assert.That(audio.SuspendCalls, Is.EqualTo(calls), "Old focus callbacks cannot duck the replacement's audio.");
            Assert.That(audio.Suspended, Is.False);
        }

        [Test]
        public void AdaptiveMusicCountsOnlyActiveOrdersUsesActualCloseTickAndIgnoresOldAttempts()
        {
            var audio = new AudioSpy(); var observer = new GameAudioObserver(audio);
            var orders = new[] {
                new OrderSnapshot(1, "salad", "zone", 0, 650, 0, 0, OrderStatus.Active),
                new OrderSnapshot(2, "salad", "zone", 0, 650, 0, 0, OrderStatus.Active),
                new OrderSnapshot(3, "salad", "zone", 0, 650, 100, 0, OrderStatus.Delivered),
                new OrderSnapshot(4, "salad", "zone", 0, 650, 100, 0, OrderStatus.Lost) };
            observer.Render(Snapshot(2, 900, orders: orders, closeTick: 1000));
            Assert.That(audio.Orders, Is.EqualTo(2)); Assert.That(audio.Closing, Is.EqualTo(.5f).Within(.0001));
            observer.Render(Snapshot(1, 0));
            Assert.That(audio.Orders, Is.EqualTo(2));
            observer.Render(Snapshot(2, 900, pause: PauseReason.Manual, orders: orders, closeTick: 1000));
            Assert.That(audio.Closing, Is.EqualTo(.5f).Within(.0001));
            observer.Render(Snapshot(2, 1000, phase: ShiftPhase.Closed, orders: orders, closeTick: 1000));
            Assert.That(audio.Orders, Is.Zero); Assert.That(audio.Closing, Is.Zero);
            observer.Render(Snapshot(3, 0, orders: orders));
            Assert.That(audio.Closing, Is.Zero);
        }

        internal static ShiftSnapshot Snapshot(long attempt, int tick = 0, PauseReason pause = PauseReason.None,
            ShiftPhase phase = ShiftPhase.Running, IEnumerable<SimulationEvent> events = null, IEnumerable<OrderSnapshot> orders = null, int closeTick = 2400)
            => new ShiftSnapshot(attempt, "qa-g3-independent-source", tick, phase, pause, 220, 0, 0, 0, 0, 0, 0, 0,
                orders ?? Array.Empty<OrderSnapshot>(), Array.Empty<ProductSnapshot>(), Array.Empty<ChefSnapshot>(),
                Array.Empty<TaskSnapshot>(), Array.Empty<StockBalance>(), Array.Empty<StationPlacement>(),
                events ?? Array.Empty<SimulationEvent>(), 6, closeTick: closeTick);

        private sealed class AudioSpy : IGameAudio
        {
            public readonly List<string> Cues = new List<string>();
            public GameAudioStage Stage;
            public bool Suspended;
            public int Stops;
            public int SuspendCalls;
            public bool IsReady => true;
            public float MusicLevel => 0;
            public float SfxLevel => 0;
            public Task PrepareAsync(CancellationToken cancellation, IProgress<float?> progress = null) => Task.CompletedTask;
            public int Orders; public float Closing;
            public void SetServiceMusic(int activeOrders, float closingProgress) { Orders = activeOrders; Closing = closingProgress; }
            public void SetStage(GameAudioStage stage) { Stage = stage; }
            public void Play(string cueId) { Cues.Add(cueId); }
            public void SetLevels(float music, float sfx) { }
            public void SetSuspended(bool suspended) { SuspendCalls++; Suspended = suspended; }
            public void StopShiftEffects() { Stops++; }
            public void Dispose() { }
        }
    }
}
