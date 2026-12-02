using RHK.Application;
using RHK.Application.Contracts;
using RHK.Audio;
using RHK.Content;
using RHK.Content.Contracts;
using RHK.Persistence;
using RHK.Presentation;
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
        public bool AutoStart {get=>autoStart;set=>autoStart=value;}
        public IGameAudio AudioOverride {get;set;}
        public PlayableSceneAssets Assets {get=>assets;set=>assets=value;}
        public Camera SceneCamera {get=>sceneCamera;set=>sceneCamera=value;}
        public CinemachineCamera Rig {get=>rig;set=>rig=value;}
        public GameCampaignLifetimeScope CurrentCampaign {get;private set;}
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance(assets);builder.RegisterInstance(sceneCamera);
            builder.RegisterInstance<ICameraNavigation>(new CinemachineNavigation(rig,2.4f,5.5f,1.8f));
            builder.Register<PlayerPrefsSettingsRepository>(Lifetime.Singleton).As<ISettingsRepository>().As<IAccessibilitySettingsRepository>();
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
                candidate=CreateChild<GameCampaignLifetimeScope>(b=>b.RegisterInstance(new GameLaunch(initialPage)),"Game Campaign");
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
    {public GamePage Page {get;}public GameLaunch(GamePage page){Page=page;}}
    public sealed class GameCampaignLifetimeScope:LifetimeScope
    {
        public GameShiftLifetimeScope CurrentShift {get;private set;}
        protected override void Configure(IContainerBuilder builder)=>builder.RegisterEntryPoint<Entry>();
        public void Replace(IPlayableSession session)
            =>Replace(session,true);
        private void Replace(IPlayableSession session,bool activate)
        {
            GameShiftLifetimeScope candidate=null;
            try
            {
                candidate=CreateChild<GameShiftLifetimeScope>(b=>b.RegisterInstance(session),"Game Shift");
                candidate.Container.Resolve<GameLoop>().Prepare();
            }
            catch {candidate?.Dispose();session.Dispose();throw;}
            var old=CurrentShift;CurrentShift=candidate;old?.Dispose();if(activate)candidate.Container.Resolve<GameLoop>().Activate();
        }
        public void Initialize(GamePage page,bool activate=true){if(CurrentShift==null)Replace(new PlayableSession(page),activate);}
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
        protected override void Configure(IContainerBuilder builder)=>builder.RegisterEntryPoint<GameLoop>(Lifetime.Scoped).AsSelf();
    }
}
