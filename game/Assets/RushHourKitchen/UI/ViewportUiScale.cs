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
        private float preferred=1;
        public ViewportUiScale(PanelSettings settings)
        {this.settings=settings??throw new ArgumentNullException(nameof(settings));}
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
            float fit=Mathf.Min(width*MaximumPreference/1024f,height*MaximumPreference/720f);
            float effective=Mathf.Min(preferred,fit);
            if(!Mathf.Approximately(settings.scale,effective))settings.scale=effective;
        }
    }
}
