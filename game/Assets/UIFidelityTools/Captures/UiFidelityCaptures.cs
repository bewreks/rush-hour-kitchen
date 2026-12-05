using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Presentation;
using RHK.UI;
using RHK.UI.Navigation;
using RHK.Economy.Contracts;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
namespace RHK.UIFidelity.Captures
{
    public sealed class UiFidelityCaptures
    {
        [Serializable] public sealed class LightAuthoring
        {
            public Vector3 euler;public float intensity,shadowStrength,shadowBias,shadowNormalBias,shadowNearPlane;
            public Color color;public int shadows;
        }
        [Serializable] public sealed class Authoring
        {
            public LightAuthoring[] lights;public float[] ambientSH;
            public string scene; public Vector3 cameraPosition,cameraEuler,lightEuler;
            public float orthographicSize,nearClip,farClip,lightIntensity,shadowStrength,shadowBias,shadowNormalBias,shadowNearPlane;
            public Color cameraBackground,lightColor,ambientLight;
            public bool orthographic,hdr,allowMsaa;
            public int ambientMode,lightShadows,antiAliasing,skinWeights,colorSpace,qualityLevel;
        }
        [Serializable] public sealed class ElementGeometry
        {
            public string path,name,type,text,classes,parent,fontAsset; public Rect pixels,contentPixels;
            public float fontSize,requiredTextWidth,requiredTextHeight;public bool enabled,visible;
        }
        [Serializable] public sealed class CaptureManifest
        {
            public string id,scope="Controlled readmodel, production GamePanel/UXML/USS and PlayableKitchenView; not a played campaign or visual acceptance PASS",scene;
            public bool pairedWithHtml;
            public int width,height,actualScreenWidth,actualScreenHeight,stationCount,chefCount,orderCount;
            public float uiScale=1;public Rect logicalRoot,worldViewport;public string alphaComposite="Premultiplied UI RT over camera RT; both raw layers also saved";
            public List<ElementGeometry> elements=new List<ElementGeometry>();
        }
        private Scene scene,previousScene;private Color previousAmbient;private AmbientMode previousMode;private SphericalHarmonicsL2 previousProbe;private int previousQuality;private bool contextCaptured;
        private PanelSettings settings;private UIDocument document;private GameObject owner;
        private GamePanel panel;private PlayableKitchenView world;private Source source;private RenderTexture uiTarget,worldTarget;
        private readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        private static string DirectoryPath=>Path.GetFullPath(Environment.GetEnvironmentVariable("RHK_UI_FIDELITY_OUTPUT")??Path.Combine(UnityEngine.Application.dataPath,"../../outputs/UI-FIDELITY-QA/captures"));
        [UnityTearDown] public IEnumerator Cleanup()
        {
            panel?.Dispose();world?.Dispose();source?.Dispose();
            if(settings!=null)settings.targetTexture=null;
            foreach(var item in owned)if(item!=null)UnityEngine.Object.Destroy(item);owned.Clear();
            if(uiTarget!=null){uiTarget.Release();UnityEngine.Object.Destroy(uiTarget);}if(worldTarget!=null){worldTarget.Release();UnityEngine.Object.Destroy(worldTarget);}
            if(previousScene.IsValid()&&previousScene.isLoaded)SceneManager.SetActiveScene(previousScene);
            if(contextCaptured){RenderSettings.ambientMode=previousMode;RenderSettings.ambientLight=previousAmbient;RenderSettings.ambientProbe=previousProbe;QualitySettings.SetQualityLevel(previousQuality,true);}
            if(scene.IsValid()&&scene.isLoaded)yield return SceneManager.UnloadSceneAsync(scene);
        }
        [UnityTest,Category("UIFidelityCapture"),Timeout(180000)]
        public IEnumerator CaptureControlledScreens()
        {
            Directory.CreateDirectory(DirectoryPath);
            var authoringPath=Path.Combine(DirectoryPath,"scene-authoring.json");
            Assert.That(File.Exists(authoringPath),Is.True,"Run UiFidelityCapture.ExportAuthoring/RunBatch before captures; no guessed scene lighting.");
            var authoring=JsonUtility.FromJson<Authoring>(File.ReadAllText(authoringPath));
            previousScene=SceneManager.GetActiveScene();previousAmbient=RenderSettings.ambientLight;previousMode=RenderSettings.ambientMode;previousProbe=RenderSettings.ambientProbe;previousQuality=QualitySettings.GetQualityLevel();contextCaptured=true;QualitySettings.SetQualityLevel(authoring.qualityLevel,true);
            scene=SceneManager.CreateScene("Controlled UI fidelity "+Guid.NewGuid().ToString("N"));SceneManager.SetActiveScene(scene);
            RenderSettings.ambientMode=(AmbientMode)authoring.ambientMode;RenderSettings.ambientLight=authoring.ambientLight;
            Assert.That(authoring.ambientSH,Has.Length.EqualTo(27),"Capture the actual scene probe, not guessed ambient GI.");
            var actualProbe=new SphericalHarmonicsL2();for(int channel=0;channel<3;channel++)for(int coefficient=0;coefficient<9;coefficient++)actualProbe[channel,coefficient]=authoring.ambientSH[channel*9+coefficient];RenderSettings.ambientProbe=actualProbe;
            owner=new GameObject("Controlled fidelity capture owner");
            var cameraObject=new GameObject("Authoring camera");cameraObject.transform.SetParent(owner.transform);
            var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;var contactShading=cameraObject.AddComponent<KitchenAmbientOcclusion>();contactShading.enabled=false;var modalBlur=cameraObject.AddComponent<KitchenModalBlur>();modalBlur.SetVisible(false);camera.cullingMask=1<<31;camera.orthographic=authoring.orthographic;camera.orthographicSize=authoring.orthographicSize;
            camera.nearClipPlane=authoring.nearClip;camera.farClipPlane=authoring.farClip;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=authoring.cameraBackground;camera.allowHDR=authoring.hdr;camera.allowMSAA=authoring.allowMsaa;
            camera.transform.SetPositionAndRotation(authoring.cameraPosition,Quaternion.Euler(authoring.cameraEuler));
            Assert.That(authoring.lights,Is.Not.Empty,"Every actual scene directional light must be exported.");
            foreach(var authoredLight in authoring.lights)
            {
                var lightObject=new GameObject("Actual authoring directional light");lightObject.transform.SetParent(owner.transform);
                var light=lightObject.AddComponent<Light>();light.type=LightType.Directional;light.cullingMask=1<<31;light.intensity=authoredLight.intensity;light.color=authoredLight.color;light.shadows=(LightShadows)authoredLight.shadows;
                light.shadowStrength=authoredLight.shadowStrength;light.shadowBias=authoredLight.shadowBias;light.shadowNormalBias=authoredLight.shadowNormalBias;light.shadowNearPlane=authoredLight.shadowNearPlane;light.transform.rotation=Quaternion.Euler(authoredLight.euler);
            }
            var requested=(Environment.GetEnvironmentVariable("RHK_UI_FIDELITY_SCREENS")??"home,menu,shopping,layout,shift,results,upgrades,campaign,pause,settings,tutorial").Split(',').Select(s=>s.Trim().ToLowerInvariant()).ToArray();
            var sizes=(Environment.GetEnvironmentVariable("RHK_UI_FIDELITY_SIZES")??"1280x720,1920x1080").Split(',');
            var assets=Resources.Load<PlayableSceneAssets>("PlayableSceneAssets");Assert.That(assets,Is.Not.Null);
            foreach(var size in sizes)
            {
                var dimensions=size.Trim().ToLowerInvariant().Split('x');int width=int.Parse(dimensions[0]),height=int.Parse(dimensions[1]);
                Assert.That(width,Is.InRange(640,3840));Assert.That(height,Is.InRange(360,2160));
                uiTarget=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);uiTarget.Create();worldTarget=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);worldTarget.antiAliasing=Math.Max(1,QualitySettings.antiAliasing);worldTarget.Create();
                camera.targetTexture=worldTarget;camera.aspect=(float)width/height;
                settings=UnityEngine.Object.Instantiate(Resources.Load<PanelSettings>("GamePanelSettings"));owned.Add(settings);settings.targetTexture=uiTarget;settings.scale=1;settings.clearColor=true;settings.colorClearValue=Color.clear;
                var uiObject=new GameObject("Production UI controlled capture");owned.Add(uiObject);uiObject.SetActive(false);document=uiObject.AddComponent<UIDocument>();document.panelSettings=settings;document.visualTreeAsset=Resources.Load<VisualTreeAsset>("GameRoot");Assert.That(document.visualTreeAsset,Is.Not.Null);uiObject.SetActive(true);
                var root=document.rootVisualElement;root.style.width=Length.Percent(100);root.style.height=Length.Percent(100);root.style.flexGrow=1;
                foreach(var id in requested)
                {
                    var page=Page(id);bool tutorial=id=="tutorial";var pause=id=="pause"?PauseReason.Manual:PauseReason.None;
                    var snapshot=FidelityReadModels.Build(page,richFixture:true,shiftMoney:page==GamePage.Kitchen?153:220,tutorial:TutorialStep.PlaceStation,tutorialVisible:tutorial,pause:pause,includeResult:id!="campaign-active",
                        selected:page==GamePage.Upgrades?UpgradeFlags.SharpKnife:UpgradeFlags.None,
                        selectedStation:page==GamePage.Kitchen?"assembly-counter":"fridge",
                        status:id=="recovery"?CampaignSaveStatus.RecoveryOffered:id=="no-save-consent"?CampaignSaveStatus.WriteBlocked:CampaignSaveStatus.Ready,
                        hasBackup:id=="recovery",hasCampaign:id!="home-empty");
                    if(id.StartsWith("equipment-",StringComparison.Ordinal)||id.StartsWith("kitchen-",StringComparison.Ordinal))snapshot=FidelityReadModels.Planning(id=="kitchen-b"?3:id=="kitchen-c"?5:1,id=="kitchen-empty"||id=="equipment-shop");
                    // Kitchen has visible assigned chefs before the clock starts. All positions are explicit controlled inputs.
                    if(page==GamePage.Kitchen)snapshot=WithPreparationChefs(snapshot);
                    source=new Source(snapshot);var viewportScale=new ViewportUiScale(settings);panel=new GamePanel(root,source,new SilentAudio(),()=>{},()=>{},applyScale:viewportScale.SetPreferred,campaignActions:source);
                    world=new PlayableKitchenView(owner.transform,camera,source,assets);world.Render(snapshot);
                    yield return null;yield return null;yield return null;
                    Task<LoadResult> captureLoad=null;
                    if(id=="equipment-shop"||id=="equipment-warehouse"||id=="equipment-placement")
                    {
                        var open=root.Q<Button>("equipment-open");using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=open;open.SendEvent(submit);}yield return null;yield return null;
                        if(id=="equipment-warehouse"||id=="equipment-placement"){var tab=root.Q<Button>("equipment-tab-owned");using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=tab;tab.SendEvent(submit);}yield return null;yield return null;}
                    }
                    if(id=="settings"||id=="settings-dropdown"||id=="new-campaign-confirm")
                    {
                        var button=root.Q<Button>(id=="new-campaign-confirm"?"new-game":"settings");Assert.That(button,Is.Not.Null);using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=button;button.SendEvent(submit);}yield return null;yield return null;
                    }
                    else if(id=="loading")
                    {
                        var pending=new TaskCompletionSource<bool>();
                        captureLoad=panel.Loading.RunAsync("Загружаем кухню",(token,progress)=>
                        {
                            // No invented percentage: this controlled operation has no measured progress.
                            token.Register(()=>pending.TrySetCanceled());return pending.Task;
                        });
                        yield return null;yield return null;
                        Assert.That(panel.Loading.IsVisible&&panel.Loading.IsRunning,Is.True,"Actual production loader must own this pending operation.");
                    }
                    else if(id=="loading-error")
                    {
                        captureLoad=panel.Loading.RunAsync("Загружаем кухню",(token,progress)=>Task.FromException(new InvalidOperationException("Не удалось загрузить ресурсы кухни. Повторите попытку.")));
                        yield return null;yield return null;
                        Assert.That(panel.Loading.IsVisible&&!panel.Loading.IsRunning,Is.True,"Actual production loader must keep an explicit retry/dismiss error.");
                    }
                    if(id=="equipment-placement")
                    {
                        var place=root.Q<Button>("equipment-deploy-spare-prep");Assert.That(place,Is.Not.Null);using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=place;place.SendEvent(submit);}yield return null;
                    }
                    if(id=="new-campaign-confirm")Assert.That(root.Q<Button>("new-game-confirm"),Is.Not.Null);
                    if(id=="settings-dropdown")
                    {
                        var choice=root.Q<DropdownField>("ui-scale");choice.value="105%";settings.scale=1.05f;yield return null;
                        choice.Focus();using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=choice;choice.SendEvent(submit);}yield return null;yield return null;
                    }
                    if(id=="no-save-consent")Assert.That(root.Q<Button>("volatile-confirm"),Is.Not.Null);
                    contactShading.enabled=world.Root.gameObject.activeSelf&&id!="layout-no-ao";modalBlur.SetVisible(panel.IsModalOpen,1,ToolkitUiHost.BackdropBlurPixels);camera.rect=panel.WorldViewport;camera.aspect=width*camera.rect.width/(height*camera.rect.height);world.Render(snapshot);foreach(var child in world.Root.GetComponentsInChildren<Transform>(true))child.gameObject.layer=31;// WorldToScreenPoint uses RT.height; production presenter flips via Screen.height.
                    if(id=="layout-drag"){var candidate=source.PreviewPlacement("assembly-counter",new Cell(6,3),1);world.ShowPreview(candidate);panel.SetDragState(true);world.Render(snapshot);}
                    if(id=="layout-denied"){var denied=source.PreviewPlacement("assembly-counter",new Cell(0,6),0);Assert.That(denied.Allowed,Is.False);world.ShowPreview(denied);panel.SetDragState(true);panel.ShowPlacementPreview(denied);world.Render(snapshot);}
                    if(id=="equipment-placement"){var pending=source.PreviewPlacement("spare-prep",new Cell(7,3),1);world.ShowPreview(pending);panel.SetDragState(true);panel.ShowPlacementPreview(pending);world.Render(snapshot);}
                    foreach(var child in world.Root.GetComponentsInChildren<Transform>(true))child.gameObject.layer=31;
                    // Translate only that Y origin for offscreen capture; with a real matching GameView this is identity.
                    var tagPositions=world.StationScreenPositions().ToDictionary(pair=>pair.Key,pair=>new Vector2(pair.Value.x,pair.Value.y+Screen.height-height));
                    panel.PositionStationLabels(tagPositions);yield return null;yield return null;
                    Assert.That(root.worldBound.width,Is.GreaterThan(0));Assert.That(root.worldBound.height,Is.GreaterThan(0));
                    if(id=="layout"&&width==1920&&Environment.GetEnvironmentVariable("RHK_RENDER_BENCH")=="1")RecordCameraCost(camera,contactShading,worldTarget);
                    camera.Render();var ui=Read(uiTarget);var backdrop=Read(worldTarget);var merged=Composite(ui,backdrop);
                    string prefix=Path.Combine(DirectoryPath,width+"x"+height+"-"+id);
                    File.WriteAllBytes(prefix+".png",merged.EncodeToPNG());File.WriteAllBytes(prefix+"-ui.png",ui.EncodeToPNG());File.WriteAllBytes(prefix+"-world.png",backdrop.EncodeToPNG());
                    var manifest=new CaptureManifest{id=id,pairedWithHtml=!new[]{"recovery","loading","loading-error","new-campaign-confirm","no-save-consent"}.Contains(id),width=width,height=height,actualScreenWidth=Screen.width,actualScreenHeight=Screen.height,scene=authoring.scene,logicalRoot=root.worldBound,worldViewport=panel.WorldViewport,stationCount=snapshot.Shift.Stations.Count,chefCount=snapshot.Shift.Chefs.Count,orderCount=snapshot.Shift.Orders.Count};
                    Walk(root,root.worldBound,width,height,manifest.elements);File.WriteAllText(prefix+".geometry.json",JsonUtility.ToJson(manifest,true));
                    UnityEngine.Object.Destroy(ui);UnityEngine.Object.Destroy(backdrop);UnityEngine.Object.Destroy(merged);
                    if(captureLoad!=null&&panel.Loading.IsRunning){panel.Loading.Cancel();for(int frame=0;frame<10&&!captureLoad.IsCompleted;frame++)yield return null;Assert.That(captureLoad.IsCompleted,Is.True,"Capture-owned operation must cancel without leaving a late UI continuation.");}
                    panel.Dispose();panel=null;world.Dispose();world=null;source.Dispose();source=null;yield return null;yield return null;
                }
                settings.targetTexture=null;camera.targetTexture=null;UnityEngine.Object.Destroy(uiObject);UnityEngine.Object.Destroy(settings);uiTarget.Release();worldTarget.Release();UnityEngine.Object.Destroy(uiTarget);UnityEngine.Object.Destroy(worldTarget);uiTarget=null;worldTarget=null;yield return null;
            }
        }
        private static void RecordCameraCost(Camera camera,KitchenAmbientOcclusion shading,RenderTexture target)
        {
            var pixel=new Texture2D(1,1,TextureFormat.RGBA32,false);var rows=new List<string>();var previous=RenderTexture.active;
            try
            {
                foreach(bool enabled in new[]{false,true})
                {
                    shading.enabled=enabled;var samples=new List<double>();
                    for(int i=0;i<36;i++){var watch=System.Diagnostics.Stopwatch.StartNew();camera.Render();RenderTexture.active=target;pixel.ReadPixels(new Rect(target.width/2,target.height/2,1,1),0,0);pixel.Apply();watch.Stop();if(i>=4)samples.Add(watch.Elapsed.TotalMilliseconds);}
                    samples.Sort();rows.Add((enabled?"1":"0")+","+samples.Count+","+samples[samples.Count/2].ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+","+samples[(int)(samples.Count*.95)].ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+","+samples.Average().ToString("F4",System.Globalization.CultureInfo.InvariantCulture));
                }
                File.WriteAllLines(Path.Combine(DirectoryPath,"native-camera-cost.csv"),new[]{"# Camera.Render plus synchronous GPU readback; no UI; not player FPS or VM evidence","# "+SystemInfo.graphicsDeviceName+" / "+SystemInfo.graphicsDeviceType+" / "+target.width+"x"+target.height+" / "+camera.rect,"contactShading,samples,medianMs,p95Ms,meanMs"}.Concat(rows));
            }
            finally{RenderTexture.active=previous;UnityEngine.Object.Destroy(pixel);shading.enabled=true;}
        }
        private static GamePage Page(string id)
        {
            switch(id){case "home":case "home-empty":return GamePage.MainMenu;case "menu":return GamePage.Menu;case "shopping":return GamePage.Shopping;case "layout-denied":case "equipment-placement":case "kitchen-empty":case "kitchen-b":case "kitchen-c":case "equipment-shop":case "equipment-warehouse":case "layout":case "layout-drag":case "layout-no-ao":case "tutorial":return GamePage.Kitchen;case "shift":case "pause":return GamePage.Service;case "results":return GamePage.Results;case "upgrades":return GamePage.Upgrades;case "campaign":case "campaign-active":return GamePage.Campaign;case "settings":case "settings-dropdown":return GamePage.Service;case "recovery":return GamePage.Recovery;case "loading":case "loading-error":return GamePage.Menu;case "new-campaign-confirm":case "no-save-consent":return GamePage.MainMenu;default:throw new ArgumentException("Unknown fidelity screen "+id);}
        }
        private static GameSnapshot WithPreparationChefs(GameSnapshot s)
        {
            var k=s.Shift;var people=k.CrewAssignments.Select(c=>new ChefSnapshot(c.ChefId,c.ZoneId,c.Spawn,0,IdleReason.NoAcceptedOrder));
            var shift=new ShiftSnapshot(k.AttemptId,k.Version,k.Tick,k.Phase,k.PauseReasons,k.Money,k.Revenue,k.PurchaseCost,k.FixedCosts,k.Fines,k.Missed,k.PotentialDemand,k.PriorityOrderId,k.Orders,k.Products,people,k.Tasks,k.Stock,k.Stations,k.Events,k.Goal,crew:k.CrewAssignments);
            return new GameSnapshot(s.Page,shift,s.Layout,s.Recipes,s.Crew,s.Cart,s.DraftMenu,s.DraftCrew,s.Issues,s.SelectedStationId,s.SelectedChefId,s.Error,s.HasCampaign,s.ContinuePage,s.CanStart,s.CartPaid,s.PreviousAttempt,s.Report,s.ForecastStoveTicks,s.Campaign,s.Equipment,s.KitchenConfigurationId,s.KitchenConfigurationName);
        }
        private static Texture2D Read(RenderTexture target)
        {var prior=RenderTexture.active;try{RenderTexture.active=target;var result=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);result.ReadPixels(new Rect(0,0,target.width,target.height),0,0);result.Apply();return result;}finally{RenderTexture.active=prior;}}
        private static Texture2D Composite(Texture2D foreground,Texture2D background)
        {
            var a=foreground.GetPixels();var b=background.GetPixels();for(int i=0;i<a.Length;i++){float alpha=a[i].a;b[i]=new Color(Mathf.Clamp01(a[i].r+b[i].r*(1-alpha)),Mathf.Clamp01(a[i].g+b[i].g*(1-alpha)),Mathf.Clamp01(a[i].b+b[i].b*(1-alpha)),1);}
            var result=new Texture2D(foreground.width,foreground.height,TextureFormat.RGBA32,false);result.SetPixels(b);result.Apply();return result;
        }
        private static void Walk(VisualElement element,Rect root,int width,int height,List<ElementGeometry> output)
        {
            if(element.resolvedStyle.display==DisplayStyle.None||element.resolvedStyle.visibility==Visibility.Hidden)return;
            Rect Pixel(Rect r)=>new Rect((r.x-root.x)*width/root.width,(r.y-root.y)*height/root.height,r.width*width/root.width,r.height*height/root.height);
            var text=element as TextElement;bool meaningful=element.GetClasses().Any(c=>!c.StartsWith("unity-",StringComparison.Ordinal))||!string.IsNullOrEmpty(element.name)||text!=null||element is Image||element is Toggle||element is RadioButton||element is ProgressBar;
            if(meaningful)
            {
                var g=new ElementGeometry{path=PathOf(element),parent=PathOf(element.parent),name=element.name,type=element.GetType().Name,text=text?.text,classes=string.Join(" ",element.GetClasses()),pixels=Pixel(element.worldBound),contentPixels=Pixel(element.LocalToWorld(element.contentRect)),fontSize=element.resolvedStyle.fontSize*height/root.height,fontAsset=element.resolvedStyle.unityFontDefinition.fontAsset?.name,enabled=element.enabledInHierarchy,visible=element.visible};
                if(text!=null){var measured=text.MeasureTextSize(text.text,element.contentRect.width,VisualElement.MeasureMode.Exactly,0,VisualElement.MeasureMode.Undefined);g.requiredTextWidth=measured.x*width/root.width;g.requiredTextHeight=measured.y*height/root.height;}output.Add(g);
            }
            foreach(var child in element.Children())Walk(child,root,width,height,output);
        }
        private static string PathOf(VisualElement element)
        {if(element==null)return "";var result=new List<string>();for(var e=element;e!=null;e=e.parent)result.Add(e.GetType().Name+"#"+e.name);result.Reverse();return string.Join("/",result);}
        private sealed class Source:IPlayableSession,ICampaignActions
        {
            private Action<GameSnapshot> changed;
            public GameSnapshot Snapshot{get;private set;}public event Action<GameSnapshot> Changed{add=>changed+=value;remove=>changed-=value;}
            public Source(GameSnapshot snapshot){Snapshot=snapshot;}
            public CommandResult Execute(GameAction action)=>new CommandResult(FailureCode.None);
            public Task<CommandResult> ExecuteAsync(GameAction action,CancellationToken token)=>Task.FromResult(Execute(action));
            public Task<CommandResult> WaitForPendingAsync(CancellationToken token)=>Task.FromResult(new CommandResult(FailureCode.None));
            public int AdvanceElapsedMilliseconds(long elapsed)=>throw new InvalidOperationException("Capture cannot drive simulation.");
            public PlacementPreview PreviewPlacement(string id,Cell anchor,int rotation){var old=Snapshot.Layout.Stations.FirstOrDefault(s=>s.Id==id)??new StationPlacement(id,"kitchen",Snapshot.Equipment.Owned.Single(i=>i.Id==id).Kind,anchor,rotation);var next=new StationPlacement(old.Id,old.ZoneId,old.Kind,anchor,rotation);var allowed=PlacementRules.Validate(Snapshot.Layout,next);return new PlacementPreview(next,allowed.Allowed,allowed.Failure.ToString());}
            public IPlayableSession CreateRetry()=>throw new InvalidOperationException("Capture cannot retry.");public void Dispose(){changed=null;}
        }
        private sealed class SilentAudio:IGameAudio
        {
            public bool IsReady=>true;public float MusicLevel=>.6f;public float SfxLevel=>.8f;public Task PrepareAsync(CancellationToken token,IProgress<float?> progress=null)=>Task.CompletedTask;
            public void SetStage(GameAudioStage stage){}public void Play(string cue){}public void SetLevels(float music,float sfx){}public void SetSuspended(bool suspended){}public void StopShiftEffects(){}public void Dispose(){}
        }
    }
}
