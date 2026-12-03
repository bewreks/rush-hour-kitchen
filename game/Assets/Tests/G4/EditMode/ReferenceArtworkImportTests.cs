using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;

namespace RHK.Tests.G4
{
    public sealed class ReferenceArtworkImportTests
    {
        [Serializable] private sealed class Entry { public string key; public string source; public string sha256; }
        [Serializable] private sealed class Entries { public Entry[] entries; }

        [Test] public void G4_ART_001_RuntimeArtworkRetainsApprovedSourceBytesAndNonSquareAspectRatios()
        {
            var manifest=Resources.Load<TextAsset>("UIReference/provenance");Assert.That(manifest,Is.Not.Null);
            var entries=JsonUtility.FromJson<Entries>("{\"entries\":"+manifest.text+"}").entries;
            CollectionAssert.AreEquivalent(new[]{"TitleWordmark","Dishes","Ingredients","Upgrades","Status","HomePreview","Fridge","Prep","Stove","Assembly"},entries.Select(e=>e.key));
            string project=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"..",".."));
            foreach(var entry in entries)
            {
                string original=Path.Combine(project,entry.source);string runtime=Path.Combine(UnityEngine.Application.dataPath,"RushHourKitchen","UI","Resources","UIReference",entry.key+".png");
                Assert.That(File.Exists(original),Is.True,entry.key+" source");Assert.That(File.Exists(runtime),Is.True,entry.key+" runtime copy");
                byte[] originalBytes=File.ReadAllBytes(original);byte[] runtimeBytes=File.ReadAllBytes(runtime);
                CollectionAssert.AreEqual(originalBytes,runtimeBytes,entry.key+" must remain the approved artwork.");
                using(var sha=SHA256.Create())Assert.That(BitConverter.ToString(sha.ComputeHash(originalBytes)).Replace("-","").ToLowerInvariant(),Is.EqualTo(entry.sha256),entry.key+" provenance");
                var imported=Resources.Load<Texture2D>("UIReference/"+entry.key);Assert.That(imported,Is.Not.Null,entry.key);
                var decoded=new Texture2D(2,2);
                try
                {
                    Assert.That(ImageConversion.LoadImage(decoded,originalBytes),Is.True,entry.key);
                    Assert.That(imported.width,Is.GreaterThan(0));Assert.That(imported.height,Is.GreaterThan(0));
                    // Import downscaling is allowed; squashing a rectangular atlas into a square is not.
                    Assert.That((double)imported.width/imported.height,Is.EqualTo((double)decoded.width/decoded.height).Within(2d/imported.height),entry.key+" aspect ratio");
                }
                finally { UnityEngine.Object.DestroyImmediate(decoded); }
            }
        }
    }
}
