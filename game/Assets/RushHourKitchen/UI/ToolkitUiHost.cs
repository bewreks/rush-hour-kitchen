using System;
using System.Collections.Generic;
using RHK.UI.Navigation;
using UnityEngine.UIElements;

namespace RHK.UI
{
    /// <summary>Concrete ordered UI Toolkit layers. The navigation module owns view lifetimes.</summary>
    public sealed class ToolkitUiHost : IDisposable
    {
        public const float BackdropBlurPixels=3f;
        private readonly VisualElement root;
        private bool backdropBlurred;
        public VisualElement Screens { get; }
        public VisualElement Transients { get; }
        public VisualElement Windows { get; }
        public VisualElement Popups { get; }
        public VisualElement Loading { get; }
        public ToolkitUiHost(VisualElement root)
        {
            this.root = root ?? throw new ArgumentNullException(nameof(root));
            Screens = AddLayer("screens-layer"); Transients = AddLayer("transients-layer");
            Windows = AddLayer("windows-layer"); Popups = AddLayer("popups-layer"); Loading = AddLayer("loading-layer");
        }
        private VisualElement AddLayer(string name)
        {
            var layer = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            layer.AddToClassList("ui-layer"); root.Add(layer); return layer;
        }
        public void SetBackdropBlur(bool blurred)
        {
            if(backdropBlurred==blurred)return;
            backdropBlurred=blurred;
            var blur=new FilterFunction(FilterFunctionType.Blur);blur.AddParameter(new FilterParameter(BackdropBlurPixels));
            Screens.style.filter=blurred?new List<FilterFunction>{blur}:new List<FilterFunction>();
            Transients.style.filter=blurred?new List<FilterFunction>{blur}:new List<FilterFunction>();
        }
        public void Dispose()
        { Screens.RemoveFromHierarchy(); Transients.RemoveFromHierarchy(); Windows.RemoveFromHierarchy(); Popups.RemoveFromHierarchy(); Loading.RemoveFromHierarchy(); }
    }

    public sealed class ToolkitUiView : IUiView
    {
        private readonly VisualElement element, layer;
        private readonly Action release;
        private bool disposed;
        public string Id { get; }
        public ToolkitUiView(string id, VisualElement element, VisualElement layer, Action release = null)
        { Id = id; this.element = element ?? throw new ArgumentNullException(nameof(element)); this.layer = layer ?? throw new ArgumentNullException(nameof(layer)); this.release = release; }
        public void Mount()
        {
            if (disposed) throw new ObjectDisposedException(nameof(ToolkitUiView));
            layer.Add(element);
        }
        public void SetInteractive(bool interactive) { if (!disposed) element.SetEnabled(interactive); }
        public void Focus()
        {
            if (disposed) return;
            var first = element.Q<Button>();
            if (first != null) first.Focus(); else element.Focus();
        }
        public Action CaptureFocus()
        {
            var previous = element.panel?.focusController?.focusedElement as VisualElement;
            return () =>
            {
                if (disposed) return;
                if (previous != null && previous.panel != null && previous.enabledInHierarchy && (previous == element || element.Contains(previous))) previous.Focus();
                else Focus();
            };
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true; release?.Invoke(); element.RemoveFromHierarchy();
        }
    }

    public sealed class ToolkitLoadingView : IUiLoadingView
    {
        private readonly RHK.Localization.ILocalization localization;
        private readonly VisualElement overlay;
        private readonly Label title, state, error;
        private readonly ProgressBar progress;
        private readonly Button cancel, retry, dismiss;
        private readonly Action cancelAction, retryAction, dismissAction;
        private VisualElement previousFocus;
        private bool visible, disposed;
        private readonly Controls.HtmlPaperSurface paper;
        private readonly Controls.HtmlButtonSurface cancelSurface,retrySurface,dismissSurface;
        public ToolkitLoadingView(VisualElement layer, Action cancelAction, Action retryAction, Action dismissAction,RHK.Localization.ILocalization localization=null)
        {
            this.localization=localization??RHK.Localization.LocalizationCatalog.Russian();
            this.cancelAction = cancelAction; this.retryAction = retryAction; this.dismissAction = dismissAction;
            overlay = UiTemplates.Clone("LoadingShell", "loading-overlay",this.localization);
            title = overlay.Q<Label>("loading-title"); state = overlay.Q<Label>("loading-state");
            progress = overlay.Q<ProgressBar>("loading-progress"); error = overlay.Q<Label>("loading-error");
            cancel = overlay.Q<Button>("loading-cancel"); retry = overlay.Q<Button>("loading-retry"); dismiss = overlay.Q<Button>("loading-dismiss");
            paper=new Controls.HtmlPaperSurface(overlay.Q(className:"settings-card"),true);
            retry.AddToClassList("primary");
            cancelSurface=new Controls.HtmlButtonSurface(cancel,false);retrySurface=new Controls.HtmlButtonSurface(retry,true);dismissSurface=new Controls.HtmlButtonSurface(dismiss,false);
            cancel.clicked += cancelAction; retry.clicked += retryAction; dismiss.clicked += dismissAction;
            overlay.style.display = DisplayStyle.None; layer.Add(overlay);
        }
        public void Render(LoadingSnapshot snapshot)
        {
            if (disposed) return;
            bool wasVisible = visible; visible = snapshot.IsVisible;
            overlay.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            title.text = snapshot.Title;
            state.text = snapshot.IsCancelling ? localization.Text("text.c86d89b1586d") : snapshot.IsRunning
                ? (snapshot.Progress.HasValue ? localization.Text("text.7a56686e2cc3") : localization.Text("text.babbcdd538d1")) : localization.Text("text.da92bab0df46");
            error.text = snapshot.Error ?? "";
            progress.style.display = snapshot.Progress.HasValue && snapshot.IsRunning ? DisplayStyle.Flex : DisplayStyle.None;
            if (snapshot.Progress.HasValue) progress.value = snapshot.Progress.Value * 100;
            cancel.style.display = snapshot.IsRunning ? DisplayStyle.Flex : DisplayStyle.None;
            cancel.SetEnabled(!snapshot.IsCancelling);
            retry.style.display = !snapshot.IsRunning && snapshot.Error != null ? DisplayStyle.Flex : DisplayStyle.None;
            dismiss.style.display = retry.style.display;
            if (visible && !wasVisible)
            { previousFocus = overlay.panel?.focusController?.focusedElement as VisualElement; cancel.Focus(); }
            else if (visible && !snapshot.IsRunning) retry.Focus();
            // Navigation re-enables the owner before RestoreFocus is called.
        }
        public void RestoreFocus()
        { if (!disposed && !visible && previousFocus?.panel != null && previousFocus.enabledInHierarchy) { previousFocus.Focus(); previousFocus = null; } }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            cancel.clicked -= cancelAction; retry.clicked -= retryAction; dismiss.clicked -= dismissAction;
            cancelSurface.Dispose();retrySurface.Dispose();dismissSurface.Dispose();paper.Dispose();
            overlay.RemoveFromHierarchy(); previousFocus = null;
        }
    }
}
