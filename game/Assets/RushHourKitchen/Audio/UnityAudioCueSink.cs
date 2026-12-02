using System;
using RHK.Application.Contracts;
using UnityEngine;

namespace RHK.Audio
{
    public sealed class UnityAudioCueSink : IAudioCueSink, IDisposable
    {
        private readonly AudioSource source;
        private readonly AudioClip confirm;
        public UnityAudioCueSink(AudioSource source, AudioClip confirm) { this.source = source; this.confirm = confirm; }
        public void Play(AudioCue cue)
        {
            if (source != null && confirm != null) source.PlayOneShot(confirm);
        }
        public void Dispose() { if (source != null) source.Stop(); }
    }
}
