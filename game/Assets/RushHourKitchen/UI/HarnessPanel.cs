using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RHK.Application.Contracts;
using RHK.UI.Navigation;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI
{
    /// <summary>Diagnostic composition; only this caller owns application pause commands.</summary>
    public sealed class HarnessPanel : IDisposable, IInputGate
    {
        private readonly VisualElement root, layout, background, settings;
        private readonly IHarnessSession session;
        private readonly Label status, resultLabel;
        private readonly Button pause;
        private readonly ToolkitUiHost host;
        private readonly ToolkitLoadingView loadingView;
        private readonly List<Action> unbind = new List<Action>();
        private bool disposed, syncingSettings;
        private int lastUiPointerFrame = -1;
        public UiNavigationManager Navigation { get; }
        public UiLoadingManager Loading { get; }
        public bool IsModalOpen => !disposed && Navigation.IsWorldInputBlocked;
        public bool IsStationDragging => false;
        public bool IsKeyboardCaptured => !disposed && root.focusController?.focusedElement != null;
        private bool CanUseMain => !disposed && Navigation.ScreenId == "main" && !Navigation.IsWorldInputBlocked;

        public HarnessPanel(VisualElement root, IHarnessSession session, Action requestNewShift,
            Func<CancellationToken, IProgress<LoadProgress>, Task> contentOperation = null)
        {
            this.root = root ?? throw new ArgumentNullException(nameof(root));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            if (requestNewShift == null) throw new ArgumentNullException(nameof(requestNewShift));
            layout = root.Q("harness-root") ?? root;
            background = root.Q(className: "diagnostic-panel") ?? throw new ArgumentException("Harness background is missing.");
            settings = Required<VisualElement>("settings-panel"); status = Required<Label>("status");
            pause = Required<Button>("pause"); resultLabel = Required<Label>("diagnostic-result");
            background.RemoveFromHierarchy(); settings.RemoveFromHierarchy();
            host = new ToolkitUiHost(layout);
            loadingView = new ToolkitLoadingView(host.Loading, () => Loading.Cancel(), RetryLoading, () => Loading.DismissError());
            Loading = new UiLoadingManager(loadingView, SynchronizationContext.Current, () => Navigation?.IsMutating ?? false);
            Navigation = new UiNavigationManager(() => Loading.IsVisible);
            Loading.Changed += OnLoadingChanged;
            Navigation.ShowScreen("main", () => new ToolkitUiView("main", background, host.Screens));
            Bind(background, "interact", () => { if (CanUseMain) session.Execute(HarnessCommand.Interact); });
            Bind(background, "pause", () => { if (CanUseMain) session.Execute(HarnessCommand.ToggleManualPause); });
            Bind(background, "resume", () => { if (CanUseMain) session.Execute(HarnessCommand.Resume); });
            Bind(background, "open-settings", OnOpenSettings);
            Bind(background, "new-shift", () => { if (CanUseMain) requestNewShift(); });
            Bind(settings, "close-settings", () => { if (!disposed && Navigation.TopWindowId == "settings" && Navigation.PopupId == null) Navigation.CloseTopWindow(); });
            Bind(settings, "nested-window", OpenNestedWindow);
            Bind(settings, "window-popup", OpenPopup);
            Bind(background, "second-screen", ShowSecondScreen);
            Bind(background, "show-popup", () => { if (CanUseMain) OpenPopup(); });
            Bind(background, "show-notification", () => { if (CanUseMain) ToggleTransient(UiTransientKind.Notification); });
            Bind(background, "show-tooltip", () => { if (CanUseMain) ToggleTransient(UiTransientKind.Tooltip); });
            Bind(background, "load-success", () => BeginDiagnosticLoad(false, true));
            Bind(background, "load-failure", () => BeginDiagnosticLoad(true, false));
            Bind(background, "load-unknown", () => BeginDiagnosticLoad(false, false));
            Bind(background, "load-content", () => BeginContentLoad(contentOperation));
            background.Q<Button>("load-content").SetEnabled(contentOperation != null);
            session.Changed += Render; root.RegisterCallback<KeyDownEvent>(OnKeyDown);
            root.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            root.RegisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
            Render(session.Snapshot);
        }
        private T Required<T>(string name) where T : VisualElement => root.Q<T>(name) ?? throw new ArgumentException("Missing UXML control: " + name);
        private void Bind(VisualElement parent, string name, Action action)
        {
            var button = parent.Q<Button>(name) ?? throw new ArgumentException("Missing UXML button: " + name);
            button.clicked += action; unbind.Add(() => button.clicked -= action);
        }
        private void OnOpenSettings()
        { if (CanUseMain) { session.Execute(HarnessCommand.OpenSettings); ShowSettings(); } }
        private void ShowSettings()
        {
            if (disposed || Navigation.IsMutating || Navigation.WindowCount > 0) return;
            settings.style.display = DisplayStyle.Flex;
            Navigation.PushWindow("settings", () => new ToolkitUiView("settings", settings, host.Windows, () =>
            {
                settings.style.display = DisplayStyle.None;
                if (!disposed && !syncingSettings) session.Execute(HarnessCommand.CloseSettings);
            }));
        }
        private void OpenNestedWindow()
        {
            if (disposed || Loading.IsVisible) return;
            var bindings = new OwnedButtons();
            var overlay = Overlay("WindowShell", RHK.Localization.DefaultText.Text("text.edf5551cefee"), RHK.Localization.DefaultText.Text("text.6d2184c7d86c"), out var card);
            bindings.Add(card, "nested-close", RHK.Localization.DefaultText.Text("text.b8ba32951d03"), () => { if (!disposed && Navigation.TopWindowId == "nested") Navigation.CloseTopWindow(); });
            bindings.Add(card, "nested-popup", RHK.Localization.DefaultText.Text("text.6e6de5b0081a"), OpenPopup);
            if (!Navigation.PushWindow("nested", () => new ToolkitUiView("nested", overlay, host.Windows, bindings.Dispose))) bindings.Dispose();
        }
        private void OpenPopup()
        {
            if (disposed || Loading.IsVisible) return;
            var bindings = new OwnedButtons();
            var overlay = Overlay("PopupShell", RHK.Localization.DefaultText.Text("text.95840751bfdd"), RHK.Localization.DefaultText.Text("text.cf14263e5662"), out var card);
            bindings.Add(card, "popup-close", RHK.Localization.DefaultText.Text("text.d9117ac8a8c2"), () => { if (!disposed) Navigation.ClosePopup(); });
            if (!Navigation.ShowPopup("context", () => new ToolkitUiView("context", overlay, host.Popups, bindings.Dispose))) bindings.Dispose();
        }
        private void ShowSecondScreen()
        {
            if (!CanUseMain) return;
            var bindings = new OwnedButtons();
            var screen = UiTemplates.Clone("SecondaryScreen", "secondary-screen");
            var content = screen.Q("secondary-content");
            bindings.Add(content, "back-screen", RHK.Localization.DefaultText.Text("text.c5a2ccac7fd2"), () => { if (!disposed) Navigation.ShowScreen("main", () => new ToolkitUiView("main", background, host.Screens)); });
            bindings.Add(content, "second-popup", RHK.Localization.DefaultText.Text("text.33c9f7fa804f"), OpenPopup);
            if (!Navigation.ShowScreen("second", () => new ToolkitUiView("second", screen, host.Screens, bindings.Dispose))) bindings.Dispose();
        }
        private void ToggleTransient(UiTransientKind kind)
        {
            if (Navigation.DismissTransient(kind)) return;
            string id = kind.ToString();
            var label = (Label)UiTemplates.Clone("TransientShell", "transient-text");
            label.text = kind == UiTransientKind.Notification ? RHK.Localization.DefaultText.Text("text.8b82815dc5d1") : RHK.Localization.DefaultText.Text("text.d2f0074cf682");
            label.name = "diagnostic-" + id; label.AddToClassList(kind == UiTransientKind.Notification ? "notification" : "tooltip"); label.pickingMode = PickingMode.Ignore;
            Navigation.ShowTransient(kind, id, () => new ToolkitUiView(id, label, host.Transients));
        }
        private static VisualElement Overlay(string template, string title, string text, out VisualElement card)
        {
            var overlay = UiTemplates.Clone(template, "shell-overlay"); overlay.style.display = DisplayStyle.Flex;
            card = overlay.Q("shell-content"); overlay.Q<Label>("shell-title").text = title;
            overlay.Q<Label>("shell-caption").text = text; return overlay;
        }
        private sealed class OwnedButtons : IDisposable
        {
            private readonly List<Action> release = new List<Action>();
            private bool disposed;
            public void Add(VisualElement parent, string name, string text, Action action)
            {
                Action guarded = () => { if (!disposed) action(); };
                var button = new Button(guarded) { name = name, text = text };
                release.Add(() => button.clicked -= guarded); parent.Add(button);
            }
            public void Dispose()
            { if (disposed) return; disposed = true; foreach (var unbind in release) unbind(); release.Clear(); }
        }

        private async void BeginDiagnosticLoad(bool failFirst, bool transitionOnSuccess)
        {
            if (!CanUseMain) return;
            int attempt = 0;
            var result = await Loading.RunAsync(RHK.Localization.DefaultText.Text("text.0807109fe68b"), async (token, reports) =>
            {
                ++attempt;
                for (int step = 0; step < 4; step++)
                {
                    // Unity's frame scheduler works in single-threaded Web players;
                    // System.Threading timers are not a portable Web wait mechanism.
                    double due = Time.unscaledTimeAsDouble + .35;
                    while (Time.unscaledTimeAsDouble < due)
                        await Awaitable.NextFrameAsync(token);
                    token.ThrowIfCancellationRequested();
                    if (failFirst || transitionOnSuccess) reports.Report(new LoadProgress((step + 1) / 4f));
                    if (failFirst && attempt == 1 && step == 1) throw new InvalidOperationException(RHK.Localization.DefaultText.Text("text.6c8d1b1316c2"));
                }
            });
            Completed(result, transitionOnSuccess);
        }
        private async void RetryLoading()
        { if (!disposed) Completed(await Loading.RetryAsync(), false); }
        private async void BeginContentLoad(Func<CancellationToken, IProgress<LoadProgress>, Task> operation)
        { if (CanUseMain && operation != null) Completed(await Loading.RunAsync(RHK.Localization.DefaultText.Text("text.d4952f742304"), operation), false); }
        private void Completed(LoadResult result, bool transition)
        {
            if (disposed || result.Outcome == LoadOutcome.Rejected) return;
            resultLabel.text = result.Outcome == LoadOutcome.Success ? RHK.Localization.DefaultText.Text("text.4ec1f254706b") : result.Outcome == LoadOutcome.Cancelled ? RHK.Localization.DefaultText.Text("text.e6742a31c4c1") : RHK.Localization.DefaultText.Text("text.0bcf21e621b5");
            // RunAsync's finally has hidden the loader before committing the new screen.
            if (result.Outcome == LoadOutcome.Success && transition) ShowSecondScreen();
        }
        private void OnLoadingChanged()
        { if (!disposed) { Navigation.RefreshInputState(); loadingView.RestoreFocus(); } }
        private void OnKeyDown(KeyDownEvent evt)
        {
            if (!disposed && evt.keyCode == KeyCode.Escape && (Loading.HandleEscape() || Navigation.HandleEscape()))
            { evt.StopImmediatePropagation(); }
        }
        private void RecordUiPointer(VisualElement target)
        {
            for (var element = target; element != null; element = element.parent)
                if (element.ClassListContains("input-blocker")) { lastUiPointerFrame = Time.frameCount; return; }
        }
        private void OnPointerDown(PointerDownEvent evt) => RecordUiPointer(evt.target as VisualElement);
        private void OnWheel(WheelEvent evt) => RecordUiPointer(evt.target as VisualElement);
        private void Render(HarnessSnapshot snapshot)
        {
            if (disposed) return;
            status.text = RHK.Localization.DefaultText.Text("text.1c60988604ee", snapshot.Generation, snapshot.Ticks, snapshot.InteractionCount, snapshot.PauseReasons);
            pause.text = snapshot.IsPaused ? RHK.Localization.DefaultText.Text("text.7782842464c8") : RHK.Localization.DefaultText.Text("text.65530fd463ea");
            if (Navigation.IsMutating) return;
            if ((snapshot.PauseReasons & RHK.Core.PauseReason.Settings) != 0) ShowSettings();
            else if (Navigation.WindowCount > 0)
            {
                syncingSettings = true;
                try { while (Navigation.WindowCount > 0 && Navigation.CloseTopWindow()) { } }
                finally { syncingSettings = false; }
            }
        }
        public bool IsPointerOverUI(float screenX, float screenY)
        {
            if (disposed || root.panel == null) return false;
            if (lastUiPointerFrame == Time.frameCount) return true;
            var point = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screenX, Screen.height - screenY));
            for (var element = root.panel.Pick(point); element != null; element = element.parent)
                if (element.ClassListContains("input-blocker")) return true;
            return false;
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true; session.Changed -= Render; root.UnregisterCallback<KeyDownEvent>(OnKeyDown);
            root.UnregisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            root.UnregisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
            foreach (var release in unbind) release(); unbind.Clear();
            Loading.Changed -= OnLoadingChanged; Loading.Dispose(); Navigation.Dispose(); host.Dispose();
            // Preserve the template for a new presenter using this same UIDocument.
            background.SetEnabled(true); layout.Add(background);
            settings.SetEnabled(true); settings.style.display = DisplayStyle.None; layout.Add(settings);
        }
    }
}
