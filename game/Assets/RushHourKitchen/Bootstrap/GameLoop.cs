using System;
using RHK.Application.Contracts;
using RHK.Audio;
using RHK.Input;
using RHK.Presentation;
using RHK.UI;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace RHK.Bootstrap
{
    public sealed class GameLoop:IStartable,ITickable,IDisposable
    {
        private readonly GameShiftLifetimeScope owner;
        private readonly GameCampaignLifetimeScope campaign;
        private readonly GameAppLifetimeScope app;
        private readonly IPlayableSession session;
        private readonly IGameAudio audio;
        private readonly ISettingsRepository preferences;
        private readonly IAccessibilitySettingsRepository accessibility;
        private readonly ICameraNavigation navigation;
        private readonly Camera camera;
        private readonly PlayableSceneAssets assets;
        private readonly IUiArtwork artwork;
        private readonly RHK.Localization.ILocalization localization;
        private readonly GameAudioObserver audioObserver;
        private readonly GamePerformanceSampler sampler=new GamePerformanceSampler();
        private GameObject uiObject;
        private PanelSettings settings;
        private ViewportUiScale viewportScale;
        private GamePanel panel;
        private IDisposable uiExtension;
        private PlayableKitchenView world;
        private KitchenModalBlur modalBlur;
        private KitchenAmbientOcclusion contactShading;
        private PlayableInputRouter input;
        private ContextMenuBridge contextMenu;
        private GameSnapshot state;
        private double previousTime,fractionalMilliseconds;
        private bool disposed,prepared,active;
        public GamePanel Ui=>panel;
        public PlayableKitchenView World=>world;
        public GameLoop(GameShiftLifetimeScope owner,GameCampaignLifetimeScope campaign,GameAppLifetimeScope app,IPlayableSession session,IGameAudio audio,ISettingsRepository preferences,ICameraNavigation navigation,Camera camera,PlayableSceneAssets assets,IAccessibilitySettingsRepository accessibility,IUiArtwork artwork=null,RHK.Localization.ILocalization localization=null)
        {this.localization=localization??RHK.Localization.LocalizationCatalog.Russian();this.artwork=artwork;this.owner=owner;this.campaign=campaign;this.app=app;this.session=session;this.audio=audio;this.preferences=preferences;this.navigation=navigation;this.camera=camera;this.assets=assets;this.accessibility=accessibility;audioObserver=new GameAudioObserver(audio);}
        public void Start()=>Prepare();
        public void Prepare()
        {
            if(disposed)throw new ObjectDisposedException(nameof(GameLoop));
            if(prepared)return;
            ValidateAssets();
            state=session.Snapshot;session.Changed+=Changed;
            world=new PlayableKitchenView(owner.transform,camera,session,assets);
            contactShading=camera.gameObject.AddComponent<KitchenAmbientOcclusion>();contactShading.enabled=false;
            modalBlur=camera.gameObject.AddComponent<KitchenModalBlur>();modalBlur.SetVisible(false);
            world.Root.gameObject.SetActive(false);
            uiObject=new GameObject("Game UI "+Guid.NewGuid().ToString("N"));uiObject.transform.SetParent(owner.transform,false);
            var document=uiObject.AddComponent<UIDocument>();settings=UnityEngine.Object.Instantiate(Resources.Load<PanelSettings>("GamePanelSettings"));document.panelSettings=settings;document.visualTreeAsset=Resources.Load<VisualTreeAsset>("GameRoot");
            document.rootVisualElement.style.display=DisplayStyle.None;
            viewportScale=new ViewportUiScale(settings);
            panel=new GamePanel(document.rootVisualElement,session,audio,()=>app.NewCampaign(),()=>campaign.Retry(),preferences,viewportScale.SetPreferred,accessibility,true,campaign.Controller,artwork,localization);
            input=new PlayableInputRouter(session,panel,world,navigation,audio,campaign.Controller,localization);prepared=true;
            // Validate the initial view before replacement is committed. It stays
            // hidden and its reader never polls until Activate.
            world.Render(state);world.Root.gameObject.SetActive(false);
        }
        public void AttachUiExtension(Func<GamePanel,IPlayableSession,VisualElement,IDisposable> factory)
        {
            if(uiExtension!=null)throw new InvalidOperationException("UI extension already attached.");
            Prepare();uiExtension=factory(panel,session,uiObject.GetComponent<UIDocument>().rootVisualElement);
        }
        public void Activate()
        {
            Prepare();if(active)return;
            panel.ApplyAudioPreferences();
            uiObject.GetComponent<UIDocument>().rootVisualElement.style.display=DisplayStyle.Flex;
            world.Root.gameObject.SetActive(state.Page==GamePage.Kitchen||state.Page==GamePage.Service);
            contextMenu=uiObject.AddComponent<ContextMenuBridge>();contextMenu.Initialize(panel);uiObject.AddComponent<GameFocusAdapter>().Initialize(session,input,audioObserver);
            previousTime=Time.unscaledTimeAsDouble;fractionalMilliseconds=0;active=true;audioObserver.Render(state.Shift);ApplyAudioStage(state);panel.BeginCampaignInitialization();
        }
        private void ApplyAudioStage(GameSnapshot snapshot)
        {if(snapshot.Page==GamePage.MainMenu)audio.SetStage(GameAudioStage.Preparation);else if(snapshot.Campaign!=null&&(snapshot.Page==GamePage.Results||snapshot.Page==GamePage.Upgrades||snapshot.Page==GamePage.Campaign&&snapshot.Campaign.CurrentResult!=null))audio.SetStage(GameAudioStage.Results);}
        public void ReapplyAudio(){if(active&&!disposed){audioObserver.Render(state.Shift);ApplyAudioStage(state);}}
        private void ValidateAssets()
        {
            if(assets==null||camera==null)throw new InvalidOperationException("Playable scene assets/camera missing.");
            foreach(var model in new[]{assets.room,assets.fridge,assets.prep,assets.stove,assets.assembly,assets.hatch})
                if(model==null||model.GetComponentsInChildren<Renderer>(true).Length==0)throw new InvalidOperationException("Playable station prefab missing renderers.");
            foreach(var model in new[]{assets.chefPrep,assets.chefCook})
            {
                if(model==null)throw new InvalidOperationException("Playable chef prefab missing.");
                var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if(skins.Length==0||Array.Exists(skins,s=>s.bones.Length==0))throw new InvalidOperationException("Playable chef rig missing.");
            }
            if(assets.prepAnimator==null||assets.cookAnimator==null)throw new InvalidOperationException("Playable animation controllers missing.");
            if(Resources.Load<PanelSettings>("GamePanelSettings")==null)throw new InvalidOperationException("GamePanelSettings missing.");
            foreach(var template in new[]{"GameRoot","GameScreen","GameCard","GameSettings","LoadingShell","WindowShell","CampaignContent"})
                if(Resources.Load<VisualTreeAsset>(template)==null)throw new InvalidOperationException("Playable UI template missing: "+template);
        }
        private void Changed(GameSnapshot snapshot){if(disposed)return;state=snapshot;if(active){audioObserver.Render(snapshot.Shift);ApplyAudioStage(snapshot);}}
        public void Tick()
        {
            if(disposed||!active||input==null)return;viewportScale.Refresh();input.Poll();if(disposed)return;
            double now=Time.unscaledTimeAsDouble;fractionalMilliseconds+=Math.Max(0,now-previousTime)*1000;previousTime=now;
            long whole=(long)fractionalMilliseconds;fractionalMilliseconds-=whole;session.AdvanceElapsedMilliseconds(whole);if(disposed)return;
            camera.rect=panel.WorldViewport;world.Render(state,Time.unscaledDeltaTime);panel.PositionStationLabels(world.StationScreenPositions());sampler.Observe(state.Shift,state.Campaign!=null?RHK.Application.CampaignScenarios.Version:null,state.Campaign?.ShiftNumber??1);
            contactShading.enabled=world.Root.gameObject.activeSelf;
            modalBlur.SetVisible(panel.IsModalOpen&&world.Root.gameObject.activeSelf,settings.scale,ToolkitUiHost.BackdropBlurPixels);
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;session.Changed-=Changed;input?.Dispose();contextMenu?.Shutdown();uiExtension?.Dispose();panel?.Dispose();world?.Dispose();if(active)audioObserver.Dispose();active=false;
            if(contactShading!=null){contactShading.enabled=false;UnityEngine.Object.Destroy(contactShading);}
            if(modalBlur!=null){modalBlur.SetVisible(false);UnityEngine.Object.Destroy(modalBlur);}
            if(uiObject!=null){uiObject.SetActive(false);UnityEngine.Object.Destroy(uiObject);}if(settings!=null)UnityEngine.Object.Destroy(settings);
            session.Dispose();
        }
    }
    public sealed class GameFocusAdapter:MonoBehaviour
    {
        private IPlayableSession session;private PlayableInputRouter input;private GameAudioObserver observer;
        public void Initialize(IPlayableSession value,PlayableInputRouter router,GameAudioObserver audioObserver=null)
        {session=value;input=router;observer=audioObserver;ApplyFocus(UnityEngine.Application.isFocused);}
        private void OnApplicationFocus(bool focused)=>ApplyFocus(focused);
        private void ApplyFocus(bool focused)
        {if(session==null)return;observer?.SetFocus(focused);if(!focused){input.CancelGesture();session.Execute(new GameAction(GameActionKind.LoseFocus));}}
        private void OnDestroy(){session=null;input=null;observer=null;}
    }
}
