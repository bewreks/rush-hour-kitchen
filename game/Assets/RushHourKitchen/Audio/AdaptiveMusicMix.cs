using System;

namespace RHK.Audio
{
    /// <summary>Presentation-only arrangement. One running timeline, additive gains, no simulation writes.</summary>
    public sealed class AdaptiveMusicMix
    {
        public const int LayerCount = 4;
        // Two measured bars of the existing recording. Targets are sampled once per phrase.
        public const double PhraseSeconds = 5.76;
        public const double LoopSeconds = 4495610d / 48000;
        // Analysis markers from the source recording, repeated with its exact loop length.
        private static readonly double[] Phrases = { 0, 6.013968254, 11.877006803, 17.728435374,
            23.556643991, 29.396462585, 35.259501134, 41.192199546, 47.148117914,
            52.825396825, 58.247256236, 64.029024943, 69.717913832, 75.569342404,
            81.397551020, 87.225759637 };
        private readonly float[] gains = new float[LayerCount], from = new float[LayerCount], target = new float[LayerCount];
        private int activeOrders;
        private float closing;
        private long phrase = -1;
        private double start;
        public float Gain(int layer) => gains[layer];
        public int ActiveOrders => activeOrders;
        public float ClosingProgress => closing;

        public void SetContext(int orders, float closingProgress)
        {
            if (orders < 0 || float.IsNaN(closingProgress) || float.IsInfinity(closingProgress))
                throw new ArgumentOutOfRangeException();
            activeOrders = orders; closing = Clamp(closingProgress);
        }
        public void Reset()
        {
            Array.Clear(gains, 0, gains.Length); Array.Clear(from, 0, from.Length); Array.Clear(target, 0, target.Length);
            phrase = -1; start = 0;
        }
        public void Advance(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            long loop = (long)(seconds / LoopSeconds);
            double position = seconds - loop * LoopSeconds;
            int marker = 0;
            while (marker + 1 < Phrases.Length && position >= Phrases[marker + 1]) marker++;
            long nextPhrase = loop * Phrases.Length + marker;
            if (nextPhrase != phrase)
            {
                // Finish the old interpolation before capturing its value (also for a long background frame).
                Interpolate(seconds);
                Array.Copy(gains, from, gains.Length);
                float pressure = Clamp((activeOrders - 1) / 2f);
                float busy = Clamp(activeOrders / 2f);
                target[0] = pressure + (Math.Max(.35f, pressure) - pressure) * closing;
                target[1] = Clamp((activeOrders - 2) / 2f) * (1 - .25f * closing);
                target[2] = closing * busy;
                target[3] = closing * (1 - busy);
                phrase = nextPhrase; start = seconds;
            }
            Interpolate(seconds);
        }
        private void Interpolate(double seconds)
        {
            float t = Clamp((float)((seconds - start) / PhraseSeconds));
            float smooth = .5f - .5f * (float)Math.Cos(Math.PI * t);
            for (int i = 0; i < gains.Length; i++) gains[i] = from[i] + (target[i] - from[i]) * smooth;
        }
        private static float Clamp(float x) => Math.Max(0, Math.Min(1, x));
    }
}
