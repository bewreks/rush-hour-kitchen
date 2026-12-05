using RHK.Application;
using RHK.Application.Contracts;
using RHK.Audio;
using RHK.Content;
using RHK.Campaign.Contracts;
using RHK.Content.Contracts;
using RHK.Persistence;
using RHK.Presentation;
using RHK.UI;
using Unity.Cinemachine;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace RHK.Bootstrap
{
    public sealed class GameAppLifetimeScope:LifetimeScope
    {
        [SerializeField] private PlayableSceneAssets assets;
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private CinemachineCamera rig;
        [SerializeField] private bool autoStart=true;
        [SerializeField] private bool enableCampaignFlow;
#if RHK_BALANCE_LAB
        [SerializeField] private RHK.BalanceLab.Unity.LabConfiguration balanceLabConfiguration;
#endif
        public bool EnableCampaignFlow {get=>enableCampaignFlow;set=>enableCampaignFlow=value;}
        public ISaveRepository SaveRepositoryOverride {get;set;}
        public ICampaignSaveCodec SaveCodecOverride {get;set;}
        public bool AutoStart {get=>autoStart;set=>autoStart=value;}
        public IGameAudio AudioOverride {get;set;}
        public PlayableSceneAssets Assets {get=>assets;set=>assets=value;}
        public Camera SceneCamera {get=>sceneCamera;set=>sceneCamera=value;}
        public CinemachineCamera Rig {get=>rig;set=>rig=value;}
        public GameCampaignLifetimeScope CurrentCampaign {get;private set;}
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance<RHK.Staff.Contracts.IChefWorkPolicy>(new RHK.Staff.DefaultChefWorkPolicy());
            builder.RegisterInstance<RHK.Localization.ILocalization>(RHK.Localization.Unity.LocalizationRuntime.Create());
            builder.RegisterInstance(assets);builder.RegisterInstance(sceneCamera);
#if RHK_BALANCE_LAB
            var labConfig=balanceLabConfiguration;
            if(labConfig==null)throw new System.InvalidOperationException("RHK_BALANCE_LAB требует отдельную тестовую сцену и JSON конфигурации.");
            builder.RegisterInstance(new RHK.BalanceLab.Unity.LabCoordinator(labConfig.Read(),()=>NewCampaign(GamePage.MainMenu)));
#else
            if(SaveRepositoryOverride!=null)builder.RegisterInstance<ISaveRepository>(SaveRepositoryOverride);else builder.Register<ISaveRepository>(_=>CampaignPersistence.CreateDefault(),Lifetime.Singleton);
            if(SaveCodecOverride!=null)builder.RegisterInstance<ICampaignSaveCodec>(SaveCodecOverride);else builder.Register<ICampaignSaveCodec,JsonCampaignSaveCodec>(Lifetime.Singleton);
#endif
            builder.RegisterInstance<ICameraNavigation>(new CinemachineNavigation(rig,2.4f,5.5f,1.8f));
#if RHK_BALANCE_LAB
            builder.Register<RHK.BalanceLab.Unity.LabPreferences>(Lifetime.Singleton).As<ISettingsRepository>().As<IAccessibilitySettingsRepository>();
#else
            builder.Register<PlayerPrefsSettingsRepository>(Lifetime.Singleton).As<ISettingsRepository>().As<IAccessibilitySettingsRepository>();
#endif
            builder.Register<AddressableContentProvider>(Lifetime.Singleton).As<IContentProvider>().AsSelf();
            builder.Register<EventContentCatalog>(_=>Resources.Load<EventContentSettings>("EventContentSettings").CreateCatalog(),Lifetime.Singleton);
            if(AudioOverride!=null)builder.RegisterInstance<IGameAudio>(AudioOverride);
            else builder.Register<IGameAudio>(r=>new GameAudioPlayer(r.Resolve<IContentProvider>(),r.Resolve<EventContentCatalog>()),Lifetime.Singleton);
            builder.RegisterEntryPoint<Entry>();
        }
        public void NewCampaign(GamePage initialPage=GamePage.Menu)
        {
            GameCampaignLifetimeScope candidate=null;
            try
            {
                candidate=CreateChild<GameCampaignLifetimeScope>(b=>b.RegisterInstance(new GameLaunch(initialPage,enableCampaignFlow)),"Game Campaign");
                candidate.Initialize(initialPage,false);
            }
            catch {candidate?.Dispose();throw;}
            var old=CurrentCampaign;CurrentCampaign=candidate;old?.Dispose();candidate.Activate();
        }
        public void EndCampaign(){var old=CurrentCampaign;CurrentCampaign=null;old?.Dispose();}
        private sealed class Entry:IStartable,System.IDisposable
        {private readonly GameAppLifetimeScope owner;public Entry(GameAppLifetimeScope owner){this.owner=owner;}public void Start(){if(owner.AutoStart)owner.NewCampaign(GamePage.MainMenu);}public void Dispose()=>owner.EndCampaign();}
    }
    public sealed class GameLaunch
    {public GamePage Page {get;}public bool CampaignMode {get;}public GameLaunch(GamePage page,bool campaignMode=false){Page=page;CampaignMode=campaignMode;}}
    public sealed class GameCampaignLifetimeScope:LifetimeScope,ICampaignTransitionHost
    {
        public GameShiftLifetimeScope CurrentShift {get;private set;}
        public CampaignController Controller {get;private set;}
        protected override void Configure(IContainerBuilder builder)
        {
#if RHK_BALANCE_LAB
            builder.Register<ISaveRepository>(r=>new RHK.BalanceLab.Unity.LabRepository(r.Resolve<RHK.BalanceLab.Unity.LabCoordinator>().Selected),Lifetime.Scoped);
            builder.Register<ICampaignSaveCodec>(r=>new RHK.BalanceLab.Unity.LabSaveCodec(r.Resolve<RHK.BalanceLab.Unity.LabCoordinator>().Selected),Lifetime.Scoped);
            builder.Register<RHK.Staff.Contracts.IChefWorkPolicy>(r=>r.Resolve<RHK.BalanceLab.Unity.LabCoordinator>().Selected,Lifetime.Scoped);
#endif
            builder.Register<CampaignController>(r=>new CampaignController(r.Resolve<ISaveRepository>(),r.Resolve<ICampaignSaveCodec>(),r.Resolve<RHK.Staff.Contracts.IChefWorkPolicy>()),Lifetime.Scoped).AsSelf();
            builder.RegisterEntryPoint<Entry>();
        }
        private void PrepareLoop(GameShiftLifetimeScope candidate)
        {
            var loop=candidate.Container.Resolve<GameLoop>();loop.Prepare();
#if RHK_BALANCE_LAB
            if(Controller!=null)
            {
                var lab=Container.Resolve<RHK.BalanceLab.Unity.LabCoordinator>();
                loop.AttachUiExtension((panel,session,root)=>new RHK.BalanceLab.Unity.LabSettingsBinding(lab,panel,session,root,Controller));
            }
#endif
        }
        public void Replace(IPlayableSession session)
            =>Replace(session,true);
        private void Replace(IPlayableSession session,bool activate)
        {
            GameShiftLifetimeScope candidate=null;
            try
            {
                candidate=CreateChild<GameShiftLifetimeScope>(b=>b.RegisterInstance(session),"Game Shift");
                PrepareLoop(candidate);
            }
            catch {candidate?.Dispose();session.Dispose();throw;}
            var old=CurrentShift;CurrentShift=candidate;old?.Dispose();if(activate)candidate.Container.Resolve<GameLoop>().Activate();
        }
        public void Initialize(GamePage page,bool activate=true)
        {
            if(CurrentShift!=null)return;
            if(Container.Resolve<GameLaunch>().CampaignMode)
            {Controller=Container.Resolve<CampaignController>();Controller.SetTransitionHost(this);Replace(Controller.CurrentSession,activate);}
            else Replace(new PlayableSession(page,Container.Resolve<RHK.Staff.Contracts.IChefWorkPolicy>()),activate);
        }
        public IPreparedCampaignTransition Prepare(IPlayableSession session)
        {
            GameShiftLifetimeScope candidate=null;
            try{candidate=CreateChild<GameShiftLifetimeScope>(b=>b.RegisterInstance(session),"Game Shift");PrepareLoop(candidate);return new Prepared(this,candidate);}
            catch{candidate?.Dispose();session.Dispose();throw;}
        }
        private sealed class Prepared:IPreparedCampaignTransition
        {
            private readonly GameCampaignLifetimeScope owner;private GameShiftLifetimeScope candidate;private bool committed;
            public Prepared(GameCampaignLifetimeScope owner,GameShiftLifetimeScope candidate){this.owner=owner;this.candidate=candidate;}
            public void Commit(){if(committed||candidate==null)throw new System.InvalidOperationException("Transition already consumed.");var old=owner.CurrentShift;owner.CurrentShift=candidate;committed=true;old?.Dispose();candidate.Container.Resolve<GameLoop>().Activate();}
            public void Dispose(){if(!committed)candidate?.Dispose();candidate=null;}
        }
        public void Activate()=>CurrentShift.Container.Resolve<GameLoop>().Activate();
        public void ReapplyAudio()=>CurrentShift.Container.Resolve<GameLoop>().ReapplyAudio();
        public void Retry()
        {
            if(!(CurrentShift.Session is IRetryCandidateSource factory))throw new System.InvalidOperationException("Retry candidate factory missing.");
            Replace(factory.CreateRetryCandidate());
        }
        public void End(){var old=CurrentShift;CurrentShift=null;old?.Dispose();}
        private sealed class Entry:IStartable,System.IDisposable
        {private readonly GameCampaignLifetimeScope owner;private readonly GameLaunch launch;public Entry(GameCampaignLifetimeScope owner,GameLaunch launch){this.owner=owner;this.launch=launch;}public void Start()=>owner.Initialize(launch.Page);public void Dispose()=>owner.End();}
    }
    public sealed class GameShiftLifetimeScope:LifetimeScope
    {
        public IPlayableSession Session=>Container.Resolve<IPlayableSession>();
        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<IUiArtwork>(r=>new ReferenceArtwork(r.Resolve<RHK.Localization.ILocalization>()),Lifetime.Scoped);
            builder.RegisterEntryPoint<GameLoop>(Lifetime.Scoped).AsSelf();
        }
    }
}
