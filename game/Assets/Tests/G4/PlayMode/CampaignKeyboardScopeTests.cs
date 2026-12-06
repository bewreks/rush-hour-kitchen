using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Bootstrap;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Persistence;
using RHK.Presentation;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using VContainer;

namespace RHK.Tests.G4
{
    public sealed class CampaignKeyboardScopeTests : InputTestFixture
    {
        private GameObject appObject,cameraObject;private GameAppLifetimeScope app;private PlayableSceneAssets assets;
        private Keyboard keyboard;private CampaignController controller;private GameLoop loop;private Repository repository;private UIDocument document;
        private VisualElement observedRoot;private EventCallback<NavigationMoveEvent> navigationObserver;
        private RenderTexture panelTarget;private string testedStationId;
        public override void Setup(){base.Setup();keyboard=InputSystem.AddDevice<Keyboard>();InputSystem.AddDevice<Mouse>();}
        public override void TearDown(){CleanupObjects();base.TearDown();}
        [UnityTest] public IEnumerator G4_UI_INPUT_001_RealScopeWorldKeyboardFocusSurvivesImmediateAndDeferredPlacementSaves()
        {
            foreach(bool defer in new[]{false,true})
            {
                yield return BuildScope();
                yield return Complete(controller.ExecuteAsync(new GameAction(GameActionKind.NewCampaign),CancellationToken.None));
                yield return Complete(controller.ExecuteAsync(new GameAction(GameActionKind.SkipTutorial),CancellationToken.None));
                yield return EquipFridgeForInput();
                yield return Complete(controller.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen),CancellationToken.None));
                yield return null;yield return null;RefreshBindings();
                panelTarget=new RenderTexture(1366,768,24);panelTarget.Create();document.panelSettings.targetTexture=panelTarget;
                document.rootVisualElement.style.width=Length.Percent(100);document.rootVisualElement.style.height=Length.Percent(100);document.rootVisualElement.style.flexGrow=1;
                yield return null;yield return null;
                Assert.That(document.rootVisualElement.worldBound.height,Is.GreaterThan(0),"Native navigation requires real panel geometry.");
                ObserveNativeNavigation(defer);
                for(int wait=0;wait<30&&loop.Ui.Loading.IsVisible;wait++)yield return null;
                loop.Ui.FocusWorld();yield return null;yield return null;repository.Defer=defer;
                Assert.That(loop.Ui.IsKeyboardCaptured,Is.False,Describe("initial world focus",defer));
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.DownArrow));yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return Settle(new Cell(0,5),0,"first Down",defer);
                yield return NativeWorldNavigation(new Vector2(0,-1),"Down default after save",defer);
                // No refocus or pointer click here: this is the observed Web regression.
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.R));yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return Settle(new Cell(0,5),1,"R after save",defer);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.RightArrow));yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return Settle(new Cell(1,5),1,"Right after second save",defer);
                yield return NativeWorldNavigation(new Vector2(1,0),"Right default after save",defer);
                yield return NativeWorldNavigation(new Vector2(0,1),"Up default after save",defer);
                yield return NativeWorldNavigation(new Vector2(-1,0),"Left default after save",defer);
                yield return GenuineUiNavigationStillWorks(defer);
                Assert.That(controller.CurrentSession.Snapshot.Error,Is.Null);
                CleanupObjects();yield return null;yield return null;
            }
        }
        [UnityTest] public IEnumerator G4_UI_INPUT_002_ReplayedCachedNullPanelTargetRetainsWorldOwnershipWithoutStealingModalOrUiNavigation()
        {
            yield return BuildScope();
            yield return Complete(controller.ExecuteAsync(new GameAction(GameActionKind.NewCampaign),CancellationToken.None));
            yield return Complete(controller.ExecuteAsync(new GameAction(GameActionKind.SkipTutorial),CancellationToken.None));
                yield return EquipFridgeForInput();
            yield return Complete(controller.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen),CancellationToken.None));
            RefreshBindings();panelTarget=new RenderTexture(1366,768,24);panelTarget.Create();document.panelSettings.targetTexture=panelTarget;
            document.rootVisualElement.style.width=Length.Percent(100);document.rootVisualElement.style.height=Length.Percent(100);document.rootVisualElement.style.flexGrow=1;
            yield return null;yield return null;loop.Ui.FocusWorld();yield return null;yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.DownArrow));yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return Settle(new Cell(0,5),0,"queued Down before fallback replay",false);
            foreach(var direction in new[]{Vector2.down,Vector2.right,Vector2.up,Vector2.left})
            {
                yield return ReplayCachedNullDirection(direction,true);
                document.rootVisualElement.Q("world-area").Blur();yield return null;
                Assert.That(document.rootVisualElement.focusController.focusedElement,Is.Null,"Reproduce the observed world FocusOut→null gap, not an already focused proxy.");
                yield return ReplayCachedNullDirection(direction,true);
            }
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.R));yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return Settle(new Cell(0,5),1,"fresh R after panel-root replay",false);
            yield return GenuineUiNavigationStillWorks(false);

            var settings=document.rootVisualElement.Q<Button>("settings");
            using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=settings;settings.SendEvent(submit);}yield return null;yield return null;
            Assert.That(loop.Ui.IsModalOpen,Is.True);string before=controller.CurrentSession.Snapshot.Shift.ToCanonicalString();
            yield return ReplayCachedNullDirection(Vector2.down,false);
            var modal=document.rootVisualElement.Q("game-settings");var focused=document.rootVisualElement.focusController.focusedElement as VisualElement;
            Assert.That(modal,Is.Not.Null);Assert.That(focused!=null&&(focused==modal||modal.Contains(focused)),Is.True,"Panel fallback must keep focus in the modal owner.");
            Assert.That(controller.CurrentSession.Snapshot.Shift.ToCanonicalString(),Is.EqualTo(before));
            Assert.That(loop.Ui.Navigation.CloseTopWindow(),Is.True);yield return null;yield return null;

            var panelRoot=document.rootVisualElement.panel.visualTree;loop.Ui.Dispose();
            var successor=new Button {name="qa-successor-owner",text="Successor owner"};document.rootVisualElement.Add(successor);successor.Focus();yield return null;
            int reached=0;EventCallback<NavigationMoveEvent> successorObserver=evt=>reached++;panelRoot.RegisterCallback(successorObserver);
            try
            {
                using(var navigation=NavigationMoveEvent.GetPooled(Vector2.down)){navigation.target=panelRoot;panelRoot.SendEvent(navigation);}
                yield return null;yield return null;
                Assert.That(reached,Is.EqualTo(1),"Disposed UI must not consume a successor owner's panel event.");
                Assert.That(document.rootVisualElement.focusController.focusedElement,Is.SameAs(successor));
                Assert.That(controller.CurrentSession.Snapshot.Shift.ToCanonicalString(),Is.EqualTo(before));
            }
            finally { panelRoot.UnregisterCallback(successorObserver);successor.RemoveFromHierarchy(); }
        }
        private IEnumerator ReplayCachedNullDirection(Vector2 direction,bool expectWorld)
        {
            var panelRoot=document.rootVisualElement.panel.visualTree;
            // Explicit replay of DefaultEventSystem.SendFocusBasedEvent's documented
            // cached-null fallback. This is NOT a native provider integration pass.
            using(var navigation=NavigationMoveEvent.GetPooled(direction)){navigation.target=panelRoot;panelRoot.SendEvent(navigation);}
            yield return null;yield return null;Debug.Log(Describe("cached-null PANEL replay "+direction,false));
            if(expectWorld)
            {
                Assert.That(document.rootVisualElement.focusController.focusedElement,Is.SameAs(document.rootVisualElement.Q("world-area")),Describe("panel-root fallback",false));
                Assert.That(loop.Ui.IsKeyboardCaptured,Is.False,Describe("panel-root fallback",false));
            }
            else { Assert.That(loop.Ui.IsModalOpen,Is.True);Assert.That(loop.Ui.IsKeyboardCaptured,Is.True); }
        }
        private IEnumerator EquipFridgeForInput()
        {
            yield return Complete(controller.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen),CancellationToken.None));
            yield return Complete(controller.ExecuteAsync(new GameAction(GameActionKind.BuyEquipment,value:(int)RHK.Kitchen.Contracts.StationKind.Fridge),CancellationToken.None));
            testedStationId=controller.CurrentSession.Snapshot.Equipment.Owned.Single(e=>e.Kind==RHK.Kitchen.Contracts.StationKind.Fridge).Id;
            yield return Complete(controller.ExecuteAsync(new GameAction(GameActionKind.DeployEquipment,testedStationId,anchor:new Cell(0,6)),CancellationToken.None));
            var selected=controller.CurrentSession.Execute(new GameAction(GameActionKind.SelectStation,testedStationId));Assert.That(selected.Succeeded,Is.True);
        }
        private IEnumerator BuildScope()
        {
            cameraObject=new GameObject("QA keyboard scope camera");var camera=cameraObject.AddComponent<Camera>();camera.orthographic=true;
            var rig=cameraObject.AddComponent<CinemachineCamera>();rig.transform.position=new Vector3(-7,9,10);rig.transform.rotation=Quaternion.LookRotation(new Vector3(0,.65f,0)-rig.transform.position,Vector3.up);
            appObject=new GameObject("QA keyboard scope app");appObject.SetActive(false);app=appObject.AddComponent<GameAppLifetimeScope>();
            app.AutoStart=false;app.EnableCampaignFlow=true;assets=UnityEngine.Object.Instantiate(Resources.Load<PlayableSceneAssets>("PlayableSceneAssets"));
            repository=new Repository();app.Assets=assets;app.SceneCamera=camera;app.Rig=rig;app.AudioOverride=new Audio();app.SaveRepositoryOverride=repository;app.SaveCodecOverride=new JsonCampaignSaveCodec();
            appObject.SetActive(true);yield return null;yield return null;app.NewCampaign(GamePage.MainMenu);yield return null;yield return null;
            controller=app.CurrentCampaign.Controller;Assert.That(controller,Is.Not.Null);yield return Complete(controller.WaitForPendingAsync(CancellationToken.None));
        }
        private void RefreshBindings()
        {var shift=app.CurrentCampaign.CurrentShift;loop=shift.Container.Resolve<GameLoop>();document=shift.GetComponentInChildren<UIDocument>(true);}
        private IEnumerator NativeWorldNavigation(Vector2 movement,string stage,bool defer)
        {
            var world=document.rootVisualElement.Q("world-area");
            Assert.That(document.rootVisualElement.focusController.focusedElement,Is.SameAs(world),Describe(stage,defer));
            // Exercise Toolkit's real directional default action. This supplies the
            // UI event explicitly because InputTestFixture resets project-wide UI actions.
            using(var navigation=NavigationMoveEvent.GetPooled(movement)){navigation.target=world;world.SendEvent(navigation);}
            yield return null;yield return null;
            Debug.Log(Describe(stage,defer));
            Assert.That(document.rootVisualElement.focusController.focusedElement,Is.SameAs(world),Describe(stage,defer));
            Assert.That(loop.Ui.IsKeyboardCaptured,Is.False,Describe(stage,defer));
        }
        private IEnumerator GenuineUiNavigationStillWorks(bool defer)
        {
            var root=document.rootVisualElement;var world=root.Q("world-area");
            using(var next=NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Next)){next.target=world;world.SendEvent(next);}
            yield return null;yield return null;
            Assert.That(root.focusController.focusedElement,Is.Not.SameAs(world),"Tab-style Next must remain available: "+Describe("Next",defer));
            Assert.That(loop.Ui.IsKeyboardCaptured,Is.True,Describe("Next reaches UI",defer));
            var rotate=root.Q<Button>("rotate-station");Assert.That(rotate,Is.Not.Null);rotate.Focus();yield return null;
            Assert.That(root.focusController.focusedElement,Is.SameAs(rotate));
            using(var down=NavigationMoveEvent.GetPooled(new Vector2(0,-1))){down.target=rotate;rotate.SendEvent(down);}
            yield return null;yield return null;
            Assert.That(root.focusController.focusedElement,Is.Not.SameAs(rotate),"Directional navigation on a genuine UI control must remain active.");
            Assert.That(root.focusController.focusedElement,Is.Not.SameAs(world));
            Assert.That(loop.Ui.IsKeyboardCaptured,Is.True,Describe("UI directional navigation",defer));
        }
        private void ObserveNativeNavigation(bool defer)
        {
            observedRoot=document.rootVisualElement;var observedDocument=document;
            navigationObserver=evt=>
            {
                string target=(evt.target as VisualElement)?.name;var direction=evt.direction;
                Debug.Log("G4_SCOPE_NAV before direction="+direction+" target="+target+" "+Describe("native navigation",defer));
                observedRoot.schedule.Execute(()=>
                {
                    if(observedDocument==null)return;
                    var focused=observedDocument.rootVisualElement.focusController.focusedElement as VisualElement;
                    Debug.Log("G4_SCOPE_NAV after direction="+direction+" target="+target+" focused="+focused?.GetType().Name+"/"+focused?.name+" frame="+Time.frameCount);
                });
            };
            observedRoot.RegisterCallback(navigationObserver,TrickleDown.TrickleDown);
        }
        private IEnumerator Settle(Cell anchor,int rotation,string stage,bool defer)
        {
            bool acknowledged=false;
            for(int wait=0;wait<90;wait++)
            {
                RefreshBindings();
                if(repository.Pending!=null&&!repository.Pending.Task.IsCompleted)
                {
                    Assert.That(defer,Is.True);yield return null;repository.Complete();acknowledged=true;
                }
                var station=controller.CurrentSession.Snapshot.Shift.Stations.Single(s=>s.Id==testedStationId);
                if(station.Anchor==anchor&&station.Rotation==rotation&&!loop.Ui.Loading.IsVisible)
                {
                    yield return null;yield return null;RefreshBindings();
                    Debug.Log(Describe(stage,defer));
                    Assert.That(loop.Ui.IsKeyboardCaptured,Is.False,Describe(stage,defer));
                    Assert.That((document.rootVisualElement.focusController.focusedElement as VisualElement)?.name,Is.EqualTo("world-area"),Describe(stage,defer));
                    if(defer)Assert.That(acknowledged,Is.True,"The deferred case must really cross an ACK boundary.");
                    yield break;
                }
                yield return null;
            }
            var actual=controller.CurrentSession.Snapshot.Shift.Stations.Single(s=>s.Id==testedStationId);
            Assert.Fail(Describe(stage,defer)+" expected="+anchor+"/"+rotation+" actual="+actual.Anchor+"/"+actual.Rotation);
        }
        private string Describe(string stage,bool defer)
        {
            var focused=document.rootVisualElement.focusController.focusedElement as VisualElement;var ancestry=new List<string>();
            for(var current=focused;current!=null;current=current.parent)ancestry.Add(current.name+":"+current.resolvedStyle.display);
            return "G4_KEYBOARD_SCOPE "+stage+" deferred="+defer+" frame="+Time.frameCount+" focus="+focused?.GetType().Name+"/"+focused?.name+" attached="+(focused?.panel!=null)+" ancestors="+string.Join(" > ",ancestry)+" captured="+loop.Ui.IsKeyboardCaptured+" loader="+loop.Ui.Loading.IsVisible+" revision="+controller.Export().Revision;
        }
        private static IEnumerator Complete(Task<CommandResult> task)
        {
            for(int wait=0;wait<90&&!task.IsCompleted;wait++)yield return null;
            Assert.That(task.IsCompleted,Is.True);Assert.That(task.IsFaulted,Is.False,task.Exception?.ToString());Assert.That(task.IsCanceled,Is.False);
            Assert.That(task.Result.Succeeded,Is.True,task.Result.Detail);yield return null;
        }
        private void CleanupObjects()
        {
            if(observedRoot!=null&&navigationObserver!=null)observedRoot.UnregisterCallback(navigationObserver,TrickleDown.TrickleDown);observedRoot=null;navigationObserver=null;
            if(document!=null&&document.panelSettings!=null)document.panelSettings.targetTexture=null;
            if(app!=null)app.Dispose();if(appObject!=null)UnityEngine.Object.DestroyImmediate(appObject);if(cameraObject!=null)UnityEngine.Object.DestroyImmediate(cameraObject);if(assets!=null)UnityEngine.Object.DestroyImmediate(assets);
            if(panelTarget!=null){panelTarget.Release();UnityEngine.Object.DestroyImmediate(panelTarget);panelTarget=null;}
            app=null;appObject=null;cameraObject=null;assets=null;
        }
        private sealed class Storage : ICampaignTextStorage
        {
            private readonly Dictionary<string,string>values=new Dictionary<string,string>();public string Read(string key)=>values.TryGetValue(key,out var value)?value:null;public void Write(string key,string value){values[key]=value;}
        }
        private sealed class Repository : ISaveRepository
        {
            private readonly CampaignSaveRepository inner=new CampaignSaveRepository(new Storage());public bool Defer;public TaskCompletionSource<SaveWriteResult>Pending;
            private string primary,backup;private CancellationToken token;
            public Task<SaveReadResult>ReadAsync(CancellationToken ct)=>inner.ReadAsync(ct);
            public Task<SaveWriteResult>WriteAsync(string next,string previous,CancellationToken ct)
            {if(!Defer)return inner.WriteAsync(next,previous,ct);primary=next;backup=previous;token=ct;Pending=new TaskCompletionSource<SaveWriteResult>();return Pending.Task;}
            public void Complete(){Pending.SetResult(inner.WriteAsync(primary,backup,token).GetAwaiter().GetResult());}
        }
        private sealed class Audio : IGameAudio
        {
            public bool IsReady=>true;public float MusicLevel=>1;public float SfxLevel=>1;public Task PrepareAsync(CancellationToken ct,IProgress<float?> progress=null)=>Task.CompletedTask;
            public void SetServiceMusic(int activeOrders, float closingProgress) { }
            public void SetStage(GameAudioStage stage){}public void Play(string cue){}public void SetLevels(float music,float sfx){}public void SetSuspended(bool suspended){}public void StopShiftEffects(){}public void Dispose(){}
        }
    }
}
