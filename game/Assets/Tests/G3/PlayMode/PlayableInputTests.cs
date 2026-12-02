using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Input;
using RHK.Kitchen.Contracts;
using RHK.Staff.Contracts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RHK.Tests.G3
{
    public sealed class PlayableInputTests : InputTestFixture
    {
        private Mouse mouse;
        private Keyboard keyboard;
        private FakeSession session;
        private FakeGate gate;
        private FakeWorld world;
        private CameraSpy camera;
        private PlayableInputRouter router;
        private AudioSpy audio;
        public override void Setup()
        {
            base.Setup(); mouse = InputSystem.AddDevice<Mouse>(); keyboard = InputSystem.AddDevice<Keyboard>();
            session = new FakeSession(); gate = new FakeGate(); world = new FakeWorld(); camera = new CameraSpy();
            audio = new AudioSpy(); router = new PlayableInputRouter(session, gate, world, camera, audio);
        }
        public override void TearDown() { router?.Dispose(); base.TearDown(); }

        [Test]
        public void G3_INPUT_001_PickingAndReleasingAStationWithoutMovingDoesNotJumpItsAnchorToTheGrabPoint()
        {
            world.Cell = new Cell(4, 4); world.Picked = "prep";
            MouseFrame(true, false, new Vector2(100, 100));
            Assert.That(router.IsDragging, Is.True);
            MouseFrame(false, false, new Vector2(100, 100));
            Assert.That(router.IsDragging, Is.False);
            Assert.That(session.Actions.Count(action => action.Kind == GameActionKind.PlaceStation), Is.Zero);
            Assert.That(session.Actions.Count(action => action.Kind == GameActionKind.SelectStation), Is.EqualTo(1));
            Assert.That(gate.Dragging, Is.False);
            CollectionAssert.AreEqual(new[] { "station-pick" }, audio.Cues);
        }

        [Test]
        public void G3_INPUT_002_DragPreservesTheGrabOffsetAndCommitsOnlyTheExactPreviewedAnchor()
        {
            world.Cell = new Cell(4, 4); world.Picked = "prep";
            MouseFrame(true, false, new Vector2(100, 100));
            world.Cell = new Cell(5, 4);
            MouseFrame(true, false, new Vector2(120, 100));
            Assert.That(world.LastPreview.Station.Anchor, Is.EqualTo(new Cell(4, 3)));
            MouseFrame(false, false, new Vector2(120, 100));
            var commit = session.Actions.Single(action => action.Kind == GameActionKind.PlaceStation);
            Assert.That(commit.Anchor, Is.EqualTo(new Cell(4, 3)));
            Assert.That(world.Preview, Is.False);
            CollectionAssert.AreEqual(new[] { "station-pick", "station-place" }, audio.Cues);
        }

        [Test]
        public void G3_INPUT_003_DeniedInsideDropReportsExactAttemptWhileUIOrOutsideCancelNeverSendPlacement()
        {
            for (int invalid = 0; invalid < 3; invalid++)
            {
                world.Inside = true; gate.OverUI = false; session.PreviewAllowed = true;
                world.Cell = new Cell(4, 4); world.Picked = "prep";
                MouseFrame(true, false, new Vector2(100, 100));
                world.Cell = new Cell(9, 7);
                session.PreviewAllowed = invalid != 0; gate.OverUI = invalid == 1; world.Inside = invalid != 2;
                MouseFrame(false, false, new Vector2(140, 110));
                Assert.That(session.Actions.Count(action => action.Kind == GameActionKind.PlaceStation), Is.EqualTo(invalid == 0 ? 1 : 0));
                if (invalid == 0)
                {
                    Assert.That(session.LastResult.Failure, Is.EqualTo(FailureCode.InvalidPlacement));
                    Assert.That(session.Snapshot.Shift.Stations.Single().Anchor, Is.EqualTo(new Cell(3, 3)));
                    Assert.That(session.Snapshot.Shift.Money, Is.EqualTo(220));
                    Assert.That(audio.Cues.Count(c => c == "ui-denied"), Is.EqualTo(1));
                }
                Assert.That(router.IsDragging || gate.Dragging || world.Preview, Is.False);
                session.Actions.Clear(); audio.Cues.Clear();
            }
        }

        [Test]
        public void G3_INPUT_004_DragReleaseFrameCannotLeakWheelOrRightButtonToCamera()
        {
            world.Cell = new Cell(4, 4); world.Picked = "prep";
            MouseFrame(true, false, new Vector2(100, 100));
            world.Cell = new Cell(5, 4);
            MouseFrame(false, true, new Vector2(120, 100), new Vector2(7, 3), 1);
            Assert.That(camera.Last, Is.EqualTo(Vector3.zero));
            MouseFrame(false, true, new Vector2(130, 100), new Vector2(10, 0));
            Assert.That(camera.Last.x, Is.Zero, "Held RMB from the consumed release frame cannot become a fresh pan.");
            MouseFrame(false, false, new Vector2(130, 100));
            MouseFrame(false, true, new Vector2(135, 100), new Vector2(5, 0));
            Assert.That(camera.Last.x, Is.EqualTo(5));
        }

        [Test]
        public void G3_INPUT_005_RotationIsOneShotShiftReversesAndTextOrSystemModifiersOwnTheirKeys()
        {
            KeyboardFrame(Key.R); KeyboardFrame(Key.R);
            Assert.That(session.Actions.Count(action => action.Kind == GameActionKind.RotateStation), Is.EqualTo(1));
            Assert.That(session.Actions.Last().Value, Is.EqualTo(1));
            KeyboardFrame(); KeyboardFrame(Key.R, Key.LeftShift);
            Assert.That(session.Actions.Last().Value, Is.EqualTo(-1));
            CollectionAssert.AreEqual(new[] { "station-rotate", "station-rotate" }, audio.Cues);
            int accepted = session.Actions.Count;
            KeyboardFrame(); KeyboardFrame(Key.R, Key.LeftCtrl);
            KeyboardFrame(Key.R);
            Assert.That(session.Actions.Count, Is.EqualTo(accepted), "Releasing Ctrl while R stays held does not manufacture a fresh R press.");
            KeyboardFrame(); gate.KeyboardCaptured = true; KeyboardFrame(Key.R);
            gate.KeyboardCaptured = false; KeyboardFrame(Key.R);
            Assert.That(session.Actions.Count, Is.EqualTo(accepted));
        }

        [Test]
        public void G3_INPUT_006_ArrowKeysUseLogicalCellsAndServiceKeysSelectOnlyTheTwoActivePeople()
        {
            KeyboardFrame(Key.RightArrow);
            Assert.That(session.Actions.Last().Anchor, Is.EqualTo(new Cell(4, 3)));
            KeyboardFrame(); KeyboardFrame(Key.UpArrow);
            Assert.That(session.Actions.Last().Anchor, Is.EqualTo(new Cell(3, 4)));
            session.Page = GamePage.Service;
            KeyboardFrame(); KeyboardFrame(Key.Digit2);
            Assert.That(session.Actions.Last().Kind, Is.EqualTo(GameActionKind.SelectChef));
            Assert.That(session.Actions.Last().TargetId, Is.EqualTo("timur"));
            KeyboardFrame(); KeyboardFrame(Key.Digit1);
            Assert.That(session.Actions.Last().Kind, Is.EqualTo(GameActionKind.SelectChef));
            Assert.That(session.Actions.Last().TargetId, Is.EqualTo("anya"));
            KeyboardFrame(); KeyboardFrame(Key.Space);
            Assert.That(session.Actions.Last().Kind, Is.EqualTo(GameActionKind.TogglePause));
            int count = session.Actions.Count;
            KeyboardFrame(); gate.KeyboardCaptured = true; KeyboardFrame(Key.Space, Key.Digit1);
            Assert.That(session.Actions.Count, Is.EqualTo(count));
        }

        [Test]
        public void G3_INPUT_007_UIAndModalBlockSceneAndCameraAndCancelHeldGestures()
        {
            gate.OverUI = true; world.Picked = "prep";
            MouseFrame(true, true, new Vector2(100, 100), new Vector2(8, 3), 1);
            Assert.That(session.Actions, Is.Empty);
            Assert.That(camera.Last, Is.EqualTo(Vector3.zero));
            MouseFrame(false, false, new Vector2(100, 100));
            gate.OverUI = false;
            MouseFrame(true, false, new Vector2(100, 100));
            gate.Modal = true;
            MouseFrame(true, true, new Vector2(130, 100), new Vector2(9, 0), 1);
            Assert.That(router.IsDragging || gate.Dragging || world.Preview, Is.False);
            int count = session.Actions.Count;
            KeyboardFrame(Key.R, Key.Space);
            Assert.That(session.Actions.Count, Is.EqualTo(count));
        }

        [Test]
        public void G3_INPUT_008_DisposeUnbindsTheReaderAndClearsItsPreviewWithoutASecondCommand()
        {
            MouseFrame(true, false, new Vector2(100, 100));
            router.Dispose(); router.Dispose();
            int count = session.Actions.Count;
            MouseFrame(false, true, new Vector2(140, 100), new Vector2(20, 10), 1);
            KeyboardFrame(Key.R);
            Assert.That(session.Actions.Count, Is.EqualTo(count));
            Assert.That(gate.Dragging || world.Preview, Is.False);
        }

        private void MouseFrame(bool left, bool right, Vector2 position, Vector2 delta = default, float wheel = 0)
        {
            var state = new MouseState { position = position, delta = delta, scroll = new Vector2(0, wheel) };
            InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, left).WithButton(MouseButton.Right, right));
            InputSystem.Update(); router.Poll();
        }
        private void KeyboardFrame(params Key[] keys)
        { InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys)); InputSystem.Update(); router.Poll(); }
        private sealed class FakeSession : IPlayableSession
        {
            public readonly List<GameAction> Actions = new List<GameAction>();
            public bool PreviewAllowed = true;
            public CommandResult LastResult;
            public GamePage Page = GamePage.Kitchen;
            public event Action<GameSnapshot> Changed { add { } remove { } }
            public GameSnapshot Snapshot
            {
                get
                {
                    var stations = new[] { new StationPlacement("prep", "zone", StationKind.Prep, new Cell(3, 3)) };
                    var crew = new[] { new ChefAssignment("anya", "zone", new Cell(0, 0)), new ChefAssignment("timur", "zone", new Cell(1, 0)) };
                    var shift = new ShiftSnapshot(1, "qa-independent-input-source", 0, Page == GamePage.Service ? ShiftPhase.Running : ShiftPhase.Preparation,
                        PauseReason.None, 220, 0, 0, 0, 0, 0, 0, 0, Array.Empty<OrderSnapshot>(), Array.Empty<ProductSnapshot>(),
                        Array.Empty<ChefSnapshot>(), Array.Empty<TaskSnapshot>(), Array.Empty<StockBalance>(), stations,
                        Array.Empty<SimulationEvent>(), 6, crew: crew);
                    return new GameSnapshot(Page, shift, selectedStationId: "prep");
                }
            }
            public CommandResult Execute(GameAction action)
            {
                Actions.Add(action);
                return LastResult = new CommandResult(action.Kind == GameActionKind.PlaceStation && !PreviewAllowed ? FailureCode.InvalidPlacement : FailureCode.None);
            }
            public int AdvanceElapsedMilliseconds(long milliseconds) => throw new InvalidOperationException("Input cannot advance simulation time.");
            public PlacementPreview PreviewPlacement(string stationId, Cell anchor, int rotation)
                => new PlacementPreview(new StationPlacement(stationId, "zone", StationKind.Prep, anchor, rotation), PreviewAllowed, PreviewAllowed ? null : "fixture denied");
            public IPlayableSession CreateRetry() => throw new InvalidOperationException();
            public void Dispose() { }
        }
        private sealed class FakeGate : IPlayableInputGate
        {
            public bool OverUI, Modal, KeyboardCaptured, Dragging;
            public bool IsModalOpen => Modal;
            public bool IsStationDragging => Dragging;
            public bool IsKeyboardCaptured => KeyboardCaptured;
            public bool IsPointerOverUI(float x, float y) => OverUI;
            public void FocusWorld() { }
            public void SetDragState(bool dragging) { Dragging = dragging; }
        }
        private sealed class FakeWorld : IPlayfieldInteraction
        {
            public bool Inside = true, Preview;
            public Cell Cell = new Cell(4, 4);
            public string Picked = "prep";
            public PlacementPreview LastPreview;
            public bool TryGetCell(float x, float y, out Cell cell) { cell = Cell; return Inside; }
            public string PickStation(float x, float y) => Picked;
            public void ShowPreview(PlacementPreview preview) { Preview = true; LastPreview = preview; }
            public void ClearPreview() { Preview = false; }
        }
        private sealed class CameraSpy : ICameraNavigation
        {
            public Vector3 Last;
            public void Navigate(float panX, float panY, float zoom) { Last = new Vector3(panX, panY, zoom); }
        }
        private sealed class AudioSpy : IGameAudio
        {
            public readonly List<string> Cues = new List<string>();
            public bool IsReady => true; public float MusicLevel => 1; public float SfxLevel => 1;
            public Task PrepareAsync(CancellationToken token, IProgress<float?> progress = null) => Task.CompletedTask;
            public void Play(string cue) => Cues.Add(cue);
            public void SetStage(GameAudioStage stage) { } public void SetLevels(float music, float sfx) { }
            public void SetSuspended(bool suspended) { } public void StopShiftEffects() { } public void Dispose() { }
        }
    }
}
