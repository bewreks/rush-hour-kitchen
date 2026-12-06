using System;
using System.Threading;
using System.Threading.Tasks;

namespace RHK.Application.Contracts
{
    public enum GameAudioStage { Preparation, Service, Results }
    public interface IGameAudio : IDisposable
    {
        bool IsReady { get; }
        float MusicLevel { get; }
        float SfxLevel { get; }
        Task PrepareAsync(CancellationToken cancellation, IProgress<float?> progress = null);
        void SetStage(GameAudioStage stage);
        /// <summary>Read-only service facts; closingProgress is 0..1 over the final part of the shift.</summary>
        void SetServiceMusic(int activeOrders, float closingProgress);
        void Play(string cueId);
        void SetLevels(float music, float sfx);
        void SetSuspended(bool suspended);
        void StopShiftEffects();
    }
}
