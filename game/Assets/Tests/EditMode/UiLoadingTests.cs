using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.UI.Navigation;

namespace RHK.Tests.EditMode
{
    public sealed class UiLoadingTests
    {
        [Test]
        public async Task LOAD_001_ReportsTruthfulProgressAndClampsInvalidValuesWithoutATimer()
        {
            var view = new LoadingProbe();
            using (var loading = new UiLoadingManager(view, new InlineContext()))
            {
                var operation = new ControlledOperation();
                Task<LoadResult> run = loading.RunAsync("assets", operation.Start);
                Assert.That(view.Last.IsVisible && view.Last.IsRunning, Is.True);
                Assert.That(view.Last.Progress, Is.Null);
                operation.Progress.Report(new LoadProgress(.4f));
                Assert.That(view.Last.Progress, Is.EqualTo(.4f));
                operation.Progress.Report(new LoadProgress(.2f));
                Assert.That(view.Last.Progress, Is.EqualTo(.2f), "Do not fabricate monotonic progress if an operation revises its estimate.");
                operation.Progress.Report(new LoadProgress(-1));
                Assert.That(view.Last.Progress, Is.EqualTo(0));
                operation.Progress.Report(new LoadProgress(2));
                Assert.That(view.Last.Progress, Is.EqualTo(1));
                operation.Progress.Report(new LoadProgress(float.NaN));
                Assert.That(view.Last.Progress, Is.Null);
                operation.Progress.Report(new LoadProgress(float.PositiveInfinity));
                Assert.That(view.Last.Progress, Is.Null);
                operation.Completion.SetResult(true);
                Assert.That((await run).Outcome, Is.EqualTo(LoadOutcome.Success));
                Assert.That(view.Last.IsVisible, Is.False);
                Assert.That(loading.IsRunning, Is.False);
            }
        }

        [Test]
        public async Task LOAD_002_OverlappingRequestIsRejectedWithoutInvokingItsOperation()
        {
            using (var loading = new UiLoadingManager(new LoadingProbe(), new InlineContext()))
            {
                var old = new ControlledOperation();
                var running = loading.RunAsync("first", old.Start);
                int starts = 0;
                var rejected = await loading.RunAsync("second", (ct, progress) => { starts++; return Task.CompletedTask; });
                Assert.That(rejected.Outcome, Is.EqualTo(LoadOutcome.Rejected));
                Assert.That(starts, Is.Zero);
                Assert.That(loading.IsRunning, Is.True);
                old.Completion.SetResult(true);
                await running;
                Assert.That((await loading.RunAsync("next", (ct, progress) => Task.CompletedTask)).Outcome,
                    Is.EqualTo(LoadOutcome.Success));
            }
        }

        [Test]
        public async Task LOAD_003_CancellationDoesNotPretendAnUnfinishedOperationHasStopped()
        {
            var view = new LoadingProbe();
            using (var loading = new UiLoadingManager(view, new InlineContext()))
            {
                var operation = new ControlledOperation();
                var run = loading.RunAsync("slow", operation.Start);
                Assert.That(loading.Cancel(), Is.True);
                Assert.That(operation.Token.IsCancellationRequested, Is.True);
                Assert.That(run.IsCompleted, Is.False);
                Assert.That(view.Last.IsVisible && loading.IsRunning, Is.True);
                operation.Progress.Report(new LoadProgress(.9f));
                Assert.That(view.Last.Progress, Is.Null, "A cancelled task cannot resume updating its loading indicator.");
                Assert.That((await loading.RunAsync("too early", (ct, progress) => Task.CompletedTask)).Outcome,
                    Is.EqualTo(LoadOutcome.Rejected));
                operation.Completion.SetCanceled();
                Assert.That((await run).Outcome, Is.EqualTo(LoadOutcome.Cancelled));
                Assert.That(view.Last.IsVisible, Is.False);
                Assert.That(loading.IsRunning, Is.False);
            }
        }

        [Test]
        public async Task LOAD_004_ErrorRequiresExplicitRetryOrDismissAndRetryUsesTheOperationAgain()
        {
            var view = new LoadingProbe();
            using (var loading = new UiLoadingManager(view, new InlineContext()))
            {
                int attempts = 0;
                var failure = new InvalidOperationException("asset unavailable");
                var first = await loading.RunAsync("load", (ct, progress) =>
                {
                    attempts++;
                    if (attempts == 1) throw failure;
                    progress.Report(new LoadProgress(.8f));
                    return Task.CompletedTask;
                });
                Assert.That(first.Outcome, Is.EqualTo(LoadOutcome.Failed));
                Assert.That(first.Error, Is.SameAs(failure));
                Assert.That(view.Last.IsVisible, Is.True);
                Assert.That(view.Last.IsRunning, Is.False);
                Assert.That(view.Last.Error, Does.Contain("asset unavailable"));
                Assert.That((await loading.RunAsync("unrelated", (ct, progress) => Task.CompletedTask)).Outcome,
                    Is.EqualTo(LoadOutcome.Rejected));
                Assert.That((await loading.RetryAsync()).Outcome, Is.EqualTo(LoadOutcome.Success));
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(view.Last.IsVisible, Is.False);
                await loading.RunAsync("fail again", (ct, progress) => Task.FromException(failure));
                Assert.That(loading.DismissError(), Is.True);
                Assert.That(view.Last.IsVisible, Is.False);
                Assert.That(loading.DismissError(), Is.False);
            }
        }

