using System;
using System.Collections.Generic;

namespace RHK.UI.Navigation
{
    /// <summary>Adapter lifecycle operations other than Mount must not throw.</summary>
    public interface IUiView : IDisposable
    {
        string Id { get; }
        void Mount();
        void SetInteractive(bool interactive);
        void Focus();
        Action CaptureFocus();
    }

    public enum UiTransientKind { Notification, Tooltip }

    /// <summary>Owns every admitted view. No simulation or engine dependencies.</summary>
    public sealed class UiNavigationManager : IDisposable
    {
        private sealed class Window
        {
            public IUiView View;
            public Action RestoreFocus;
        }
        private readonly Func<bool> isLoadingVisible;
        private readonly List<Window> windows = new List<Window>();
        private readonly Dictionary<UiTransientKind, IUiView> transients = new Dictionary<UiTransientKind, IUiView>();
        private IUiView screen, popup;
        private Action popupRestoreFocus;
        private bool disposed, mutating, pendingDispose;
        public event Action Changed;
        public string ScreenId => screen?.Id;
        public int WindowCount => windows.Count;
        public string TopWindowId => windows.Count == 0 ? null : windows[windows.Count - 1].View.Id;
        public string PopupId => popup?.Id;
        public bool IsMutating => mutating;
        public bool IsWorldInputBlocked => !disposed && (windows.Count > 0 || popup != null || isLoadingVisible());

        public UiNavigationManager(Func<bool> isLoadingVisible = null)
        { this.isLoadingVisible = isLoadingVisible ?? (() => false); }

        private bool Enter()
        {
            if (disposed) throw new ObjectDisposedException(nameof(UiNavigationManager));
            if (mutating || isLoadingVisible()) return false;
            mutating = true; return true;
        }
        private static IUiView Prepare(string id, Func<IUiView> factory)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A view id is required.", nameof(id));
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            IUiView view = null;
            try
            {
                view = factory() ?? throw new InvalidOperationException("View factory returned null.");
                if (view.Id != id) throw new InvalidOperationException("View id does not match the requested id.");
                view.Mount(); return view;
            }
            catch { view?.Dispose(); throw; }
        }
        public bool ShowScreen(string id, Func<IUiView> factory)
        {
            if (!Enter()) return false;
            try
            {
                if (screen?.Id == id || windows.Count != 0 || popup != null) return false;
                var candidate = Prepare(id, factory);
                var previous = screen; screen = candidate;
                foreach (var view in transients.Values) view.Dispose();
                transients.Clear();
                previous?.Dispose(); candidate.SetInteractive(true); candidate.Focus();
                Changed?.Invoke(); return true;
            }
            finally { mutating = false; if (pendingDispose) Dispose(); }
        }
        public bool PushWindow(string id, Func<IUiView> factory)
        {
            if (!Enter()) return false;
            try
            {
                if (screen == null || popup != null || windows.Count >= 8 || windows.Exists(w => w.View.Id == id)) return false;
                var candidate = Prepare(id, factory);
                var previous = windows.Count == 0 ? screen : windows[windows.Count - 1].View;
                var restore = previous.CaptureFocus();
                previous.SetInteractive(false);
                windows.Add(new Window { View = candidate, RestoreFocus = restore });
                candidate.SetInteractive(true); candidate.Focus(); Changed?.Invoke(); return true;
            }
            finally { mutating = false; if (pendingDispose) Dispose(); }
        }
        public bool CloseTopWindow()
        {
            if (!Enter()) return false;
            try
            {
                if (windows.Count == 0) return false;
                if (popup != null) { popup.Dispose(); popup = null; popupRestoreFocus = null; }
                var last = windows[windows.Count - 1]; windows.RemoveAt(windows.Count - 1);
                last.View.Dispose();
                var previous = windows.Count == 0 ? screen : windows[windows.Count - 1].View;
                previous?.SetInteractive(true);
                if (last.RestoreFocus != null) last.RestoreFocus(); else previous?.Focus();
                Changed?.Invoke(); return true;
            }
            finally { mutating = false; if (pendingDispose) Dispose(); }
        }
        public bool ShowPopup(string id, Func<IUiView> factory)
        {
            if (!Enter()) return false;
            try
            {
                if (screen == null || popup != null) return false;
                var candidate = Prepare(id, factory);
                var owner = windows.Count == 0 ? screen : windows[windows.Count - 1].View;
                popupRestoreFocus = owner.CaptureFocus(); owner.SetInteractive(false);
                popup = candidate; popup.SetInteractive(true); popup.Focus(); Changed?.Invoke(); return true;
            }
            finally { mutating = false; if (pendingDispose) Dispose(); }
        }
        public bool ClosePopup()
        {
            if (!Enter()) return false;
            try
            {
                if (popup == null) return false;
                popup.Dispose(); popup = null;
                var owner = windows.Count == 0 ? screen : windows[windows.Count - 1].View;
                owner?.SetInteractive(true);
                var restore = popupRestoreFocus; popupRestoreFocus = null;
                if (restore != null) restore(); else owner?.Focus();
                Changed?.Invoke(); return true;
            }
            finally { mutating = false; if (pendingDispose) Dispose(); }
        }
        public bool ShowTransient(UiTransientKind kind, string id, Func<IUiView> factory)
        {
            if (!Enter()) return false;
            try
            {
                if (!Enum.IsDefined(typeof(UiTransientKind), kind)) throw new ArgumentOutOfRangeException(nameof(kind));
                transients.TryGetValue(kind, out var previous);
                if (previous?.Id == id) return false;
                var candidate = Prepare(id, factory); transients[kind] = candidate;
                previous?.Dispose(); candidate.SetInteractive(false); Changed?.Invoke(); return true;
            }
            finally { mutating = false; if (pendingDispose) Dispose(); }
        }
        public bool DismissTransient(UiTransientKind kind)
        {
            if (!Enter()) return false;
            try
            {
                if (!transients.TryGetValue(kind, out var previous)) return false;
                transients.Remove(kind); previous.Dispose(); Changed?.Invoke(); return true;
            }
            finally { mutating = false; if (pendingDispose) Dispose(); }
        }
        public bool HandleEscape() => popup != null ? ClosePopup() : CloseTopWindow();
        /// <summary>Called by the UI loading host when its higher layer changes.</summary>
        public void RefreshInputState()
        {
            if (disposed) return;
            bool loading = isLoadingVisible();
            screen?.SetInteractive(!loading && windows.Count == 0 && popup == null);
            for (int i = 0; i < windows.Count; i++) windows[i].View.SetInteractive(!loading && popup == null && i == windows.Count - 1);
            popup?.SetInteractive(!loading);
        }
        public void Dispose()
        {
            if (disposed) return;
            if (mutating) { pendingDispose = true; return; }
            disposed = true; pendingDispose = false; Changed = null;
            for (int i = windows.Count - 1; i >= 0; i--) windows[i].View.Dispose();
            windows.Clear(); popup?.Dispose(); popup = null; popupRestoreFocus = null;
            foreach (var view in transients.Values) view.Dispose(); transients.Clear();
            screen?.Dispose(); screen = null;
        }
    }
}
