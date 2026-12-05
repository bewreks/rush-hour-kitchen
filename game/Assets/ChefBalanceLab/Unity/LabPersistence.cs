using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Persistence;
using UnityEngine;

namespace RHK.BalanceLab.Unity
{
    public sealed class LabSaveCodec:ICampaignSaveCodec
    {
        private readonly JsonCampaignSaveCodec inner=new JsonCampaignSaveCodec();
        private readonly BalanceProfile profile;
        public LabSaveCodec(BalanceProfile profile){this.profile=profile??throw new ArgumentNullException(nameof(profile));}
        public string Encode(CampaignSave save)=>Wrap(inner.Encode(save));
        public string Wrap(string payload)=>new JObject{
            ["magic"]="RHK_CHEF_BALANCE_LAB_SAVE_1",["profileId"]=profile.Id,["profileVersion"]=profile.Version,
            ["configurationHash"]=profile.ConfigurationHash,["payload"]=payload}.ToString(Newtonsoft.Json.Formatting.None);
        public bool TryDecode(string json,out CampaignSave save)
        {
            save=null;
            try
            {
                var doc=JObject.Parse(json,new JsonLoadSettings{DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
                if(doc.Properties().Count()!=5||(string)doc["magic"]!="RHK_CHEF_BALANCE_LAB_SAVE_1"||(string)doc["profileId"]!=profile.Id||(string)doc["profileVersion"]!=profile.Version||(string)doc["configurationHash"]!=profile.ConfigurationHash)return false;
                return inner.TryDecode((string)doc["payload"],out save);
            }
            catch(Exception e)when(e is Newtonsoft.Json.JsonException||e is ArgumentException||e is InvalidCastException){return false;}
        }
    }
    public sealed class LabRepository:ISaveRepository
    {
        public string Prefix {get;}
        public LabRepository(BalanceProfile profile){Prefix="rhk.chef-balance-lab.v1."+profile.ConfigurationHash+"."+profile.Id+".";}
        public Task<SaveReadResult> ReadAsync(CancellationToken token)
        {token.ThrowIfCancellationRequested();try{return Task.FromResult(new SaveReadResult(true,Read("primary"),Read("backup")));}catch(Exception e){return Task.FromResult(new SaveReadResult(false,error:e.Message));}}
        private string Read(string key)=>PlayerPrefs.HasKey(Prefix+key)?PlayerPrefs.GetString(Prefix+key):null;
        public Task<SaveWriteResult> WriteAsync(string primary,string backup,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            try{if(backup!=null)PlayerPrefs.SetString(Prefix+"backup",backup);PlayerPrefs.SetString(Prefix+"primary",primary);PlayerPrefs.Save();return Task.FromResult(new SaveWriteResult(true));}
            catch(Exception e){return Task.FromResult(new SaveWriteResult(false,e.Message));}
        }
    }
    public sealed class LabPreferences:ISettingsRepository,IAccessibilitySettingsRepository
    {
        private const string Prefix="rhk.chef-balance-lab.preferences.";
        // Test builds start silent, including their first interactive gesture.
        public AudioPreferences Load()=>new AudioPreferences(PlayerPrefs.GetInt(Prefix+"music",0),PlayerPrefs.GetInt(Prefix+"effects",0));
        public void Save(AudioPreferences value){PlayerPrefs.SetInt(Prefix+"music",value.MusicPercent);PlayerPrefs.SetInt(Prefix+"effects",value.EffectsPercent);PlayerPrefs.Save();}
        public AccessibilityPreferences LoadAccessibility()=>new AccessibilityPreferences(Mathf.Clamp(PlayerPrefs.GetFloat(Prefix+"scale",1),.9f,1.05f),true,true);
        public void SaveAccessibility(AccessibilityPreferences value){PlayerPrefs.SetFloat(Prefix+"scale",value.UiScale);PlayerPrefs.Save();}
    }

}