        [Test]
        public async Task LOAD_005_QueuedLateProgressCannotOverwriteASubsequentOperation()
        {
            var view = new LoadingProbe();
            var context = new QueueContext();
            using (var loading = new UiLoadingManager(view, context))
            {
                var old = new ControlledOperation();
                var run = loading.RunAsync("old", old.Start);
                await Task.Run(() => old.Progress.Report(new LoadProgress(.9f)));
                Assert.That(context.Pending, Is.GreaterThan(0));
                loading.Cancel();
                old.Completion.SetCanceled();
                Assert.That((await run).Outcome, Is.EqualTo(LoadOutcome.Cancelled));
                var current = new ControlledOperation();
                var next = loading.RunAsync("new", current.Start);
                context.Drain();
                Assert.That(view.Last.Title, Is.EqualTo("new"));
                Assert.That(view.Last.Progress, Is.Null, "Queued previous-generation progress must not update a new loader.");
                current.Completion.SetResult(true);
                await next;
            }
        }

        [Test]
        public async Task LOAD_006_DisposeCancelsAndInvalidatesQueuedCallbacksAndLateCompletion()
        {
            var view = new LoadingProbe();
            var context = new QueueContext();
            var loading = new UiLoadingManager(view, context);
            var operation = new ControlledOperation();
            var run = loading.RunAsync("old", operation.Start);
            await Task.Run(() => operation.Progress.Report(new LoadProgress(.5f)));
            loading.Dispose(); loading.Dispose();
            Assert.That(operation.Token.IsCancellationRequested, Is.True);
            Assert.That(view.Disposals, Is.EqualTo(1));
            int renders = view.Renders;
            context.Drain();
            operation.Completion.SetResult(true);
            await run;
            context.Drain();
            Assert.That(view.Renders, Is.EqualTo(renders));
            Assert.That(loading.IsVisible, Is.False);
        }

        [Test]
        public async Task LOAD_007_ThrowingInitialObserverCannotStrandRunningStateOrStartTheOperation()
        {
            var view = new LoadingProbe();
            using (var loading = new UiLoadingManager(view, new InlineContext()))
            {
                var failure = new InvalidOperationException("observer failed");
                int calls = 0, starts = 0;
                Action observer = () => { if (++calls == 1) throw failure; };
                loading.Changed += observer;
                var result = await loading.RunAsync("load", (ct, progress) => { starts++; return Task.CompletedTask; });
                Assert.That(result.Outcome, Is.EqualTo(LoadOutcome.Failed));
                Assert.That(result.Error, Is.SameAs(failure));
                Assert.That(starts, Is.Zero);
                Assert.That(loading.IsRunning, Is.False);
                Assert.That(loading.IsVisible, Is.True);
                Assert.That(view.Last.IsRunning, Is.False);
                Assert.That(loading.Cancel(), Is.False);
                loading.Changed -= observer;
                Assert.That(loading.DismissError(), Is.True);
                Assert.That((await loading.RunAsync("healthy", (ct, progress) => Task.CompletedTask)).Outcome,
                    Is.EqualTo(LoadOutcome.Success));
            }
        }

        [Test]
        public async Task LOAD_008_FinalObserverFailureRendersTheSameVisibleErrorThatBlocksNewWork()
        {
            var view = new LoadingProbe();
            using (var loading = new UiLoadingManager(view, new InlineContext()))
            {
                var failure = new InvalidOperationException("completion observer failed");
                loading.Changed += () => { if (!loading.IsRunning) throw failure; };
                var result = await loading.RunAsync("load", (ct, progress) => Task.CompletedTask);
                Assert.That(result.Outcome, Is.EqualTo(LoadOutcome.Failed));
                Assert.That(result.Error, Is.SameAs(failure));
                Assert.That(loading.IsRunning, Is.False);
                Assert.That(loading.IsVisible, Is.True);
                Assert.That(view.Last.IsVisible, Is.True, "A blocking error must be visible, not only stored in manager fields.");
                Assert.That(view.Last.Error, Is.EqualTo(loading.Snapshot.Error));
                Assert.That(view.Last.Error, Does.Contain("completion observer failed"));
            }
        }

        private sealed class ControlledOperation
        {
            public readonly TaskCompletionSource<bool> Completion = new TaskCompletionSource<bool>();
            public CancellationToken Token;
            public IProgress<LoadProgress> Progress;
            public Task Start(CancellationToken token, IProgress<LoadProgress> progress)
            { Token = token; Progress = progress; return Completion.Task; }
        }
        private sealed class LoadingProbe : IUiLoadingView
        {
            public LoadingSnapshot Last;
            public int Renders, Disposals;
            public void Render(LoadingSnapshot snapshot) { Last = snapshot; Renders++; }
            public void Dispose() { Disposals++; }
        }
        private sealed class InlineContext : SynchronizationContext
        { public override void Post(SendOrPostCallback callback, object state) { callback(state); } }
        private sealed class QueueContext : SynchronizationContext
        {
            private readonly Queue<Action> queue = new Queue<Action>();
            public int Pending { get { lock (queue) return queue.Count; } }
            public override void Post(SendOrPostCallback callback, object state)
            { lock (queue) queue.Enqueue(() => callback(state)); }
            public void Drain()
            {
                while (true)
                {
                    Action next;
                    lock (queue) { if (queue.Count == 0) return; next = queue.Dequeue(); }
                    next();
                }
            }
        }
    }
}
