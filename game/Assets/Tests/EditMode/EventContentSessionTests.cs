using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Content.Contracts;

namespace RHK.Tests.EditMode
{
    public sealed class EventContentSessionTests
    {
        [Test]
        public async Task CONTENT_SESSION_001_NewerProfileWinsAndLateOldCandidateIsReleasedWithoutForwardingProgress()
        {
            var provider = new ControlledProvider();
            using (var session = new EventContentSession<string>(provider, Catalog()))
            {
                int oldReports = 0;
                var old = session.SwitchAsync("default", "room", CancellationToken.None,
                    new InlineProgress(_ => oldReports++));
                var next = session.SwitchAsync("new-year", "room", CancellationToken.None);
                Assert.That(provider.Requests[0].Token.IsCancellationRequested, Is.True);
                provider.Requests[0].Progress.Report(.9f);
                Assert.That(oldReports, Is.Zero);
                var chosen = new ProbeLease("new content");
                provider.Requests[1].Completion.SetResult(chosen);
                await next;
                Assert.That(session.CurrentProfile, Is.EqualTo("new-year"));
                Assert.That(session.Value, Is.EqualTo("new content"));
                var stale = new ProbeLease("old content");
                provider.Requests[0].Completion.SetResult(stale); // Deliberately ignores cooperative cancellation.
                await ExpectCancelled(old);
                Assert.That(stale.Disposals, Is.EqualTo(1));
                Assert.That(chosen.Disposals, Is.Zero);
                Assert.That(session.Value, Is.EqualTo("new content"));
                Assert.That(session.CurrentProfile, Is.EqualTo("new-year"));
            }
        }

        [Test]
        public async Task CONTENT_SESSION_002_FailedProfileKeepsThePreviousLeaseAndDoesNotHideFailureWithFallback()
        {
            var provider = new ControlledProvider();
            using (var session = new EventContentSession<string>(provider, Catalog()))
            {
                var first = session.SwitchAsync("default", "room", CancellationToken.None);
                var retained = new ProbeLease("retained");
                provider.Requests[0].Completion.SetResult(retained);
                await first;
                var next = session.SwitchAsync("new-year", "room", CancellationToken.None);
                var failure = new InvalidOperationException("existing override failed to load");
                provider.Requests[1].Completion.SetException(failure);
                try { await next; Assert.Fail("Load failure must reach caller."); }
                catch (InvalidOperationException exception) { Assert.That(exception, Is.SameAs(failure)); }
                Assert.That(session.CurrentProfile, Is.EqualTo("default"));
                Assert.That(session.Value, Is.EqualTo("retained"));
                Assert.That(retained.Disposals, Is.Zero);
                Assert.That(provider.Requests.Count, Is.EqualTo(2), "A broken override must not secretly request a fallback asset.");
                Assert.That(provider.Requests[1].Address, Is.EqualTo("new-year/room"));
            }
        }

        [Test]
        public async Task CONTENT_SESSION_003_DisposeReleasesCurrentAndLateReplacementExactlyOnce()
        {
            var provider = new ControlledProvider();
            var session = new EventContentSession<string>(provider, Catalog());
            var first = session.SwitchAsync("default", "room", CancellationToken.None);
            var current = new ProbeLease("current");
            provider.Requests[0].Completion.SetResult(current);
            await first;
            int reports = 0;
            var pending = session.SwitchAsync("new-year", "room", CancellationToken.None, new InlineProgress(_ => reports++));
            session.Dispose(); session.Dispose();
            Assert.That(current.Disposals, Is.EqualTo(1));
            Assert.That(provider.Requests[1].Token.IsCancellationRequested, Is.True);
            provider.Requests[1].Progress.Report(1);
            Assert.That(reports, Is.Zero);
            var late = new ProbeLease("late");
            provider.Requests[1].Completion.SetResult(late);
            await ExpectCancelled(pending);
            Assert.That(late.Disposals, Is.EqualTo(1));
            Assert.That(session.CurrentProfile, Is.Null);
            Assert.Throws<ObjectDisposedException>(() => { var value = session.Value; });
        }

        private static async Task ExpectCancelled(Task task)
        {
            try { await task; Assert.Fail("Superseded/disposed content must not commit successfully."); }
            catch (OperationCanceledException) { }
        }
        private static EventContentCatalog Catalog() => new EventContentCatalog("default",
            new Dictionary<string, IDictionary<string, string>>
            {
                ["default"] = new Dictionary<string, string> { ["room"] = "default/room" },
                ["new-year"] = new Dictionary<string, string> { ["room"] = "new-year/room" }
            });
        private sealed class ControlledProvider : IContentProvider
        {
            public readonly List<Request> Requests = new List<Request>();
            public async Task<IContentLease<T>> LoadAsync<T>(string address, CancellationToken token, IProgress<float?> progress = null) where T : class
            {
                var request = new Request { Address = address, Token = token, Progress = progress };
                Requests.Add(request);
                return (IContentLease<T>)await request.Completion.Task;
            }
        }
        private sealed class Request
        {
            public string Address;
            public CancellationToken Token;
            public IProgress<float?> Progress;
            public readonly TaskCompletionSource<object> Completion = new TaskCompletionSource<object>();
        }
        private sealed class ProbeLease : IContentLease<string>
        {
            private readonly string value;
            public int Disposals;
            public ProbeLease(string value) { this.value = value; }
            public string Value => Disposals == 0 ? value : throw new ObjectDisposedException(nameof(ProbeLease));
            public void Dispose() { Disposals++; }
        }
        private sealed class InlineProgress : IProgress<float?>
        {
            private readonly Action<float?> report;
            public InlineProgress(Action<float?> report) { this.report = report; }
            public void Report(float? value) { report(value); }
        }
    }
}
