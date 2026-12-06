using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace RHK.Persistence
{
    public sealed class WebCampaignTextStorage : ICampaignTextStorage
    {
        [Serializable] private sealed class Response { public bool ok; public string value; public string error; }
        private static readonly string Prefix = "rhk.experiment.manual."+RHK.Application.Contracts.SimulationRules.DefaultLateWindowTicks+".v1.";
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern string RHK_CampaignRead(string key);
        [DllImport("__Internal")] private static extern string RHK_CampaignWrite(string key, string value);
#endif
        private static string Key(string key)
        {
            if (key != "primary" && key != "backup") throw new ArgumentException("Unknown campaign storage key.", nameof(key));
            return Prefix + key;
        }
        public string Read(string key)
        {
            string fullKey = Key(key);
#if UNITY_WEBGL && !UNITY_EDITOR
            return Check(RHK_CampaignRead(fullKey)).value;
#else
            throw new PlatformNotSupportedException("Browser storage is available only in a Web player: " + fullKey);
#endif
        }
        public void Write(string key, string value)
        {
            string fullKey = Key(key);
            if (value == null) throw new ArgumentNullException(nameof(value));
#if UNITY_WEBGL && !UNITY_EDITOR
            Check(RHK_CampaignWrite(fullKey, value));
#else
            throw new PlatformNotSupportedException("Browser storage is available only in a Web player: " + fullKey);
#endif
        }
        private static Response Check(string json)
        {
            var response = JsonUtility.FromJson<Response>(json);
            if (response == null || !response.ok) throw new InvalidOperationException(response?.error ?? "Browser storage returned no acknowledgement.");
            return response;
        }
    }
    public static class CampaignPersistence
    {
        // Called only by Bootstrap; storage never consults a container or discovers business services.
        public static CampaignSaveRepository CreateDefault()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
#if RHK_QA_STORAGE_FAILURE
            if (!Debug.isDebugBuild) throw new InvalidOperationException("Storage fault harness must never be a release build.");
            Debug.Log("RHK_QA_STORAGE_FAILURE_ARMED: isolated local acceptance build, not the public game");
            return new CampaignSaveRepository(new QuotaFailureStorage(new WebCampaignTextStorage()));
#else
            return new CampaignSaveRepository(new WebCampaignTextStorage());
#endif
#else
            return new CampaignSaveRepository(new FileCampaignTextStorage(System.IO.Path.Combine(UnityEngine.Application.persistentDataPath, "ManualOrders-"+RHK.Application.Contracts.SimulationRules.DefaultLateWindowTicks)));
#endif
        }
#if UNITY_WEBGL && !UNITY_EDITOR && RHK_QA_STORAGE_FAILURE
        // This class does not exist in the normal build. The separate localhost
        // harness exercises a genuine browser setItem quota error and its UI path.
        private sealed class QuotaFailureStorage : ICampaignTextStorage
        {
            private readonly ICampaignTextStorage browser;
            public QuotaFailureStorage(ICampaignTextStorage browser) { this.browser = browser; }
            public string Read(string key) => browser.Read(key);
            public void Write(string key, string value)
            {
                try { browser.Write(key, key == "primary" ? new string('x', 10 * 1024 * 1024) : value); }
                catch (Exception exception)
                { Debug.Log("RHK_QA_STORAGE_FAILURE_OBSERVED " + exception.Message); throw; }
                if (key == "primary") throw new InvalidOperationException("Diagnostic origin unexpectedly accepted the quota probe; this is not a successful save.");
            }
        }
#endif
    }
}
