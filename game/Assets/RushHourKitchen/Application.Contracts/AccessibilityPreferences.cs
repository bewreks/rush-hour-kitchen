using System;

namespace RHK.Application.Contracts
{
    public readonly struct AccessibilityPreferences
    {
        public float UiScale { get; }
        public bool ReduceMotion { get; }
        public bool ReduceFlashes { get; }
        public AccessibilityPreferences(float uiScale=1,bool reduceMotion=true,bool reduceFlashes=true)
        {if(float.IsNaN(uiScale)||float.IsInfinity(uiScale)||uiScale<.9f||uiScale>1.05f)throw new ArgumentOutOfRangeException(nameof(uiScale));UiScale=uiScale;ReduceMotion=reduceMotion;ReduceFlashes=reduceFlashes;}
    }
    public interface IAccessibilitySettingsRepository
    {
        AccessibilityPreferences LoadAccessibility();
        void SaveAccessibility(AccessibilityPreferences preferences);
    }
}
