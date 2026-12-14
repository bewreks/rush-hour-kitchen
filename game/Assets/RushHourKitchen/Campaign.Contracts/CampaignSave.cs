using System;
using System.Threading;
using System.Threading.Tasks;

namespace RHK.Campaign.Contracts
{
    // Transport-only mutable DTOs. Decode is never authorization: Application validates
    // and defensively copies every field before creating a live campaign.
    [Serializable] public sealed class CampaignSave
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
        public CheckpointSave Checkpoint;
        public PlanSave Plan;
        public PlanSave NextPlan;
        public ResultSave CurrentResult;
        public ResultSave[] CompletedResults=Array.Empty<ResultSave>();
        public ResultSave[] BestResults=Array.Empty<ResultSave>();
        public ResultSave[] PreviousAttempts=Array.Empty<ResultSave>();
        public int TutorialCompleted;
        // Bounded, presence-tagged campaign wire; never a recursively serialized DTO.
        public string ReplayResumeJson;
        public int ReplayProgressShift;
        // Current campaign resources may change after a historical result through a replay.
        public bool HasPostResultResources;
        public int PostResultMoney;
        public StockSave[] PostResultStock=Array.Empty<StockSave>();
    }
    [Serializable] public sealed class EquipmentSave
    {
        public string Id;
        public int Kind;
    }
    [Serializable]
    public sealed class CheckpointSave
    {
        public EquipmentSave[] Equipment=Array.Empty<EquipmentSave>();
        public int NextEquipmentId=1;
        public int Money=220;
        public int Upgrades;
        public bool IntershiftChoiceCommitted=true;
        public StockSave[] Stock=Array.Empty<StockSave>();
        public bool AllowDebt;
    }
    [Serializable] public sealed class PlanSave
    {
        public string[] Menu=Array.Empty<string>();
        public string[] ConfirmedMenu=Array.Empty<string>();
        public CrewSave[] Crew=Array.Empty<CrewSave>();
        public CrewSave[] ConfirmedCrew=Array.Empty<CrewSave>();
        public StationSave[] Stations=Array.Empty<StationSave>();
        public StockSave[] Cart=Array.Empty<StockSave>();
        // Preparation-payment reload policy is explicit and validated by Application.
        public bool CartPaid;
    }
    [Serializable] public sealed class StockSave { public string ZoneId; public string IngredientId; public int Quantity; }
    [Serializable] public sealed class CrewSave { public string ChefId; public string ZoneId; public int X; public int Y; }
    [Serializable] public sealed class StationSave { public string Id; public string ZoneId; public int Kind; public int X; public int Y; public int Rotation; public bool IsFixed; }
    [Serializable] public sealed class ResultSave
    {
        public int AfterHoursDelivered;
        public int OnTimeDelivered;
        public int LateDelivered;
        public int GoalDelivered;
        public int LateDiscount;
        public int LateFines;
        public int LateWindowTicks;
        public int LateGoalPercent;
        public string ExperimentVersion;
        public string SourceCommit;

        public int ShiftNumber;
        public long AttemptId;
        public uint Seed;
        public int Money;
        public int Delivered;
        public int Lost;
        public int Missed;
        public int StopListDeclined;
        public bool HasDemandBreakdown;
        public string DemandVersion;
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
        public StockSave[] AvailableStock=Array.Empty<StockSave>();
    }
    public sealed class SaveReadResult
    {
        public bool Succeeded { get; }
        public string Primary { get; }
        public string Backup { get; }
        public string Error { get; }
        public SaveReadResult(bool succeeded,string primary=null,string backup=null,string error=null)
        {Succeeded=succeeded;Primary=primary;Backup=backup;Error=error;}
    }
    public sealed class SaveWriteResult
    {
        public bool Succeeded { get; }
        public string Error { get; }
        public SaveWriteResult(bool succeeded,string error=null){Succeeded=succeeded;Error=error;}
    }
    public interface ICampaignSaveCodec
    {
        string Encode(CampaignSave save);
        bool TryDecode(string json,out CampaignSave save);
    }
    public interface ISaveRepository
    {
        Task<SaveReadResult> ReadAsync(CancellationToken cancellationToken);
        // backup is chosen only from a successfully validated previous primary.
        // Null backup preserves the existing backup; it never deletes recovery bytes.
        Task<SaveWriteResult> WriteAsync(string primary,string backup,CancellationToken cancellationToken);
    }
}
