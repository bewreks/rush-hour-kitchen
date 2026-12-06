using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Bootstrap;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using System.Linq;
using RHK.Persistence;
using RHK.Presentation;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using VContainer;

namespace RHK.Tests.G4
{
    public sealed class CampaignScopeTests
    {
        private GameObject appObject,cameraObject;private GameAppLifetimeScope app;private PlayableSceneAssets assets;private Audio audio;
        [UnitySetUp] public IEnumerator Setup()
        {
            cameraObject=new GameObject("QA G4 camera");var camera=cameraObject.AddComponent<Camera>();var rig=cameraObject.AddComponent<CinemachineCamera>();
            appObject=new GameObject("QA G4 app");appObject.SetActive(false);app=appObject.AddComponent<GameAppLifetimeScope>();
            app.AutoStart=false;app.EnableCampaignFlow=true;assets=UnityEngine.Object.Instantiate(Resources.Load<PlayableSceneAssets>("PlayableSceneAssets"));
            Assert.That(assets,Is.Not.Null);app.Assets=assets;app.SceneCamera=camera;app.Rig=rig;audio=new Audio();app.AudioOverride=audio;app.SaveCodecOverride=new JsonCampaignSaveCodec();yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(app!=null)app.Dispose();if(appObject!=null)UnityEngine.Object.Destroy(appObject);if(cameraObject!=null)UnityEngine.Object.Destroy(cameraObject);if(assets!=null)UnityEngine.Object.Destroy(assets);yield return null;yield return null;
        }
        [UnityTest] public IEnumerator G4_SCOPE_001_RealControllerTransitionHostRetainsOldScopeOnAuthoringFailureAndCommitsOnlyASuccessfulRetry()
        {
            var repository=new Repository();app.SaveRepositoryOverride=repository;yield return StartApp();
            var campaign=app.CurrentCampaign;var controller=campaign.Controller;Assert.That(controller,Is.Not.Null);
            yield return Completed(controller.ExecuteAsync(new GameAction(GameActionKind.NewCampaign),CancellationToken.None),true);
            var oldShift=campaign.CurrentShift;var oldSession=oldShift.Session;var oldWorld=oldShift.Container.Resolve<GameLoop>().World.Root.gameObject;
            string saved=repository.Storage.Values["primary"];int stops=audio.Stops;var fridge=assets.fridge;assets.fridge=null;
            yield return Completed(controller.ExecuteAsync(new GameAction(GameActionKind.NewCampaign),CancellationToken.None),false);
            yield return null;yield return null;
            Assert.That(campaign.CurrentShift,Is.SameAs(oldShift));Assert.That(controller.CurrentSession,Is.SameAs(oldSession));Assert.That(oldWorld!=null,Is.True);
            Assert.That(repository.Storage.Values["primary"],Is.EqualTo(saved));Assert.That(audio.Stops,Is.EqualTo(stops));
            Assert.That(app.GetComponentsInChildren<GameShiftLifetimeScope>(true).Length,Is.EqualTo(1));
            Assert.That(oldSession.Execute(new GameAction(GameActionKind.Navigate,page:GamePage.Shopping)).Succeeded,Is.True);
            assets.fridge=fridge;
            yield return Completed(controller.ExecuteAsync(new GameAction(GameActionKind.RetryCampaign),CancellationToken.None),true);yield return null;
            Assert.That(campaign.CurrentShift,Is.Not.SameAs(oldShift));Assert.That(oldWorld==null,Is.True);Assert.That(audio.Stops,Is.EqualTo(stops+1));
            Assert.That(oldSession.Execute(new GameAction(GameActionKind.SelectStation,"fridge")).Failure,Is.EqualTo(FailureCode.Disposed));
            Assert.That(campaign.CurrentShift.Session,Is.SameAs(controller.CurrentSession));
            Assert.That(campaign.CurrentShift.GetComponentsInChildren<UIDocument>(true).Length,Is.EqualTo(1));
            Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(500));
            Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned,Is.Empty);
        }
        [UnityTest] public IEnumerator G4_SCOPE_002_DestroyingCampaignCancelsItsInitialLoaderAndLateReadCannotAdoptIntoTheReplacement()
        {
            var repository=new Repository {HoldRead=true};app.SaveRepositoryOverride=repository;yield return StartApp();
            var campaign=app.CurrentCampaign;var oldController=campaign.Controller;var oldSession=campaign.CurrentShift.Session;
            var oldWorld=campaign.CurrentShift.Container.Resolve<GameLoop>().World.Root.gameObject;
            Assert.That(campaign.CurrentShift.Container.Resolve<GameLoop>().Ui.Loading.IsRunning,Is.True);
            app.EndCampaign();Assert.That(repository.ReadToken.IsCancellationRequested,Is.True);
            var oldData=CampaignRules.NewCampaign("qa-late-old-campaign");repository.Reading.SetResult(new SaveReadResult(true,new JsonCampaignSaveCodec().Encode(oldData)));
            yield return null;yield return null;Assert.That(app.CurrentCampaign,Is.Null);Assert.That(oldWorld==null,Is.True);
            Assert.That(oldSession.Execute(new GameAction(GameActionKind.Start)).Failure,Is.EqualTo(FailureCode.Disposed));
            repository.HoldRead=false;app.NewCampaign(GamePage.MainMenu);yield return null;yield return null;
            Assert.That(app.CurrentCampaign.Controller,Is.Not.SameAs(oldController));
            Assert.That(app.CurrentCampaign.Controller.Export().CampaignId,Is.Not.EqualTo("qa-late-old-campaign"));
            Assert.That(app.CurrentCampaign.CurrentShift.Session.Snapshot.HasCampaign,Is.False);
        }
        [UnityTest] public IEnumerator V2_SCOPE_001_BuyDeployAndStoreReconcileTheActualSceneByOwnedIdentity()
        {
            var repository=new Repository();app.SaveRepositoryOverride=repository;yield return StartApp();var campaign=app.CurrentCampaign;var controller=campaign.Controller;
            yield return Completed(controller.ExecuteAsync(new GameAction(GameActionKind.NewCampaign),CancellationToken.None),true);
            yield return Completed(controller.ExecuteAsync(new GameAction(GameActionKind.SkipTutorial),CancellationToken.None),true);
            yield return Completed(controller.ExecuteAsync(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen),CancellationToken.None),true);
            var loop=campaign.CurrentShift.Container.Resolve<GameLoop>();
            Assert.That(controller.CurrentSession.Snapshot.Shift.Stations.Count(s=>!s.IsFixed),Is.Zero);
            var ids=new System.Collections.Generic.List<string>();
            for(int i=0;i<2;i++)
            {
                yield return Completed(controller.ExecuteAsync(new GameAction(GameActionKind.BuyEquipment,value:(int)StationKind.Prep),CancellationToken.None),true);
                string id=controller.CurrentSession.Snapshot.Equipment.Owned.Single(e=>!ids.Contains(e.Id)).Id;ids.Add(id);yield return null;
                Assert.That(loop.World.Root.Find(id),Is.Null,"Buying into the warehouse cannot create an already-installed model.");
                yield return Completed(controller.ExecuteAsync(new GameAction(GameActionKind.DeployEquipment,id,anchor:new Cell(i*3,2)),CancellationToken.None),true);yield return null;
                var model=loop.World.Root.Find(id);Assert.That(model,Is.Not.Null);Assert.That(model.GetComponentsInChildren<Renderer>(true).Length,Is.GreaterThan(0));
                Assert.That(model.position,Is.EqualTo(KitchenCoordinateMapper.StationPosition(controller.CurrentSession.Snapshot.Shift.Stations.Single(s=>s.Id==id))));
            }
            Assert.That(loop.World.Root.Find(ids[0]),Is.Not.SameAs(loop.World.Root.Find(ids[1])));
            yield return Completed(controller.ExecuteAsync(new GameAction(GameActionKind.StoreEquipment,ids[0]),CancellationToken.None),true);yield return null;yield return null;
            Assert.That(loop.World.Root.Find(ids[0]),Is.Null);Assert.That(loop.World.Root.Find(ids[1]),Is.Not.Null);
            Assert.That(controller.CurrentSession.Snapshot.Equipment.Owned.Count,Is.EqualTo(2));Assert.That(controller.CurrentSession.Snapshot.Shift.Money,Is.EqualTo(380));
        }
        private IEnumerator StartApp()
        {appObject.SetActive(true);yield return null;yield return null;app.NewCampaign(GamePage.MainMenu);yield return null;yield return null;}
        private static IEnumerator Completed(Task<CommandResult> task,bool success)
        {
            for(int i=0;i<180&&!task.IsCompleted;i++)yield return null;
            Assert.That(task.IsCompleted,Is.True,"A campaign operation did not complete in 180 editor frames.");
            Assert.That(task.IsFaulted,Is.False,task.Exception?.ToString());Assert.That(task.IsCanceled,Is.False);
            Assert.That(task.Result.Succeeded,Is.EqualTo(success),task.Result.Detail);yield return null;
        }
        private sealed class TextStorage : ICampaignTextStorage
        {
            public readonly Dictionary<string,string>Values=new Dictionary<string,string>();public string Read(string key)=>Values.TryGetValue(key,out var value)?value:null;
            public void Write(string key,string value){Values[key]=value;}
        }
        private sealed class Repository : ISaveRepository
        {
            public readonly TextStorage Storage=new TextStorage();private CampaignSaveRepository inner;public bool HoldRead;public CancellationToken ReadToken;
            public TaskCompletionSource<SaveReadResult> Reading;
            public Task<SaveReadResult>ReadAsync(CancellationToken token)
            {ReadToken=token;if(HoldRead){Reading=new TaskCompletionSource<SaveReadResult>();return Reading.Task;}return (inner??(inner=new CampaignSaveRepository(Storage))).ReadAsync(token);}
            public Task<SaveWriteResult>WriteAsync(string primary,string backup,CancellationToken token)=>(inner??(inner=new CampaignSaveRepository(Storage))).WriteAsync(primary,backup,token);
        }
        private sealed class Audio : IGameAudio
        {
            public int Stops;public bool IsReady=>true;public float MusicLevel=>1;public float SfxLevel=>1;
            public Task PrepareAsync(CancellationToken token,IProgress<float?> progress=null)=>Task.CompletedTask;
            public void SetServiceMusic(int activeOrders, float closingProgress) { }
            public void SetStage(GameAudioStage stage){}public void Play(string cue){}public void SetLevels(float music,float sfx){}public void SetSuspended(bool suspended){}public void StopShiftEffects(){Stops++;}public void Dispose(){}
        }
    }
}
