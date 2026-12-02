using System;
using System.Collections.Generic;
using NUnit.Framework;
using RHK.UI.Navigation;

namespace RHK.Tests.EditMode
{
    public sealed class UiNavigationTests
    {
        [Test]
        public void NAV_001_ScreenTransitionCommitsOnlyAfterCandidateMountSucceeds()
        {
            using (var nav = new UiNavigationManager())
            {
                var old = new ProbeView("old");
                Assert.That(nav.ShowScreen(old.Id, () => old), Is.True);
                var failing = new ProbeView("broken") { OnMount = () => throw new InvalidOperationException("failed mount") };
                Assert.Throws<InvalidOperationException>(() => nav.ShowScreen(failing.Id, () => failing));
                Assert.That(nav.ScreenId, Is.EqualTo(old.Id));
                Assert.That(old.Interactive, Is.True);
                Assert.That(old.Disposals, Is.Zero);
                Assert.That(failing.Disposals, Is.EqualTo(1));
                Assert.Throws<ArgumentException>(() => nav.ShowScreen("throwing factory", () => throw new ArgumentException()));
                Assert.That(nav.ScreenId, Is.EqualTo(old.Id));
                var next = new ProbeView("next") { OnMount = () => Assert.That(old.Disposals, Is.Zero) };
                Assert.That(nav.ShowScreen(next.Id, () => next), Is.True);
                Assert.That(old.Disposals, Is.EqualTo(1));
                Assert.That(next.Interactive, Is.True);
                Assert.That(nav.ScreenId, Is.EqualTo(next.Id));
            }
        }

        [Test]
        public void NAV_002_DuplicateAndReentrantCommandsDoNotCreateUnownedViews()
        {
            using (var nav = new UiNavigationManager())
            {
                var screen = new ProbeView("screen");
                int factories = 0;
                screen.OnMount = () =>
                {
                    Assert.That(nav.IsMutating, Is.True);
                    Assert.That(nav.ShowScreen("nested", () => { factories++; return new ProbeView("nested"); }), Is.False);
                };
                Assert.That(nav.ShowScreen(screen.Id, () => screen), Is.True);
                Assert.That(nav.ShowScreen(screen.Id, () => { factories++; return screen; }), Is.False);
                Assert.That(nav.IsMutating, Is.False);
                Assert.That(factories, Is.Zero);
                Assert.That(nav.ScreenId, Is.EqualTo(screen.Id));
            }
        }

        [Test]
        public void NAV_003_EscapeClosesOnlyTopWindowAndRestoresPriorFocus()
        {
            using (var nav = new UiNavigationManager())
            {
                var screen = new ProbeView("screen");
                var lower = new ProbeView("lower");
                var upper = new ProbeView("upper");
                nav.ShowScreen(screen.Id, () => screen);
                nav.PushWindow(lower.Id, () => lower);
                nav.PushWindow(upper.Id, () => upper);
                Assert.That(screen.Interactive, Is.False);
                Assert.That(lower.Interactive, Is.False);
                Assert.That(upper.Interactive, Is.True);
                Assert.That(nav.IsWorldInputBlocked, Is.True);
                Assert.That(nav.HandleEscape(), Is.True);
                Assert.That(upper.Disposals, Is.EqualTo(1));
                Assert.That(nav.WindowCount, Is.EqualTo(1));
                Assert.That(nav.TopWindowId, Is.EqualTo(lower.Id));
                Assert.That(lower.Interactive, Is.True);
                Assert.That(lower.FocusRestores, Is.EqualTo(1));
                Assert.That(screen.Interactive, Is.False);
                Assert.That(nav.HandleEscape(), Is.True);
                Assert.That(screen.Interactive, Is.True);
                Assert.That(screen.FocusRestores, Is.EqualTo(1));
                Assert.That(nav.IsWorldInputBlocked, Is.False);
                Assert.That(nav.HandleEscape(), Is.False);
            }
        }

