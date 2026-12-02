using RHK.Application.Contracts;
using RHK.Input;
using UnityEngine;

namespace RHK.Bootstrap
{
    public sealed class FocusPauseAdapter : MonoBehaviour
    {
        private IHarnessSession session;
        private HarnessInputRouter input;
        public void Initialize(IHarnessSession target, HarnessInputRouter router) { session = target; input = router; }
        private void OnApplicationFocus(bool focused)
        {
            if (focused || session == null || session.IsDisposed) return;
            input.CancelGesture(); session.Execute(HarnessCommand.LoseFocus);
        }
    }
}
