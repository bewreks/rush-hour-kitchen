using System.Runtime.InteropServices;
using RHK.Application.Contracts;
using UnityEngine;
using UnityEngine.Scripting;

namespace RHK.Input
{
    /// <summary>Synchronous Web canvas hit-test; the UI and the rest of the document keep their context menu.</summary>
    public sealed class ContextMenuBridge : MonoBehaviour
    {
        private IInputGate gate;
        public void Initialize(IInputGate gate)
        {
            this.gate = gate;
#if UNITY_WEBGL && !UNITY_EDITOR
            RHK_InstallContextMenuGuard(gameObject.name);
#endif
        }

        [Preserve]
        public void QueryContextMenu(string coordinates)
        {
            var point = JsonUtility.FromJson<BrowserPoint>(coordinates);
            bool inside = point.x >= 0 && point.x < Screen.width && point.y >= 0 && point.y < Screen.height;
            bool suppress = gate != null && inside && !gate.IsModalOpen && !gate.IsPointerOverUI(point.x, point.y);
#if UNITY_WEBGL && !UNITY_EDITOR
            RHK_SetContextMenuDecision(suppress ? 1 : 0);
#endif
        }

        public void Shutdown()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            RHK_RemoveContextMenuGuard(gameObject.name);
#endif
            gate = null;
        }
        private void OnDestroy() => Shutdown();

        [System.Serializable, Preserve]
        private sealed class BrowserPoint { public float x; public float y; }
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void RHK_InstallContextMenuGuard(string target);
        [DllImport("__Internal")] private static extern void RHK_SetContextMenuDecision(int decision);
        [DllImport("__Internal")] private static extern void RHK_RemoveContextMenuGuard(string target);
#endif
    }
}
