using RHK.Application.Contracts;
using UnityEngine;

namespace RHK.Persistence
{
    /// <summary>G1 preferences adapter only; this does not implement campaign persistence.</summary>
    public sealed class PlayerPrefsSettingsRepository : ISettingsRepository, IAccessibilitySettingsRepository
    {
        public AccessibilityPreferences LoadAccessibility()
        {
            float scale=PlayerPrefs.GetFloat("rhk.experiment.manual.ui-scale",1);
            if(float.IsNaN(scale)||float.IsInfinity(scale))scale=1;
            return new AccessibilityPreferences(Mathf.Clamp(scale,.9f,1.05f),PlayerPrefs.GetInt("rhk.experiment.manual.reduce-motion",0)!=0,PlayerPrefs.GetInt("rhk.experiment.manual.reduce-flashes",1)!=0);
        }
        public void SaveAccessibility(AccessibilityPreferences preferences)
        {PlayerPrefs.SetFloat("rhk.experiment.manual.ui-scale",preferences.UiScale);PlayerPrefs.SetInt("rhk.experiment.manual.reduce-motion",preferences.ReduceMotion?1:0);PlayerPrefs.SetInt("rhk.experiment.manual.reduce-flashes",preferences.ReduceFlashes?1:0);PlayerPrefs.Save();}
        private const string Prefix = "rhk.experiment.manual.preferences.";
        public AudioPreferences Load() => new AudioPreferences(
            Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "music", 0), 0, 100),
            Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "effects", 0), 0, 100));
        public void Save(AudioPreferences preferences)
        {
            PlayerPrefs.SetInt(Prefix + "music", preferences.MusicPercent);
            PlayerPrefs.SetInt(Prefix + "effects", preferences.EffectsPercent);
            PlayerPrefs.Save();
        }
    }
}
