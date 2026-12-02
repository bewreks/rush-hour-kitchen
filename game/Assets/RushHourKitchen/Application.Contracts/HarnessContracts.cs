using System;
using RHK.Core;

namespace RHK.Application.Contracts
{
    public enum HarnessCommand { Interact, ToggleManualPause, OpenSettings, CloseSettings, LoseFocus, Resume }
    public enum AudioCue { UiConfirm }

    public readonly struct HarnessSnapshot
    {
        public int Generation { get; }
        public long Ticks { get; }
        public PauseReason PauseReasons { get; }
        public int InteractionCount { get; }
        public bool IsPaused => PauseReasons != PauseReason.None;

        public HarnessSnapshot(int generation, long ticks, PauseReason pauseReasons, int interactionCount)
        {
            Generation = generation;
            Ticks = ticks;
            PauseReasons = pauseReasons;
            InteractionCount = interactionCount;
        }
    }

    public interface IHarnessSession : IDisposable
    {
        int Generation { get; }
        bool IsDisposed { get; }
        HarnessSnapshot Snapshot { get; }
        event Action<HarnessSnapshot> Changed;
        void Execute(HarnessCommand command);
        void AdvanceTick();
    }

    public interface IAudioCueSink { void Play(AudioCue cue); }

    public readonly struct AudioPreferences
    {
        public int MusicPercent { get; }
        public int EffectsPercent { get; }
        public AudioPreferences(int musicPercent, int effectsPercent)
        {
            if (musicPercent < 0 || musicPercent > 100) throw new ArgumentOutOfRangeException(nameof(musicPercent));
            if (effectsPercent < 0 || effectsPercent > 100) throw new ArgumentOutOfRangeException(nameof(effectsPercent));
            MusicPercent = musicPercent;
            EffectsPercent = effectsPercent;
        }
    }

    public interface ISettingsRepository
    {
        AudioPreferences Load();
        void Save(AudioPreferences preferences);
    }

    public interface IInputGate
    {
        bool IsModalOpen { get; }
        bool IsStationDragging { get; }
        bool IsKeyboardCaptured { get; }
        bool IsPointerOverUI(float screenX, float screenY);
    }

    public interface ICameraNavigation { void Navigate(float panX, float panY, float zoom); }
}
