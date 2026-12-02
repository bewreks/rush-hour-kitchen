using System;
using RHK.Application.Contracts;
using RHK.Content;
using RHK.Input;
using RHK.UI;
using RHK.UI.Navigation;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace RHK.Bootstrap
{
    /// <summary>Engine lifecycle adapter. No cooking or economic rules live here.</summary>
    public sealed class ShiftLoop : IStartable, ITickable, IDisposable
    {
        private readonly IHarnessSession session;
        private readonly ShiftLifetimeScope owner;
        private readonly CampaignLifetimeScope campaign;
        private readonly ICameraNavigation navigation;
        private readonly EventContentDemonstration content;
        private HarnessPanel panel;
        private HarnessInputRouter input;
        private ContextMenuBridge contextMenu;
        private GameObject uiObject;
        private double previousTime, accumulator;
        private bool disposed;
        public HarnessPanel Ui => panel;

        public ShiftLoop(IHarnessSession session, ShiftLifetimeScope owner, CampaignLifetimeScope campaign, ICameraNavigation navigation,
            EventContentDemonstration content)
        { this.session = session; this.owner = owner; this.campaign = campaign; this.navigation = navigation; this.content = content; }

        public void Start()
        {
            var settings = Resources.Load<PanelSettings>("HarnessPanelSettings");
            var tree = Resources.Load<VisualTreeAsset>("HarnessScreen");
            if (settings == null || tree == null) throw new InvalidOperationException("Run G1ProjectSetup.Configure to create the G1 scene resources.");
            uiObject = new GameObject("Shift UI " + Guid.NewGuid().ToString("N")); uiObject.transform.SetParent(owner.transform, false);
            var document = uiObject.AddComponent<UIDocument>();
            document.panelSettings = settings; document.visualTreeAsset = tree;
            panel = new HarnessPanel(document.rootVisualElement, session, () => campaign.RecreateShift(),
                (token, reports) => content.RunAsync(token, new ContentProgress(reports)));
            input = new HarnessInputRouter(panel, session, navigation);
            uiObject.AddComponent<FocusPauseAdapter>().Initialize(session, input);
            contextMenu = uiObject.AddComponent<ContextMenuBridge>(); contextMenu.Initialize(panel);
            previousTime = Time.unscaledTimeAsDouble;
        }

        public void Tick()
        {
            if (disposed || input == null || session.IsDisposed) return;
            input.Poll();
            var now = Time.unscaledTimeAsDouble;
            var elapsed = Math.Max(0, now - previousTime); previousTime = now;
            if (session.Snapshot.IsPaused) { accumulator = 0; return; }
            accumulator += elapsed;
            while (accumulator >= .1) { session.AdvanceTick(); accumulator -= .1; }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            input?.Dispose(); contextMenu?.Shutdown(); panel?.Dispose();
            if (uiObject != null)
            {
                uiObject.SetActive(false);
                UnityEngine.Object.Destroy(uiObject);
            }
        }

        private sealed class ContentProgress : IProgress<float?>
        {
            private readonly IProgress<LoadProgress> target;
            public ContentProgress(IProgress<LoadProgress> target) { this.target = target; }
            public void Report(float? fraction) => target.Report(new LoadProgress(fraction));
        }

    }
}
