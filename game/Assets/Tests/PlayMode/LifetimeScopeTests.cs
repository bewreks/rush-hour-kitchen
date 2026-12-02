using System;
using System.Collections;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Bootstrap;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace RHK.Tests.PlayMode
{
    /// <summary>Exercises the real composition roots rather than a parallel test-only container.</summary>
    public sealed class LifetimeScopeTests
    {
        private GameObject appObject;
        private AppLifetimeScope app;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Assert.That(Resources.Load<UnityEngine.UIElements.PanelSettings>("HarnessPanelSettings"), Is.Not.Null,
                "Run G1ProjectSetup.Configure before PlayMode tests.");
            appObject = new GameObject("QA App Scope");
            appObject.SetActive(false);
            app = appObject.AddComponent<AppLifetimeScope>();
            app.AutoStart = false;
            appObject.SetActive(true);
            yield return null;
            Assert.That(app.Container, Is.Not.Null);
            Assert.That(app.CurrentCampaign, Is.Null);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (app != null) app.DisposeCampaign();
            if (appObject != null) UnityEngine.Object.Destroy(appObject);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator PM_SCOPE_001_RecreateDisposesOldStateAndPreservesAppAdapters()
        {
            CampaignLifetimeScope campaign = app.CreateCampaign();
            Assert.That(app.CreateCampaign(), Is.SameAs(campaign), "CreateCampaign must not duplicate a live campaign.");
            ShiftLifetimeScope first = campaign.StartNewShift();
            IHarnessSession oldSession = first.Session;
            IAudioCueSink sharedAudio = first.Container.Resolve<IAudioCueSink>();
            oldSession.Execute(HarnessCommand.Interact);
            ShiftLifetimeScope second = campaign.RecreateShift();
            IHarnessSession newSession = second.Session;
            Assert.That(oldSession.IsDisposed, Is.True);
            Assert.That(newSession, Is.Not.SameAs(oldSession));
            Assert.That(newSession.Generation, Is.GreaterThan(oldSession.Generation));
            Assert.That(newSession.Snapshot.InteractionCount, Is.Zero);
            Assert.That(second.Container.Resolve<IAudioCueSink>(), Is.SameAs(sharedAudio), "App adapter identity survives a Shift replacement.");
            Assert.Throws<ObjectDisposedException>(() => oldSession.Execute(HarnessCommand.Interact));
            Assert.That(newSession.Snapshot.InteractionCount, Is.Zero);
            yield return null;
            yield return null;
            Assert.That(first == null, Is.True, "Disposed Shift GameObject must be destroyed, not only its container.");
            Assert.That(campaign.CurrentShift, Is.SameAs(second));
        }

        [UnityTest]
        public IEnumerator PM_SCOPE_002_DisposeCampaignReleasesShiftAndCanStartFresh()
        {
            CampaignLifetimeScope firstCampaign = app.CreateCampaign();
            ShiftLifetimeScope oldShift = firstCampaign.StartNewShift();
            IHarnessSession oldSession = oldShift.Session;
            app.DisposeCampaign();
            Assert.That(app.CurrentCampaign, Is.Null);
            Assert.That(oldSession.IsDisposed, Is.True);
            app.DisposeCampaign();
            CampaignLifetimeScope replacement = app.CreateCampaign();
            ShiftLifetimeScope newShift = replacement.StartNewShift();
            Assert.That(replacement, Is.Not.SameAs(firstCampaign));
            Assert.That(newShift.Session.IsDisposed, Is.False);
            Assert.That(newShift.Session.Snapshot.InteractionCount, Is.Zero);
            yield return null;
            yield return null;
            Assert.That(firstCampaign == null, Is.True);
            Assert.That(oldShift == null, Is.True);
            Assert.That(app.CurrentCampaign, Is.SameAs(replacement));
        }

        [UnityTest]
        public IEnumerator PM_SCOPE_003_TenShiftReplacementsDoNotLeaveOldSessionsAlive()
        {
            CampaignLifetimeScope campaign = app.CreateCampaign();
            IHarnessSession previous = campaign.StartNewShift().Session;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                IHarnessSession current = campaign.RecreateShift().Session;
                Assert.That(previous.IsDisposed, Is.True);
                Assert.That(current.IsDisposed, Is.False);
                previous = current;
                yield return null;
            }
            campaign.EndShift();
            Assert.That(previous.IsDisposed, Is.True);
            Assert.That(campaign.CurrentShift, Is.Null);
            yield return null;
            yield return null;
            Assert.That(appObject.GetComponentsInChildren<ShiftLifetimeScope>(true), Is.Empty);
        }
    }
}
