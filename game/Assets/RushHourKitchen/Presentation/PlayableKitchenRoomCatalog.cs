using System;
using UnityEngine;
namespace RHK.Presentation
{
    /// <summary>Presentation-only geometry for the explicitly selected logical kitchen configuration.</summary>
    [CreateAssetMenu(menuName="Rush Hour Kitchen/Kitchen room catalog")]
    public sealed class PlayableKitchenRoomCatalog:ScriptableObject
    {
        [Serializable] public sealed class Entry { public string Id; public GameObject Room; public Texture2D Preview; }
        public Entry[] Entries=Array.Empty<Entry>();
        public bool TryResolve(string configurationId,out GameObject room)
        {
            string id=string.IsNullOrEmpty(configurationId)?"A":configurationId;
            foreach(var entry in Entries)if(entry!=null&&string.Equals(entry.Id,id,StringComparison.Ordinal)){room=entry.Room;return room!=null;}
            room=null;return false;
        }
        public GameObject Resolve(string configurationId)
        {if(TryResolve(configurationId,out var room))return room;throw new InvalidOperationException("Missing compatible kitchen geometry: "+configurationId);}
    }
}
