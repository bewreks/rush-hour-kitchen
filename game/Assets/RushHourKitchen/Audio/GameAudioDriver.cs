using UnityEngine;
namespace RHK.Audio
{
    public sealed class GameAudioDriver : MonoBehaviour
    {
        public GameAudioPlayer Owner { private get; set; }
        private void Update() => Owner?.Tick(Time.unscaledDeltaTime);
    }
}
