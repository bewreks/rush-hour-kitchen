using System;
using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.UI;
using RHK.UI.Navigation;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RHK.Tests.PlayMode
{
    /// <summary>Checks actual UXML bindings using an independent read-model source, without game simulation.</summary>
    public sealed class HarnessPanelTests
    {
        private GameObject uiObject;
        private PanelSettings settings;
        private UIDocument document;
        private HarnessPanel presenter;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            uiObject = new GameObject("QA isolated UI");
            uiObject.SetActive(false);
            document = uiObject.AddComponent<UIDocument>();
            document.panelSettings = settings;
            document.visualTreeAsset = Resources.Load<VisualTreeAsset>("HarnessScreen");
            Assert.That(document.visualTreeAsset, Is.Not.Null, "Actual runtime UXML must be importable.");
            uiObject.SetActive(true);
            yield return null;
            Assert.That(document.rootVisualElement.panel, Is.Not.Null);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            presenter?.Dispose(); presenter = null;
            if (uiObject != null) UnityEngine.Object.Destroy(uiObject);
            if (settings != null) UnityEngine.Object.Destroy(settings);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PM_UI_001_TenShowHideCyclesDoNotMultiplyCommandsOrSubscriptions()
        {
            var source = new FakeSession(1);
            Button button = document.rootVisualElement.Q<Button>("interact");
            for (int cycle = 0; cycle < 10; cycle++)
            {
                presenter = new HarnessPanel(document.rootVisualElement, source, () => { });
                Assert.That(source.SubscriptionCount, Is.EqualTo(1));
                Submit(button);
                yield return null;
                Assert.That(source.ExecuteCount, Is.EqualTo(cycle + 1), "Exactly one command per active presenter.");
                presenter.Dispose(); presenter.Dispose(); presenter = null;
                Assert.That(source.SubscriptionCount, Is.Zero);
                Submit(button);
                yield return null;
                Assert.That(source.ExecuteCount, Is.EqualTo(cycle + 1), "Disposed presenter must not react.");
            }
        }

        [UnityTest]
        public IEnumerator PM_UI_002_ReplacedSourceCannotOverwriteNewScreen()
        {
            var oldSource = new FakeSession(1);
            presenter = new HarnessPanel(document.rootVisualElement, oldSource, () => { });
            presenter.Dispose();
            var newSource = new FakeSession(2);
            presenter = new HarnessPanel(document.rootVisualElement, newSource, () => { });
            string before = document.rootVisualElement.Q<Label>("status").text;
            oldSource.Publish(new HarnessSnapshot(99, 900, PauseReason.None, 99));
            Assert.That(document.rootVisualElement.Q<Label>("status").text, Is.EqualTo(before));
            Assert.That(oldSource.SubscriptionCount, Is.Zero);
            Submit(document.rootVisualElement.Q<Button>("interact"));
            yield return null;
            Assert.That(oldSource.ExecuteCount, Is.Zero);
            Assert.That(newSource.ExecuteCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator PM_UI_003_ViewSendsTypedCommandsAndRendersReadOnlySnapshot()
        {
            var source = new FakeSession(7);
            int newShiftCalls = 0;
            presenter = new HarnessPanel(document.rootVisualElement, source, () => newShiftCalls++);
            Submit(document.rootVisualElement.Q<Button>("open-settings"));
            yield return null;
            Assert.That(source.LastCommand, Is.EqualTo(HarnessCommand.OpenSettings));
            source.Publish(new HarnessSnapshot(7, 45, PauseReason.Settings | PauseReason.Manual, 3));
            Assert.That(presenter.IsModalOpen, Is.True);
            Assert.That(document.rootVisualElement.Q<Label>("status").text, Does.Contain("45"));
            Submit(document.rootVisualElement.Q<Button>("close-settings"));
            yield return null;
            Assert.That(source.LastCommand, Is.EqualTo(HarnessCommand.CloseSettings));
            source.Publish(new HarnessSnapshot(7, 45, PauseReason.Manual, 3));
            Submit(document.rootVisualElement.Q<Button>("new-shift"));
            yield return null;
            Assert.That(newShiftCalls, Is.EqualTo(1));
            Assert.That(source.Snapshot.PauseReasons, Is.EqualTo(PauseReason.Manual),
                "UI command must not directly mutate the source state.");
        }

        private static void Submit(Button button)
        {
            Assert.That(button, Is.Not.Null);
            // The real Button routes this native UI Toolkit event to its Clickable action.
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        [UnityTest]
        public IEnumerator PM_UI_004_SettingsOwnInputAndBackgroundCommandsStayInactive()
        {
            var source = new FakeSession(1);
            int newShiftCalls = 0;
            presenter = new HarnessPanel(document.rootVisualElement, source, () => newShiftCalls++);
            source.Publish(new HarnessSnapshot(1, 0, PauseReason.Settings, 0));
            Submit(document.rootVisualElement.Q<Button>("interact"));
            Submit(document.rootVisualElement.Q<Button>("new-shift"));
            yield return null;
            Assert.That(source.ExecuteCount, Is.Zero, "Modal window must block background keyboard submission as well as pointer input.");
            Assert.That(newShiftCalls, Is.Zero);
            Submit(document.rootVisualElement.Q<Button>("close-settings"));
            yield return null;
            Assert.That(source.LastCommand, Is.EqualTo(HarnessCommand.CloseSettings));
            source.Publish(new HarnessSnapshot(1, 0, PauseReason.None, 0));
            Submit(document.rootVisualElement.Q<Button>("interact"));
            yield return null;
            Assert.That(source.ExecuteCount, Is.EqualTo(2), "After closing, one close command plus one interact command are accepted.");
        }

        [UnityTest]
        public IEnumerator PM_UI_SYSTEM_005_EscapeCancelsOnlyLoaderThenPopupThenSettingsAndPreservesOtherPauseReasons()
        {
            using (var session = new RHK.Application.HarnessSession(1, new SilentAudio()))
            {
                presenter = new HarnessPanel(document.rootVisualElement, session, () => { });
                session.Execute(HarnessCommand.ToggleManualPause);
                session.Execute(HarnessCommand.LoseFocus);
                session.Execute(HarnessCommand.OpenSettings);
                presenter.Navigation.ShowPopup("owned", () => new ToolkitUiView("owned",
                    new VisualElement(), document.rootVisualElement.Q("popups-layer")));
                var operation = new TaskCompletionSource<bool>();
                var run = presenter.Loading.RunAsync("test operation", (token, progress) => operation.Task);
                PauseReason before = session.Snapshot.PauseReasons;
                Escape(document.rootVisualElement);
                Assert.That(presenter.Loading.IsRunning, Is.True);
                Assert.That(presenter.Navigation.PopupId, Is.EqualTo("owned"));
                Assert.That(presenter.Navigation.WindowCount, Is.EqualTo(1));
                Assert.That(session.Snapshot.PauseReasons, Is.EqualTo(before));
                operation.SetResult(true);
                for (int i = 0; i < 180 && !run.IsCompleted; i++) yield return null;
                Assert.That(run.IsCompleted, Is.True);
                Assert.That(run.GetAwaiter().GetResult().Outcome, Is.EqualTo(LoadOutcome.Cancelled));
                Escape(document.rootVisualElement);
                Assert.That(presenter.Navigation.PopupId, Is.Null);
                Assert.That(presenter.Navigation.WindowCount, Is.EqualTo(1));
                Assert.That(session.Snapshot.PauseReasons, Is.EqualTo(before));
                Escape(document.rootVisualElement);
                Assert.That(presenter.Navigation.WindowCount, Is.Zero);
                Assert.That(session.Snapshot.PauseReasons, Is.EqualTo(PauseReason.Manual | PauseReason.Focus));
            }
        }

        [UnityTest]
        public IEnumerator PM_UI_SYSTEM_006_DisposedPopupButtonCannotCloseAReplacementPopup()
        {
            presenter = new HarnessPanel(document.rootVisualElement, new FakeSession(1), () => { });
            Submit(document.rootVisualElement.Q<Button>("show-popup"));
            yield return null;
            var oldClose = document.rootVisualElement.Q<Button>("popup-close");
            Assert.That(oldClose, Is.Not.Null);
            Assert.That(presenter.Navigation.ClosePopup(), Is.True);
            Submit(document.rootVisualElement.Q<Button>("show-popup"));
            yield return null;
            var replacementClose = document.rootVisualElement.Q<Button>("popup-close");
            Assert.That(replacementClose, Is.Not.Null);
            Assert.That(replacementClose, Is.Not.SameAs(oldClose));
            Submit(oldClose);
            yield return null;
            Assert.That(presenter.Navigation.PopupId, Is.EqualTo("context"));
            Assert.That(document.rootVisualElement.Q<Button>("popup-close"), Is.SameAs(replacementClose));
            Submit(replacementClose);
            yield return null;
            Assert.That(presenter.Navigation.PopupId, Is.Null);
        }

        [UnityTest]
        public IEnumerator PM_UI_WEB_007_DiagnosticButtonsFinishRetryAndTransitionWhileScaledTimeIsStopped()
        {
            var source = new FakeSession(1);
            source.Publish(new HarnessSnapshot(1, 0, PauseReason.Manual, 0));
            presenter = new HarnessPanel(document.rootVisualElement, source, () => { });
            float previousScale = Time.timeScale;
            Time.timeScale = 0;
            try
            {
                Submit(document.rootVisualElement.Q<Button>("load-failure"));
                float deadline = Time.realtimeSinceStartup + 10;
                while (presenter.Loading.IsRunning && Time.realtimeSinceStartup < deadline) yield return null;
                yield return null; // Let the caller's awaited result update its view.
                Assert.That(presenter.Loading.IsRunning, Is.False);
                Assert.That(presenter.Loading.IsVisible, Is.True);
                Assert.That(presenter.Loading.Snapshot.Error, Is.Not.Null.And.Not.Empty);
                Assert.That(presenter.Navigation.ScreenId, Is.EqualTo("main"));
                Submit(document.rootVisualElement.Q<Button>("loading-retry"));
                deadline = Time.realtimeSinceStartup + 10;
                while (presenter.Loading.IsRunning && Time.realtimeSinceStartup < deadline) yield return null;
                yield return null;
                Assert.That(presenter.Loading.IsRunning, Is.False);
                Assert.That(presenter.Loading.IsVisible, Is.False);
                Assert.That(document.rootVisualElement.Q<Label>("diagnostic-result").text, Does.Contain("завершено"));
                Submit(document.rootVisualElement.Q<Button>("load-success"));
                deadline = Time.realtimeSinceStartup + 10;
                while (presenter.Loading.IsRunning && Time.realtimeSinceStartup < deadline) yield return null;
                yield return null;
                Assert.That(presenter.Loading.IsRunning, Is.False);
                Assert.That(presenter.Loading.IsVisible, Is.False);
                Assert.That(presenter.Navigation.ScreenId, Is.EqualTo("second"));
                Assert.That(source.ExecuteCount, Is.Zero, "Diagnostic loading must not issue pause or other game commands.");
                Assert.That(source.Snapshot.PauseReasons, Is.EqualTo(PauseReason.Manual));
            }
            finally { Time.timeScale = previousScale; }
        }

        private static void Escape(VisualElement root)
        {
            using (var key = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = KeyCode.Escape }))
            { key.target = root; root.SendEvent(key); }
        }

        private sealed class SilentAudio : IAudioCueSink { public void Play(AudioCue cue) { } }

        private sealed class FakeSession : IHarnessSession
        {
            private Action<HarnessSnapshot> changed;
            public int Generation { get; }
            public bool IsDisposed { get; private set; }
            public HarnessSnapshot Snapshot { get; private set; }
            public int ExecuteCount { get; private set; }
            public HarnessCommand LastCommand { get; private set; }
            public int SubscriptionCount => changed?.GetInvocationList().Length ?? 0;
            public event Action<HarnessSnapshot> Changed { add => changed += value; remove => changed -= value; }
            public FakeSession(int generation) { Generation = generation; Snapshot = new HarnessSnapshot(generation, 0, PauseReason.None, 0); }
            public void Execute(HarnessCommand command) { ExecuteCount++; LastCommand = command; }
            public void AdvanceTick() { throw new InvalidOperationException("UI must not run simulation."); }
            public void Publish(HarnessSnapshot snapshot) { Snapshot = snapshot; changed?.Invoke(snapshot); }
            public void Dispose() { IsDisposed = true; changed = null; }
        }
    }
}
