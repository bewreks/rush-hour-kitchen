using System;
using System.Collections.Generic;
using RHK.Content.Contracts;
using UnityEngine;

namespace RHK.Content
{
    [CreateAssetMenu(menuName = "Rush Hour Kitchen/Event content profiles")]
    public sealed class EventContentSettings : ScriptableObject
    {
        [Serializable] public sealed class Entry { public string slot, address; }
        [Serializable] public sealed class Profile { public string id; public Entry[] entries = Array.Empty<Entry>(); }
        public string baseline = "default";
        public Profile[] profiles = Array.Empty<Profile>();
        public EventContentCatalog CreateCatalog()
        {
            var data = new Dictionary<string, IDictionary<string, string>>(StringComparer.Ordinal);
            foreach (var profile in profiles)
            {
                var entries = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var entry in profile.entries) entries.Add(entry.slot, entry.address);
                data.Add(profile.id, entries);
            }
            return new EventContentCatalog(baseline, data);
        }
    }
}
