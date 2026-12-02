using System;
using System.Collections;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.UI;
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
