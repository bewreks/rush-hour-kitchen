using System;
using System.Threading;
using System.Threading.Tasks;
using RHK.Content.Contracts;
using UnityEngine;

namespace RHK.Content
{
    /// <summary>Diagnostic operation for the loading host. Actual event activation is an application decision.</summary>
    public sealed class EventContentDemonstration : IDisposable
    {
        private readonly EventContentSession<TextAsset> session;
        private int next;
        private static readonly string[] Profiles = { "default", "new-year", "halloween" };
        public EventContentDemonstration(IContentProvider provider, EventContentCatalog catalog)
        { session = new EventContentSession<TextAsset>(provider, catalog); }
        public async Task RunAsync(CancellationToken token, IProgress<float?> progress)
        {
            string profile = Profiles[next % Profiles.Length];
            await session.SwitchAsync(profile, "diagnostic.message", token, progress);
            token.ThrowIfCancellationRequested();
            Debug.Log("EVENT_CONTENT_LOADED profile=" + session.CurrentProfile + " text=" + session.Value.text.Trim());
            next++;
        }
        public void Dispose() => session.Dispose();
    }
}
