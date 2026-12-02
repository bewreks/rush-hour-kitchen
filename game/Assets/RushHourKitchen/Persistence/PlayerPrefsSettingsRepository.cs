using RHK.Application.Contracts;
using UnityEngine;

namespace RHK.Persistence
{
    /// <summary>G1 preferences adapter only; this does not implement campaign persistence.</summary>
    public sealed class PlayerPrefsSettingsRepository : ISettingsRepository
    {
        private const string Prefix = "rhk.g1.preferences.";
        public AudioPreferences Load() => new AudioPreferences(
            Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "music", 60), 0, 100),
            Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "effects", 80), 0, 100));
        public void Save(AudioPreferences preferences)
        {
            PlayerPrefs.SetInt(Prefix + "music", preferences.MusicPercent);
            PlayerPrefs.SetInt(Prefix + "effects", preferences.EffectsPercent);
            PlayerPrefs.Save();
        }
    }
}
