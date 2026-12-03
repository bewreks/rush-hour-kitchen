using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RHK.Tests.EditMode
{
    /// <summary>Checks project contracts against resolved Editor/package state, not a copied fixture.</summary>
    public sealed class ProjectContractTests
    {
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));

        [Test]
        public void AT_VERSION_001_ActualEditorAndRecordedVersionAreTheApprovedVersion()
        {
            Assert.That(UnityEngine.Application.unityVersion, Is.EqualTo("6000.3.24f1"));
            string versionFile = File.ReadAllText(Path.Combine(ProjectRoot, "ProjectSettings/ProjectVersion.txt"));
            Assert.That(versionFile, Does.Match(@"(?m)^m_EditorVersion:\s*6000\.3\.24f1\s*$"));
        }

        [Test]
        public void AT_INPUT_001_ProjectEnablesOnlyTheNewInputSystem()
        {
            string settings = File.ReadAllText(Path.Combine(ProjectRoot, "ProjectSettings/ProjectSettings.asset"));
            Match match = Regex.Match(settings, @"(?m)^\s*activeInputHandler:\s*(\d+)\s*$");
            Assert.That(match.Success, Is.True, "Player Settings must explicitly record Active Input Handling.");
            Assert.That(match.Groups[1].Value, Is.EqualTo("1"), "1 = Input System Package (New); 0 and 2 violate REQ-STACK-002.");
        }

        [Test]
        public void AT_INPUT_003_PlayerBuildUsesThePersistedDesktopDeviceAllowlist()
        {
            // This is the build-config key consumed by Input System's own build processor.
            Assert.That(EditorBuildSettings.TryGetConfigObject<InputSettings>(
                "com.unity.input.settings", out var configured), Is.True,
                "An in-memory settings change does not configure the player build.");
            Assert.That(configured, Is.Not.Null);
            Assert.That(InputSystem.settings, Is.SameAs(configured),
                "The tested live profile and the profile included in the player must agree.");
            CollectionAssert.AreEquivalent(new[] { "Keyboard", "Mouse" }, configured.supportedDevices.ToArray(),
                "Empty means every device: unrelated HID/flight peripherals must not be instantiated by this MVP.");
            Assert.That(EditorUtility.IsPersistent(configured), Is.True);
            string path = AssetDatabase.GetAssetPath(configured);
            Assert.That(path.StartsWith("Assets/", StringComparison.Ordinal), Is.True,
                "The build profile must be a versioned project asset, not a package or transient object.");
            Assert.That(File.Exists(Path.Combine(ProjectRoot, path)), Is.True);
            Assert.That(AssetDatabase.LoadAssetAtPath<InputSettings>(path), Is.SameAs(configured));
            Assert.That(EditorUtility.IsDirty(configured), Is.False,
                "Save the device allowlist before testing/building; an unsaved Editor object is not reproducible.");

            var serialized = new SerializedObject(configured);
            var devices = serialized.FindProperty("m_SupportedDevices");
            Assert.That(devices, Is.Not.Null);
            var recorded = Enumerable.Range(0, devices.arraySize)
                .Select(i => devices.GetArrayElementAtIndex(i).stringValue).ToArray();
            CollectionAssert.AreEquivalent(new[] { "Keyboard", "Mouse" }, recorded);
            Assert.That(configured.scrollDeltaBehavior,
                Is.EqualTo(InputSettings.ScrollDeltaBehavior.UniformAcrossAllPlatforms),
                "The camera consumes normalized wheel steps; platform-native 120-unit deltas change its sensitivity.");
        }

        [Test]
        public void AT_INPUT_004_ProjectWideUiNavigationUsesTheRequiredPassthroughVectorAction()
        {
            var asset=AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/RushHourKitchen/Input/G1InputActions.inputactions");
            Assert.That(asset,Is.Not.Null);Assert.That(InputSystem.actions,Is.SameAs(asset),"Validate the real project-wide UI asset used by Toolkit.");
            var navigate=asset.FindAction("UI/Navigate",true);
            Assert.That(navigate.type,Is.EqualTo(InputActionType.PassThrough),"InputForUI requires PassThrough, not legacy Value action semantics.");
            Assert.That(navigate.expectedControlType,Is.EqualTo("Vector2"));
            var parts=navigate.bindings.Where(binding=>binding.isPartOfComposite).Select(binding=>binding.effectivePath).ToArray();
            CollectionAssert.AreEquivalent(new[]{"<Keyboard>/upArrow","<Keyboard>/downArrow","<Keyboard>/leftArrow","<Keyboard>/rightArrow"},parts,"Preserve all four existing navigation controls while correcting action type.");
        }

        [TestCase("com.unity.inputsystem")]
        [TestCase("com.unity.cinemachine")]
        [TestCase("com.unity.test-framework")]
        public void AT_PACKAGES_001_RequiredPackagesAreResolvedAndLocked(string packageName)
        {
            PackageInfo resolved = PackageInfo.GetAllRegisteredPackages().SingleOrDefault(p => p.name == packageName);
            Assert.That(resolved, Is.Not.Null, packageName + " must resolve in this Editor, not only appear in a proposal.");
            Assert.That(resolved.version, Does.Match(@"^\d+\.\d+\.\d+"));
            string escaped = Regex.Escape(packageName);
            string manifest = File.ReadAllText(Path.Combine(ProjectRoot, "Packages/manifest.json"));
            string packageLock = File.ReadAllText(Path.Combine(ProjectRoot, "Packages/packages-lock.json"));
            Assert.That(manifest, Does.Match("\"" + escaped + "\"\\s*:\\s*\"[^\"]+\""));
            Assert.That(packageLock, Does.Match("\"" + escaped + "\"\\s*:\\s*\\{"));
            Assert.That(packageLock, Does.Contain("\"" + resolved.version + "\""), "Lock must include the resolved version.");
        }

        [Test]
        public void AT_PACKAGES_002_VContainerIsResolvedAndRecorded()
        {
            PackageInfo resolved = PackageInfo.GetAllRegisteredPackages().SingleOrDefault(p => p.name == "jp.hadashikick.vcontainer");
            Assert.That(resolved, Is.Not.Null, "VContainer must be a resolved UPM dependency.");
            string manifest = File.ReadAllText(Path.Combine(ProjectRoot, "Packages/manifest.json"));
            string packageLock = File.ReadAllText(Path.Combine(ProjectRoot, "Packages/packages-lock.json"));
            Assert.That(manifest, Does.Contain("\"jp.hadashikick.vcontainer\""));
            Assert.That(packageLock, Does.Contain("\"jp.hadashikick.vcontainer\""));
            Assert.That(resolved.version, Is.Not.Empty);
        }

        [Test]
        public void AT_INPUT_002_RuntimeHasNoLegacyInputOrGlobalServiceLocator()
        {
            string runtimeRoot = Path.Combine(UnityEngine.Application.dataPath, "RushHourKitchen");
            Assert.That(Directory.Exists(runtimeRoot), Is.True);
            foreach (string file in Directory.GetFiles(runtimeRoot, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Split(Path.DirectorySeparatorChar).Contains("Editor")) continue;
                string code = RemoveCommentsAndStrings(File.ReadAllText(file));
                Assert.That(code, Does.Not.Match(@"\b(?:UnityEngine\.)?Input\.Get(?:Axis|Key|MouseButton|Button)\w*\s*\("), file);
                Assert.That(code, Does.Not.Contain("StandaloneInputModule"), file);
                Assert.That(code, Does.Not.Match(@"\bvoid\s+OnGUI\s*\("), file);
                Assert.That(code, Does.Not.Match(@"\b(?:FindObjectOfType|FindAnyObjectByType|FindFirstObjectByType)\s*[<(]"), file);
                Assert.That(code, Does.Not.Match(@"\bLifetimeScope\s*\.\s*Find\s*\("), file);
                bool composition = file.Split(Path.DirectorySeparatorChar).Contains("Bootstrap");
                if (!composition)
                {
                    // A catalog can legitimately Resolve(profile, slot). DI resolution asks
                    // for a service type or goes through a container/resolver receiver.
                    Assert.That(code, Does.Not.Match(@"\.\s*Resolve\s*<"), file);
                    Assert.That(code, Does.Not.Match(@"\.\s*Resolve\s*\(\s*typeof\s*\("), file);
                    Assert.That(code, Does.Not.Match(@"\b(?:\w*[Cc]ontainer|\w*[Rr]esolver|\w*[Ss]erviceProvider)\s*\.\s*Resolve\s*\("), file);
                }
            }
        }

        private static string RemoveCommentsAndStrings(string text)
        {
            return Regex.Replace(text, "@\"(?:\"\"|[^\"])*\"|\"(?:\\\\.|[^\"\\\\])*\"|//[^\\r\\n]*|/\\*[\\s\\S]*?\\*/", string.Empty);
        }
    }
}
