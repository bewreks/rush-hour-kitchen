using System;
using RHK.Core;
using RHK.Application.Contracts;

namespace RHK.Application
{
    /// <summary>G1 diagnostic application. It is not the G2 cooking simulation.</summary>
    public sealed class HarnessSession : IHarnessSession
    {
        private readonly SimulationClock clock = new SimulationClock();
        private readonly IAudioCueSink audio;
        private int interactionCount;
        public int Generation { get; }
        public bool IsDisposed { get; private set; }
        public HarnessSnapshot Snapshot => new HarnessSnapshot(Generation, clock.Ticks, clock.PauseReasons, interactionCount);
        public event Action<HarnessSnapshot> Changed;

        public HarnessSession(int generation, IAudioCueSink audio)
        {
            if (generation < 1) throw new ArgumentOutOfRangeException(nameof(generation));
            this.audio = audio ?? throw new ArgumentNullException(nameof(audio));
            Generation = generation;
        }

        public void Execute(HarnessCommand command)
        {
            ThrowIfDisposed();
            switch (command)
            {
                case HarnessCommand.Interact: checked { interactionCount++; } break;
                case HarnessCommand.ToggleManualPause:
                    clock.SetPause(PauseReason.Manual, (clock.PauseReasons & PauseReason.Manual) == 0); break;
                case HarnessCommand.OpenSettings: clock.SetPause(PauseReason.Settings, true); break;
                case HarnessCommand.CloseSettings: clock.SetPause(PauseReason.Settings, false); break;
                case HarnessCommand.LoseFocus: clock.SetPause(PauseReason.Focus, true); break;
                case HarnessCommand.Resume: clock.ResumeUserPauses(); break;
                default: throw new ArgumentOutOfRangeException(nameof(command));
            }
            Changed?.Invoke(Snapshot);
            if (command == HarnessCommand.Interact) audio.Play(AudioCue.UiConfirm);
        }

        public void AdvanceTick()
        {
            ThrowIfDisposed();
            if (clock.Step()) Changed?.Invoke(Snapshot);
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;
            Changed = null;
        }

        private void ThrowIfDisposed()
        {
            if (IsDisposed) throw new ObjectDisposedException(nameof(HarnessSession));
        }
    }
}
