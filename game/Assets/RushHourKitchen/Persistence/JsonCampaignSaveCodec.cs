using System;
using System.Security.Cryptography;
using System.Text;
using RHK.Campaign.Contracts;
using UnityEngine;

namespace RHK.Persistence
{
    /// <summary>Wire integrity only; the Application validator authorizes the decoded DTO.</summary>
    public sealed class JsonCampaignSaveCodec : ICampaignSaveCodec
    {
        private const int MaximumCharacters = 1024 * 1024;
        [Serializable] private sealed class Envelope
        {
            public int FormatVersion;
            public string Payload;
            public string Sha256;
        }
        // Unity inline class serialization replaces null references with empty objects.
        // Presence belongs to the checksummed wire, rather than to business defaults.
        [Serializable] private sealed class Payload
        {
            public bool HasData, HasCheckpoint, HasPlan, HasCurrentResult, HasNextPlan;
            public CampaignSave Data;
        }
        [Serializable] private sealed class LegacyCheckpoint
        { public int Money; public int Upgrades; public bool IntershiftChoiceCommitted; public StockSave[] Stock; }
        [Serializable] private sealed class LegacyCampaign
        {
            public int SchemaVersion,GridVersion;public string CatalogVersion,ScenarioVersion,CampaignId;public long Revision,AttemptId,NextAttemptId;public uint Seed;
            public int Phase,ShiftNumber;public bool CampaignComplete,ResultPending;public LegacyCheckpoint Checkpoint;public PlanSave Plan,NextPlan;public OldResultSave CurrentResult;
            public OldResultSave[] CompletedResults,BestResults,PreviousAttempts;public int TutorialCompleted;
        }
        [Serializable] private sealed class LegacyPayload
        { public bool HasData,HasCheckpoint,HasPlan,HasCurrentResult,HasNextPlan;public LegacyCampaign Data; }
        [Serializable] private sealed class OldResultSave
    {
        public int ShiftNumber;
        public long AttemptId;
        public uint Seed;
        public int Money;
        public int Delivered;
        public int Lost;
        public int Missed;
        public int PotentialDemand;
        public int Stars;
        public int Revenue;
        public int PurchaseCost;
        public int FixedCosts;
        public int Fines;
        public int ConsumedIngredientCost;
        public long DeliveredElapsedTicks;
        public int WaitingStationTicks;
        public int WaitingChefTicks;
        public int TransportTicks;
        public int WorkingTicks;
        public bool GoalReached;
        public StockSave[] AvailableStock;
    }
        [Serializable] private sealed class OldPlanningCampaign
        {
            public int SchemaVersion,GridVersion;public string CatalogVersion,ScenarioVersion,CampaignId;public long Revision,AttemptId,NextAttemptId;public uint Seed;
            public int Phase,ShiftNumber;public bool CampaignComplete,ResultPending;public Version2Checkpoint Checkpoint;public PlanSave Plan,NextPlan;public OldResultSave CurrentResult;
            public OldResultSave[] CompletedResults,BestResults,PreviousAttempts;public int TutorialCompleted;
        }
        [Serializable] private sealed class OldPlanningPayload {public bool HasData,HasCheckpoint,HasPlan,HasCurrentResult,HasNextPlan;public OldPlanningCampaign Data;}
        [Serializable] private sealed class Version2Checkpoint
        { public EquipmentSave[] Equipment;public int NextEquipmentId;public int Money;public int Upgrades;public bool IntershiftChoiceCommitted;public StockSave[] Stock; }
        [Serializable] private sealed class Version2Campaign
        {
        public int SchemaVersion=1;
        public int GridVersion=6;
        public string CatalogVersion="gdd-0.14-v1";
        public string ScenarioVersion="campaign-technical-v1";
        public string CampaignId;
        public long Revision;
        public long AttemptId=1;
        public long NextAttemptId=2;
        public uint Seed=1;
        public int Phase;
        public int ShiftNumber=1;
        public bool CampaignComplete;
        public bool ResultPending;
        public Version2Checkpoint Checkpoint;
        public PlanSave Plan;
        public PlanSave NextPlan;
        public ResultSave CurrentResult;
        public ResultSave[] CompletedResults=Array.Empty<ResultSave>();
        public ResultSave[] BestResults=Array.Empty<ResultSave>();
        public ResultSave[] PreviousAttempts=Array.Empty<ResultSave>();
        public int TutorialCompleted;
        }
        [Serializable] private sealed class Version2Payload
        { public bool HasData,HasCheckpoint,HasPlan,HasCurrentResult,HasNextPlan;public Version2Campaign Data; }
        public string Encode(CampaignSave save)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));
            string payload = JsonUtility.ToJson(new Payload { HasData = true, HasCheckpoint = save.Checkpoint != null,
                HasPlan = save.Plan != null, HasCurrentResult = save.CurrentResult != null, HasNextPlan = save.NextPlan != null, Data = save });

            string json = JsonUtility.ToJson(new Envelope { FormatVersion = 3, Payload = payload, Sha256 = Digest(payload) });
            if (json.Length > MaximumCharacters) throw new ArgumentException("Campaign save exceeds its bounded transport size.");
            return json;
        }
        public bool TryDecode(string json, out CampaignSave save)
        {
            save = null;
            if (string.IsNullOrWhiteSpace(json) || json.Length > MaximumCharacters) return false;
            try
            {
                var envelope = JsonUtility.FromJson<Envelope>(json);
                if (envelope == null || (envelope.FormatVersion != 1&&envelope.FormatVersion != 2&&envelope.FormatVersion != 3) || string.IsNullOrWhiteSpace(envelope.Payload)
                    || !string.Equals(envelope.Sha256, Digest(envelope.Payload), StringComparison.Ordinal)) return false;
                var payload = JsonUtility.FromJson<Payload>(envelope.Payload);
                // This is a machine-authored format, not a general JSON import. Requiring
                // the complete canonical DTO prevents omitted fields inheriting valid defaults.
                string canonical=envelope.FormatVersion==1?(payload?.Data?.SchemaVersion==1?JsonUtility.ToJson(JsonUtility.FromJson<LegacyPayload>(envelope.Payload)):JsonUtility.ToJson(JsonUtility.FromJson<OldPlanningPayload>(envelope.Payload))):envelope.FormatVersion==2?JsonUtility.ToJson(JsonUtility.FromJson<Version2Payload>(envelope.Payload)):JsonUtility.ToJson(payload);
                if (payload == null || !payload.HasData || payload.Data == null || !string.Equals(canonical, envelope.Payload, StringComparison.Ordinal))
                { save = null; return false; }
                save = payload.Data;save.PostResultStock=save.PostResultStock??Array.Empty<StockSave>();
                if (!payload.HasCheckpoint) save.Checkpoint = null;
                if (!payload.HasPlan) save.Plan = null;
                if (!payload.HasCurrentResult) save.CurrentResult = null;
                if (!payload.HasNextPlan) save.NextPlan = null;
                return true;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is FormatException)
            { save = null; return false; }
        }
        private static string Digest(string value)
        {
            using (var algorithm = SHA256.Create())
            {
                var bytes = algorithm.ComputeHash(Encoding.UTF8.GetBytes(value));
                var text = new StringBuilder(bytes.Length * 2);
                foreach (byte item in bytes) text.Append(item.ToString("x2"));
                return text.ToString();
            }
        }
    }
}
