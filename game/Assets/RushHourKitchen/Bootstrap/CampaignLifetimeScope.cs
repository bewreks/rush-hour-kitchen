using VContainer;
using VContainer.Unity;

namespace RHK.Bootstrap
{
    public sealed class CampaignLifetimeScope : LifetimeScope
    {
        private int nextGeneration = 1;
        public ShiftLifetimeScope CurrentShift { get; private set; }
        protected override void Configure(IContainerBuilder builder)
        {
            // LifetimeScope.InstallTo registers this scope as its concrete type.
            builder.RegisterEntryPoint<CampaignEntryPoint>(Lifetime.Scoped);
        }

        public ShiftLifetimeScope StartNewShift()
        {
            EndShift();
            int generation = nextGeneration++;
            CurrentShift = CreateChild<ShiftLifetimeScope>(
                builder => builder.RegisterInstance(new ShiftGeneration(generation)), "Shift Scope " + generation);
            return CurrentShift;
        }

        public ShiftLifetimeScope RecreateShift() => StartNewShift();
        public void EndShift()
        {
            if (CurrentShift == null) return;
            var previous = CurrentShift; CurrentShift = null; previous.Dispose();
        }

        private sealed class CampaignEntryPoint : IStartable, System.IDisposable
        {
            private readonly CampaignLifetimeScope owner;
            public CampaignEntryPoint(CampaignLifetimeScope owner) { this.owner = owner; }
            public void Start() { if (owner.CurrentShift == null) owner.StartNewShift(); }
            public void Dispose() => owner.EndShift();
        }
    }

    public sealed class ShiftGeneration
    {
        public int Value { get; }
        public ShiftGeneration(int value) { Value = value; }
    }
}
