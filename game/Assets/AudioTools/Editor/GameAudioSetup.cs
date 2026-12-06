using System;
using System.IO;
using System.Linq;
using RHK.Audio;
using RHK.Content;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;
using UnityEngine.Audio;

namespace RHK.Audio.Editor
{
    public static class GameAudioSetup
    {
        [Serializable] private sealed class ClipCheck { public string id, webLoadType; public int samples, channels, frequency; public float seconds; }
        [Serializable] private sealed class ImportReport
        {
            public string status = "CONFIGURED", source = "runtime OGG: original ACE-Step mix and procedural additive layers", mixer = "Music/SFX attenuation only", artisticApproval = "PENDING";
            public int music = 3, adaptiveLayers = 4, sfx = 40;
            public long decodedFloatPcmEstimateBytes;
            public ClipCheck[] clips;
        }
        [MenuItem("Rush Hour Kitchen/Audio/Configure existing G3 candidates")]
        public static void Configure()
        {
            AssetDatabase.Refresh();
            var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            if (settings == null) throw new InvalidOperationException("Configure EventContentSetup first.");
            var group = settings.FindGroup("RHK Game Audio") ?? settings.CreateGroup("RHK Game Audio", false, false, true, null,
                typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            var schema = group.GetSchema<BundledAssetGroupSchema>();
            schema.BuildPath.SetVariableByName(settings, AddressableAssetSettings.kLocalBuildPath);
            schema.LoadPath.SetVariableByName(settings, AddressableAssetSettings.kLocalLoadPath);
            schema.IncludeInBuild = true;
            var config = AssetDatabase.LoadAssetAtPath<EventContentSettings>("Assets/RushHourKitchen/Content/Resources/EventContentSettings.asset");
            if (config == null) throw new InvalidOperationException("EventContentSettings missing.");
            var baseline = config.profiles.Single(p => p.id == config.baseline);
            var entries = baseline.entries.ToList();
            var reportData = new ImportReport();
            var checks = new System.Collections.Generic.List<ClipCheck>();
            foreach (string id in GameAudioCatalog.Ids)
            {
                string path = "Assets/RushHourKitchen/Audio/Data/" + id + ".ogg";
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) throw new InvalidOperationException("Missing candidate: " + path);
                var sample = importer.defaultSampleSettings;
                sample.loadType = AudioClipLoadType.DecompressOnLoad;
                sample.compressionFormat = AudioCompressionFormat.Vorbis;
                sample.quality = 0.7f;
                sample.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                sample.preloadAudioData = true;
                importer.defaultSampleSettings = sample;
                importer.SetOverrideSampleSettings("WebGL", sample);
                importer.loadInBackground = false;
                importer.SaveAndReimport();
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null || clip.samples <= 0) throw new InvalidOperationException("Audio decode failed: " + id);
                checks.Add(new ClipCheck { id = id, samples = clip.samples, channels = clip.channels, frequency = clip.frequency, seconds = clip.length, webLoadType = importer.GetOverrideSampleSettings("WebGL").loadType.ToString() });
                reportData.decodedFloatPcmEstimateBytes += (long)clip.samples * clip.channels * sizeof(float);
                var entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), group);
                entry.address = "audio/default/" + id;
                entry.SetLabel("event:default", true, true);
                string slot = "audio." + id;
                if (!entries.Any(e => e.slot == slot)) entries.Add(new EventContentSettings.Entry { slot = slot, address = entry.address });
            }
            baseline.entries = entries.ToArray(); config.CreateCatalog();
            var service = checks.Single(c => c.id == "02-easy-evening");
            foreach (string id in GameAudioCatalog.AdaptiveLayers)
            {
                var layer = checks.Single(c => c.id == id);
                if (layer.samples != service.samples || layer.frequency != service.frequency || layer.channels != service.channels)
                    throw new InvalidOperationException("Adaptive music import changed alignment: " + id);
            }
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/RushHourKitchen/Audio/Resources/GameAudioMixer.mixer");
            if (mixer == null || mixer.FindMatchingGroups("Music").Length != 1 || !mixer.FindMatchingGroups("SFX").Any(g => g.name == "SFX") || mixer.FindMatchingGroups("UI").Length != 1 || mixer.FindMatchingGroups("Notifications").Length != 1 || mixer.FindMatchingGroups("Kitchen-Ambience").Length != 1)
                throw new InvalidOperationException("Game audio mixer import failed.");
            EditorUtility.SetDirty(config); EditorUtility.SetDirty(settings); EditorUtility.SetDirty(group); EditorUtility.SetDirty(schema);
            AssetDatabase.SaveAssets();
            string report = Path.GetFullPath("../outputs/G3-QA/audio-import.json");
            Directory.CreateDirectory(Path.GetDirectoryName(report));
            reportData.clips = checks.ToArray();
            File.WriteAllText(report, JsonUtility.ToJson(reportData, true));
            Debug.Log("G3_AUDIO_CONFIGURED " + checks.Count + " candidates, four aligned adaptive layers, Addressable semantic slots, Web DecompressOnLoad; listening pending.");
        }
    }
}
