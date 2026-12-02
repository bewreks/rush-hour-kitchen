using System;
using System.IO;
using RHK.Content;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace RHK.Content.Editor
{
    public static class EventContentSetup
    {
        [MenuItem("Rush Hour Kitchen/Content/Configure diagnostic event profiles")]
        public static void Configure()
        {
            const string data = "Assets/RushHourKitchen/ContentData";
            const string resources = "Assets/RushHourKitchen/Content/Resources";
            Directory.CreateDirectory(data); Directory.CreateDirectory(resources);
            string[] ids = { "default", "new-year", "halloween" };
            foreach (string id in ids)
            {
                string path = data + "/" + id + ".txt";
                if (!File.Exists(path)) File.WriteAllText(path, "Diagnostic event profile: " + id + ". This is text test content, not a finished holiday art pack.\n");
            }
            AssetDatabase.Refresh();
            var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            if (settings == null) throw new InvalidOperationException("Addressables settings could not be created.");
            var group = settings.FindGroup("RHK Local Event Diagnostics") ?? settings.CreateGroup(
                "RHK Local Event Diagnostics", false, false, true, null,
                typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            var schema = group.GetSchema<BundledAssetGroupSchema>();
            schema.BuildPath.SetVariableByName(settings, AddressableAssetSettings.kLocalBuildPath);
            schema.LoadPath.SetVariableByName(settings, AddressableAssetSettings.kLocalLoadPath);
            schema.IncludeInBuild = true;
            settings.BuildRemoteCatalog = false;
            settings.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
            foreach (string id in ids)
            {
                string guid = AssetDatabase.AssetPathToGUID(data + "/" + id + ".txt");
                var entry = settings.CreateOrMoveEntry(guid, group);
                entry.address = "diagnostic/" + id;
                entry.SetLabel("event:" + id, true, true);
            }
            const string configPath = resources + "/EventContentSettings.asset";
            var config = AssetDatabase.LoadAssetAtPath<EventContentSettings>(configPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<EventContentSettings>();
                config.baseline = "default";
                config.profiles = new[]
                {
                    Profile("default", Entry("diagnostic.message", "diagnostic/default"), Entry("diagnostic.shared", "diagnostic/default")),
                    Profile("new-year", Entry("diagnostic.message", "diagnostic/new-year")),
                    Profile("halloween", Entry("diagnostic.message", "diagnostic/halloween"))
                };
                AssetDatabase.CreateAsset(config, configPath);
            }
            config.CreateCatalog(); // Fail invalid authoring before shipping a player.
            EditorUtility.SetDirty(settings); EditorUtility.SetDirty(group); EditorUtility.SetDirty(schema);
            AssetDatabase.SaveAssets();
            Debug.Log("EVENT_CONTENT_CONFIGURED Addressables2.10.3: default/new-year/halloween diagnostic text; local bundles only.");
        }
        private static EventContentSettings.Entry Entry(string slot, string address) => new EventContentSettings.Entry { slot = slot, address = address };
        private static EventContentSettings.Profile Profile(string id, params EventContentSettings.Entry[] entries) => new EventContentSettings.Profile { id = id, entries = entries };
    }
}
