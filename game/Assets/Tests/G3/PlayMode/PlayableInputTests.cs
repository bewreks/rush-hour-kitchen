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
        public void TallModelDragCanCommitNearWallEvenWhenCursorProjectsOutsideFloor()
        {
            world.Inside=false;world.ProjectOutside=true;world.Cell=new Cell(3,-2);world.Picked="prep";
            MouseFrame(true,false,new Vector2(100,100));
            Assert.That(world.LastPreview.Station.Anchor,Is.EqualTo(new Cell(3,3)),"Picking a tall model must not move its anchor.");
            world.Cell=new Cell(4,-2);MouseFrame(true,false,new Vector2(125,100));
            Assert.That(world.LastPreview.Station.Anchor,Is.EqualTo(new Cell(4,3)));
            MouseFrame(false,false,new Vector2(125,100));
            Assert.That(session.Actions.Single(a=>a.Kind==GameActionKind.PlaceStation).Anchor,Is.EqualTo(new Cell(4,3)),"Room validation applies to the model, not to the mouse's floor ray.");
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
                Assert.That(session.Actions.Count(action => action.Kind == GameActionKind.PlaceStation), Is.Zero);
                if (invalid == 0)
                {
                    Assert.That(session.LastResult.Failure, Is.EqualTo(FailureCode.None),"No invalid mutation was submitted.");
                    Assert.That(router.IsDragging&&world.Preview,Is.True);
                    Assert.That(gate.LastPreview.Allowed,Is.False);
                    KeyboardFrame(Key.Escape);KeyboardFrame();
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
        public void G3_INPUT_006_ArrowKeysUseLogicalCellsAndServiceDigitsDoNotSelectPeople()
        {
            KeyboardFrame(Key.RightArrow);
            Assert.That(session.Actions.Last().Anchor, Is.EqualTo(new Cell(4, 3)));
            KeyboardFrame(); KeyboardFrame(Key.UpArrow);
            Assert.That(session.Actions.Last().Anchor, Is.EqualTo(new Cell(3, 4)));
            session.Page = GamePage.Service;int beforeDigits=session.Actions.Count;
            KeyboardFrame();KeyboardFrame(Key.Digit2);KeyboardFrame();KeyboardFrame(Key.Digit1);Assert.That(session.Actions.Count,Is.EqualTo(beforeDigits));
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

        [Test] public void InvalidDropKeepsRedPreviewUntilCorrectedAndConfirmedOrEscaped()
        {
            world.Cell=new Cell(4,4);world.Picked="prep";MouseFrame(true,false,new Vector2(100,100));
            session.PreviewAllowed=false;world.Cell=new Cell(9,7);MouseFrame(true,false,new Vector2(140,110));
            Assert.That(gate.LastPreview.Allowed,Is.False,"Denial is visible before releasing the button.");
            MouseFrame(false,false,new Vector2(140,110));Assert.That(router.IsDragging,Is.True);Assert.That(session.Actions.Count(a=>a.Kind==GameActionKind.PlaceStation),Is.Zero);
            session.PreviewAllowed=true;world.Cell=new Cell(6,4);MouseFrame(false,false,new Vector2(150,100));
            Assert.That(gate.LastPreview.Allowed,Is.True);MouseFrame(true,false,new Vector2(150,100));
            var action=session.Actions.Single(a=>a.Kind==GameActionKind.PlaceStation);Assert.That(action.Anchor,Is.EqualTo(new Cell(5,3)));Assert.That(router.IsDragging,Is.False);
        }
        [Test] public void WarehousePlacementFollowsCursorRotatesAndCommitsOnlyOnAnAllowedClick()
        {
            session.Stored=true;gate.EquipmentToPlaceId="stored-prep";world.Cell=new Cell(5,5);
            MouseFrame(false,false,new Vector2(120,100));Assert.That(world.Preview,Is.True);Assert.That(session.Actions,Is.Empty);
            KeyboardFrame(Key.R);Assert.That(world.LastPreview.Station.Rotation,Is.EqualTo(1));
            session.PreviewAllowed=false;MouseFrame(true,false,new Vector2(120,100));Assert.That(session.Actions,Is.Empty);Assert.That(router.IsDragging,Is.True);
            MouseFrame(false,false,new Vector2(120,100));session.PreviewAllowed=true;world.Cell=new Cell(6,5);MouseFrame(true,false,new Vector2(130,100));
            var action=session.Actions.Single();Assert.That(action.Kind,Is.EqualTo(GameActionKind.DeployEquipment));Assert.That(action.TargetId,Is.EqualTo("stored-prep"));Assert.That(action.Anchor,Is.EqualTo(new Cell(5,4)));Assert.That(action.Value,Is.EqualTo(1));Assert.That(action.Flag,Is.False,"The clicked location is explicit; never auto-place somewhere else.");Assert.That(gate.EquipmentToPlaceId,Is.Null);
        }
        [Test] public void PlacementTargetExistsBeforeFirstHoverAndSurvivesLeavingTheKitchen()
        {
            session.Stored=true;gate.EquipmentToPlaceId="stored-prep";world.Inside=false;gate.OverUI=true;
            MouseFrame(false,false,new Vector2(700,100));
            Assert.That(world.HighlightId,Is.EqualTo("stored-prep"));Assert.That(world.Preview,Is.False);
            gate.OverUI=false;world.Inside=true;MouseFrame(false,false,new Vector2(120,100));Assert.That(world.Preview,Is.True);
            world.Inside=false;gate.OverUI=true;MouseFrame(false,false,new Vector2(700,100));
            Assert.That(world.Preview,Is.False);Assert.That(world.HighlightId,Is.EqualTo("stored-prep"));
            KeyboardFrame(Key.R);Assert.That(world.HighlightRotation,Is.EqualTo(1),"Rotation updates highlighted places even without a ghost");
            KeyboardFrame();KeyboardFrame(Key.Escape);Assert.That(world.HighlightId,Is.Null);Assert.That(session.Actions,Is.Empty);
        }
        [Test] public void EscapeLeavesAnOwnedWarehouseItemUnchangedWithoutADeploymentOrRefund()
        {
            session.Stored=true;gate.EquipmentToPlaceId="stored-prep";MouseFrame(false,false,new Vector2(100,100));KeyboardFrame(Key.Escape);
            Assert.That(gate.EquipmentToPlaceId,Is.Null);Assert.That(router.IsDragging||world.Preview,Is.False);Assert.That(session.Actions,Is.Empty);Assert.That(session.Snapshot.Equipment.Owned.Single().IsDeployed,Is.False);Assert.That(session.Snapshot.Shift.Money,Is.EqualTo(220));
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
            public bool Stored;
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
                    return new GameSnapshot(Page, shift, selectedStationId: "prep",equipment:Stored?new EquipmentSnapshot(Array.Empty<EquipmentOffer>(),new[]{new EquipmentItem("stored-prep",StationKind.Prep,"Разделка",false,true,false)},0,true):null);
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
        private sealed class FakeGate : IPlayableInputGate,IStationPlacementUi
        {
            public bool OverUI, Modal, KeyboardCaptured, Dragging;
            public string EquipmentToPlaceId {get;set;}
            public PlacementPreview LastPreview;
            public void EndEquipmentPlacement(){EquipmentToPlaceId=null;}
            public void ShowPlacementPreview(PlacementPreview preview){LastPreview=preview;}
            public bool IsModalOpen => Modal;
            public bool IsStationDragging => Dragging;
            public bool IsKeyboardCaptured => KeyboardCaptured;
            public bool IsPointerOverUI(float x, float y) => OverUI;
            public void FocusWorld() { }
            public void SetDragState(bool dragging) { Dragging = dragging; }
        }
        private sealed class FakeWorld : IPlayfieldInteraction
        {
            public bool Inside = true, Preview,ProjectOutside;
            public Cell Cell = new Cell(4, 4);
            public string Picked = "prep";
            public PlacementPreview LastPreview;
            public string HighlightId;public int HighlightRotation;
            public void SetPlacementTarget(string stationId,int rotation){HighlightId=stationId;HighlightRotation=rotation;}
            public bool TryGetCell(float x, float y, out Cell cell) { cell = Cell; return Inside; }
            public bool TryProjectFloorCell(float x,float y,out Cell cell){cell=Cell;return Inside||ProjectOutside;}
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
            public void SetServiceMusic(int activeOrders, float closingProgress) { }
            public void SetStage(GameAudioStage stage) { } public void SetLevels(float music, float sfx) { }
            public void SetSuspended(bool suspended) { } public void StopShiftEffects() { } public void Dispose() { }
        }
    }
}
