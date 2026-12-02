using RHK.Application;
using RHK.Application.Contracts;
using VContainer;
using VContainer.Unity;

namespace RHK.Bootstrap
{
    public sealed class ShiftLifetimeScope : LifetimeScope
    {
        public IHarnessSession Session => Container.Resolve<IHarnessSession>();
        protected override void Configure(IContainerBuilder builder)
        {
            // LifetimeScope.InstallTo registers this scope as its concrete type.
            builder.Register<IHarnessSession>(resolver => new HarnessSession(
                resolver.Resolve<ShiftGeneration>().Value, resolver.Resolve<IAudioCueSink>()), Lifetime.Scoped);
            builder.RegisterEntryPoint<ShiftLoop>(Lifetime.Scoped);
        }
    }
}
