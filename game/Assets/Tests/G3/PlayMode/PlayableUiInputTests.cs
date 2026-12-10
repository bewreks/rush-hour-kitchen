using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using RHK.UI;

namespace RHK.Tests.G3
{
    public sealed class PlayableUiInputTests : InputTestFixture
    {
        private GameObject uiObject;
        private PanelSettings settings;
        private GamePanel panel;
        private PlayableInputRouter router;
        public override void TearDown()
        {
            router?.Dispose(); panel?.Dispose();
            if (uiObject != null) UnityEngine.Object.DestroyImmediate(uiObject);
            if (settings != null) UnityEngine.Object.DestroyImmediate(settings);
            base.TearDown();
        }
        [UnityTest] public IEnumerator G3_UI_INPUT_001_SpaceSubmittingFocusedStartCannotAlsoPauseTheNewServicePage()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>(); InputSystem.AddDevice<Mouse>();
            var source = new Source(); var audio = new Audio();
            settings = ScriptableObject.CreateInstance<PanelSettings>(); settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            uiObject = new GameObject("QA native submit ownership"); uiObject.SetActive(false);
            var document = uiObject.AddComponent<UIDocument>(); document.panelSettings = settings;
            document.visualTreeAsset = Resources.Load<VisualTreeAsset>("GameRoot"); uiObject.SetActive(true); yield return null;
            panel = new GamePanel(document.rootVisualElement, source, audio, () => { }, () => { });
            router = new PlayableInputRouter(source, panel, new NoWorld(), new NoCamera());
            var start = document.rootVisualElement.Q<Button>("start-shift");
            Assert.That(start.enabledInHierarchy, Is.True); start.Focus(); yield return null;
            Assert.That(document.rootVisualElement.focusController.focusedElement, Is.SameAs(start));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); InputSystem.Update();
            Diagnose("before-submit", document, keyboard);
            Assert.That(keyboard.spaceKey.isPressed, Is.True);
            // Native Toolkit submit plus the same physical InputSystem edge. This checks
            // explicit presenter/router ownership, not OS event-provider scheduling.
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = start; start.SendEvent(submit); }
            Assert.That(source.Snapshot.Page, Is.EqualTo(GamePage.Service));
            Diagnose("after-submit", document, keyboard);
            router.Poll();
            CollectionAssert.AreEqual(new[] { GameActionKind.Start }, source.Actions);
            Assert.That(source.Snapshot.Shift.PauseReasons, Is.EqualTo(PauseReason.None));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState()); InputSystem.Update(); router.Poll();
            Diagnose("released-before-yield", document, keyboard);
            yield return null;
            Diagnose("after-yield", document, keyboard);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); InputSystem.Update();
            Diagnose("fresh-space", document, keyboard); router.Poll();
            CollectionAssert.AreEqual(new[] { GameActionKind.Start, GameActionKind.TogglePause }, source.Actions,
                "A fresh later Space still belongs to active pause after the submit was consumed.");
        }
        private void Diagnose(string stage, UIDocument document, Keyboard keyboard)
        {
            var focused = document.rootVisualElement.focusController.focusedElement as VisualElement;
            var action = InputSystem.ListEnabledActions().Single(a => a.actionMap?.name == "PlayableKitchen" && a.name == "Pause");
            Debug.Log("G3_UI_INPUT_DIAG " + stage + " frame=" + Time.frameCount + " focus=" + (focused == null ? "null" : focused.GetType().Name + "/" + focused.name)
                + " attached=" + (focused?.panel != null) + " parent=" + focused?.parent?.name + " captured=" + panel.IsKeyboardCaptured
                + " key=" + keyboard.spaceKey.isPressed + " keyEdge=" + keyboard.spaceKey.wasPressedThisFrame
                + " action=" + action.ReadValue<float>() + " actionEdge=" + action.WasPressedThisFrame());
        }
        private sealed class Source : IPlayableSession
        {
            public readonly List<GameActionKind> Actions = new List<GameActionKind>();
            public GameSnapshot Snapshot { get; private set; } = GamePanelTests.Data(GamePage.Kitchen);
            public event Action<GameSnapshot> Changed;
            public CommandResult Execute(GameAction action)
            {
                Actions.Add(action.Kind);
                if (action.Kind == GameActionKind.Start) { Snapshot = GamePanelTests.Data(GamePage.Service); Changed?.Invoke(Snapshot); }
                return new CommandResult(FailureCode.None);
            }
            public int AdvanceElapsedMilliseconds(long elapsed) => throw new InvalidOperationException();
            public PlacementPreview PreviewPlacement(string id, Cell anchor, int rotation) => throw new InvalidOperationException();
            public IPlayableSession CreateRetry() => throw new InvalidOperationException(); public void Dispose() { }
        }
        private sealed class NoWorld : IPlayfieldInteraction
        {
            public void SetPlacementTarget(string stationId,int rotation){}
            public bool TryGetCell(float x, float y, out Cell cell) { cell = default; return false; }
            public bool TryProjectFloorCell(float x,float y,out Cell cell){cell=default;return false;}
            public string PickStation(float x, float y) => null; public void ShowPreview(PlacementPreview preview) { } public void ClearPreview() { }
        }
        private sealed class NoCamera : ICameraNavigation { public void Navigate(float x, float y, float zoom) { } }
        private sealed class Audio : IGameAudio
        {
            public bool IsReady => true; public float MusicLevel => 1; public float SfxLevel => 1;
            public Task PrepareAsync(CancellationToken token, IProgress<float?> progress = null) => Task.CompletedTask;
            public void SetServiceMusic(int activeOrders, float closingProgress) { }
            public void SetStage(GameAudioStage stage) { } public void Play(string cue) { } public void SetLevels(float music, float sfx) { }
            public void SetSuspended(bool suspended) { } public void StopShiftEffects() { } public void Dispose() { }
        }
    }
}
