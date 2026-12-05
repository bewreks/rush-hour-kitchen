using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace RHK.Tests.EditMode
{
    /// <summary>Enforces the assembly dependency policy from GDD 12, independent of concrete services.</summary>
    public sealed class AssemblyBoundaryTests
    {
        [Serializable]
        private sealed class Definition
        {
            public string name;
            public string[] references = Array.Empty<string>();
            public string[] includePlatforms = Array.Empty<string>();
            public bool noEngineReferences;
        }

        private static Dictionary<string, Definition> ReadRuntimeDefinitions()
        {
            string root = Path.Combine(UnityEngine.Application.dataPath, "RushHourKitchen");
            Assert.That(Directory.Exists(root), Is.True, "G1 must contain real runtime modules.");
            string[] paths = Directory.GetFiles(root, "*.asmdef", SearchOption.AllDirectories);
            var all = paths.ToDictionary(file => file, file => JsonUtility.FromJson<Definition>(File.ReadAllText(file)));
            var guidNames = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string file in paths)
            {
                if (!File.Exists(file + ".meta")) continue;
                Match guid = Regex.Match(File.ReadAllText(file + ".meta"), @"(?m)^guid:\s*([0-9a-fA-F]{32})");
                if (guid.Success) guidNames["GUID:" + guid.Groups[1].Value] = all[file].name;
            }
            foreach (Definition definition in all.Values)
                definition.references = (definition.references ?? Array.Empty<string>())
                    .Select(reference => guidNames.TryGetValue(reference, out string name) ? name : reference).ToArray();
            var definitions = all.Values
                .Where(definition => definition.includePlatforms == null || !definition.includePlatforms.Contains("Editor"))
                .ToArray();
            Assert.That(definitions.Select(d => d.name), Is.Unique, "Assembly names must be unique.");
            var byName = definitions.ToDictionary(d => d.name, StringComparer.Ordinal);
            Assert.That(byName.ContainsKey("RHK.Core"), Is.True);
            Assert.That(byName.ContainsKey("RHK.Application.Contracts"), Is.True);
            Assert.That(byName.ContainsKey("RHK.Application"), Is.True);
            Assert.That(byName.ContainsKey("RHK.UI"), Is.True);
            Assert.That(byName.ContainsKey("RHK.Bootstrap"), Is.True);
            return byName;
        }

        [Test]
        public void AT_ARCH_001_RuntimeAssemblyGraphHasNoCycles()
        {
            var modules = ReadRuntimeDefinitions();
            var visited = new HashSet<string>();
            var active = new HashSet<string>();
            foreach (string name in modules.Keys) Visit(name, modules, visited, active);
        }

        private static void Visit(string name, Dictionary<string, Definition> modules,
            HashSet<string> visited, HashSet<string> active)
        {
            Assert.That(active.Contains(name), Is.False, "Runtime dependency cycle at " + name);
            if (!visited.Add(name)) return;
            active.Add(name);
            foreach (string dependency in modules[name].references ?? Array.Empty<string>())
            {
                if (modules.ContainsKey(dependency)) Visit(dependency, modules, visited, active);
            }
            active.Remove(name);
        }

        [Test]
        public void AT_ARCH_002_PureModulesCannotReferenceEngineOrAdapters()
        {
            var modules = ReadRuntimeDefinitions();
            foreach (Definition module in modules.Values.Where(d => IsPure(d.name)))
            {
                Assert.That(module.noEngineReferences, Is.True, module.name + " must compile without implicit engine references.");
                foreach (string reference in module.references ?? Array.Empty<string>())
                {
                    Assert.That(reference.StartsWith("Unity", StringComparison.Ordinal), Is.False, module.name + " -> " + reference);
                    Assert.That(reference.StartsWith("VContainer", StringComparison.Ordinal), Is.False, module.name + " -> " + reference);
                    if (reference.StartsWith("RHK.", StringComparison.Ordinal))
                        Assert.That(IsPure(reference), Is.True, module.name + " cannot depend on adapter " + reference);
                }
                var compiled = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == module.name);
                Assert.That(compiled, Is.Not.Null, module.name + " must actually compile/load.");
                foreach (var reference in compiled.GetReferencedAssemblies())
                {
                    Assert.That(reference.Name.StartsWith("Unity", StringComparison.Ordinal), Is.False, module.name + " compiled engine dependency.");
                    Assert.That(reference.Name.StartsWith("VContainer", StringComparison.Ordinal), Is.False, module.name + " compiled DI dependency.");
                }
            }
        }

        [Test]
        public void AT_ARCH_003_UIAndPresentationUseOnlyApplicationContracts()
        {
            var modules = ReadRuntimeDefinitions();
            // Preserve the actual DI boundary independently of method-name heuristics:
            // only composition roots may compile against the container.
            foreach (Definition module in modules.Values.Where(d => d.name != "RHK.Bootstrap"))
            {
                foreach (string reference in module.references)
                    Assert.That(reference.StartsWith("VContainer", StringComparison.Ordinal), Is.False,
                        module.name + " cannot resolve services outside composition roots.");
                var compiled = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == module.name);
                Assert.That(compiled, Is.Not.Null, module.name);
                foreach (var reference in compiled.GetReferencedAssemblies())
                    Assert.That(reference.Name.StartsWith("VContainer", StringComparison.Ordinal), Is.False, module.name);
            }
            string[] adapters = { "RHK.UI", "RHK.Input", "RHK.Presentation", "RHK.Audio", "RHK.Persistence" };
            foreach (string name in adapters.Where(modules.ContainsKey))
            {
                var projectReferences = (modules[name].references ?? Array.Empty<string>()).Where(r => r.StartsWith("RHK."));
                foreach (string reference in projectReferences)
                    CollectionAssert.Contains(AdapterContracts(name), reference,
                        name + " bypasses application contracts.");
            }
        }

        [Test]
        public void AT_ARCH_004_AddressablesAdapterCannotReachBusinessOrUiImplementations()
        {
            var modules = ReadRuntimeDefinitions();
            Assert.That(modules.ContainsKey("RHK.Content.Contracts"), Is.True);
            Assert.That(modules.ContainsKey("RHK.Content"), Is.True);
            foreach (string reference in modules["RHK.Content"].references)
                CollectionAssert.Contains(new[] { "RHK.Content.Contracts", "Unity.Addressables", "Unity.ResourceManager" }, reference);
            foreach (Definition module in modules.Values.Where(d => IsPure(d.name)))
                foreach (string reference in module.references)
                    Assert.That(reference, Does.Not.Contain("Addressables"), module.name);
        }

        [Test] public void LocalizationRemainsAnEngineFreeLeafWithNoBusinessDependencies()
        {
            var module=ReadRuntimeDefinitions()["RHK.Localization"];
            Assert.That(module.noEngineReferences,Is.True);Assert.That(module.references,Is.Empty);
            var compiled=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name==module.name);
            Assert.That(compiled.GetReferencedAssemblies().Any(a=>a.Name.StartsWith("Unity")||a.Name.StartsWith("RHK.")||a.Name.StartsWith("VContainer")),Is.False);
        }

        // Snapshot value types remain pure ports; implementations and concrete adapters stay forbidden.
        private static string[] AdapterContracts(string name)
        {
            var common = new[] { "RHK.Core", "RHK.Application.Contracts" };
            if(name=="RHK.UI"||name=="RHK.Input")common=common.Concat(new[]{"RHK.Localization"}).ToArray();
            if (name == "RHK.UI") return common.Concat(new[] { "RHK.UI.Navigation", "RHK.Kitchen.Contracts", "RHK.Orders.Contracts", "RHK.Staff.Contracts", "RHK.Economy.Contracts" }).ToArray();
            if (name == "RHK.Input") return common.Concat(new[] { "RHK.Kitchen.Contracts", "RHK.Staff.Contracts" }).ToArray();
            if (name == "RHK.Presentation") return common.Concat(new[] { "RHK.Kitchen.Contracts", "RHK.Orders.Contracts", "RHK.Staff.Contracts" }).ToArray();
            if (name == "RHK.Audio") return common.Concat(new[] { "RHK.Content.Contracts", "RHK.Kitchen.Contracts", "RHK.Orders.Contracts" }).ToArray();
            if (name == "RHK.Persistence") return common.Concat(new[] { "RHK.Campaign.Contracts" }).ToArray();
            return common;
        }

        private static bool IsPure(string name)
        {
            return name == "RHK.Core" || name == "RHK.Localization" || name == "RHK.Application" || name == "RHK.Application.Contracts" || name == "RHK.UI.Navigation"
                || name.EndsWith(".Contracts", StringComparison.Ordinal)
                || new[] { "RHK.Kitchen", "RHK.Staff", "RHK.Orders", "RHK.Economy", "RHK.Campaign" }.Contains(name);
        }
    }
}
