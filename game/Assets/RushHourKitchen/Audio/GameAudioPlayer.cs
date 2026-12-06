using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RHK.Application.Contracts;
using RHK.Content.Contracts;
using UnityEngine;
using UnityEngine.Audio;

namespace RHK.Audio
{
    /// <summary>App-owned presentation adapter. Atomic Addressable leases; no simulation RNG or clock.</summary>
    public sealed class GameAudioPlayer : IGameAudio
    {
        private readonly IContentProvider provider;
        private readonly EventContentCatalog catalog;
        private readonly AudioMixer mixer;
        private readonly AudioMixerGroup uiGroup, notificationGroup, kitchenGroup;
        private readonly GameObject root;
        private readonly AudioSource[] music = new AudioSource[2], voices = new AudioSource[8];
        private readonly AudioSource[] layers = new AudioSource[AdaptiveMusicMix.LayerCount];
        private readonly AdaptiveMusicMix arrangement = new AdaptiveMusicMix();
        private bool servicePlaying;
        private int serviceSource;
        private double serviceStarted;
        public int ServiceMusicStarts { get; private set; }
        public bool ServiceMusicPlaying => servicePlaying;
        public float AdaptiveLayerGain(int layer) => layers[layer].volume;
        public float AdaptiveLayerPosition(int layer) => layers[layer].time;
        public float ServiceMusicPosition => music[serviceSource].time;
        private readonly AudioSource room, stove;
        private readonly Dictionary<string, IContentLease<AudioClip>> clips = new Dictionary<string, IContentLease<AudioClip>>(StringComparer.Ordinal);
        private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> variants = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private Task pending;
        private bool disposed, suspended;
        private int currentMusic;
        private float fade;
        private readonly float[] musicGain = new float[2], fadeFrom = new float[2];
        private float duck = 1, roomGain, stoveGain;
        private bool stoveRequested;
        public string LastPlayedCue { get; private set; }
        public long AcceptedCueCount { get; private set; }
        private GameAudioStage stage;
        public bool IsReady => !disposed && clips.Count == GameAudioCatalog.Ids.Count;
        public float MusicLevel { get; private set; } = 0.65f;
        public float SfxLevel { get; private set; } = 0.7f;
        public int ActiveLeaseCount => clips.Count;
        public GameAudioDiagnostics Diagnostics
        {
            get
            {
                if (disposed) return new GameAudioDiagnostics(0, 0, false, false, -80, -80, true);
                mixer.GetFloat("MusicVolume", out float musicDb); mixer.GetFloat("SFXVolume", out float sfxDb);
                int active = 0; foreach (var voice in voices) if (voice.isPlaying) active++;
                return new GameAudioDiagnostics(clips.Count, active, room.isPlaying, stove.isPlaying, musicDb, sfxDb, disposed);
            }
        }
        public GameAudioPlayer(IContentProvider provider, EventContentCatalog catalog)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            mixer = Resources.Load<AudioMixer>("GameAudioMixer");
            if (mixer == null) throw new InvalidOperationException("GameAudioMixer is not configured.");
            var musicGroup = mixer.FindMatchingGroups("Music");
            uiGroup = mixer.FindMatchingGroups("UI").SingleGroup();
            notificationGroup = mixer.FindMatchingGroups("Notifications").SingleGroup();
            kitchenGroup = mixer.FindMatchingGroups("Kitchen-Ambience").SingleGroup();
            if (musicGroup.Length != 1) throw new InvalidOperationException("Music mixer group required.");
            root = new GameObject("RHK Audio");
            for (int i = 0; i < music.Length; i++) music[i] = AddSource(true);
            for (int i = 0; i < voices.Length; i++) voices[i] = AddSource(false);
            room = AddSource(true); stove = AddSource(true);
            foreach (var source in music) source.outputAudioMixerGroup = musicGroup[0];
            for (int i = 0; i < layers.Length; i++)
            { layers[i] = AddSource(true); layers[i].outputAudioMixerGroup = musicGroup[0]; }
            foreach (var source in voices) source.outputAudioMixerGroup = kitchenGroup;
            room.outputAudioMixerGroup = stove.outputAudioMixerGroup = kitchenGroup;
            root.AddComponent<GameAudioDriver>().Owner = this;
        }
        private AudioSource AddSource(bool loop)
        {
            var source = root.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = loop; source.spatialBlend = 0;
            source.volume = 0; return source;
        }
        public Task PrepareAsync(CancellationToken cancellation, IProgress<float?> progress = null)
        {
            if (disposed) throw new ObjectDisposedException(nameof(GameAudioPlayer));
            cancellation.ThrowIfCancellationRequested();
            if (IsReady) return Task.CompletedTask;
            if (pending != null && !pending.IsCompleted) throw new InvalidOperationException("Audio preparation is already running.");
            return pending = LoadAsync(cancellation, progress);
        }
        private async Task LoadAsync(CancellationToken cancellation, IProgress<float?> progress)
        {
            var candidate = new Dictionary<string, IContentLease<AudioClip>>(StringComparer.Ordinal);
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, lifetime.Token))
            {
                try
                {
                    foreach (string id in GameAudioCatalog.Ids)
                    {
                        linked.Token.ThrowIfCancellationRequested();
                        var lease = await provider.LoadAsync<AudioClip>(catalog.Resolve("default", "audio." + id), linked.Token);
                        candidate.Add(id, lease);
                        if (lease.Value == null) throw new InvalidOperationException("Missing audio clip: " + id);
                        progress?.Report((float)candidate.Count / GameAudioCatalog.Ids.Count);
                    }
                    linked.Token.ThrowIfCancellationRequested();
                    // Fail atomically rather than allow independently looping layers to drift.
                    var service = candidate["02-easy-evening"].Value;
                    foreach (string id in GameAudioCatalog.AdaptiveLayers)
                    {
                        var layer = candidate[id].Value;
                        if (layer.samples != service.samples || layer.frequency != service.frequency || layer.channels != service.channels)
                            throw new InvalidOperationException("Adaptive music alignment mismatch: " + id);
                    }
                    foreach (var pair in candidate) clips.Add(pair.Key, pair.Value);
                    candidate.Clear(); SetStage(stage);
                }
                finally { foreach (var lease in candidate.Values) lease.Dispose(); }
            }
        }
        public void SetStage(GameAudioStage value)
        {
            if (disposed) return;
            if (!Enum.IsDefined(typeof(GameAudioStage), value)) throw new ArgumentOutOfRangeException(nameof(value));
            bool stageChanged = stage != value;
            stage = value;
            if (stageChanged && stage != GameAudioStage.Service) foreach (var voice in voices) voice.Stop();
            if (!IsReady) return;
            string id = stage == GameAudioStage.Service ? "02-easy-evening" : stage == GameAudioStage.Results ? "03-after-hours" : "01-warm-preparation";
            var clip = clips[id].Value;
            if (music[currentMusic].clip != clip)
            {
                int target = music[1 - currentMusic].clip == clip ? 1 - currentMusic : musicGain[0] <= musicGain[1] ? 0 : 1;
                if (music[target].clip != clip)
                {
                    if (servicePlaying && target == serviceSource) StopServiceMusic();
                    music[target].Stop(); music[target].clip = clip; musicGain[target] = 0;
                }
                currentMusic = target;
                for (int i = 0; i < music.Length; i++) fadeFrom[i] = musicGain[i];
                if (stage == GameAudioStage.Service) StartServiceMusic();
                else if (!music[currentMusic].isPlaying) music[currentMusic].Play();
                fade = 0;
            }
            else if (stage == GameAudioStage.Service && !servicePlaying) StartServiceMusic();
            if (room.clip != clips["kitchen-room-loop"].Value) room.clip = clips["kitchen-room-loop"].Value;
            if (stove.clip != clips["stove-sizzle-loop"].Value) stove.clip = clips["stove-sizzle-loop"].Value;
            if (stage == GameAudioStage.Service && !suspended && SfxLevel > 0)
            { if (!room.isPlaying) room.Play(); }
            else stoveRequested = false;
            ApplyLevels();
        }
        private void StartServiceMusic()
        {
            if (servicePlaying) return;
            serviceSource = currentMusic;
            arrangement.Reset();
            serviceStarted = AudioSettings.dspTime + .12;
            // Schedule all five sources on the same DSP boundary, including silent layers.
            music[serviceSource].Stop(); music[serviceSource].time = 0;
            music[serviceSource].PlayScheduled(serviceStarted);
            for (int i = 0; i < layers.Length; i++)
            {
                layers[i].Stop(); layers[i].clip = clips[GameAudioCatalog.AdaptiveLayers[i]].Value;
                layers[i].time = 0; layers[i].volume = 0; layers[i].PlayScheduled(serviceStarted);
            }
            servicePlaying = true; ServiceMusicStarts++;
        }
        private void StopServiceMusic()
        {
            foreach (var layer in layers) layer.Stop();
            servicePlaying = false; arrangement.Reset();
        }
        public void SetServiceMusic(int activeOrders, float closingProgress)
        {
            if (!disposed) arrangement.SetContext(activeOrders, closingProgress);
        }
        public void SetLevels(float musicLevel, float sfxLevel)
        {
            if (float.IsNaN(musicLevel) || float.IsInfinity(musicLevel) || float.IsNaN(sfxLevel) || float.IsInfinity(sfxLevel)) throw new ArgumentOutOfRangeException();
            if (disposed) return;
            MusicLevel = Mathf.Clamp01(musicLevel); SfxLevel = Mathf.Clamp01(sfxLevel);
            if (SfxLevel == 0) StopShiftEffects();
            else if (IsReady && stage == GameAudioStage.Service && !suspended && !room.isPlaying) room.Play();
            ApplyLevels();
        }
        public void SetSuspended(bool value)
        {
            if (disposed || suspended == value) return;
            suspended = value;
            if (value) { foreach (var voice in voices) voice.Stop(); }
            else if (IsReady && stage == GameAudioStage.Service && SfxLevel > 0) room.Play();
            ApplyLevels();
        }
        public void Play(string cueId)
        {
            if (!IsReady || SfxLevel == 0 || string.IsNullOrWhiteSpace(cueId)) return;
            if (cueId == "stove-sizzle-loop")
            { stoveRequested = !suspended && stage == GameAudioStage.Service; if (stoveRequested && !stove.isPlaying) stove.Play(); return; }
            if (cueId == "stove-stop") { stoveRequested = false; return; }
            if (suspended && !cueId.StartsWith("ui-", StringComparison.Ordinal)) return;
            string family = cueId;
            int suffix = cueId.LastIndexOf('-');
            int requested = -1;
            if (suffix > 0 && int.TryParse(cueId.Substring(suffix + 1), out int number) && clips.ContainsKey(cueId.Substring(0, suffix) + "-1"))
            { family = cueId.Substring(0, suffix); requested = number - 1; }
            int count = 0;
            while (clips.ContainsKey(family + "-" + (count + 1))) count++;
            int variant = -1;
            if (count > 0)
            {
                bool hasPrevious = variants.TryGetValue(family, out int previous);
                variant = requested >= 0 && requested < count ? requested : hasPrevious ? (previous + 1) % count : 0;
                if (hasPrevious && variant == previous && count > 1) variant = (variant + 1) % count;
                cueId = family + "-" + (variant + 1);
            }
            else if (!clips.ContainsKey(cueId)) return;
            if (cueId.EndsWith("loop", StringComparison.Ordinal) || cueId.StartsWith("0", StringComparison.Ordinal)) return;
            float now = Time.unscaledTime;
            float cooldown = family == "order-urgent" ? 4 : family.StartsWith("order-new", StringComparison.Ordinal) ? 0.7f : family.StartsWith("dish-ready", StringComparison.Ordinal) ? 0.5f : family.StartsWith("footstep", StringComparison.Ordinal) ? 0.18f : family.StartsWith("prep-", StringComparison.Ordinal) ? 0.35f : 0.1f;
            if (lastPlayed.TryGetValue(family, out float last) && now - last < cooldown) return;
            int priority = family == "order-urgent" || family == "order-lost" || family.StartsWith("shift-", StringComparison.Ordinal) ? 32 : 128;
            AudioSource chosen = null;
            foreach (var source in voices) if (!source.isPlaying) { chosen = source; break; }
            if (chosen == null) foreach (var source in voices) if (source.priority > priority) { chosen = source; break; }
            if (chosen == null) return;
            if (variant >= 0) variants[family] = variant;
            lastPlayed[family] = now; chosen.Stop(); chosen.priority = priority; chosen.clip = clips[cueId].Value;
            chosen.outputAudioMixerGroup = family.StartsWith("ui-", StringComparison.Ordinal) || family.StartsWith("station-", StringComparison.Ordinal) ? uiGroup
                : family.StartsWith("order-", StringComparison.Ordinal) || family.StartsWith("shift-", StringComparison.Ordinal) || family == "dish-ready" || family == "cash" ? notificationGroup : kitchenGroup;
            LastPlayedCue = cueId; AcceptedCueCount++;
            chosen.volume = 1; chosen.Play();
        }
        internal void Tick(float seconds)
        {
            if (disposed) return;
            fade = Mathf.MoveTowards(fade, 1, seconds / 3f);
            duck = Mathf.MoveTowards(duck, suspended ? 0.5f : 1, seconds);
            roomGain = Mathf.MoveTowards(roomGain, !suspended && stage == GameAudioStage.Service && SfxLevel > 0 ? 0.22f : 0, seconds * 0.55f);
            stoveGain = Mathf.MoveTowards(stoveGain, !suspended && stoveRequested && SfxLevel > 0 ? 0.2f : 0, seconds * 0.5f);
            for (int i = 0; i < music.Length; i++) musicGain[i] = Mathf.Lerp(fadeFrom[i], i == currentMusic ? 1 : 0, fade);
            // Business pause freezes simulation facts, while the musical timeline keeps running.
            if (servicePlaying) arrangement.Advance(Math.Max(0, AudioSettings.dspTime - serviceStarted));
            ApplyLevels();
            if (fade >= 1 && music[1 - currentMusic].isPlaying) music[1 - currentMusic].Stop();
            if (servicePlaying && stage != GameAudioStage.Service && musicGain[serviceSource] == 0) StopServiceMusic();
            if (roomGain == 0 && room.isPlaying) room.Stop();
            if (stoveGain == 0 && stove.isPlaying) stove.Stop();
        }
        private void ApplyLevels()
        {
            mixer.SetFloat("MusicVolume", MusicLevel == 0 ? -80 : 20 * Mathf.Log10(MusicLevel));
            mixer.SetFloat("SFXVolume", SfxLevel == 0 ? -80 : 20 * Mathf.Log10(SfxLevel));
            float level = (MusicLevel == 0 ? 0 : 1) * duck;
            music[0].volume = musicGain[0] * level;
            music[1].volume = musicGain[1] * level;
            for (int i = 0; i < layers.Length; i++)
                layers[i].volume = servicePlaying ? arrangement.Gain(i) * musicGain[serviceSource] * level : 0;
            foreach (var voice in voices) voice.volume = SfxLevel == 0 ? 0 : 1;
            room.volume = SfxLevel == 0 ? 0 : roomGain;
            stove.volume = SfxLevel == 0 ? 0 : stoveGain;
        }
        public void StopShiftEffects()
        {
            if (disposed) return;
            foreach (var source in voices) source.Stop();
            room.Stop(); stove.Stop(); roomGain = stoveGain = 0; stoveRequested = false;
        }
        public void Dispose()
        {
            if (disposed) return; disposed = true; lifetime.Cancel();
            foreach (var source in music) source.Stop();
            StopServiceMusic();
            foreach (var source in voices) source.Stop();
            room.Stop(); stove.Stop();
            foreach (var lease in clips.Values) lease.Dispose(); clips.Clear();
            if (root != null) UnityEngine.Object.Destroy(root);
            lifetime.Dispose();
        }
    }
    internal static class MixerGroupSelection
    {
        public static AudioMixerGroup SingleGroup(this AudioMixerGroup[] groups)
        { if (groups.Length != 1) throw new InvalidOperationException("Audio mixer subgroups are not configured."); return groups[0]; }
    }
}
