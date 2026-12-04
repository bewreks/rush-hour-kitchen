using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.Tests.G4
{
    public sealed class UiStyleCompatibilityTests
    {
        [Test] public void RuntimeStylesUsePseudoStatesKnownToTheInstalledUiToolkit()
        {
            var native=typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.PseudoStates",true);
            var supported=new HashSet<string>(Enum.GetNames(native).Select(name=>name.ToLowerInvariant()));
            supported.Add("enabled");supported.Add("inactive");
            var failures=new List<string>();
            foreach(var path in Directory.GetFiles(Path.Combine(UnityEngine.Application.dataPath,"RushHourKitchen/UI/Resources"),"*.uss",SearchOption.AllDirectories))
            {
                string text=Regex.Replace(File.ReadAllText(path),@"/\*[\s\S]*?\*/","");
                foreach(Match selector in Regex.Matches(text,@"[^{}]+(?=\{)"))
                    foreach(Match pseudo in Regex.Matches(selector.Value,@":([a-zA-Z-]+)"))
                        if(!supported.Contains(pseudo.Groups[1].Value))failures.Add(Path.GetFileName(path)+": "+pseudo.Value);
            }
            Assert.That(failures,Is.Empty,"Web CSS selectors must not be silently ignored by the pinned Unity editor.");
        }
    }
}
