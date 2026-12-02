using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Core;

namespace RHK.Staff
{
    public sealed class RouteMotion
    {
        private readonly Cell[] path;
        private readonly int stepUnits;
        public int ProgressUnits { get; private set; }
        public int TraversedCells => Math.Min(path.Length - 1, ProgressUnits / 100);
        public Cell Position => path[TraversedCells];
        public bool Arrived => ProgressUnits >= (path.Length - 1) * 100;
        public RouteMotion(IReadOnlyList<Cell> path, bool trained = false)
        {
            if (path == null || path.Count == 0) throw new ArgumentException("Nonempty route required.");
            this.path = path.ToArray(); stepUnits = trained ? 23 : 20;
            for (int i = 1; i < path.Count; i++) if (path[i - 1].Manhattan(path[i]) != 1) throw new ArgumentException("Cardinal adjacent route required.");
        }
        public bool Step() { if (!Arrived) ProgressUnits = Math.Min(checked(ProgressUnits + stepUnits), (path.Length - 1) * 100); return Arrived; }
    }
    public static class OperationTiming
    {
        public static int WorkTicks(int baseTicks, bool universal, bool upgraded)
        {
            if (baseTicks <= 0) throw new ArgumentOutOfRangeException(nameof(baseTicks));
            long numerator = checked((long)baseTicks * (universal ? 6 : 1) * (upgraded ? 4 : 1));
            int denominator = (universal ? 5 : 1) * (upgraded ? 5 : 1);
            return checked((int)((numerator + denominator - 1) / denominator));
        }
    }
}
