using System;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RHK.Tests.PlayMode
{
    /// <summary>Feeds actual Input System devices through the adapter, with replaceable UI/camera ports.</summary>
    public sealed class InputRoutingTests : InputTestFixture
    {
        private Mouse mouse;
        private Keyboard keyboard;
        private FakeGate gate;
        private CameraSpy camera;
        private HarnessSession session;
        private HarnessInputRouter router;

        public override void Setup()
        {
            base.Setup();
            mouse = InputSystem.AddDevice<Mouse>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            gate = new FakeGate(); camera = new CameraSpy();
            session = new HarnessSession(1, new SilentAudio());
            router = new HarnessInputRouter(gate, session, camera);
        }

        public override void TearDown()
        {
            router?.Dispose(); session?.Dispose();
            base.TearDown();
        }

        [Test]
        public void PM_INPUT_001_CameraRequiresKitchenAndNoHigherPriorityOwner()
        {
            for (int mask = 0; mask < 16; mask++)
            {
                bool ui = (mask & 1) != 0, modal = (mask & 2) != 0;
                bool drag = (mask & 4) != 0, kitchen = (mask & 8) != 0;
                bool permitted = InputRoutingPolicy.CanCameraNavigate(new InputContext(ui, modal, drag, kitchen));
                Assert.That(permitted, Is.EqualTo(kitchen && !ui && !modal && !drag), "Context mask " + mask);
            }
        }

        [Test]
        public void PM_INPUT_002_FirstRightClickPansWithoutPriorHover()
        {
            MouseFrame(true, new Vector2(8, -3));
            Assert.That(camera.LastPan, Is.EqualTo(new Vector2(8, -3)));
        }

        [Test]
        public void PM_INPUT_003_UIOrModalOrStationDragBlocksCameraAndScroll()
        {
            foreach (Action block in new Action[] { () => gate.OverUI = true,
                () => gate.Modal = true, () => gate.Dragging = true })
            {
                gate.OverUI = gate.Modal = gate.Dragging = false;
                MouseFrame(false, Vector2.zero);
                block();
                MouseFrame(true, new Vector2(4, 5), 120);
                Assert.That(camera.LastPan, Is.EqualTo(Vector2.zero));
                Assert.That(camera.LastZoom, Is.Zero);
            }
        }

        [Test]
        public void PM_INPUT_004_EnteringUIReleasesPanUntilANewPress()
        {
            MouseFrame(true, new Vector2(3, 0));
            Assert.That(camera.LastPan.x, Is.EqualTo(3));
            gate.OverUI = true;
            MouseFrame(true, new Vector2(7, 0));
            gate.OverUI = false;
            MouseFrame(true, new Vector2(9, 0));
            Assert.That(camera.LastPan, Is.EqualTo(Vector2.zero));
            MouseFrame(false, Vector2.zero);
            MouseFrame(true, new Vector2(2, 0));
            Assert.That(camera.LastPan.x, Is.EqualTo(2));
        }

        [Test]
        public void PM_INPUT_005_CancelGestureDoesNotResumeAnAlreadyHeldPan()
        {
            MouseFrame(true, new Vector2(3, 0));
            router.CancelGesture();
            MouseFrame(true, new Vector2(6, 0));
            Assert.That(camera.LastPan, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void PM_INPUT_006_UICapturedSpaceIsNotASecondGameplayCommand()
        {
            gate.KeyboardCaptured = true;
            KeyboardFrame(true);
            Assert.That(session.Snapshot.PauseReasons, Is.EqualTo(PauseReason.None));
            gate.KeyboardCaptured = false;
            KeyboardFrame(true);
            Assert.That(session.Snapshot.PauseReasons, Is.EqualTo(PauseReason.None), "Held input must not become a fresh press.");
            KeyboardFrame(false);
            KeyboardFrame(true);
            Assert.That(session.Snapshot.PauseReasons, Is.EqualTo(PauseReason.Manual));
            KeyboardFrame(true);
            Assert.That(session.Snapshot.PauseReasons, Is.EqualTo(PauseReason.Manual), "Holding Space does not repeat-toggle.");
        }

        [Test]
        public void PM_INPUT_007_DisposedReaderDoesNotReceiveNewDeviceInput()
        {
            router.Dispose();
            int calls = camera.Calls;
            MouseFrame(true, new Vector2(6, 2), 120);
            KeyboardFrame(true);
            Assert.That(camera.Calls, Is.EqualTo(calls));
            Assert.That(session.Snapshot.PauseReasons, Is.EqualTo(PauseReason.None));
        }

        private void MouseFrame(bool right, Vector2 delta, float wheel = 0)
        {
            var state = new MouseState { position = new Vector2(Screen.width * .5f, Screen.height * .5f), delta = delta, scroll = new Vector2(0, wheel) };
            state = state.WithButton(MouseButton.Right, right);
            InputSystem.QueueStateEvent(mouse, state);
            InputSystem.Update(); router.Poll();
        }

        private void KeyboardFrame(bool space)
        {
            InputSystem.QueueStateEvent(keyboard, space ? new KeyboardState(Key.Space) : new KeyboardState());
            InputSystem.Update(); router.Poll();
        }

        private sealed class FakeGate : IInputGate
        {
            public bool OverUI, Modal, Dragging, KeyboardCaptured;
            public bool IsModalOpen => Modal;
            public bool IsStationDragging => Dragging;
            public bool IsKeyboardCaptured => KeyboardCaptured;
            public bool IsPointerOverUI(float x, float y) => OverUI;
        }
        private sealed class CameraSpy : ICameraNavigation
        {
            public int Calls;
            public Vector2 LastPan;
            public float LastZoom;
            public void Navigate(float panX, float panY, float zoom) { Calls++; LastPan = new Vector2(panX, panY); LastZoom = zoom; }
        }
        private sealed class SilentAudio : IAudioCueSink { public void Play(AudioCue cue) { } }
    }
}
