using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace RHK.Content.Contracts
{
    public interface IContentLease<out T> : IDisposable where T : class { T Value { get; } }
    public interface IContentProvider
    {
        Task<IContentLease<T>> LoadAsync<T>(string address, CancellationToken cancellationToken,
            IProgress<float?> progress = null) where T : class;
    }

    /// <summary>Immutable logical slot mapping. Missing overrides fall back; failed loads do not silently change theme.</summary>
    public sealed class EventContentCatalog
    {
        private readonly Dictionary<string, Dictionary<string, string>> profiles;
        private readonly string baseline;
        public EventContentCatalog(string baseline, IDictionary<string, IDictionary<string, string>> profiles)
        {
            if (string.IsNullOrWhiteSpace(baseline)) throw new ArgumentException("Baseline profile required.", nameof(baseline));
            if (profiles == null) throw new ArgumentNullException(nameof(profiles));
            this.baseline = baseline;
            this.profiles = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (var profile in profiles)
            {
                if (string.IsNullOrWhiteSpace(profile.Key) || profile.Value == null) throw new ArgumentException("Invalid profile.");
                var entries = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var entry in profile.Value)
                {
                    if (string.IsNullOrWhiteSpace(entry.Key) || string.IsNullOrWhiteSpace(entry.Value))
                        throw new ArgumentException("Content slots and addresses must be nonempty.");
                    entries.Add(entry.Key, entry.Value);
                }
                this.profiles.Add(profile.Key, entries);
            }
            if (!this.profiles.ContainsKey(baseline)) throw new ArgumentException("Baseline profile does not exist.");
        }
        public string Resolve(string profile, string slot)
        {
            if (string.IsNullOrWhiteSpace(profile)) throw new ArgumentException("Profile required.", nameof(profile));
            if (string.IsNullOrWhiteSpace(slot)) throw new ArgumentException("Slot required.", nameof(slot));
            if (!profiles.TryGetValue(profile, out var selected)) throw new KeyNotFoundException("Unknown event profile: " + profile);
            if (selected.TryGetValue(slot, out var address)) return address;
            if (profiles[baseline].TryGetValue(slot, out address)) return address;
            throw new KeyNotFoundException("Unknown content slot: " + slot);
        }
    }
}
