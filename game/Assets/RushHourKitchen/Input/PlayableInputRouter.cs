using System;
using System.Linq;
using System.Threading;
using RHK.Application.Contracts;
using RHK.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RHK.Input
{
    public sealed class PlayableInputRouter : IDisposable
    {
        private readonly IPlayableSession session;
        private readonly IPlayableInputGate gate;
        private readonly IPlayfieldInteraction world;
        private readonly ICameraNavigation camera;
        private readonly IGameAudio audio;
        private readonly ICampaignActions campaignActions;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private bool commitPending,committedThisPoll;
        private readonly InputActionMap map=new InputActionMap("PlayableKitchen");
        private readonly InputAction pointer,left,right,delta,zoom,pause,rotate,shift,ctrl,alt,meta,up,down,west,east,one,two;
        private bool disposed,panning,dragging,moved;
        private Vector2 pressPoint;
        private Cell offset,previewAnchor;
        private int previewRotation;
        private string dragStation;
        public bool IsDragging=>dragging;
        public bool IsCommitPending=>commitPending;
        public PlayableInputRouter(IPlayableSession session,IPlayableInputGate gate,IPlayfieldInteraction world,ICameraNavigation camera,IGameAudio audio=null,ICampaignActions campaignActions=null)
        {
            this.session=session;this.gate=gate;this.world=world;this.camera=camera;this.audio=audio;this.campaignActions=campaignActions;
            pointer=map.AddAction("Pointer",InputActionType.PassThrough,"<Pointer>/position");left=Button("Select","<Mouse>/leftButton");right=Button("Pan","<Mouse>/rightButton");
            delta=map.AddAction("Delta",InputActionType.PassThrough,"<Pointer>/delta");zoom=map.AddAction("Zoom",InputActionType.PassThrough,"<Mouse>/scroll/y");
            pause=Button("Pause","<Keyboard>/space");rotate=Button("Rotate","<Keyboard>/r");shift=Button("Shift","<Keyboard>/leftShift");shift.AddBinding("<Keyboard>/rightShift");ctrl=Button("Ctrl","<Keyboard>/leftCtrl");ctrl.AddBinding("<Keyboard>/rightCtrl");alt=Button("Alt","<Keyboard>/leftAlt");alt.AddBinding("<Keyboard>/rightAlt");meta=Button("Meta","<Keyboard>/leftMeta");meta.AddBinding("<Keyboard>/rightMeta");
            up=Button("Up","<Keyboard>/upArrow");down=Button("Down","<Keyboard>/downArrow");west=Button("Left","<Keyboard>/leftArrow");east=Button("Right","<Keyboard>/rightArrow");one=Button("Chef1","<Keyboard>/1");two=Button("Chef2","<Keyboard>/2");map.Enable();
        }
        private InputAction Button(string name,string path)=>map.AddAction(name,InputActionType.Button,path);
        public void Poll()
        {
            if(disposed)return;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            TracePressedKey();
#endif
            committedThisPoll=false;
            if(commitPending){CancelGesture(true);camera.Navigate(0,0,0);return;}
            var point=pointer.ReadValue<Vector2>();bool overUI=gate.IsPointerOverUI(point.x,point.y),modal=gate.IsModalOpen;
            bool dragOwnedThisFrame=dragging;
            bool inside=world.TryGetCell(point.x,point.y,out var cell);
            var snapshot=session.Snapshot;
            bool playfieldPage=snapshot.Page==GamePage.Kitchen||snapshot.Page==GamePage.Service;
            if(modal){CancelGesture();return;}
            string picked=playfieldPage&&left.WasPressedThisFrame()&&!overUI?world.PickStation(point.x,point.y):null;
            if(playfieldPage&&left.WasPressedThisFrame()&&!overUI&&(inside||picked!=null))
            {
                gate.FocusWorld();
                if(picked!=null)session.Execute(new GameAction(GameActionKind.SelectStation,picked));
                var selected=snapshot.Shift.Stations.FirstOrDefault(s=>s.Id==(picked??snapshot.SelectedStationId));
                if(snapshot.Page==GamePage.Kitchen&&selected!=null&&!selected.IsFixed)
                {
                    dragging=true;dragOwnedThisFrame=true;dragStation=selected.Id;pressPoint=point;moved=picked==null;offset=picked==null?new Cell(0,0):new Cell(cell.X-selected.Anchor.X,cell.Y-selected.Anchor.Y);previewRotation=selected.Rotation;previewAnchor=selected.Anchor;gate.SetDragState(true);panning=false;
                    audio?.Play("station-pick");
                }
            }
            if(dragging)
            {
                if((point-pressPoint).sqrMagnitude>16)moved=true;
                if(inside&&!overUI){previewAnchor=new Cell(cell.X-offset.X,cell.Y-offset.Y);world.ShowPreview(session.PreviewPlacement(dragStation,previewAnchor,previewRotation));}
                if(left.WasReleasedThisFrame())
                {
                    if(moved&&inside&&!overUI)Commit(new GameAction(GameActionKind.PlaceStation,dragStation,value:previewRotation,anchor:previewAnchor));
                    CancelGesture(commitPending);
                }
                else if(!left.IsPressed())CancelGesture();
            }
            bool keyboard=!gate.IsKeyboardCaptured&&!ctrl.IsPressed()&&!alt.IsPressed()&&!meta.IsPressed();
            if(keyboard)
            {
                if(rotate.WasPressedThisFrame()&&snapshot.Page==GamePage.Kitchen)
                {if(dragging){previewRotation=(previewRotation+(shift.IsPressed()?3:1))%4;world.ShowPreview(session.PreviewPlacement(dragStation,previewAnchor,previewRotation));}else Commit(new GameAction(GameActionKind.RotateStation,value:shift.IsPressed()?-1:1));}
                if(!dragging&&snapshot.Page==GamePage.Kitchen)
                {
                    int dx=(east.WasPressedThisFrame()?1:0)-(west.WasPressedThisFrame()?1:0),dy=(up.WasPressedThisFrame()?1:0)-(down.WasPressedThisFrame()?1:0);
                    if(dx!=0||dy!=0){var station=snapshot.Shift.Stations.FirstOrDefault(s=>s.Id==snapshot.SelectedStationId);if(station!=null)Commit(new GameAction(GameActionKind.PlaceStation,station.Id,value:station.Rotation,anchor:new Cell(station.Anchor.X+dx,station.Anchor.Y+dy)));}
                }
                if(snapshot.Page==GamePage.Service)
                {
                    if(pause.WasPressedThisFrame())session.Execute(new GameAction(GameActionKind.TogglePause));
                    int index=one.WasPressedThisFrame()?0:two.WasPressedThisFrame()?1:-1;
                    if(index>=0&&snapshot.Shift.CrewAssignments.Count>index)session.Execute(new GameAction(GameActionKind.SelectChef,snapshot.Shift.CrewAssignments[index].ChefId));
                }
            }
            bool permitted=playfieldPage&&inside&&!overUI&&!dragOwnedThisFrame&&!dragging&&!gate.IsStationDragging;
            if(right.WasPressedThisFrame())panning=permitted;
            if(!right.IsPressed()||!permitted)panning=false;
            var movement=panning?delta.ReadValue<Vector2>():Vector2.zero;camera.Navigate(movement.x,movement.y,permitted?zoom.ReadValue<float>():0);
        }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        private void TracePressedKey()
        {
            string key=rotate.WasPressedThisFrame()?"R":up.WasPressedThisFrame()?"Up":down.WasPressedThisFrame()?"Down":west.WasPressedThisFrame()?"Left":east.WasPressedThisFrame()?"Right":null;
            if(key==null)return;var state=session.Snapshot;var station=state.Shift.Stations.FirstOrDefault(x=>x.Id==state.SelectedStationId);
            Debug.Log("RHK_INPUT_KEY frame="+Time.frameCount+" key="+key+" capture="+gate.IsKeyboardCaptured+" modal="+gate.IsModalOpen+" pending="+commitPending+" dragging="+dragging+" page="+state.Page+" station="+station?.Id+" anchor="+station?.Anchor+" rotation="+station?.Rotation);
        }
#endif
        public void CancelGesture(bool keepPreview=false){dragging=false;panning=false;dragStation=null;if(!keepPreview)world.ClearPreview();gate.SetDragState(false);}
        private void Commit(GameAction action)
        {
            if(committedThisPoll)return;
            committedThisPoll=true;
            if(campaignActions!=null){CommitCampaignAsync(action);return;}
            var result=session.Execute(action);PlayFeedback(action,result);
        }
        // Input callbacks cannot be awaited by Input System. Own the pending operation,
        // catch its failures and ignore late completions after this adapter is disposed.
        private async void CommitCampaignAsync(GameAction action)
        {
            if(disposed||commitPending)return;
            commitPending=true;CancelGesture(true);
            try
            {
                var result=await campaignActions.ExecuteAsync(action,lifetime.Token);
                if(!disposed)PlayFeedback(action,result);
            }
            catch(OperationCanceledException) when(disposed||lifetime.IsCancellationRequested) { }
            catch(Exception exception)
            {if(!disposed){Debug.LogException(exception);audio?.Play("ui-denied");}}
            finally{commitPending=false;if(!disposed)world.ClearPreview();}
        }
        private void PlayFeedback(GameAction action,CommandResult result)
        {audio?.Play(result.Succeeded?(action.Kind==GameActionKind.RotateStation?"station-rotate":"station-place"):"ui-denied");}
        public void Dispose(){if(disposed)return;CancelGesture();disposed=true;lifetime.Cancel();map.Disable();map.Dispose();lifetime.Dispose();}
    }
}
