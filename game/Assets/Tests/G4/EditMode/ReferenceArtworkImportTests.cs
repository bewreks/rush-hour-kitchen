using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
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
            CollectionAssert.AreEquivalent(new[]{"TitleWordmark","Dishes","Ingredients","Upgrades","Status","HomePreview","CampaignFirst","CampaignLayout","Fridge","Prep","Stove","Assembly"},entries.Select(e=>e.key));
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
            ValidateHtmlLineIcons(project);
        }
        private static void ValidateHtmlLineIcons(string project)
        {
            string html=File.ReadAllText(Path.Combine(project,"outputs/ui-prototype/app.js"));
            string folder=Path.Combine(UnityEngine.Application.dataPath,"RushHourKitchen/UI/Resources/UIReference/LineIcons");
            var paths=Regex.Match(html,@"const paths = \{([\s\S]*?)\n  \};");Assert.That(paths.Success,Is.True,"Approved HTML SVG dictionary must be inspectable.");
            var glyphs=Regex.Matches(paths.Groups[1].Value,@"(?m)^\s*(\w+): '([^']*)'");Assert.That(glyphs.Count,Is.GreaterThanOrEqualTo(16));
            foreach(Match glyph in glyphs)
            {
                string key=glyph.Groups[1].Value;string svg=File.ReadAllText(Path.Combine(folder,key+".svg"));
                var actualPath=Regex.Match(svg,"<path d=\"([^\"]*)\"");
                Assert.That(actualPath.Success,Is.True,key);
                Assert.That(actualPath.Groups[1].Value,Is.EqualTo(glyph.Groups[2].Value),key+" exact source path, independent of production lookup tables");
                Assert.That(svg,Does.Contain("viewBox=\"0 0 24 24\""));Assert.That(svg,Does.Contain("stroke-width=\"1.8\""));Assert.That(svg,Does.Contain("fill=\"none\""));
                var imported=Resources.Load<Texture2D>("UIReference/LineIcons/"+key);Assert.That(imported,Is.Not.Null,key+" imported PNG");
                Assert.That(imported.width,Is.GreaterThanOrEqualTo(48));Assert.That(imported.width,Is.EqualTo(imported.height));
                var decoded=new Texture2D(2,2);
                try
                {
                    Assert.That(ImageConversion.LoadImage(decoded,File.ReadAllBytes(Path.Combine(folder,key+".png"))),Is.True);
                    var opaque=decoded.GetPixels32().Where(pixel=>pixel.a>=200).ToArray();Assert.That(opaque.Length,Is.GreaterThan(0),key+" cannot be blank");
                    Assert.That(opaque.All(pixel=>pixel.r>=250&&pixel.g>=250&&pixel.b>=250),Is.True,key+" source is white for runtime tinting");
                    Assert.That(decoded.GetPixels32().Any(pixel=>pixel.a==0),Is.True,key+" must retain transparent negative space");
                }
                finally { UnityEngine.Object.DestroyImmediate(decoded); }
            }
        }
    }
}
