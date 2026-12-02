using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RHK.Content;
using RHK.Content.Contracts;
using UnityEngine;
using UnityEngine.TestTools;

namespace RHK.Tests.PlayMode
{
    public sealed class AddressableContentProviderTests
    {
        [UnityTest]
        public IEnumerator CONTENT_PROVIDER_001_RealAssetHasTwoIndependentOwnedLeasesAndDisposeInvalidatesAccess()
        {
            using (var provider = new AddressableContentProvider())
            {
                var reports = new List<float?>();
                var firstTask = provider.LoadAsync<TextAsset>("diagnostic/default", CancellationToken.None,
                    new InlineProgress(value => reports.Add(value)));
                yield return WaitFor(firstTask);
                var first = firstTask.GetAwaiter().GetResult();
                Assert.That(first.Value, Is.Not.Null);
                Assert.That(first.Value.text, Does.Contain("Diagnostic event profile"));
                Assert.That(reports[0], Is.Null);
                Assert.That(reports[reports.Count - 1], Is.EqualTo(1));
                var secondTask = provider.LoadAsync<TextAsset>("diagnostic/default", CancellationToken.None);
                yield return WaitFor(secondTask);
                var second = secondTask.GetAwaiter().GetResult();
                Assert.That(provider.ActiveLeaseCount, Is.EqualTo(2));
                first.Dispose(); first.Dispose();
                Assert.Throws<ObjectDisposedException>(() => { var value = first.Value; });
                Assert.That(second.Value.text, Does.Contain("Diagnostic event profile"));
                Assert.That(provider.ActiveLeaseCount, Is.EqualTo(1));
                provider.Dispose(); provider.Dispose();
                Assert.That(provider.ActiveLeaseCount, Is.Zero);
                Assert.Throws<ObjectDisposedException>(() => { var value = second.Value; });
                second.Dispose();
                Assert.That(provider.PendingLoadCount, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator CONTENT_PROVIDER_002_PreCancelledRequestDoesNotStartAnAddressablesOperation()
        {
            using (var provider = new AddressableContentProvider())
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                int reports = 0;
                var run = provider.LoadAsync<TextAsset>("diagnostic/default", cancellation.Token,
                    new InlineProgress(_ => reports++));
                yield return WaitFor(run);
                Assert.That(run.IsCanceled, Is.True);
                Assert.That(reports, Is.Zero);
                Assert.That(provider.PendingLoadCount, Is.Zero);
                Assert.That(provider.ActiveLeaseCount, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator CONTENT_PROVIDER_003_CancelledPendingLoadFinishesItsCleanupWithoutTransferringALease()
        {
            using (var provider = new AddressableContentProvider())
            using (var cancellation = new CancellationTokenSource())
            {
                var run = provider.LoadAsync<TextAsset>("diagnostic/default", cancellation.Token,
                    new InlineProgress(value => { if (!value.HasValue) cancellation.Cancel(); }));
                yield return WaitFor(run);
                Assert.That(run.IsCanceled, Is.True);
                Assert.That(provider.ActiveLeaseCount, Is.Zero);
                Assert.That(provider.PendingLoadCount, Is.Zero);
                var next = provider.LoadAsync<TextAsset>("diagnostic/default", CancellationToken.None);
                yield return WaitFor(next);
                using (var lease = next.GetAwaiter().GetResult()) Assert.That(lease.Value, Is.Not.Null);
                Assert.That(provider.ActiveLeaseCount, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator CONTENT_PROVIDER_004_DisposeAtCompletionProgressCannotLeakATransferredHandle()
        {
            var provider = new AddressableContentProvider();
            try
            {
                var run = provider.LoadAsync<TextAsset>("diagnostic/default", CancellationToken.None,
                    new InlineProgress(value => { if (value == 1) provider.Dispose(); }));
                yield return WaitFor(run);
                Assert.That(run.IsCanceled, Is.True);
                Assert.That(provider.ActiveLeaseCount, Is.Zero);
                Assert.That(provider.PendingLoadCount, Is.Zero);
                var late = provider.LoadAsync<TextAsset>("diagnostic/default", CancellationToken.None);
                yield return WaitFor(late);
                Assert.That(late.IsFaulted, Is.True);
                Assert.Throws<ObjectDisposedException>(() => late.GetAwaiter().GetResult());
            }
            finally { provider.Dispose(); }
        }

        [UnityTest]
        public IEnumerator CONTENT_PROVIDER_005_AuthoredProfileOverridesAndFallbackLoadThroughRealProvider()
        {
            var settings = Resources.Load<EventContentSettings>("EventContentSettings");
            Assert.That(settings, Is.Not.Null, "Run EventContentSetup.Configure before these integration tests.");
            var catalog = settings.CreateCatalog();
            using (var provider = new AddressableContentProvider())
            {
                foreach (var profile in settings.profiles)
                {
                    var run = provider.LoadAsync<TextAsset>(catalog.Resolve(profile.id, "diagnostic.message"), CancellationToken.None);
                    yield return WaitFor(run);
                    using (var lease = run.GetAwaiter().GetResult())
                        Assert.That(lease.Value.text, Does.Contain(profile.id));
                    Assert.That(catalog.Resolve(profile.id, "diagnostic.shared"),
                        Is.EqualTo(catalog.Resolve(settings.baseline, "diagnostic.shared")));
                }
                Assert.That(provider.ActiveLeaseCount, Is.Zero);
                Assert.That(provider.PendingLoadCount, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator CONTENT_PROVIDER_006_MissingAddressReportsErrorAndLeavesNoOwnedLeaseOrPendingLoad()
        {
            using (var provider = new AddressableContentProvider())
            {
                // Initialize with a real entry so this failure cannot be an initialization-chain failure.
                var good = provider.LoadAsync<TextAsset>("diagnostic/default", CancellationToken.None);
                yield return WaitFor(good);
                good.GetAwaiter().GetResult().Dispose();
                LogAssert.Expect(LogType.Error, new Regex("InvalidKeyException"));
                var missing = provider.LoadAsync<TextAsset>("qa/intentionally-missing-address", CancellationToken.None);
                yield return WaitFor(missing);
                Assert.That(missing.IsFaulted, Is.True);
                var error = Assert.Throws<InvalidOperationException>(() => missing.GetAwaiter().GetResult());
                Assert.That(error.Message, Does.Contain("qa/intentionally-missing-address"));
                Assert.That(error.InnerException, Is.Not.Null);
                Assert.That(error.InnerException.GetType().Name, Is.EqualTo("InvalidKeyException"));
                Assert.That(provider.ActiveLeaseCount, Is.Zero);
                Assert.That(provider.PendingLoadCount, Is.Zero);
                LogAssert.NoUnexpectedReceived();
            }
        }

        private static IEnumerator WaitFor(Task task)
        {
            float deadline = Time.realtimeSinceStartup + 20;
            while (!task.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(task.IsCompleted, Is.True, "Addressables did not finish within the bounded integration timeout.");
        }
        private sealed class InlineProgress : IProgress<float?>
        {
            private readonly Action<float?> report;
            public InlineProgress(Action<float?> report) { this.report = report; }
            public void Report(float? value) { report(value); }
        }
    }
}

