using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Audio;
using RHK.Content.Contracts;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.TestTools;

namespace RHK.Tests.G3
{
    public sealed class GameAudioPlayerTests
    {
        private AudioClip clip;
        private GameAudioPlayer player;
        private ControlledAudioProvider provider;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Assert.That(Resources.Load<AudioMixer>("GameAudioMixer"), Is.Not.Null, "Run the G3 audio setup before PlayMode.");
            clip = AudioClip.Create("QA synthetic audio fixture", 480000, 1, 48000, false);
            provider = new ControlledAudioProvider(clip);
            var slots = GameAudioCatalog.Ids.ToDictionary(id => "audio." + id, id => id);
            player = new GameAudioPlayer(provider, new EventContentCatalog("default",
                new Dictionary<string, IDictionary<string, string>> { ["default"] = slots }));
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            player?.Dispose();
            if (clip != null) UnityEngine.Object.Destroy(clip);
            yield return null;
        }

        [UnityTest]
        public IEnumerator G3_AUDIO_PLAYER_001_PreparationOwnsOneLeasePerClipAndIndependentZeroLevelsMuteTheirGroups()
        {
            var prepare = player.PrepareAsync(CancellationToken.None);
            yield return WaitFor(prepare);
            prepare.GetAwaiter().GetResult();
            Assert.That(player.IsReady, Is.True);
            Assert.That(player.ActiveLeaseCount, Is.EqualTo(GameAudioCatalog.Ids.Count));
            player.PrepareAsync(CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(provider.Requests, Is.EqualTo(GameAudioCatalog.Ids.Count));
            player.SetStage(GameAudioStage.Service);
            player.Play("stove-sizzle-loop");
            player.Play("ui-click");
            player.SetLevels(0, .7f);
            yield return null;
            Assert.That(player.Diagnostics.MusicDb, Is.LessThanOrEqualTo(-79));
            Assert.That(player.Diagnostics.SfxDb, Is.GreaterThan(-79));
            player.SetLevels(.6f, 0);
            player.SetStage(GameAudioStage.Service); // Must not restart an ambient loop while muted.
            player.Play("stove-sizzle-loop");
            player.Play("order-served");
            yield return null;
            Assert.That(player.Diagnostics.MusicDb, Is.GreaterThan(-79));
            Assert.That(player.Diagnostics.SfxDb, Is.LessThanOrEqualTo(-79));
            Assert.That(player.Diagnostics.ActiveVoices, Is.Zero);
            Assert.That(player.Diagnostics.RoomPlaying, Is.False);
            Assert.That(player.Diagnostics.StovePlaying, Is.False);
            player.Dispose(); player.Dispose();
            Assert.That(player.Diagnostics.Disposed, Is.True);
            Assert.That(player.Diagnostics.ActiveLeases, Is.Zero);
            foreach (var lease in provider.Leases) Assert.That(lease.Disposals, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator G3_AUDIO_PLAYER_002_FailedBatchReleasesItsCandidatesAndARetryCanPrepareFresh()
        {
            provider.FailRequest = 4;
            var failed = player.PrepareAsync(CancellationToken.None);
            yield return WaitFor(failed);
            Assert.That(failed.IsFaulted, Is.True);
            Assert.That(failed.Exception.GetBaseException().Message, Does.Contain("Independent fake provider failure"));
            Assert.That(player.IsReady, Is.False);
            Assert.That(player.ActiveLeaseCount, Is.Zero);
            foreach (var lease in provider.Leases) Assert.That(lease.Disposals, Is.EqualTo(1));
            provider.FailRequest = -1;
            var retry = player.PrepareAsync(CancellationToken.None);
            yield return WaitFor(retry);
            retry.GetAwaiter().GetResult();
            Assert.That(player.IsReady, Is.True);
            Assert.That(provider.Leases.Count(lease => lease.Disposals == 0), Is.EqualTo(GameAudioCatalog.Ids.Count));
        }

        [UnityTest]
        public IEnumerator G3_AUDIO_PLAYER_003_DisposeCancelsPendingPreparationAndLateLeaseCannotReviveAudioOrLeak()
        {
            provider.BlockRequest = 4;
            var pending = player.PrepareAsync(CancellationToken.None);
            Assert.That(pending.IsCompleted, Is.False);
            Assert.Throws<InvalidOperationException>(() => player.PrepareAsync(CancellationToken.None));
            player.Dispose();
            Assert.That(provider.PendingToken.IsCancellationRequested, Is.True);
            provider.FinishBlocked(); // Provider deliberately ignores cancellation until completion.
            yield return WaitFor(pending);
            Assert.That(pending.IsCanceled, Is.True);
            Assert.That(player.IsReady, Is.False);
            Assert.That(player.Diagnostics.Disposed, Is.True);
            Assert.That(player.Diagnostics.ActiveLeases, Is.Zero);
            Assert.That(player.Diagnostics.ActiveVoices, Is.Zero);
            Assert.That(player.Diagnostics.RoomPlaying || player.Diagnostics.StovePlaying, Is.False);
            foreach (var lease in provider.Leases) Assert.That(lease.Disposals, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator G3_AUDIO_PLAYER_004_SuppressedAndUnallocatedRequestsCannotAdvanceTheAudibleVariantSequence()
        {
            var prepared = player.PrepareAsync(CancellationToken.None);
            yield return WaitFor(prepared); prepared.GetAwaiter().GetResult();
            player.Play("order-new");
            Assert.That(player.LastPlayedCue, Is.EqualTo("order-new-1"));
            long first = player.AcceptedCueCount;
            player.Play("order-new-2");
            Assert.That(player.AcceptedCueCount, Is.EqualTo(first), "Explicit variant IDs must share the family cooldown.");
            Assert.That(player.LastPlayedCue, Is.EqualTo("order-new-1"));
            foreach (string family in new[] { "ui-click", "ui-confirm", "ui-back", "ui-denied", "station-pick", "station-rotate", "plate-set" })
                player.Play(family);
            Assert.That(player.Diagnostics.ActiveVoices, Is.EqualTo(8), "Long synthetic clips make this a genuine full-pool refusal.");
            yield return new WaitForSecondsRealtime(.8f);
            long full = player.AcceptedCueCount;
            string previousCue = player.LastPlayedCue;
            player.Play("order-new");
            Assert.That(player.AcceptedCueCount, Is.EqualTo(full));
            Assert.That(player.LastPlayedCue, Is.EqualTo(previousCue));
            player.SetLevels(.6f, 0); player.SetLevels(.6f, .7f);
            player.Play("order-new");
            Assert.That(player.LastPlayedCue, Is.EqualTo("order-new-2"), "Only an accepted audible request advances to the next variation.");
            Assert.That(player.AcceptedCueCount, Is.EqualTo(full + 1));
            player.Play("order-new-1");
            Assert.That(player.AcceptedCueCount, Is.EqualTo(full + 1));
        }

        private static IEnumerator WaitFor(Task operation)
        {
            float deadline = Time.realtimeSinceStartup + 10;
            while (!operation.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(operation.IsCompleted, Is.True, "Audio task did not complete within the test deadline.");
        }
        [UnityTest]
        public IEnumerator AdaptiveMusicKeepsAllLayersInPhaseThroughContextMutePauseAndRepaints()
        {
            player.SetLevels(0, 0); // No audible playback is needed for transport assertions.
            var prepared = player.PrepareAsync(CancellationToken.None);
            yield return WaitFor(prepared); prepared.GetAwaiter().GetResult();
            player.SetServiceMusic(4, 1);
            player.SetStage(GameAudioStage.Service);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(player.ServiceMusicPosition, Is.GreaterThan(.1f));
            for (int i = 0; i < 4; i++)
            {
                Assert.That(player.AdaptiveLayerPosition(i), Is.EqualTo(player.ServiceMusicPosition).Within(.025f));
                Assert.That(player.AdaptiveLayerGain(i), Is.Zero);
            }
            float before = player.ServiceMusicPosition;
            for (int i = 0; i < 10; i++) { player.SetStage(GameAudioStage.Service); player.SetServiceMusic(i, .5f); }
            player.SetSuspended(true);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(player.ServiceMusicPosition, Is.GreaterThan(before));
            player.SetSuspended(false); player.SetLevels(.6f, 0);
            Assert.That(player.ServiceMusicStarts, Is.EqualTo(1), "Mix changes, mute and pause must not restart any layer.");
            for (int i = 0; i < 4; i++)
                Assert.That(player.AdaptiveLayerPosition(i), Is.EqualTo(player.ServiceMusicPosition).Within(.025f));
            player.Dispose();
            Assert.That(player.Diagnostics.ActiveLeases, Is.Zero);
        }
        [UnityTest]
        public IEnumerator MisalignedMusicFailsAtomicallyAndCanRetryWithoutLeakingClips()
        {
            var wrong = AudioClip.Create("wrong length", 24000, 1, 48000, false);
            try
            {
                provider.Resolve = address => address == "music-rush-drive" ? wrong : clip;
                var failed = player.PrepareAsync(CancellationToken.None);
                yield return WaitFor(failed);
                Assert.That(failed.IsFaulted, Is.True);
                Assert.That(failed.Exception.GetBaseException().Message, Does.Contain("alignment mismatch"));
                Assert.That(player.ActiveLeaseCount, Is.Zero);
                foreach (var lease in provider.Leases) Assert.That(lease.Disposals, Is.EqualTo(1));
                provider.Resolve = null;
                var retry = player.PrepareAsync(CancellationToken.None);
                yield return WaitFor(retry); retry.GetAwaiter().GetResult();
                Assert.That(player.IsReady, Is.True);
            }
            finally { UnityEngine.Object.Destroy(wrong); }
        }

        [UnityTest]
        public IEnumerator ResultsFadeStopsLayersAndAnotherServiceStartsFresh()
        {
            var prep = AudioClip.Create("prep", 480000, 1, 48000, false);
            var results = AudioClip.Create("results", 480000, 1, 48000, false);
            try
            {
                player.SetLevels(0, 0);
                provider.Resolve = address => address == "01-warm-preparation" ? prep : address == "03-after-hours" ? results : clip;
                var prepared = player.PrepareAsync(CancellationToken.None);
                yield return WaitFor(prepared); prepared.GetAwaiter().GetResult();
                player.SetStage(GameAudioStage.Service);
                yield return new WaitForSecondsRealtime(.3f);
                player.SetStage(GameAudioStage.Results);
                yield return new WaitForSecondsRealtime(3.2f);
                Assert.That(player.ServiceMusicPlaying, Is.False);
                player.SetStage(GameAudioStage.Service);
                yield return new WaitForSecondsRealtime(.3f);
                Assert.That(player.ServiceMusicPlaying, Is.True);
                Assert.That(player.ServiceMusicStarts, Is.EqualTo(2));
                Assert.That(player.ServiceMusicPosition, Is.LessThan(1));
                // Rapid navigation must not leave the service layers under a reused stage source.
                player.SetStage(GameAudioStage.Results); player.SetStage(GameAudioStage.Preparation);
                yield return new WaitForSecondsRealtime(3.2f);
                Assert.That(player.ServiceMusicPlaying, Is.False);
            }
            finally { UnityEngine.Object.Destroy(prep); UnityEngine.Object.Destroy(results); }
        }

        private sealed class ControlledAudioProvider : IContentProvider
        {
            private readonly AudioClip clip;
            private TaskCompletionSource<object> blocked;
            public readonly List<ClipLease> Leases = new List<ClipLease>();
            public int Requests, FailRequest = -1, BlockRequest = -1;
            public Func<string, AudioClip> Resolve;
            public CancellationToken PendingToken;
            public ControlledAudioProvider(AudioClip clip) { this.clip = clip; }
            public async Task<IContentLease<T>> LoadAsync<T>(string address, CancellationToken token, IProgress<float?> progress = null) where T : class
            {
                Requests++;
                if (Requests == FailRequest) throw new InvalidOperationException("Independent fake provider failure");
                if (Requests == BlockRequest)
                {
                    PendingToken = token; blocked = new TaskCompletionSource<object>();
                    return (IContentLease<T>)await blocked.Task;
                }
                return (IContentLease<T>)(object)NewLease(Resolve?.Invoke(address));
            }
            public void FinishBlocked() { blocked.SetResult(NewLease()); }
            private ClipLease NewLease(AudioClip resolved = null) { var lease = new ClipLease(resolved ?? clip); Leases.Add(lease); return lease; }
        }
        private sealed class ClipLease : IContentLease<AudioClip>
        {
            private readonly AudioClip clip;
            public int Disposals;
            public ClipLease(AudioClip clip) { this.clip = clip; }
            public AudioClip Value => Disposals == 0 ? clip : throw new ObjectDisposedException(nameof(ClipLease));
            public void Dispose() { Disposals++; }
        }
    }
}
