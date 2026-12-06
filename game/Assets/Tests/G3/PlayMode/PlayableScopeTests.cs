using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Bootstrap;
using RHK.Core;
using RHK.Presentation;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace RHK.Tests.G3
{
    public sealed class PlayableScopeTests
    {
        private GameObject appObject, cameraObject;
        private GameAppLifetimeScope app;
        private AudioSpy audio;
        private PlayableSceneAssets ownedAssets;
        [UnitySetUp] public IEnumerator Setup()
        {
            cameraObject = new GameObject("QA playable camera"); var camera = cameraObject.AddComponent<Camera>();
            var rig = cameraObject.AddComponent<CinemachineCamera>();
            appObject = new GameObject("QA playable app"); appObject.SetActive(false);
            app = appObject.AddComponent<GameAppLifetimeScope>(); app.AutoStart = false;
            var imported = Resources.Load<PlayableSceneAssets>("PlayableSceneAssets"); Assert.That(imported, Is.Not.Null);
            ownedAssets = UnityEngine.Object.Instantiate(imported); app.Assets = ownedAssets;
            app.SceneCamera = camera; app.Rig = rig; audio = new AudioSpy(); app.AudioOverride = audio;
            appObject.SetActive(true); yield return null; yield return null;
            Assert.That(app.Container, Is.Not.Null); Assert.That(app.CurrentCampaign, Is.Null);
            app.NewCampaign(GamePage.Menu); yield return null; yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (app != null) app.Dispose();
            if (appObject != null) UnityEngine.Object.Destroy(appObject);
            if (cameraObject != null) UnityEngine.Object.Destroy(cameraObject);
            if (ownedAssets != null) UnityEngine.Object.Destroy(ownedAssets);
            yield return null; yield return null;
        }
        [UnityTest] public IEnumerator G3_SCOPE_001_TenRealShiftReplacementsDestroyOldWorldAndCannotAcceptOldCommands()
        {
            var campaign = app.CurrentCampaign;
            for (int i = 0; i < 10; i++)
            {
                var shift = campaign.CurrentShift; var oldSession = shift.Session;
                var loop = shift.Container.Resolve<GameLoop>(); Assert.That(loop.Ui, Is.Not.Null); Assert.That(loop.World, Is.Not.Null);
                var world = loop.World.Root.gameObject; int stopped = audio.Stops;
                var oldAttempt = oldSession.Snapshot.Shift.AttemptId;
                campaign.Retry(); yield return null; yield return null;
                var next = campaign.CurrentShift;
                Assert.That(next, Is.Not.SameAs(shift)); Assert.That(next.Session.Snapshot.Shift.AttemptId, Is.GreaterThan(oldAttempt));
                Assert.That(oldSession.Execute(new GameAction(GameActionKind.ToggleRecipe, "salad")).Failure, Is.EqualTo(FailureCode.Disposed));
                Assert.That(oldSession.AdvanceElapsedMilliseconds(100000), Is.Zero);
                Assert.That(world == null, Is.True); Assert.That(audio.Stops, Is.EqualTo(stopped + 1));
                Assert.That(next.GetComponentsInChildren<UnityEngine.UIElements.UIDocument>(true).Length, Is.EqualTo(1));
                Assert.That(next.Session.Snapshot.Shift.Money, Is.EqualTo(220));
                Assert.That(next.Session.Snapshot.DraftMenu.Count, Is.EqualTo(3));
            }
        }
        [UnityTest] public IEnumerator G3_SCOPE_002_EndCampaignCancelsLoadingAndLateAudioCompletionCannotReviveScopes()
        {
            var shift = app.CurrentCampaign.CurrentShift; var loop = shift.Container.Resolve<GameLoop>();
            var world = loop.World.Root.gameObject; var session = shift.Session;
            var completion = new TaskCompletionSource<bool>(); CancellationToken token = default;
            var task = loop.Ui.Loading.RunAsync("QA pending owned work", (ct, progress) => { token = ct; return completion.Task; });
            Assert.That(loop.Ui.Loading.IsRunning, Is.True);
            app.EndCampaign(); Assert.That(token.IsCancellationRequested, Is.True);
            completion.SetResult(true); yield return null; yield return null;
            Assert.That(task.IsCompleted, Is.True); Assert.That(app.CurrentCampaign, Is.Null);
            Assert.That(world == null, Is.True);
            Assert.That(session.Execute(new GameAction(GameActionKind.Start)).Failure, Is.EqualTo(FailureCode.Disposed));
            app.NewCampaign(GamePage.Menu); yield return null; yield return null;
            Assert.That(app.CurrentCampaign.CurrentShift.Session.Snapshot.Page, Is.EqualTo(GamePage.Menu));
            Assert.That(app.CurrentCampaign.CurrentShift.Session.Snapshot.Shift.Money, Is.EqualTo(220));
        }
        [UnityTest] public IEnumerator G3_SCOPE_003_FailedRealAuthoringCandidateRetainsOldCampaignShiftBindingsAndAudio()
        {
            var campaign = app.CurrentCampaign; var shift = campaign.CurrentShift; var session = shift.Session;
            var loop = shift.Container.Resolve<GameLoop>(); var world = loop.World.Root.gameObject;
            long attempt = session.Snapshot.Shift.AttemptId; int stops = audio.Stops;
            var fridge = ownedAssets.fridge; ownedAssets.fridge = null;
            Assert.Throws<InvalidOperationException>(() => app.NewCampaign(GamePage.Menu));
            yield return null; yield return null;
            Assert.That(app.CurrentCampaign, Is.SameAs(campaign)); Assert.That(campaign.CurrentShift, Is.SameAs(shift));
            Assert.That(session.Snapshot.Shift.AttemptId, Is.EqualTo(attempt)); Assert.That(world != null, Is.True);
            Assert.That(audio.Stops, Is.EqualTo(stops), "An unactivated candidate cannot stop the live shift's effects.");
            Assert.That(app.GetComponentsInChildren<GameCampaignLifetimeScope>(true).Length, Is.EqualTo(1));
            Assert.Throws<InvalidOperationException>(() => campaign.Retry());
            yield return null; yield return null;
            Assert.That(campaign.CurrentShift, Is.SameAs(shift)); Assert.That(audio.Stops, Is.EqualTo(stops));
            Assert.That(app.GetComponentsInChildren<GameShiftLifetimeScope>(true).Length, Is.EqualTo(1));
            Assert.That(shift.GetComponentsInChildren<UnityEngine.UIElements.UIDocument>(true).Length, Is.EqualTo(1));
            var oldDocument = shift.GetComponentInChildren<UnityEngine.UIElements.UIDocument>(true);
            var oldButton = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(oldDocument.rootVisualElement, "recipe-salad");
            Assert.That(oldButton, Is.Not.Null); Assert.That(oldButton.enabledInHierarchy, Is.True);
            using (var submit = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled())
            { submit.target = oldButton; oldButton.SendEvent(submit); }
            Assert.That(session.Snapshot.DraftMenu.Count, Is.EqualTo(2), "Old command bindings remain usable after rollback.");
            ownedAssets.fridge = fridge;
            campaign.Retry(); yield return null; yield return null;
            Assert.That(campaign.CurrentShift, Is.Not.SameAs(shift));
            Assert.That(campaign.CurrentShift.Session.Snapshot.Shift.AttemptId, Is.GreaterThan(attempt));
            Assert.That(world == null, Is.True); Assert.That(audio.Stops, Is.EqualTo(stops + 1));
        }
        private sealed class AudioSpy : IGameAudio
        {
            public int Stops;
            public bool IsReady => true; public float MusicLevel => .5f; public float SfxLevel => .5f;
            public Task PrepareAsync(CancellationToken token, IProgress<float?> progress = null) => Task.CompletedTask;
            public void SetServiceMusic(int activeOrders, float closingProgress) { }
            public void SetStage(GameAudioStage stage) { } public void Play(string cue) { }
            public void SetLevels(float music, float sfx) { } public void SetSuspended(bool suspended) { }
            public void StopShiftEffects() => Stops++; public void Dispose() { }
        }
    }
}