        [Test]
        public void NAV_004_PopupBelongsToTopModalAndEscapeClosesOnlyOneLayer()
        {
            using (var nav = new UiNavigationManager())
            {
                var screen = new ProbeView("screen");
                var modal = new ProbeView("window");
                var popup = new ProbeView("popup");
                nav.ShowScreen(screen.Id, () => screen);
                nav.PushWindow(modal.Id, () => modal);
                Assert.That(nav.ShowPopup(popup.Id, () => popup), Is.True);
                Assert.That(modal.Interactive, Is.False);
                Assert.That(screen.Interactive, Is.False);
                Assert.That(popup.Interactive, Is.True);
                Assert.That(nav.PushWindow("another", () => throw new Exception("must not construct")), Is.False);
                Assert.That(nav.ShowScreen("other", () => throw new Exception("must not construct")), Is.False);
                Assert.That(nav.HandleEscape(), Is.True);
                Assert.That(popup.Disposals, Is.EqualTo(1));
                Assert.That(nav.WindowCount, Is.EqualTo(1));
                Assert.That(modal.Interactive, Is.True);
                Assert.That(modal.FocusRestores, Is.EqualTo(1));
                Assert.That(screen.Interactive, Is.False);
                var ownedPopup = new ProbeView("owned");
                nav.ShowPopup(ownedPopup.Id, () => ownedPopup);
                Assert.That(nav.CloseTopWindow(), Is.True);
                Assert.That(ownedPopup.Disposals, Is.EqualTo(1));
                Assert.That(nav.PopupId, Is.Null);
                Assert.That(screen.Interactive, Is.True);
                Assert.That(nav.IsWorldInputBlocked, Is.False);
            }
        }
        [Test]
        public void NAV_005_NotificationAndTooltipArePassiveAndReplacementDisposesOldViews()
        {
            using (var nav = new UiNavigationManager())
            {
                var screen = new ProbeView("screen");
                nav.ShowScreen(screen.Id, () => screen);
                var note = new ProbeView("note");
                var replacement = new ProbeView("replacement");
                nav.ShowTransient(UiTransientKind.Notification, note.Id, () => note);
                nav.ShowTransient(UiTransientKind.Tooltip, "tip", () => new ProbeView("tip"));
                Assert.That(nav.IsWorldInputBlocked, Is.False);
                Assert.That(screen.Interactive, Is.True);
                nav.ShowTransient(UiTransientKind.Notification, replacement.Id, () => replacement);
                Assert.That(note.Disposals, Is.EqualTo(1));
                Assert.That(nav.DismissTransient(UiTransientKind.Notification), Is.True);
                Assert.That(replacement.Disposals, Is.EqualTo(1));
                Assert.That(nav.DismissTransient(UiTransientKind.Notification), Is.False);
                Assert.That(nav.IsWorldInputBlocked, Is.False);
            }
        }

        [Test]
        public void NAV_006_LoadingOwnsInputAndRejectsNavigationUntilItExits()
        {
            bool loading = false;
            using (var nav = new UiNavigationManager(() => loading))
            {
                nav.ShowScreen("screen", () => new ProbeView("screen"));
                loading = true;
                Assert.That(nav.IsWorldInputBlocked, Is.True);
                Assert.That(nav.ShowScreen("other", () => throw new Exception()), Is.False);
                Assert.That(nav.PushWindow("window", () => throw new Exception()), Is.False);
                Assert.That(nav.ShowPopup("popup", () => throw new Exception()), Is.False);
                Assert.That(nav.HandleEscape(), Is.False, "Coordinator must offer Escape to loader, not mutate navigation.");
                loading = false;
                Assert.That(nav.IsWorldInputBlocked, Is.False);
                Assert.That(nav.PushWindow("window", () => new ProbeView("window")), Is.True);
            }
        }

        [Test]
        public void NAV_007_TenLifetimesDisposeEveryOwnedViewExactlyOnce()
        {
            for (int cycle = 0; cycle < 10; cycle++)
            {
                var views = new List<ProbeView>();
                var nav = new UiNavigationManager();
                Func<string, ProbeView> create = id => { var view = new ProbeView(id); views.Add(view); return view; };
                nav.ShowScreen("screen", () => create("screen"));
                nav.PushWindow("window", () => create("window"));
                nav.ShowTransient(UiTransientKind.Notification, "note", () => create("note"));
                nav.Dispose(); nav.Dispose();
                foreach (var view in views) Assert.That(view.Disposals, Is.EqualTo(1));
            }
        }

        [Test]
        public void NAV_008_WindowBoundRejectsOverflowWithoutInvokingItsFactory()
        {
            using (var nav = new UiNavigationManager())
            {
                nav.ShowScreen("screen", () => new ProbeView("screen"));
                for (int i = 0; i < 8; i++)
                {
                    string id = "window" + i;
                    Assert.That(nav.PushWindow(id, () => new ProbeView(id)), Is.True);
                }
                Assert.That(nav.PushWindow("overflow", () => throw new Exception()), Is.False);
                Assert.That(nav.WindowCount, Is.EqualTo(8));
                for (int i = 0; i < 8; i++) Assert.That(nav.HandleEscape(), Is.True);
                Assert.That(nav.WindowCount, Is.Zero);
            }
        }

        [Test]
        public void NAV_009_DisposeInsideFactoryCannotLeaveAnAdmittedViewAlive()
        {
            var nav = new UiNavigationManager();
            var old = new ProbeView("old");
            var candidate = new ProbeView("candidate");
            nav.ShowScreen(old.Id, () => old);
            nav.ShowScreen(candidate.Id, () => { nav.Dispose(); return candidate; });
            Assert.That(old.Disposals, Is.EqualTo(1));
            Assert.That(candidate.Disposals, Is.EqualTo(1));
            nav.Dispose();
            Assert.That(candidate.Disposals, Is.EqualTo(1));
            Assert.Throws<ObjectDisposedException>(() => nav.ShowScreen("late", () => new ProbeView("late")));
        }

        private sealed class ProbeView : IUiView
        {
            public string Id { get; }
            public bool Interactive;
            public int Disposals, FocusRestores;
            public Action OnMount;
            public ProbeView(string id) { Id = id; }
            public void Mount() { OnMount?.Invoke(); }
            public void SetInteractive(bool value) { Interactive = value; }
            public void Focus() { }
            public Action CaptureFocus() => () => FocusRestores++;
            public void Dispose() { Disposals++; }
        }
    }
}

