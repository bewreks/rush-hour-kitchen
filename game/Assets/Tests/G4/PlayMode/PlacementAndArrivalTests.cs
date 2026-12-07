using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Persistence;
using RHK.Presentation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace RHK.Tests.G4
{
 public sealed class PlacementAndArrivalTests
 {
  CampaignController controller;PlayableKitchenView view;GameObject owner,cameraObject,lightObject;Camera camera;
  RenderTexture target;Color ambient;AmbientMode mode;bool reducedMotion;
  [UnitySetUp] public IEnumerator Setup()
  {
   ambient=RenderSettings.ambientLight;mode=RenderSettings.ambientMode;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.65f,.65f);
   owner=new GameObject("QA placement and arrival");owner.layer=31;
   cameraObject=new GameObject("Arrival camera");camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.orthographicSize=3;camera.aspect=4f/3;camera.cullingMask=1<<31;
   camera.transform.position=new Vector3(-7,8,9);camera.transform.LookAt(new Vector3(.5f,.8f,.5f));camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.84f,.68f);
   lightObject=new GameObject("Arrival key light");var light=lightObject.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.1f;light.cullingMask=1<<31;light.transform.rotation=Quaternion.Euler(50,-30,0);
   target=new RenderTexture(800,600,24);target.Create();camera.targetTexture=target;
   controller=new CampaignController(new MemoryRepository(),new JsonCampaignSaveCodec());
   var initialize=controller.InitializeAsync(CancellationToken.None);yield return new WaitUntil(()=>initialize.IsCompleted);Assert.That(initialize.Result.Succeeded,Is.True);
   yield return Act(new GameAction(GameActionKind.NewCampaign));yield return Act(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));yield return Act(new GameAction(GameActionKind.SkipTutorial));
  }
  [UnityTearDown] public IEnumerator Cleanup()
  {
   view?.Dispose();controller?.Dispose();if(camera!=null)camera.targetTexture=null;if(target!=null){target.Release();UnityEngine.Object.Destroy(target);}
   UnityEngine.Object.Destroy(owner);UnityEngine.Object.Destroy(cameraObject);UnityEngine.Object.Destroy(lightObject);
   RenderSettings.ambientLight=ambient;RenderSettings.ambientMode=mode;yield return null;
  }
  IEnumerator Act(GameAction action)
  {var task=controller.ExecuteAsync(action,CancellationToken.None);yield return new WaitUntil(()=>task.IsCompleted);Assert.That(task.Result.Succeeded,Is.True,action.Kind+": "+task.Result.Detail);}
  void CreateView()
  {
   view=new PlayableKitchenView(owner.transform,camera,controller.CurrentSession,Resources.Load<PlayableSceneAssets>("PlayableSceneAssets"),()=>reducedMotion);
   view.Render(controller.CurrentSession.Snapshot);foreach(var t in view.Root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
  }
  int GreenCells()=>Enumerable.Range(0,6).SelectMany(y=>Enumerable.Range(0,8).Select(x=>view.Root.Find("Placement "+x+","+y))).Count(t=>t.gameObject.activeSelf&&t.GetComponent<Renderer>().sharedMaterial.color.g>t.GetComponent<Renderer>().sharedMaterial.color.r);
  int Clouds()=>view.Root.Cast<Transform>().Count(t=>t.name.StartsWith("Chef arrival ")&&t.gameObject.activeSelf);
  [UnityTest] public IEnumerator ManualExperiment_AreaPersistsWithoutGhostAndPreparationHidesChefs()
  {
   yield return Act(new GameAction(GameActionKind.BuyEquipment,value:(int)StationKind.Fridge));CreateView();
   string id=controller.Export().Checkpoint.Equipment.Single().Id;
   view.SetPlacementTarget(id,0);view.Render(controller.CurrentSession.Snapshot);
   Assert.That(GreenCells(),Is.EqualTo(4),"Highlight must exist before any cursor preview");
   foreach(string chef in new[]{"anya","timur"})Assert.That(view.Root.Find(chef).gameObject.activeSelf,Is.False);
   var before=controller.CurrentSession.Snapshot.Shift.ToCanonicalString();
   view.ShowPreview(controller.CurrentSession.PreviewPlacement(id,new Cell(3,1),0));view.Render(controller.CurrentSession.Snapshot);
   view.ClearPreview();view.Render(controller.CurrentSession.Snapshot);yield return null;
   Assert.That(GreenCells(),Is.EqualTo(4),"Leaving kitchen hides ghost, never the selected station's allowed area");Assert.That(view.Root.Find(id),Is.Null);
   view.SetPlacementTarget(id,3);view.Render(controller.CurrentSession.Snapshot);Assert.That(GreenCells(),Is.Zero,"No alternative rotation in the teaching kitchen");
   Assert.That(controller.CurrentSession.Snapshot.Shift.ToCanonicalString(),Is.EqualTo(before));
   view.SetPlacementTarget(null,0);view.Render(controller.CurrentSession.Snapshot);Assert.That(GreenCells(),Is.Zero,"Explicit cancellation ends selection");
   yield return Act(new GameAction(GameActionKind.BuyEquipment,value:(int)StationKind.Prep));
   var prepId=controller.Export().Checkpoint.Equipment.Single(e=>e.Kind==(int)StationKind.Prep).Id;
   view.SetPlacementTarget(prepId,0);view.Render(controller.CurrentSession.Snapshot);
   Assert.That(GreenCells(),Is.EqualTo(4),"Exactly one 2x2 prep position");
   var outlines=view.Root.Cast<Transform>().Where(t=>t.name.StartsWith("Allowed placement ")&&t.gameObject.activeSelf).ToArray();Assert.That(outlines.Length,Is.EqualTo(1));
   foreach(var outline in outlines)
   {
    var points=new Vector3[4];outline.GetComponent<LineRenderer>().GetPositions(points);
    Assert.That(points.Max(p=>p.x)-points.Min(p=>p.x),Is.EqualTo(1).Within(.001));
    Assert.That(points.Max(p=>p.z)-points.Min(p=>p.z),Is.EqualTo(1).Within(.001),"Every option is 2x2 half-metre tiles");
   }
  }
  [UnityTest] public IEnumerator ManualExperiment_ChefsAppearInSmokeOnceAndRespectReducedMotion()
  {
   foreach(var kind in new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly})
   {
    yield return Act(new GameAction(GameActionKind.BuyEquipment,value:(int)kind));
    var id=controller.Export().Checkpoint.Equipment.Single(e=>e.Kind==(int)kind).Id;
    yield return Act(new GameAction(GameActionKind.DeployEquipment,id,flag:true));
   }
   yield return Act(new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));yield return Act(new GameAction(GameActionKind.ForecastCart));yield return Act(new GameAction(GameActionKind.BuyCart));yield return Act(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));CreateView();
   Assert.That(view.Root.Find("anya").gameObject.activeSelf,Is.False);yield return Act(new GameAction(GameActionKind.Start));
   var snapshot=controller.CurrentSession.Snapshot;var before=snapshot.Shift.ToCanonicalString();
   view.ArrivalPresentationReady=false;view.Render(snapshot,4f);
   Assert.That(Clouds(),Is.Zero,"Preparation/loading must not start an unseen appearance");Assert.That(view.Root.Find("anya").gameObject.activeSelf,Is.False);
   view.ArrivalPresentationReady=true;view.Render(snapshot,4f);
   Assert.That(Clouds(),Is.EqualTo(2));Assert.That(view.Root.Find("anya").gameObject.activeSelf,Is.False);
   Assert.That(view.Root.GetComponentsInChildren<Collider>().Any(c=>c.enabled),Is.False,"Smoke must not own input colliders");
   for(int frame=0;frame<40;frame++){view.Render(snapshot,.05f);Capture(frame);yield return null;}
   Assert.That(Clouds(),Is.Zero);Assert.That(view.Root.Find("anya").gameObject.activeSelf&&view.Root.Find("timur").gameObject.activeSelf,Is.True);
   view.Render(snapshot,.5f);Assert.That(Clouds(),Is.Zero,"Service redraw must not replay arrival");
   Assert.That(controller.CurrentSession.Snapshot.Shift.ToCanonicalString(),Is.EqualTo(before),"Presentation animation never advances gameplay");
   view.Dispose();yield return null;reducedMotion=true;CreateView();Assert.That(Clouds(),Is.Zero);Assert.That(view.Root.Find("anya").gameObject.activeSelf,Is.True);
  }
  void Capture(int frame)
  {
   camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(800,600,TextureFormat.RGBA32,false);
   try{image.ReadPixels(new Rect(0,0,800,600),0,0);image.Apply();Directory.CreateDirectory("../experiments/manual-orders/results/captures");File.WriteAllBytes("../experiments/manual-orders/results/captures/chef-arrival-"+frame.ToString("D2")+".png",image.EncodeToPNG());}
   finally{RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
  }
  sealed class MemoryRepository:ISaveRepository
  {
   string primary,backup;
   public Task<SaveReadResult> ReadAsync(CancellationToken token)=>Task.FromResult(new SaveReadResult(true,primary,backup));
   public Task<SaveWriteResult> WriteAsync(string value,string previous,CancellationToken token){primary=value;if(previous!=null)backup=previous;return Task.FromResult(new SaveWriteResult(true));}
  }
 }
}
