using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RHK.Economy.Contracts;
using RHK.Campaign.Contracts;

namespace RHK.Application.Contracts
{
    public enum CampaignSaveStatus { NotLoaded, Ready, RecoveryOffered, InvalidData, WriteBlocked, Volatile, Busy }
    public enum TutorialStep { PlaceStation, ChooseCrew, StartShift, InspectBusyStation, UsePause, Complete, SecondStove }
    public sealed class CampaignResultView
    {
        public int AfterHoursDelivered {get;}
        public int OnTimeDelivered {get;}
        public int LateDelivered {get;}
        public int LateDiscount {get;}
        public int ShiftNumber { get; }
        public int Revenue {get;}
        public int PurchaseCost {get;}
        public int FixedCosts {get;}
        public int Fines {get;}
        public int ConsumedIngredientCost {get;}
        public long DeliveredElapsedTicks {get;}
        public int WaitingStationTicks {get;}
        public int WaitingChefTicks {get;}
        public int TransportTicks {get;}
        public int WorkingTicks {get;}
        public int Delivered { get; }
        public int Lost { get; }
        public int Missed { get; }
        public int StopListDeclined {get;}
        public bool HasDemandBreakdown {get;}
        public int OtherMissed=>Missed-StopListDeclined;
        public string DemandVersion {get;}
        public int Money { get; }
        public int Stars { get; }
        public bool GoalReached { get; }
        public CampaignResultView(int shiftNumber,int delivered,int lost,int missed,int money,int stars,bool goalReached)
        {ShiftNumber=shiftNumber;Delivered=delivered;Lost=lost;Missed=missed;Money=money;Stars=stars;GoalReached=goalReached;}
        public CampaignResultView(ResultSave result):this(result.ShiftNumber,result.Delivered,result.Lost,result.Missed,result.Money,result.Stars,result.GoalReached)
        {AfterHoursDelivered=result.AfterHoursDelivered;OnTimeDelivered=result.OnTimeDelivered;LateDelivered=result.LateDelivered;LateDiscount=result.LateDiscount;StopListDeclined=result.StopListDeclined;HasDemandBreakdown=result.HasDemandBreakdown;DemandVersion=result.DemandVersion;Revenue=result.Revenue;PurchaseCost=result.PurchaseCost;FixedCosts=result.FixedCosts;Fines=result.Fines;ConsumedIngredientCost=result.ConsumedIngredientCost;DeliveredElapsedTicks=result.DeliveredElapsedTicks;WaitingStationTicks=result.WaitingStationTicks;WaitingChefTicks=result.WaitingChefTicks;TransportTicks=result.TransportTicks;WorkingTicks=result.WorkingTicks;}
    }
    public sealed class CampaignShiftView
    {
        public int Number {get;}
        public int DemandCount {get;}
        public int Goal {get;}
        public string KitchenConfigurationId {get;}
        public string KitchenConfigurationName {get;}
        public CampaignShiftView(int number,int demandCount,int goal,string kitchenConfigurationId=null,string kitchenConfigurationName=null){Number=number;DemandCount=demandCount;Goal=goal;KitchenConfigurationId=kitchenConfigurationId;KitchenConfigurationName=kitchenConfigurationName;}
    }
    public sealed class CampaignSnapshot
    {
        public int? Wallet {get;}
        public bool IsReplay {get;}
        public bool CanSelectReplay {get;}
        public int ProgressShiftNumber {get;}
        public IReadOnlyList<CampaignResultView> BestResults {get;}
        public int ShiftNumber { get; }
        public string Title { get; }
        public string Condition { get; }
        public int DemandCount { get; }
        public int Goal { get; }
        public bool IsComplete { get; }
        public bool IsEditingNextPlan {get;}
        public bool HasValidBackup {get;}
        public bool IsVolatile {get;}
        public bool CanReplayCompleted { get; }
        public bool CanAdvance { get; }
        public UpgradeFlags SelectedUpgrade { get; }
        public UpgradeFlags OwnedUpgrades { get; }
        public ResourceQuote UpgradeQuote { get; }
        public CampaignSaveStatus SaveStatus { get; }
        public string SaveMessage { get; }
        public TutorialStep Tutorial { get; }
        public bool TutorialVisible { get; }
        public DecisionLessonView DecisionLesson {get;}
        public IReadOnlyList<CampaignResultView> Results { get; }
        public CampaignResultView CurrentResult {get;}
        public CampaignResultView PreviousAttempt {get;}
        public IReadOnlyList<CampaignShiftView> Shifts {get;}
        public CampaignSnapshot(int shiftNumber,string title,string condition,int demandCount,int goal,bool isComplete=false,bool canReplayCompleted=false,bool canAdvance=false,
            UpgradeFlags selectedUpgrade=UpgradeFlags.None,UpgradeFlags ownedUpgrades=UpgradeFlags.None,ResourceQuote upgradeQuote=null,CampaignSaveStatus saveStatus=CampaignSaveStatus.Ready,
            string saveMessage=null,TutorialStep tutorial=TutorialStep.Complete,bool tutorialVisible=false,IEnumerable<CampaignResultView> results=null,CampaignResultView currentResult=null,bool isEditingNextPlan=false,bool hasValidBackup=false,CampaignResultView previousAttempt=null,bool isVolatile=false,IEnumerable<CampaignShiftView> shifts=null,DecisionLessonView decisionLesson=null,IEnumerable<CampaignResultView> bestResults=null,bool isReplay=false,int progressShiftNumber=0,bool canSelectReplay=true,int? wallet=null)
        {
            Wallet=wallet;IsReplay=isReplay;CanSelectReplay=canSelectReplay&&!isReplay;ProgressShiftNumber=progressShiftNumber>0?progressShiftNumber:shiftNumber;BestResults=Array.AsReadOnly((bestResults??results??Array.Empty<CampaignResultView>()).ToArray());
            IsVolatile=isVolatile||saveStatus==CampaignSaveStatus.Volatile;HasValidBackup=hasValidBackup;IsEditingNextPlan=isEditingNextPlan;ShiftNumber=shiftNumber;Title=title;Condition=condition;DemandCount=demandCount;Goal=goal;IsComplete=isComplete;CanReplayCompleted=canReplayCompleted;CanAdvance=canAdvance;
            DecisionLesson=decisionLesson;SelectedUpgrade=selectedUpgrade;OwnedUpgrades=ownedUpgrades;UpgradeQuote=upgradeQuote;SaveStatus=saveStatus;SaveMessage=saveMessage;Tutorial=tutorial;TutorialVisible=tutorialVisible;
            Shifts=Array.AsReadOnly((shifts??Array.Empty<CampaignShiftView>()).ToArray());
            PreviousAttempt=previousAttempt;CurrentResult=currentResult;Results=Array.AsReadOnly((results??Array.Empty<CampaignResultView>()).ToArray());
        }
    }
    public interface IPreparedCampaignTransition : IDisposable { void Commit(); }
    public interface ICampaignTransitionHost { IPreparedCampaignTransition Prepare(IPlayableSession candidate); }
    public interface ICampaignActions
    {
        Task<CommandResult> ExecuteAsync(GameAction action,CancellationToken cancellationToken);
        Task<CommandResult> WaitForPendingAsync(CancellationToken cancellationToken);
    }
}
