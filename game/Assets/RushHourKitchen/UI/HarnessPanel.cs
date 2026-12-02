using System;
using RHK.Application.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI
{
    /// <summary>A disposable UI Toolkit adapter; it contains no simulation rules.</summary>
    public sealed class HarnessPanel : IDisposable, IInputGate
    {
        private readonly VisualElement root;
        private readonly IHarnessSession session;
        private readonly Action requestNewShift;
        private readonly Label status;
        private readonly VisualElement settings;
        private readonly VisualElement background;
        private readonly Button interact, pause, openSettings, closeSettings, resume, newShift;
        private bool disposed, modalOpen;

        public bool IsModalOpen => !disposed && modalOpen;
        public bool IsStationDragging => false; // No station implementation exists in G1.
        public bool IsKeyboardCaptured => !disposed && root.focusController?.focusedElement != null;

        public HarnessPanel(VisualElement root, IHarnessSession session, Action requestNewShift)
        {
            this.root = root ?? throw new ArgumentNullException(nameof(root));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.requestNewShift = requestNewShift ?? throw new ArgumentNullException(nameof(requestNewShift));
            status = Required<Label>("status");
            settings = Required<VisualElement>("settings-panel");
            background = root.Q(className: "diagnostic-panel") ?? throw new ArgumentException("Harness is missing its background panel.");
            interact = Required<Button>("interact"); pause = Required<Button>("pause");
            openSettings = Required<Button>("open-settings"); closeSettings = Required<Button>("close-settings");
            resume = Required<Button>("resume"); newShift = Required<Button>("new-shift");
            interact.clicked += OnInteract; pause.clicked += OnPause;
            openSettings.clicked += OnOpenSettings; closeSettings.clicked += OnCloseSettings;
            resume.clicked += OnResume; newShift.clicked += OnNewShift;
            session.Changed += Render;
            root.RegisterCallback<KeyDownEvent>(OnKeyDown);
            Render(session.Snapshot);
        }

        public bool IsPointerOverUI(float screenX, float screenY)
        {
            if (disposed || root.panel == null) return false;
            var point = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screenX, Screen.height - screenY));
            var picked = root.panel.Pick(point);
            // Full-screen layout roots are transparent to scene input; only marked panels own it.
            for (var element = picked; element != null; element = element.parent)
                if (element.ClassListContains("input-blocker")) return true;
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            session.Changed -= Render;
            root.UnregisterCallback<KeyDownEvent>(OnKeyDown);
            interact.clicked -= OnInteract; pause.clicked -= OnPause;
            openSettings.clicked -= OnOpenSettings; closeSettings.clicked -= OnCloseSettings;
            resume.clicked -= OnResume; newShift.clicked -= OnNewShift;
        }

        private T Required<T>(string name) where T : VisualElement => root.Q<T>(name) ??
            throw new ArgumentException($"Harness UXML is missing {name} ({typeof(T).Name}).", nameof(root));
        private bool CanUseBackground => !disposed && !modalOpen;
        private void OnInteract() { if (CanUseBackground) session.Execute(HarnessCommand.Interact); }
        private void OnPause() { if (CanUseBackground) session.Execute(HarnessCommand.ToggleManualPause); }
        private void OnOpenSettings() { if (CanUseBackground) session.Execute(HarnessCommand.OpenSettings); }
        private void OnCloseSettings() { if (!disposed && modalOpen) session.Execute(HarnessCommand.CloseSettings); }
        private void OnResume() { if (CanUseBackground) session.Execute(HarnessCommand.Resume); }
        private void OnNewShift() { if (CanUseBackground) requestNewShift(); }
        private void OnKeyDown(KeyDownEvent evt)
        {
            if (!disposed && modalOpen && evt.keyCode == KeyCode.Escape)
            {
                session.Execute(HarnessCommand.CloseSettings);
                evt.StopPropagation();
            }
        }
        private void Render(HarnessSnapshot snapshot)
        {
            if (disposed) return;
            status.text = $"Scope #{snapshot.Generation}\nTicks: {snapshot.Ticks}\nInteractions: {snapshot.InteractionCount}\nPause: {snapshot.PauseReasons}";
            bool wasOpen = modalOpen;
            modalOpen = (snapshot.PauseReasons & RHK.Core.PauseReason.Settings) != 0;
            settings.style.display = modalOpen ? DisplayStyle.Flex : DisplayStyle.None;
            background.SetEnabled(!modalOpen);
            if (modalOpen && !wasOpen) closeSettings.Focus();
            else if (!modalOpen && wasOpen) openSettings.Focus();
            pause.text = snapshot.IsPaused ? "Ручная пауза: переключить" : "Пауза";
        }
    }
}
