using System;

namespace RHK.Core
{
    [Flags]
    public enum PauseReason { None = 0, Manual = 1, Settings = 2, Focus = 4, Tutorial = 8 }

    /// <summary>A tick source owned by the application, independent of engine and frame rate.</summary>
    public sealed class SimulationClock
    {
        public const int TickMilliseconds = 100;
        public long Ticks { get; private set; }
        public PauseReason PauseReasons { get; private set; }
        public bool IsPaused => PauseReasons != PauseReason.None;

        public bool Step()
        {
            if (IsPaused) return false;
            checked { Ticks++; }
            return true;
        }

        public void SetPause(PauseReason reason, bool active)
        {
            const PauseReason known = PauseReason.Manual | PauseReason.Settings | PauseReason.Focus | PauseReason.Tutorial;
            if ((reason & ~known) != 0) throw new ArgumentOutOfRangeException(nameof(reason));
            PauseReasons = active ? PauseReasons | reason : PauseReasons & ~reason;
        }

        public void ResumeUserPauses() => SetPause(PauseReason.Manual | PauseReason.Focus, false);
    }
}
