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
        private readonly RHK.Localization.ILocalization localization;
        private readonly IPlayableInputGate gate;
        private readonly IPlayfieldInteraction world;
        private readonly ICameraNavigation camera;
        private readonly IGameAudio audio;
        private readonly ICampaignActions campaignActions;
        private readonly IStationPlacementUi placementUi;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private bool commitPending,committedThisPoll;
        private readonly InputActionMap map=new InputActionMap("PlayableKitchen");
        private readonly InputAction pointer,left,right,delta,zoom,pause,rotate,shift,ctrl,alt,meta,up,down,west,east,escape;
        private bool disposed,panning,dragging,moved,cursorPlacement,warehousePlacement;
        private PlacementPreview lastPreview;
        private Vector2 cursorPoint;
        private Cell cursorShift;
        private Vector2 pressPoint;
        private Cell offset,previewAnchor;
        private int previewRotation;
        private string dragStation;
        public bool IsDragging=>dragging;
        public bool IsCommitPending=>commitPending;
        public PlayableInputRouter(IPlayableSession session,IPlayableInputGate gate,IPlayfieldInteraction world,ICameraNavigation camera,IGameAudio audio=null,ICampaignActions campaignActions=null,RHK.Localization.ILocalization localization=null)
        {
            this.localization=localization??RHK.Localization.LocalizationCatalog.Russian();
            this.session=session;this.gate=gate;this.world=world;this.camera=camera;this.audio=audio;this.campaignActions=campaignActions;placementUi=gate as IStationPlacementUi;
            pointer=map.AddAction("Pointer",InputActionType.PassThrough,"<Pointer>/position");left=Button("Select","<Mouse>/leftButton");right=Button("Pan","<Mouse>/rightButton");
            delta=map.AddAction("Delta",InputActionType.PassThrough,"<Pointer>/delta");zoom=map.AddAction("Zoom",InputActionType.PassThrough,"<Mouse>/scroll/y");
            pause=Button("Pause","<Keyboard>/space");rotate=Button("Rotate","<Keyboard>/r");shift=Button("Shift","<Keyboard>/leftShift");shift.AddBinding("<Keyboard>/rightShift");ctrl=Button("Ctrl","<Keyboard>/leftCtrl");ctrl.AddBinding("<Keyboard>/rightCtrl");alt=Button("Alt","<Keyboard>/leftAlt");alt.AddBinding("<Keyboard>/rightAlt");meta=Button("Meta","<Keyboard>/leftMeta");meta.AddBinding("<Keyboard>/rightMeta");
            up=Button("Up","<Keyboard>/upArrow");down=Button("Down","<Keyboard>/downArrow");west=Button("Left","<Keyboard>/leftArrow");east=Button("Right","<Keyboard>/rightArrow");escape=Button("CancelPlacement","<Keyboard>/escape");map.Enable();
        }
        private InputAction Button(string name,string path)=>map.AddAction(name,InputActionType.Button,path);
        public void Poll()
        {
            if(disposed)return;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            TracePressedKey();
#endif
            committedThisPoll=false;
            if(commitPending){camera.Navigate(0,0,0);return;}
            var point=pointer.ReadValue<Vector2>();bool overUI=gate.IsPointerOverUI(point.x,point.y),modal=gate.IsModalOpen;
            bool dragOwnedThisFrame=dragging;
            bool inside=world.TryGetCell(point.x,point.y,out var cell);
            bool projected=world.TryProjectFloorCell(point.x,point.y,out var dragCell);
            var snapshot=session.Snapshot;
            bool playfieldPage=snapshot.Page==GamePage.Kitchen||snapshot.Page==GamePage.Service;
            if(modal){CancelGesture();return;}
            if(snapshot.Page!=GamePage.Kitchen&&(dragging||placementUi?.EquipmentToPlaceId!=null)){CancelGesture();}
            if(escape.WasPressedThisFrame()&&(dragging||placementUi?.EquipmentToPlaceId!=null)){CancelGesture();camera.Navigate(0,0,0);return;}
            if(placementUi?.EquipmentToPlaceId!=null&&!cursorPlacement)
            {
                dragStation=placementUi.EquipmentToPlaceId;previewRotation=0;dragging=cursorPlacement=warehousePlacement=true;cursorPoint=point;cursorShift=default;
                world.SetPlacementTarget(dragStation,previewRotation);
                gate.FocusWorld();gate.SetDragState(true);panning=false;
            }
            if(cursorPlacement)
            {
                HandleCursorPlacement(snapshot,point,warehousePlacement?inside:projected,warehousePlacement?cell:dragCell,overUI);camera.Navigate(0,0,0);return;
            }
            string picked=playfieldPage&&left.WasPressedThisFrame()&&!overUI?world.PickStation(point.x,point.y):null;
            if(playfieldPage&&left.WasPressedThisFrame()&&!overUI&&(inside||picked!=null))
            {
                gate.FocusWorld();
                if(picked!=null)session.Execute(new GameAction(GameActionKind.SelectStation,picked));
                var selected=snapshot.Shift.Stations.FirstOrDefault(s=>s.Id==(picked??snapshot.SelectedStationId));
                if(snapshot.Page==GamePage.Kitchen&&selected!=null&&!selected.IsFixed&&projected)
                {
                    dragging=true;dragOwnedThisFrame=true;dragStation=selected.Id;pressPoint=point;moved=picked==null;offset=picked==null?new Cell(0,0):new Cell(dragCell.X-selected.Anchor.X,dragCell.Y-selected.Anchor.Y);previewRotation=selected.Rotation;previewAnchor=selected.Anchor;gate.SetDragState(true);panning=false;
                    audio?.Play("station-pick");
                }
            }
            if(dragging)
            {
                world.SetPlacementTarget(dragStation,previewRotation);
                if((point-pressPoint).sqrMagnitude>16)moved=true;
                if(projected&&!overUI){previewAnchor=new Cell(dragCell.X-offset.X,dragCell.Y-offset.Y);ShowPreview(session.PreviewPlacement(dragStation,previewAnchor,previewRotation));}
                else {world.ClearPreview();lastPreview=null;placementUi?.ShowPlacementPreview(new PlacementPreview(null,false,localization.Text("text.65987ecb6d6f")));}
                if(left.WasReleasedThisFrame())
                {
                    if(moved&&projected&&!overUI&&lastPreview?.Allowed==false)
                    {
                        // Keep the denied ghost and let the player correct it without restarting the drag.
                        cursorPlacement=true;warehousePlacement=false;cursorPoint=point;cursorShift=default;audio?.Play("ui-denied");return;
                    }
                    if(moved&&projected&&!overUI&&lastPreview?.Allowed==true)Commit(new GameAction(GameActionKind.PlaceStation,dragStation,value:lastPreview.Station.Rotation,anchor:lastPreview.Station.Anchor));
                    CancelGesture(commitPending);
                }
                else if(!left.IsPressed())CancelGesture();
            }
            bool keyboard=!gate.IsKeyboardCaptured&&!ctrl.IsPressed()&&!alt.IsPressed()&&!meta.IsPressed();
            if(keyboard)
            {
                if(rotate.WasPressedThisFrame()&&snapshot.Page==GamePage.Kitchen&&snapshot.KitchenConfigurationId!="T")
                {if(dragging){previewRotation=(previewRotation+(shift.IsPressed()?3:1))%4;ShowPreview(session.PreviewPlacement(dragStation,previewAnchor,previewRotation));}else Commit(new GameAction(GameActionKind.RotateStation,value:shift.IsPressed()?-1:1));}
                if(!dragging&&snapshot.Page==GamePage.Kitchen)
                {
                    int dx=(east.WasPressedThisFrame()?1:0)-(west.WasPressedThisFrame()?1:0),dy=(up.WasPressedThisFrame()?1:0)-(down.WasPressedThisFrame()?1:0);
                    if(dx!=0||dy!=0){var station=snapshot.Shift.Stations.FirstOrDefault(s=>s.Id==snapshot.SelectedStationId);if(station!=null)Commit(new GameAction(GameActionKind.PlaceStation,station.Id,value:station.Rotation,anchor:new Cell(station.Anchor.X+dx,station.Anchor.Y+dy)));}
                }
                if(snapshot.Page==GamePage.Service)
                {
                    if(pause.WasPressedThisFrame())session.Execute(new GameAction(GameActionKind.TogglePause));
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
        private void ShowPreview(PlacementPreview preview){lastPreview=preview;world.ShowPreview(preview);placementUi?.ShowPlacementPreview(preview);}
        private void HandleCursorPlacement(GameSnapshot snapshot,Vector2 point,bool inside,Cell cell,bool overUI)
        {
            if(snapshot.Page!=GamePage.Kitchen||warehousePlacement&&snapshot.Equipment?.Owned.Any(i=>i.Id==dragStation&&!i.IsDeployed)!=true||!warehousePlacement&&!snapshot.Shift.Stations.Any(s=>s.Id==dragStation)){CancelGesture();return;}
            bool keyboard=!gate.IsKeyboardCaptured&&!ctrl.IsPressed()&&!alt.IsPressed()&&!meta.IsPressed();
            if((point-cursorPoint).sqrMagnitude>1){cursorShift=default;cursorPoint=point;}
            if(keyboard)
            {
                if(rotate.WasPressedThisFrame()&&snapshot.KitchenConfigurationId!="T")previewRotation=(previewRotation+(shift.IsPressed()?3:1))%4;
                cursorShift=new Cell(cursorShift.X+(east.WasPressedThisFrame()?1:0)-(west.WasPressedThisFrame()?1:0),cursorShift.Y+(up.WasPressedThisFrame()?1:0)-(down.WasPressedThisFrame()?1:0));
            }
            world.SetPlacementTarget(dragStation,previewRotation);
            if(inside&&!overUI)
            {
                var shape=session.PreviewPlacement(dragStation,cell,previewRotation).Station;
                if(shape==null){CancelGesture();return;}
                var grab=warehousePlacement?new Cell(shape.Width/2,shape.Height/2):offset;
                previewAnchor=new Cell(cell.X-grab.X+cursorShift.X,cell.Y-grab.Y+cursorShift.Y);
                ShowPreview(session.PreviewPlacement(dragStation,previewAnchor,previewRotation));
                if(left.WasPressedThisFrame())
                {
                    if(lastPreview.Allowed){Commit(new GameAction(warehousePlacement?GameActionKind.DeployEquipment:GameActionKind.PlaceStation,dragStation,value:lastPreview.Station.Rotation,anchor:lastPreview.Station.Anchor));CancelGesture(commitPending);}
                    else audio?.Play("ui-denied");
                }
            }
            else {world.ClearPreview();lastPreview=null;placementUi?.ShowPlacementPreview(new PlacementPreview(null,false,localization.Text("text.beed916e0d44")));}
        }
        public void CancelGesture(bool keepPreview=false)
        {
            dragging=false;panning=false;cursorPlacement=false;warehousePlacement=false;dragStation=null;lastPreview=null;
            if(!keepPreview){world.SetPlacementTarget(null,0);world.ClearPreview();placementUi?.EndEquipmentPlacement();placementUi?.ShowPlacementPreview(null);}
            gate.SetDragState(false);
        }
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
            finally{commitPending=false;if(!disposed){world.SetPlacementTarget(null,0);world.ClearPreview();placementUi?.EndEquipmentPlacement();placementUi?.ShowPlacementPreview(null);}}
        }
        private void PlayFeedback(GameAction action,CommandResult result)
        {audio?.Play(result.Succeeded?(action.Kind==GameActionKind.RotateStation?"station-rotate":"station-place"):"ui-denied");}
        public void Dispose(){if(disposed)return;CancelGesture();disposed=true;lifetime.Cancel();map.Disable();map.Dispose();lifetime.Dispose();}
    }
}
