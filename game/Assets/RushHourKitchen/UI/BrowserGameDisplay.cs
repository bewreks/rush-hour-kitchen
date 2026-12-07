using System.Runtime.InteropServices;
using UnityEngine;
namespace RHK.UI
{
    public interface IGameDisplay
    {
        float PixelRatio {get;}
        bool IsFullscreen {get;}
        bool TryToggleFullscreen();
        bool TakeFullscreenFailure();
    }
    /// <summary>Replaceable browser/standalone adapter; owns no game rules or saved UI preferences.</summary>
    public sealed class BrowserGameDisplay : IGameDisplay
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern float RHK_DisplayPixelRatio();
        [DllImport("__Internal")] private static extern int RHK_DisplayIsFullscreen();
        [DllImport("__Internal")] private static extern int RHK_DisplayToggleFullscreen();
        [DllImport("__Internal")] private static extern int RHK_DisplayTakeFailure();
        public float PixelRatio=>RHK_DisplayPixelRatio();
        public bool IsFullscreen=>RHK_DisplayIsFullscreen()!=0;
        public bool TryToggleFullscreen()=>RHK_DisplayToggleFullscreen()!=0;
        public bool TakeFullscreenFailure()=>RHK_DisplayTakeFailure()!=0;
#else
        public float PixelRatio=>1;
        public bool IsFullscreen=>Screen.fullScreen;
        public bool TryToggleFullscreen(){Screen.fullScreen=!Screen.fullScreen;return true;}
        public bool TakeFullscreenFailure()=>false;
#endif
    }
}
