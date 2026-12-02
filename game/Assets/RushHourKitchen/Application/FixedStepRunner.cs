using System;

namespace RHK.Application
{
    /// <summary>Borrowed simulation; this runner owns only its integer elapsed accumulator.</summary>
    public sealed class FixedStepRunner : IDisposable
    {
        private readonly ShiftSimulation simulation;
        private long revision;
        private bool disposed;
        public long RemainderMilliseconds { get; private set; }
        public FixedStepRunner(ShiftSimulation simulation)
        { this.simulation=simulation??throw new ArgumentNullException(nameof(simulation));revision=simulation.TimingRevision; }
        public int AdvanceElapsedMilliseconds(long elapsedMilliseconds)
        {
            if(elapsedMilliseconds<0)throw new ArgumentOutOfRangeException(nameof(elapsedMilliseconds));
            if(disposed)return 0;
            // An interval that straddles a pause/resume is not attributable to active
            // simulation time. Discard it as well as an older partial tick.
            if(revision!=simulation.TimingRevision||!simulation.CanAdvance)
            {revision=simulation.TimingRevision;RemainderMilliseconds=0;return 0;}
            long total=checked(RemainderMilliseconds+elapsedMilliseconds);int advanced=0;
            while(total>=100)
            {
                if(!simulation.Step()){total=0;break;}
                advanced=checked(advanced+1);total-=100;
                if(!simulation.CanAdvance){total=0;break;}
            }
            revision=simulation.TimingRevision;RemainderMilliseconds=total;return advanced;
        }
        public void Dispose() {disposed=true;RemainderMilliseconds=0;}
    }
}
