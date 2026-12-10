using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Input;
using RHK.Kitchen.Contracts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace RHK.Tests.G4
{
    public sealed class PersistentInputTests : InputTestFixture
    {
        private Mouse mouse; private Keyboard keyboard; private PlayableInputRouter router;
        private Source source; private Gate gate; private World world; private CameraSpy camera; private AudioSpy audio; private Flow flow;
        public override void Setup()
        {
            base.Setup();mouse=InputSystem.AddDevice<Mouse>();keyboard=InputSystem.AddDevice<Keyboard>();
            source=new Source();gate=new Gate();world=new World();camera=new CameraSpy();audio=new AudioSpy();flow=new Flow();
            router=new PlayableInputRouter(source,gate,world,camera,audio,flow);
        }
        public override void TearDown(){router?.Dispose();flow?.Pending?.TrySetResult(new CommandResult(FailureCode.None));base.TearDown();}
        [UnityTest] public IEnumerator G4_INPUT_003_ActualProjectUiNavigationReadsFourDirectionsAndReturnsToZeroAfterRelease()
        {
            // Official isolated InputTestFixture + actual persisted asset data.
            // This proves the reader contract, not native UI provider dispatch in a hidden Editor.
            var asset=InputActionAsset.FromJson(File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,"RushHourKitchen/Input/G1InputActions.inputactions")));
            try
            {
                var navigate=asset.FindAction("UI/Navigate",true);Assert.That(navigate.type,Is.EqualTo(InputActionType.PassThrough));asset.Enable();
                var keys=new[]{Key.UpArrow,Key.DownArrow,Key.LeftArrow,Key.RightArrow};var vectors=new[]{Vector2.up,Vector2.down,Vector2.left,Vector2.right};
                for(int index=0;index<keys.Length;index++)
                {
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys[index]));yield return null;
                    Assert.That(navigate.ReadValue<Vector2>(),Is.EqualTo(vectors[index]),keys[index]+" UI reader vector");
                    Assert.That(navigate.WasPressedThisFrame(),Is.True,keys[index]+" repeat helper initial edge");
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
                    Assert.That(navigate.ReadValue<Vector2>(),Is.EqualTo(Vector2.zero),keys[index]+" release must stop repeats");
                }
            }
            finally {asset.Disable();UnityEngine.Object.DestroyImmediate(asset);}
        }

        [UnityTest] public IEnumerator G4_INPUT_001_PersistentDragUsesTheAsyncPortAndBlocksNewGesturesUntilDurableAcknowledgement()
        {
            MouseFrame(true,false,new Vector2(100,100));world.Cell=new Cell(5,4);MouseFrame(false,false,new Vector2(120,100));
            Assert.That(router.IsCommitPending,Is.True);Assert.That(flow.Actions.Count,Is.EqualTo(1));
            Assert.That(flow.Actions[0].Kind,Is.EqualTo(GameActionKind.PlaceStation));Assert.That(flow.Actions[0].Anchor,Is.EqualTo(new Cell(4,3)));
            CollectionAssert.AreEqual(new[]{"station-pick"},audio.Cues);
            MouseFrame(true,true,new Vector2(140,110),new Vector2(20,10),1);KeyboardFrame(Key.R,Key.RightArrow);
            Assert.That(camera.Last,Is.EqualTo(Vector3.zero));Assert.That(flow.Actions.Count,Is.EqualTo(1));
            Assert.That(source.SyncPlacementAttempts,Is.Zero);
            flow.Pending.SetResult(new CommandResult(FailureCode.None));yield return null;
            Assert.That(router.IsCommitPending,Is.False);CollectionAssert.AreEqual(new[]{"station-pick","station-place"},audio.Cues);
            MouseFrame(false,false,new Vector2(140,110));KeyboardFrame();KeyboardFrame(Key.R,Key.RightArrow);
            Assert.That(flow.Actions.Count,Is.EqualTo(2),"R+arrow in one input update cannot submit two stale-snapshot commits.");
            Assert.That(flow.Actions[1].Kind,Is.EqualTo(GameActionKind.RotateStation));
            flow.Pending.SetResult(new CommandResult(FailureCode.None));yield return null;
            Assert.That(audio.Cues.FindAll(c=>c=="station-rotate").Count,Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator G4_INPUT_002_DisposeCancelsPendingCommandAndIgnoresLateAcknowledgementAudio()
        {
            MouseFrame(true,false,new Vector2(100,100));world.Cell=new Cell(5,4);MouseFrame(false,false,new Vector2(120,100));
            Assert.That(router.IsCommitPending,Is.True);int cues=audio.Cues.Count;
            router.Dispose();Assert.That(flow.Token.IsCancellationRequested,Is.True);Assert.That(gate.Dragging||world.Preview,Is.False);
            flow.Pending.SetResult(new CommandResult(FailureCode.None));yield return null;
            Assert.That(audio.Cues.Count,Is.EqualTo(cues));
            KeyboardFrame(Key.R);Assert.That(flow.Actions.Count,Is.EqualTo(1));Assert.That(source.SyncPlacementAttempts,Is.Zero);
        }
        private void MouseFrame(bool left,bool right,Vector2 point,Vector2 delta=default,float wheel=0)
        {
            var state=new MouseState {position=point,delta=delta,scroll=new Vector2(0,wheel)};
            InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left,left).WithButton(MouseButton.Right,right));InputSystem.Update();router.Poll();
        }
        private void KeyboardFrame(params Key[] keys){InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));InputSystem.Update();router.Poll();}
        private sealed class Flow : ICampaignActions
        {
            public readonly List<GameAction> Actions=new List<GameAction>();public TaskCompletionSource<CommandResult> Pending;public CancellationToken Token;
            public Task<CommandResult> ExecuteAsync(GameAction action,CancellationToken token){Actions.Add(action);Token=token;Pending=new TaskCompletionSource<CommandResult>();return Pending.Task;}
            public Task<CommandResult> WaitForPendingAsync(CancellationToken token)=>Pending.Task;
        }
        private sealed class Source : IPlayableSession
        {
            public int SyncPlacementAttempts;
            public GameSnapshot Snapshot
            {
                get
                {
                    var station=new StationPlacement("prep","kitchen",StationKind.Prep,new Cell(3,3));
                    var shift=new ShiftSnapshot(1,"qa-independent-persistent-input",0,ShiftPhase.Preparation,PauseReason.None,220,0,0,0,0,0,0,0,
                        Array.Empty<OrderSnapshot>(),Array.Empty<ProductSnapshot>(),Array.Empty<ChefSnapshot>(),Array.Empty<TaskSnapshot>(),Array.Empty<StockBalance>(),new[]{station},Array.Empty<SimulationEvent>(),6);
                    return new GameSnapshot(GamePage.Kitchen,shift,selectedStationId:"prep");
                }
            }
            public event Action<GameSnapshot> Changed {add{}remove{}}
            public CommandResult Execute(GameAction action)
            {if(action.Kind==GameActionKind.PlaceStation||action.Kind==GameActionKind.RotateStation){SyncPlacementAttempts++;throw new InvalidOperationException("Persistent placement must not bypass the async transaction port.");}return new CommandResult(FailureCode.None);}
            public PlacementPreview PreviewPlacement(string id,Cell anchor,int rotation)=>new PlacementPreview(new StationPlacement(id,"kitchen",StationKind.Prep,anchor,rotation),true);
            public int AdvanceElapsedMilliseconds(long elapsed)=>throw new InvalidOperationException();public IPlayableSession CreateRetry()=>throw new InvalidOperationException();public void Dispose(){}
        }
        private sealed class Gate : IPlayableInputGate
        {
            public bool Dragging;public bool IsModalOpen=>false;public bool IsStationDragging=>Dragging;public bool IsKeyboardCaptured=>false;
            public bool IsPointerOverUI(float x,float y)=>false;public void FocusWorld(){}public void SetDragState(bool dragging){Dragging=dragging;}
        }
        private sealed class World : IPlayfieldInteraction
        {
            public Cell Cell=new Cell(4,4);public bool Preview;
            public void SetPlacementTarget(string stationId,int rotation){}
            public bool TryGetCell(float x,float y,out Cell cell){cell=Cell;return true;}public bool TryProjectFloorCell(float x,float y,out Cell cell){cell=Cell;return true;}public string PickStation(float x,float y)=>"prep";
            public void ShowPreview(PlacementPreview preview){Preview=true;}public void ClearPreview(){Preview=false;}
        }
        private sealed class CameraSpy : ICameraNavigation {public Vector3 Last;public void Navigate(float x,float y,float zoom){Last=new Vector3(x,y,zoom);}}
        private sealed class AudioSpy : IGameAudio
        {
            public readonly List<string>Cues=new List<string>();public bool IsReady=>true;public float MusicLevel=>1;public float SfxLevel=>1;
            public Task PrepareAsync(CancellationToken token,IProgress<float?> progress=null)=>Task.CompletedTask;
            public void Play(string cue)=>Cues.Add(cue);public void SetServiceMusic(int activeOrders, float closingProgress) { }
            public void SetStage(GameAudioStage stage){}public void SetLevels(float music,float sfx){}
            public void SetSuspended(bool suspended){}public void StopShiftEffects(){}public void Dispose(){}
        }
    }
}
