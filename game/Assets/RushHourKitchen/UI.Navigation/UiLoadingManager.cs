using System;
using System.Threading;
using System.Threading.Tasks;

namespace RHK.UI.Navigation
{
    public readonly struct LoadProgress
    {
        public float? Fraction { get; }
        public LoadProgress(float? fraction)
        {
            Fraction = fraction.HasValue && !float.IsNaN(fraction.Value) && !float.IsInfinity(fraction.Value)
                ? Math.Max(0, Math.Min(1, fraction.Value)) : (float?)null;
        }
    }
    public enum LoadOutcome { Success, Cancelled, Failed, Rejected }
    public readonly struct LoadResult
    {
        public LoadOutcome Outcome { get; }
        public Exception Error { get; }
        public LoadResult(LoadOutcome outcome, Exception error = null) { Outcome = outcome; Error = error; }
    }
    public readonly struct LoadingSnapshot
    {
        public bool IsVisible { get; }
        public bool IsRunning { get; }
        public bool IsCancelling { get; }
        public string Title { get; }
        public string Error { get; }
        public float? Progress { get; }
        public LoadingSnapshot(bool visible, bool running, bool cancelling, string title, string error, float? progress)
        { IsVisible = visible; IsRunning = running; IsCancelling = cancelling; Title = title; Error = error; Progress = progress; }
    }
    /// <summary>Render/Dispose must not throw. Implementations run on the manager's owner context.</summary>
    public interface IUiLoadingView : IDisposable { void Render(LoadingSnapshot snapshot); }

    /// <summary>Construct/call on the owner thread. Worker progress is marshalled to the captured
    /// context. One cooperative operation at a time; no simulation pause decisions.</summary>
    public sealed class UiLoadingManager : IDisposable
    {
        private readonly IUiLoadingView view;
        private readonly SynchronizationContext context;
        private readonly Func<bool> isTransitioning;
        private CancellationTokenSource cancellation;
        private Func<CancellationToken, IProgress<LoadProgress>, Task> retry;
        private string title, error;
        private float? progress;
        private bool disposed, visible, running, cancelling;
        private long generation;
        public bool IsVisible => visible;
        public bool IsRunning => running;
        public LoadingSnapshot Snapshot => new LoadingSnapshot(visible, running, cancelling, title, error, progress);
        public event Action Changed;

        public UiLoadingManager(IUiLoadingView view, SynchronizationContext context = null, Func<bool> isTransitioning = null)
        { this.view = view ?? throw new ArgumentNullException(nameof(view)); this.context = context ?? SynchronizationContext.Current; this.isTransitioning = isTransitioning ?? (() => false); }

        public Task<LoadResult> RunAsync(string title, Func<CancellationToken, IProgress<LoadProgress>, Task> operation)
        {
            if (disposed) throw new ObjectDisposedException(nameof(UiLoadingManager));
            if (operation == null) throw new ArgumentNullException(nameof(operation));
            if (visible || running || isTransitioning()) return Task.FromResult(new LoadResult(LoadOutcome.Rejected));
            return RunCoreAsync(title, operation);
        }
        public Task<LoadResult> RetryAsync()
        {
            if (disposed) throw new ObjectDisposedException(nameof(UiLoadingManager));
            if (running || isTransitioning() || error == null || retry == null) return Task.FromResult(new LoadResult(LoadOutcome.Rejected));
            return RunCoreAsync(title, retry);
        }
        private async Task<LoadResult> RunCoreAsync(string newTitle, Func<CancellationToken, IProgress<LoadProgress>, Task> operation)
        {
            long current = ++generation;
            var source = new CancellationTokenSource(); cancellation = source;
            title = newTitle; error = null; progress = null; running = visible = true; cancelling = false; retry = operation;
            var outcome = new LoadResult(LoadOutcome.Success);
            try
            {
                Publish();
                await operation(source.Token, new GuardedProgress(this, current));
                if (source.IsCancellationRequested) outcome = new LoadResult(LoadOutcome.Cancelled);
            }
            catch (OperationCanceledException) when (source.IsCancellationRequested)
            { outcome = new LoadResult(LoadOutcome.Cancelled); }
            catch (Exception exception)
            { outcome = new LoadResult(LoadOutcome.Failed, exception); }
            finally
            {
                source.Dispose();
                if (!disposed && generation == current)
                {
                    cancellation = null; running = false; cancelling = false;
                    // Failures remain visible with retry/dismiss, never a false completion.
                    visible = outcome.Outcome == LoadOutcome.Failed;
                    error = outcome.Error?.Message;
                    if (!visible) { progress = null; retry = null; }
                    try { Publish(); }
                    catch (Exception notificationError)
                    {
                        // Observer failures are returned explicitly, after ownership cleanup.
                        outcome = new LoadResult(LoadOutcome.Failed, outcome.Error == null ? notificationError : new AggregateException(outcome.Error, notificationError));
                        if (!disposed && generation == current)
                        {
                            visible = true; error = outcome.Error.Message;
                            // Re-render without re-invoking the faulty observer. Its callback
                            // might already have disposed this owner or started an explicit retry.
                            view.Render(Snapshot);
                        }
                    }
                }
            }
            return outcome;
        }
        private void Report(long current, LoadProgress report)
        {
            void Apply()
            {
                if (disposed || generation != current || !running || cancelling) return;
                progress = report.Fraction; Publish();
            }
            if (context != null && SynchronizationContext.Current != context) context.Post(_ => Apply(), null);
            else Apply();
        }
        public bool Cancel()
        {
            if (disposed || !running || cancelling) return false;
            cancelling = true; cancellation.Cancel(); Publish(); return true;
        }
        public bool DismissError()
        {
            if (disposed || running || !visible) return false;
            visible = false; error = null; retry = null; progress = null; Publish(); return true;
        }
        public bool HandleEscape() => visible && (running ? Cancel() || cancelling : DismissError());
        private void Publish() { view.Render(Snapshot); Changed?.Invoke(); }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true; ++generation; visible = running = cancelling = false; Changed = null;
            cancellation?.Cancel(); cancellation = null;
            // The async method owns/disposes its CTS when the worker actually exits.
            retry = null; view.Dispose();
        }
        private sealed class GuardedProgress : IProgress<LoadProgress>
        {
            private readonly UiLoadingManager owner;
            private readonly long generation;
            public GuardedProgress(UiLoadingManager owner, long generation) { this.owner = owner; this.generation = generation; }
            public void Report(LoadProgress value) => owner.Report(generation, value);
        }
    }
}
