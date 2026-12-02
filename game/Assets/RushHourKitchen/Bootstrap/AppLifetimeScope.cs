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
    public sealed class AppLifetimeScope : LifetimeScope
    {
        [SerializeField] private bool autoStart = true;
        [SerializeField] private CinemachineCamera sceneCamera;
        public bool AutoStart { get => autoStart; set => autoStart = value; }
        public CinemachineCamera SceneCamera { get => sceneCamera; set => sceneCamera = value; }
        public CampaignLifetimeScope CurrentCampaign { get; private set; }

        protected override void Configure(IContainerBuilder builder)
        {
            // LifetimeScope.InstallTo registers this scope as its concrete type.
            ICameraNavigation navigation = sceneCamera != null ? new CinemachineNavigation(sceneCamera) : new NoCamera();
            builder.RegisterInstance(navigation);
            builder.Register<ISettingsRepository, PlayerPrefsSettingsRepository>(Lifetime.Singleton);
            builder.Register<AddressableContentProvider>(Lifetime.Singleton).As<IContentProvider>().AsSelf();
            builder.Register<EventContentCatalog>(_ =>
            {
                var settings = Resources.Load<EventContentSettings>("EventContentSettings");
                if (settings == null) throw new System.InvalidOperationException("Run EventContentSetup.Configure to create the content profiles.");
                return settings.CreateCatalog();
            }, Lifetime.Singleton);
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            var confirm = Resources.Load<AudioClip>("G1Confirm");
            builder.Register<IAudioCueSink>(_ => new UnityAudioCueSink(source, confirm), Lifetime.Singleton);
            builder.RegisterEntryPoint<AppEntryPoint>();
        }

        public CampaignLifetimeScope CreateCampaign()
        {
            if (CurrentCampaign == null)
                CurrentCampaign = CreateChild<CampaignLifetimeScope>(childScopeName: "Campaign Scope");
            return CurrentCampaign;
        }

        public void DisposeCampaign()
        {
            if (CurrentCampaign == null) return;
            var previous = CurrentCampaign; CurrentCampaign = null; previous.Dispose();
        }

        private sealed class AppEntryPoint : IStartable, System.IDisposable
        {
            private readonly AppLifetimeScope owner;
            public AppEntryPoint(AppLifetimeScope owner) { this.owner = owner; }
            public void Start() { if (owner.AutoStart) owner.CreateCampaign(); }
            public void Dispose() => owner.DisposeCampaign();
        }

        private sealed class NoCamera : ICameraNavigation
        { public void Navigate(float panX, float panY, float zoom) { } }
    }
}
