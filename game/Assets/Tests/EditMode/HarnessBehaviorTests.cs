using System;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Core;

namespace RHK.Tests.EditMode
{
    /// <summary>Exercises G1 application boundaries without a scene, renderer, or DI container.</summary>
    public sealed class HarnessBehaviorTests
    {
        [Test]
        public void UT_CLOCK_001_ClockAdvancesInApprovedDiscreteTicks()
        {
            var clock = new SimulationClock();
            Assert.That(SimulationClock.TickMilliseconds, Is.EqualTo(100));
            for (int tick = 0; tick < 100; tick++) Assert.That(clock.Step(), Is.True);
            Assert.That(clock.Ticks, Is.EqualTo(100));
        }

        [Test]
        public void IT_PAUSE_001_ClosingSettingsDoesNotClearManualOrFocusPause()
        {
            using (var session = new HarnessSession(1, new CountingAudio()))
            {
                session.Execute(HarnessCommand.ToggleManualPause);
                session.Execute(HarnessCommand.OpenSettings);
                session.Execute(HarnessCommand.LoseFocus);
                session.Execute(HarnessCommand.CloseSettings);
                session.AdvanceTick();
                Assert.That(session.Snapshot.PauseReasons, Is.EqualTo(PauseReason.Manual | PauseReason.Focus));
                Assert.That(session.Snapshot.Ticks, Is.Zero);
                session.Execute(HarnessCommand.Resume);
                session.AdvanceTick();
                Assert.That(session.Snapshot.PauseReasons, Is.EqualTo(PauseReason.None));
                Assert.That(session.Snapshot.Ticks, Is.EqualTo(1));
            }
        }

        [Test]
        public void IT_PAUSE_002_ResumeCannotBypassAnOpenSettingsWindow()
        {
            using (var session = new HarnessSession(1, new CountingAudio()))
            {
                session.Execute(HarnessCommand.OpenSettings);
                session.Execute(HarnessCommand.LoseFocus);
                session.Execute(HarnessCommand.Resume);
                session.AdvanceTick();
                Assert.That(session.Snapshot.PauseReasons, Is.EqualTo(PauseReason.Settings));
                Assert.That(session.Snapshot.Ticks, Is.Zero);
                session.Execute(HarnessCommand.CloseSettings);
                session.AdvanceTick();
                Assert.That(session.Snapshot.Ticks, Is.EqualTo(1));
            }
        }

        [Test]
        public void IT_PAUSE_003_ActivePauseStillAcceptsApplicationCommands()
        {
            using (var session = new HarnessSession(1, new CountingAudio()))
            {
                session.Execute(HarnessCommand.ToggleManualPause);
                session.Execute(HarnessCommand.Interact);
                session.AdvanceTick();
                Assert.That(session.Snapshot.InteractionCount, Is.EqualTo(1));
                Assert.That(session.Snapshot.Ticks, Is.Zero);
            }
        }

        [Test]
        public void IT_AUDIO_001_ReplacingAudioWithASilentAdapterDoesNotChangeApplicationState()
        {
            var countingAudio = new CountingAudio();
            using (var sounding = new HarnessSession(3, countingAudio))
            using (var silent = new HarnessSession(3, new SilentAudio()))
            {
                foreach (HarnessCommand command in new[] { HarnessCommand.Interact, HarnessCommand.OpenSettings,
                    HarnessCommand.LoseFocus, HarnessCommand.CloseSettings, HarnessCommand.Resume, HarnessCommand.Interact })
                {
                    sounding.Execute(command);
                    silent.Execute(command);
                    sounding.AdvanceTick();
                    silent.AdvanceTick();
                }
                Assert.That(sounding.Snapshot, Is.EqualTo(silent.Snapshot));
                Assert.That(countingAudio.Count, Is.EqualTo(2));
            }
        }

        [Test]
        public void IT_SCOPE_001_DisposedSessionCannotPublishOrMutateANewAttempt()
        {
            var oldSession = new HarnessSession(1, new CountingAudio());
            int calls = 0;
            oldSession.Changed += _ => calls++;
            oldSession.Execute(HarnessCommand.Interact);
            oldSession.Dispose();
            oldSession.Dispose();
            using (var newSession = new HarnessSession(2, new CountingAudio()))
            {
                Assert.Throws<ObjectDisposedException>(() => oldSession.Execute(HarnessCommand.Interact));
                Assert.Throws<ObjectDisposedException>(() => oldSession.AdvanceTick());
                Assert.That(calls, Is.EqualTo(1));
                Assert.That(newSession.Snapshot.Generation, Is.EqualTo(2));
                Assert.That(newSession.Snapshot.InteractionCount, Is.Zero);
                Assert.That(newSession.Snapshot.Ticks, Is.Zero);
            }
        }

        [Test]
        public void UT_READMODEL_001_AnEarlierSnapshotDoesNotChangeWithLaterCommands()
        {
            using (var session = new HarnessSession(1, new CountingAudio()))
            {
                HarnessSnapshot before = session.Snapshot;
                session.Execute(HarnessCommand.Interact);
                session.AdvanceTick();
                Assert.That(before.InteractionCount, Is.Zero);
                Assert.That(before.Ticks, Is.Zero);
                Assert.That(session.Snapshot.InteractionCount, Is.EqualTo(1));
                Assert.That(session.Snapshot.Ticks, Is.EqualTo(1));
            }
        }

        private sealed class CountingAudio : IAudioCueSink
        {
            public int Count { get; private set; }
            public void Play(AudioCue cue) { Count++; }
        }

        private sealed class SilentAudio : IAudioCueSink
        {
            public void Play(AudioCue cue) { }
        }
    }
}
