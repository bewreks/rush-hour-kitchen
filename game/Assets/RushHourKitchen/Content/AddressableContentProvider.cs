using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RHK.Content.Contracts;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace RHK.Content
{
    /// <summary>Owner-thread adapter. Uses Completed events, not AsyncOperationHandle.Task (Web-compatible).</summary>
    public sealed class AddressableContentProvider : IContentProvider, IDisposable
    {
        private readonly int ownerThread = Thread.CurrentThread.ManagedThreadId;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly HashSet<IDisposable> leases = new HashSet<IDisposable>();
        private bool disposed;
        private int pending;
        public int ActiveLeaseCount => leases.Count;
        public int PendingLoadCount => pending;

        public async Task<IContentLease<T>> LoadAsync<T>(string address, CancellationToken cancellationToken,
            IProgress<float?> progress = null) where T : class
        {
            EnsureOwnerThread();
            if (disposed) throw new ObjectDisposedException(nameof(AddressableContentProvider));
            if (string.IsNullOrWhiteSpace(address)) throw new ArgumentException("Address required.", nameof(address));
            cancellationToken.ThrowIfCancellationRequested();
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, cancellationToken))
            {
                progress?.Report(null); // Completion is observable; no fabricated download percentage.
                var handle = Addressables.LoadAssetAsync<T>(address);
                pending++;
                bool transferred = false;
                try
                {
                    var completion = new TaskCompletionSource<bool>();
                    if (handle.IsDone) completion.TrySetResult(true);
                    else handle.Completed += _ => completion.TrySetResult(true);
                    await completion.Task;
                    EnsureOwnerThread();
                    linked.Token.ThrowIfCancellationRequested();
                    if (handle.Status != AsyncOperationStatus.Succeeded)
                        throw new InvalidOperationException("Addressable load failed: " + address, handle.OperationException);
                    progress?.Report(1);
                    linked.Token.ThrowIfCancellationRequested(); // Progress callbacks may dispose the owner.
                    var lease = new AssetLease<T>(this, handle);
                    leases.Add(lease); transferred = true;
                    return lease;
                }
                finally
                {
                    pending--;
                    if (!transferred && handle.IsValid()) Addressables.Release(handle);
                }
            }
        }
        private void EnsureOwnerThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != ownerThread)
                throw new InvalidOperationException("Addressables content must be accessed on its Unity owner thread.");
        }
        public void Dispose()
        {
            EnsureOwnerThread();
            if (disposed) return;
            disposed = true; lifetime.Cancel();
            foreach (var lease in new List<IDisposable>(leases)) lease.Dispose();
            // Pending operations retain their handles until completion, then release in finally.
            lifetime.Dispose();
        }
        private sealed class AssetLease<T> : IContentLease<T> where T : class
        {
            private readonly AddressableContentProvider owner;
            private AsyncOperationHandle<T> handle;
            private bool released;
            public AssetLease(AddressableContentProvider owner, AsyncOperationHandle<T> handle)
            { this.owner = owner; this.handle = handle; }
            public T Value
            {
                get { owner.EnsureOwnerThread(); if (released) throw new ObjectDisposedException(nameof(AssetLease<T>)); return handle.Result; }
            }
            public void Dispose()
            {
                owner.EnsureOwnerThread(); if (released) return;
                released = true; owner.leases.Remove(this);
                if (handle.IsValid()) Addressables.Release(handle);
            }
        }
    }
}
