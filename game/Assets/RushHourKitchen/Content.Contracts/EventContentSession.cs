using System;
using System.Threading;
using System.Threading.Tasks;

namespace RHK.Content.Contracts
{
    /// <summary>Owner-thread profile selection. A candidate replaces the current lease only after successful loading.</summary>
    public sealed class EventContentSession<T> : IDisposable where T : class
    {
        private readonly IContentProvider provider;
        private readonly EventContentCatalog catalog;
        private IContentLease<T> current;
        private CancellationTokenSource pending;
        private long generation;
        private bool disposed;
        public string CurrentProfile { get; private set; }
        public T Value
        {
            get
            {
                if (disposed) throw new ObjectDisposedException(nameof(EventContentSession<T>));
                if (current == null) throw new InvalidOperationException("No event profile has been loaded.");
                return current.Value;
            }
        }
        public EventContentSession(IContentProvider provider, EventContentCatalog catalog)
        { this.provider = provider ?? throw new ArgumentNullException(nameof(provider)); this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog)); }

        public async Task SwitchAsync(string profile, string slot, CancellationToken token, IProgress<float?> progress = null)
        {
            if (disposed) throw new ObjectDisposedException(nameof(EventContentSession<T>));
            token.ThrowIfCancellationRequested();
            string address = catalog.Resolve(profile, slot);
            long request = ++generation;
            var source = CancellationTokenSource.CreateLinkedTokenSource(token);
            var previousRequest = pending; pending = source;
            IContentLease<T> candidate = null;
            try
            {
                previousRequest?.Cancel();
                source.Token.ThrowIfCancellationRequested();
                if (disposed || generation != request) throw new OperationCanceledException(source.Token);
                candidate = await provider.LoadAsync<T>(address, source.Token, new GuardedProgress(this, request, progress));
                if (candidate == null) throw new InvalidOperationException("Content provider returned no lease.");
                source.Token.ThrowIfCancellationRequested();
                if (disposed || generation != request) throw new OperationCanceledException(source.Token);
                var previous = current; current = candidate; candidate = null;
                CurrentProfile = profile;
                previous?.Dispose();
            }
            finally
            {
                candidate?.Dispose();
                if (ReferenceEquals(pending, source)) pending = null;
                source.Dispose();
            }
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true; ++generation;
            var request = pending; pending = null; request?.Cancel();
            current?.Dispose(); current = null; CurrentProfile = null;
        }
        private sealed class GuardedProgress : IProgress<float?>
        {
            private readonly EventContentSession<T> owner;
            private readonly long request;
            private readonly IProgress<float?> target;
            public GuardedProgress(EventContentSession<T> owner, long request, IProgress<float?> target)
            { this.owner = owner; this.request = request; this.target = target; }
            public void Report(float? value)
            { if (!owner.disposed && owner.generation == request) target?.Report(value); }
        }
    }
}
