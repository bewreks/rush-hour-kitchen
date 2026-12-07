using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI
{
    /// <summary>Keeps the tested desktop layout usable in a smaller embedded browser without changing saved preferences.</summary>
    public sealed class ViewportUiScale
    {
        // Existing desktop coverage includes 1024x768 and 1280x720 at 105%.
        private const float MaximumPreference=1.05f;
        private readonly PanelSettings settings;
        private readonly Func<float> pixelRatio;
        private float preferred=1;
        public ViewportUiScale(PanelSettings settings,Func<float> pixelRatio=null)
        {this.settings=settings??throw new ArgumentNullException(nameof(settings));this.pixelRatio=pixelRatio;}
        public void SetPreferred(float value)
        {
            if(float.IsNaN(value)||float.IsInfinity(value)||value<.9f||value>MaximumPreference)throw new ArgumentOutOfRangeException(nameof(value));
            preferred=value;Refresh();
        }
        public void Refresh()
        {
            int width=settings.targetTexture!=null?settings.targetTexture.width:Screen.width;
            int height=settings.targetTexture!=null?settings.targetTexture.height:Screen.height;
            if(width<=0||height<=0)return;
            float density=pixelRatio?.Invoke()??1;
            if(float.IsNaN(density)||float.IsInfinity(density)||density<=0)density=1;
            // Fit in CSS-sized coordinates, then rasterize at the real canvas density.
            float fit=Mathf.Min(width/density*MaximumPreference/1024f,height/density*MaximumPreference/720f);
            float effective=Mathf.Min(preferred,fit)*density;
            if(!Mathf.Approximately(settings.scale,effective))settings.scale=effective;
        }
    }
}
