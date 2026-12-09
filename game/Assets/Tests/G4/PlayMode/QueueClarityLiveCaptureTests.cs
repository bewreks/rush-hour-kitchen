using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Persistence;
using RHK.Presentation;
using RHK.Orders.Contracts;
using RHK.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RHK.Tests.G4
{
 public sealed class QueueClarityLiveCaptureTests
 {
  [Serializable] public sealed class SceneLight { public Vector3 euler;public float intensity,shadowStrength,shadowBias,shadowNormalBias,shadowNearPlane;public Color color;public int shadows; }
  [Serializable] public sealed class SceneAuthoring {public SceneLight[] lights;public float[] ambientSH;public Vector3 cameraPosition,cameraEuler;public float orthographicSize,nearClip,farClip;public Color cameraBackground,ambientLight;public bool orthographic,hdr,allowMsaa;public int ambientMode;}
  Scene scene,previousScene;AmbientMode oldMode;Color oldAmbient;SphericalHarmonicsL2 oldProbe;
  CampaignController controller;GamePanel panel;PlayableKitchenView world;PanelSettings settings;RenderTexture uiTarget,worldTarget;Camera camera;GameObject owner;
  const string Out="../outputs/QUEUE-CLARITY-PREVIEW/";
  [UnityTearDown] public IEnumerator Cleanup()
  {
   panel?.Dispose();world?.Dispose();controller?.Dispose();if(settings!=null)settings.targetTexture=null;if(camera!=null)camera.targetTexture=null;
   if(owner!=null)UnityEngine.Object.Destroy(owner);if(settings!=null)UnityEngine.Object.Destroy(settings);
   foreach(var target in new[]{uiTarget,worldTarget})if(target!=null){target.Release();UnityEngine.Object.Destroy(target);}
   if(previousScene.IsValid()&&previousScene.isLoaded)SceneManager.SetActiveScene(previousScene);
   RenderSettings.ambientMode=oldMode;RenderSettings.ambientLight=oldAmbient;RenderSettings.ambientProbe=oldProbe;
   if(scene.IsValid()&&scene.isLoaded)yield return SceneManager.UnloadSceneAsync(scene);
  }
  void Act(GameAction action)
  {var result=controller.ExecuteAsync(action,CancellationToken.None).GetAwaiter().GetResult();Assert.That(result.Succeeded,Is.True,action.Kind+": "+result.Failure+" "+result.Detail+" page="+controller.CurrentSession.Snapshot.Page+" cash="+controller.CurrentSession.Snapshot.Shift.Money+" paid="+controller.CurrentSession.Snapshot.CartPaid+" cost="+controller.CurrentSession.Snapshot.CartCost);}
  static void Press(Button button)
  {Assert.That(button,Is.Not.Null);Assert.That(button.enabledInHierarchy,Is.True);using var submit=NavigationSubmitEvent.GetPooled();submit.target=button;button.SendEvent(submit);}
  [UnityTest,Explicit("Manual capture: requires prepared-first.json in QUEUE-CLARITY-PREVIEW and RHK_LINEAR_PAYMENT."),Timeout(120000)] public IEnumerator CaptureRealFirstShiftAssignmentAndReassignment()
  {
   Directory.CreateDirectory(Out);
   var save=JsonUtility.FromJson<CampaignSave>(File.ReadAllText(Out+"prepared-first.json"));save.CurrentResult=null;save.NextPlan=null;save.TutorialCompleted=7;
   Assert.That(CampaignSaveValidator.TryMigrate(save,out var migrated,out var reason),Is.True,reason);save=migrated;
   var codec=new JsonCampaignSaveCodec();var repository=new Repository{Primary=codec.Encode(save)};
   controller=new CampaignController(repository,codec);Assert.That(controller.InitializeAsync(CancellationToken.None).GetAwaiter().GetResult().Succeeded,Is.True);
   Act(new GameAction(GameActionKind.SkipTutorial));Act(new GameAction(GameActionKind.Navigate,page:GamePage.Menu));Act(new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));Act(new GameAction(GameActionKind.BuyCart));
   Act(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));Act(new GameAction(GameActionKind.Start));Act(new GameAction(GameActionKind.SkipTutorial));
   controller.CurrentSession.AdvanceElapsedMilliseconds(0);
   while(controller.CurrentSession.Snapshot.Shift.Tick<401)
   {
    var snap=controller.CurrentSession.Snapshot.Shift;
    foreach(var order in snap.Orders.Where(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==null&&o.Id<=4))
     Act(new GameAction(GameActionKind.AssignOrder,order.Id.ToString(),chefId:order.Id==4?"anya":"timur"));
    Assert.That(controller.CurrentSession.AdvanceElapsedMilliseconds(100),Is.EqualTo(1),"tick="+snap.Tick+" pause="+snap.PauseReasons);
   }
   Act(new GameAction(GameActionKind.TogglePause));var state=controller.CurrentSession.Snapshot;
   Assert.That(state.Shift.Orders.Single(o=>o.Id==5).AssignedChefId,Is.Null);
   foreach(var chef in new[]{"anya","timur"})Assert.That(state.Shift.Orders.Any(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==chef&&o.StartedTick>=0),Is.True,"Both chefs really have started orders");
   previousScene=SceneManager.GetActiveScene();oldMode=RenderSettings.ambientMode;oldAmbient=RenderSettings.ambientLight;oldProbe=RenderSettings.ambientProbe;
   scene=SceneManager.CreateScene("Real first-shift queue preview");SceneManager.SetActiveScene(scene);
   var authored=JsonUtility.FromJson<SceneAuthoring>(File.ReadAllText("../outputs/UI-FIDELITY-QA/final/runtime-portable/scene-authoring.json"));
   RenderSettings.ambientMode=(AmbientMode)authored.ambientMode;RenderSettings.ambientLight=authored.ambientLight;
   var probe=new SphericalHarmonicsL2();for(int c=0;c<3;c++)for(int k=0;k<9;k++)probe[c,k]=authored.ambientSH[c*9+k];RenderSettings.ambientProbe=probe;
   owner=new GameObject("Real runtime queue preview");camera=new GameObject("Actual authored camera").AddComponent<Camera>();camera.transform.SetParent(owner.transform);
   camera.enabled=false;camera.cullingMask=1<<31;camera.orthographic=authored.orthographic;camera.orthographicSize=authored.orthographicSize;
   camera.nearClipPlane=authored.nearClip;camera.farClipPlane=authored.farClip;camera.backgroundColor=authored.cameraBackground;camera.clearFlags=CameraClearFlags.SolidColor;camera.allowHDR=authored.hdr;camera.allowMSAA=authored.allowMsaa;
   camera.transform.SetPositionAndRotation(authored.cameraPosition,Quaternion.Euler(authored.cameraEuler));
   foreach(var source in authored.lights)
   {
    var light=new GameObject("Authored light").AddComponent<Light>();light.transform.SetParent(owner.transform);light.type=LightType.Directional;light.cullingMask=1<<31;
    light.intensity=source.intensity;light.color=source.color;light.shadows=(LightShadows)source.shadows;light.shadowStrength=source.shadowStrength;light.shadowBias=source.shadowBias;light.shadowNormalBias=source.shadowNormalBias;light.shadowNearPlane=source.shadowNearPlane;light.transform.rotation=Quaternion.Euler(source.euler);
   }
   const int width=1366,height=768;
   uiTarget=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);uiTarget.Create();worldTarget=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);worldTarget.antiAliasing=Math.Max(1,QualitySettings.antiAliasing);worldTarget.Create();camera.targetTexture=worldTarget;
   settings=UnityEngine.Object.Instantiate(Resources.Load<PanelSettings>("GamePanelSettings"));settings.targetTexture=uiTarget;settings.clearColor=true;settings.colorClearValue=Color.clear;settings.scale=1;
   var uiObject=new GameObject("Actual production UI");uiObject.transform.SetParent(owner.transform);uiObject.SetActive(false);var document=uiObject.AddComponent<UIDocument>();document.panelSettings=settings;document.visualTreeAsset=Resources.Load<VisualTreeAsset>("GameRoot");uiObject.SetActive(true);
   var root=document.rootVisualElement;root.style.width=Length.Percent(100);root.style.height=Length.Percent(100);root.style.flexGrow=1;
   panel=new GamePanel(root,controller.CurrentSession,new SilentAudio(),()=>{},()=>{},campaignActions:controller);
   world=new PlayableKitchenView(owner.transform,camera,controller.CurrentSession,Resources.Load<PlayableSceneAssets>("PlayableSceneAssets"));
   var shading=camera.gameObject.AddComponent<KitchenAmbientOcclusion>();shading.enabled=true;
   for(int frame=0;frame<24;frame++){Draw();yield return null;}
   Press(root.Q<Button>("priority-5"));for(int frame=0;frame<4;frame++){Draw();yield return null;}
   Press(root.Q<Button>("assign-5-timur"));for(int frame=0;frame<5;frame++){Draw();yield return null;}
   Assert.That(controller.CurrentSession.Snapshot.Shift.Orders.Single(o=>o.Id==5).AssignedChefId,Is.EqualTo("timur"));
   root.Q("world-area").Focus();yield return null;Draw();yield return null;Capture("soup-to-timur");
   Press(root.Q<Button>("assign-5-anya"));for(int frame=0;frame<5;frame++){Draw();yield return null;}
   Assert.That(controller.CurrentSession.Snapshot.Shift.Orders.Single(o=>o.Id==5).AssignedChefId,Is.EqualTo("anya"));
   Assert.That(root.Q<Label>("chef-activity-anya").text,Does.StartWith("Сейчас:"));Assert.That(root.Q<Button>("queue-chip-5").text,Does.Contain("Суп · №5"));
   root.Q("world-area").Focus();yield return null;Draw();yield return null;Capture("soup-to-anya");
  }
  void Draw()
  {
   camera.rect=panel.WorldViewport;camera.aspect=uiTarget.width*camera.rect.width/(uiTarget.height*camera.rect.height);
   world.Render(controller.CurrentSession.Snapshot,.1f);foreach(var child in world.Root.GetComponentsInChildren<Transform>(true))child.gameObject.layer=31;
   var tagPositions=world.StationScreenPositions().ToDictionary(pair=>pair.Key,pair=>new Vector2(pair.Value.x,pair.Value.y+Screen.height-uiTarget.height));panel.PositionStationLabels(tagPositions);
  }
  void Capture(string name)
  {
   camera.Render();var ui=Read(uiTarget);var sceneImage=Read(worldTarget);var a=ui.GetPixels();var b=sceneImage.GetPixels();
   for(int i=0;i<a.Length;i++){float alpha=a[i].a;b[i]=new Color(Mathf.Clamp01(a[i].r+b[i].r*(1-alpha)),Mathf.Clamp01(a[i].g+b[i].g*(1-alpha)),Mathf.Clamp01(a[i].b+b[i].b*(1-alpha)),1);}
   var merged=new Texture2D(ui.width,ui.height,TextureFormat.RGBA32,false);merged.SetPixels(b);merged.Apply();File.WriteAllBytes(Out+name+".png",merged.EncodeToPNG());
   File.WriteAllBytes(Out+name+"-ui.png",ui.EncodeToPNG());File.WriteAllBytes(Out+name+"-world.png",sceneImage.EncodeToPNG());
   File.WriteAllText(Out+name+".state.txt",controller.CurrentSession.Snapshot.Shift.ToCanonicalString());
   UnityEngine.Object.Destroy(ui);UnityEngine.Object.Destroy(sceneImage);UnityEngine.Object.Destroy(merged);
  }
  static Texture2D Read(RenderTexture target)
  {var old=RenderTexture.active;RenderTexture.active=target;var result=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);result.ReadPixels(new Rect(0,0,target.width,target.height),0,0);result.Apply();RenderTexture.active=old;return result;}
  sealed class Repository:ISaveRepository
  {public string Primary,Backup;public Task<SaveReadResult>ReadAsync(CancellationToken ct)=>Task.FromResult(new SaveReadResult(true,Primary,Backup));public Task<SaveWriteResult>WriteAsync(string p,string b,CancellationToken ct){Primary=p;if(b!=null)Backup=b;return Task.FromResult(new SaveWriteResult(true));}}
  sealed class SilentAudio:IGameAudio
  {public bool IsReady=>true;public float MusicLevel=>0;public float SfxLevel=>0;public Task PrepareAsync(CancellationToken ct,IProgress<float?> p=null)=>Task.CompletedTask;public void SetServiceMusic(int n,float f){}public void SetStage(GameAudioStage s){}public void Play(string s){}public void SetLevels(float m,float s){}public void SetSuspended(bool b){}public void StopShiftEffects(){}public void Dispose(){}}
 }
}
