using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.UI;
using RHK.UI.Navigation;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RHK.Tests.PlayMode
{
    public sealed class ToolkitUiSystemTests
    {
        private GameObject uiObject;
        private PanelSettings settings;
        private UIDocument document;
        private ToolkitUiHost host;
        private UiNavigationManager navigation;
        private UiLoadingManager loading;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            uiObject = new GameObject("QA reusable UI host");
            uiObject.SetActive(false);
            document = uiObject.AddComponent<UIDocument>();
            document.panelSettings = settings;
            uiObject.SetActive(true);
            yield return null;
            host = new ToolkitUiHost(document.rootVisualElement);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            loading?.Dispose(); navigation?.Dispose(); host?.Dispose();
            loading = null; navigation = null; host = null;
            if (uiObject != null) UnityEngine.Object.Destroy(uiObject);
            if (settings != null) UnityEngine.Object.Destroy(settings);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PM_UI_SYSTEM_001_NestedRealViewsDisableBackgroundAndRestoreExactFocus()
        {
            navigation = new UiNavigationManager();
            var screen = new VisualElement();
            screen.Add(new Button { text = "first" });
            var chosen = new Button { text = "chosen screen action" };
            screen.Add(chosen);
            navigation.ShowScreen("screen", () => new ToolkitUiView("screen", screen, host.Screens));
            chosen.Focus();
            yield return null;
            Assert.That(document.rootVisualElement.focusController.focusedElement, Is.SameAs(chosen));
            var modal = new VisualElement();
            var modalButton = new Button { text = "modal action" }; modal.Add(modalButton);
            navigation.PushWindow("modal", () => new ToolkitUiView("modal", modal, host.Windows));
            yield return null;
            Assert.That(screen.enabledInHierarchy, Is.False);
            Assert.That(document.rootVisualElement.focusController.focusedElement, Is.SameAs(modalButton));
            var popup = new VisualElement(); popup.Add(new Button { text = "confirm" });
            navigation.ShowPopup("popup", () => new ToolkitUiView("popup", popup, host.Popups));
            yield return null;
            Assert.That(modal.enabledInHierarchy, Is.False);
            Assert.That(popup.enabledInHierarchy, Is.True);
            navigation.HandleEscape();
            yield return null;
            Assert.That(modal.enabledInHierarchy, Is.True);
            Assert.That(popup.parent, Is.Null);
            Assert.That(navigation.WindowCount, Is.EqualTo(1));
            Assert.That(document.rootVisualElement.focusController.focusedElement, Is.SameAs(modalButton));
            navigation.HandleEscape();
            yield return null;
            Assert.That(screen.enabledInHierarchy, Is.True);
            Assert.That(document.rootVisualElement.focusController.focusedElement, Is.SameAs(chosen));
        }

        [UnityTest]
        public IEnumerator PM_UI_SYSTEM_002_WorkerProgressAndCompletionReachRealToolkitOnlyOnOwnerThread()
        {
            int owner = Thread.CurrentThread.ManagedThreadId;
            var toolkit = new ToolkitLoadingView(host.Loading, () => loading.Cancel(), () => { }, () => { });
            var probe = new ThreadRecordingView(toolkit);
            loading = new UiLoadingManager(probe, SynchronizationContext.Current);
            navigation = new UiNavigationManager(() => loading.IsVisible);
            loading.Changed += navigation.RefreshInputState;
            var screen = new VisualElement(); screen.Add(new Button());
            navigation.ShowScreen("screen", () => new ToolkitUiView("screen", screen, host.Screens));
            var completion = new TaskCompletionSource<bool>();
            IProgress<LoadProgress> reports = null;
            var run = loading.RunAsync("worker asset", (ct, progress) => { reports = progress; return completion.Task; });
            Assert.That(screen.enabledInHierarchy, Is.False);
            Assert.That(navigation.IsWorldInputBlocked, Is.True);
            var worker = Task.Run(() => reports.Report(new LoadProgress(.6f)));
            for (int i = 0; i < 180 && (!worker.IsCompleted || probe.Last.Progress != .6f); i++) yield return null;
            Assert.That(worker.IsCompleted, Is.True);
            Assert.That(probe.Last.Progress, Is.EqualTo(.6f));
            Assert.That(document.rootVisualElement.Q<ProgressBar>("loading-progress").value, Is.EqualTo(60).Within(.001f));
            var finish = Task.Run(() => completion.TrySetResult(true));
            for (int i = 0; i < 180 && !run.IsCompleted; i++) yield return null;
            Assert.That(run.IsCompleted, Is.True, "Completion must return to the owning Unity context.");
            Assert.That(run.GetAwaiter().GetResult().Outcome, Is.EqualTo(LoadOutcome.Success));
            Assert.That(screen.enabledInHierarchy, Is.True);
            foreach (int thread in probe.Threads) Assert.That(thread, Is.EqualTo(owner));
            Assert.That(document.rootVisualElement.Q("loading-overlay").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(finish.IsFaulted, Is.False);
        }

        [UnityTest]
        public IEnumerator PM_UI_SYSTEM_003_TenLoadingViewLifetimesDoNotRetainButtonCallbacks()
        {
            int cancels = 0;
            for (int cycle = 0; cycle < 10; cycle++)
            {
                var view = new ToolkitLoadingView(host.Loading, () => cancels++, () => { }, () => { });
                view.Render(new LoadingSnapshot(true, true, false, "load", null, null));
                var button = host.Loading.Q<Button>("loading-cancel");
                Submit(button);
                yield return null;
                Assert.That(cancels, Is.EqualTo(cycle + 1));
                view.Dispose(); view.Dispose();
                Submit(button);
                yield return null;
                Assert.That(cancels, Is.EqualTo(cycle + 1));
                Assert.That(host.Loading.childCount, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator PM_UI_SYSTEM_004_DisposedLoaderCannotTouchNewRealUiAfterLateWorkerReport()
        {
            var completion = new TaskCompletionSource<bool>();
            IProgress<LoadProgress> reports = null;
            CancellationToken token = default;
            loading = new UiLoadingManager(new ToolkitLoadingView(host.Loading, () => { }, () => { }, () => { }));
            var oldRun = loading.RunAsync("old", (ct, progress) => { token = ct; reports = progress; return completion.Task; });
            loading.Dispose();
            Assert.That(token.IsCancellationRequested, Is.True);
            loading = new UiLoadingManager(new ToolkitLoadingView(host.Loading, () => { }, () => { }, () => { }));
            var nextCompletion = new TaskCompletionSource<bool>();
            var nextRun = loading.RunAsync("replacement", (ct, progress) => nextCompletion.Task);
            var late = Task.Run(() => { reports.Report(new LoadProgress(.99f)); completion.TrySetResult(true); });
            for (int i = 0; i < 180 && !oldRun.IsCompleted; i++) yield return null;
            Assert.That(oldRun.IsCompleted, Is.True);
            Assert.That(late.IsFaulted, Is.False);
            Assert.That(host.Loading.Q<Label>("loading-title").text, Is.EqualTo("replacement"));
            Assert.That(host.Loading.Q<ProgressBar>("loading-progress").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(loading.IsRunning, Is.True);
            nextCompletion.TrySetResult(true);
            for (int i = 0; i < 180 && !nextRun.IsCompleted; i++) yield return null;
            Assert.That(nextRun.IsCompleted, Is.True);
        }

        private static void Submit(Button button)
        {
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = button; button.SendEvent(submit); }
        }
        private sealed class ThreadRecordingView : IUiLoadingView
        {
            private readonly IUiLoadingView inner;
            public readonly List<int> Threads = new List<int>();
            public LoadingSnapshot Last;
            public ThreadRecordingView(IUiLoadingView inner) { this.inner = inner; }
            public void Render(LoadingSnapshot snapshot)
            { Threads.Add(Thread.CurrentThread.ManagedThreadId); Last = snapshot; inner.Render(snapshot); }
            public void Dispose() { inner.Dispose(); }
        }
    }
}
