using System;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Campaign;
using RHK.Campaign.Contracts;
using RHK.Economy;
using RHK.Economy.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;

namespace RHK.Application
{
    public sealed class CampaignDecision
    {
        private readonly CampaignSave candidate;
        public CommandResult Result {get;}
        public bool Succeeded=>Result.Succeeded;
        public CampaignSave Candidate=>CampaignSaveCopy.Clone(candidate);
        public ResourceQuote Quote {get;}
        public CampaignDecision(CommandResult result,CampaignSave candidate=null,ResourceQuote quote=null){Result=result;this.candidate=CampaignSaveCopy.Clone(candidate);Quote=quote;}
    }
    public static class CampaignRules
    {
        public static CampaignSave NewCampaign(string id)
        {
            var save=new CampaignSave {SchemaVersion=2,CatalogVersion=PlanningRecipes.Version,CampaignId=id,ScenarioVersion=CampaignScenarios.Version,Plan=CampaignPlans.Empty(1),Checkpoint=new CheckpointSave {Money=EquipmentRules.StartingMoney},Seed=CampaignScenarios.Seed(1)};
            if(!CampaignSaveValidator.TryValidate(save,out var reason))throw new ArgumentException(reason);
            return save;
        }
        public static CampaignDecision ConfirmAdvance(CampaignSave source,PlanSave nextPlan,UpgradeFlags upgrade,Staff.Contracts.IChefWorkPolicy workPolicy=null)
        {
            if(!CampaignSaveValidator.TryValidate(source,out var reason))return Fail(FailureCode.InvalidData,reason);
            if(!CampaignProgression.CanAdvance(source))return Fail(FailureCode.InvalidPhase);
            if(upgrade!=UpgradeFlags.None&&upgrade!=UpgradeFlags.SharpKnife&&upgrade!=UpgradeFlags.PowerfulBurner&&upgrade!=UpgradeFlags.Assembly&&upgrade!=UpgradeFlags.Training)return Fail(FailureCode.InvalidData);
            if(((UpgradeFlags)source.Checkpoint.Upgrades&upgrade)!=0)return Fail(FailureCode.InvalidData,"Upgrade already owned.");
            if(nextPlan==null||nextPlan.Menu==null||nextPlan.Menu.Length!=3||nextPlan.Crew==null||nextPlan.Crew.Length!=2)return Fail(FailureCode.InvalidMenu);
            var next=CampaignSaveCopy.Clone(source);next.ShiftNumber++;next.Seed=CampaignScenarios.Seed(next.ShiftNumber);next.Revision=checked(source.Revision+1);
            next.AttemptId=source.NextAttemptId;next.NextAttemptId=checked(source.NextAttemptId+1);next.Phase=0;next.ResultPending=false;next.CampaignComplete=false;next.CurrentResult=null;next.NextPlan=null;next.PreviousAttempts=Array.Empty<ResultSave>();
            next.CompletedResults=source.CompletedResults.Concat(new[]{source.CurrentResult}).Select(CampaignSaveCopy.Clone).ToArray();
            next.Checkpoint=new CheckpointSave {Money=ResultMoney(source),Equipment=source.Checkpoint.Equipment.Select(CampaignSaveCopy.Clone).ToArray(),NextEquipmentId=source.Checkpoint.NextEquipmentId,Upgrades=source.Checkpoint.Upgrades,IntershiftChoiceCommitted=true,Stock=ResultStock(source).Select(CampaignSaveCopy.Clone).ToArray()};
            ClearResultResources(next);next.Plan=CampaignSaveCopy.Clone(nextPlan);next.Plan.ConfirmedMenu=next.Plan.Menu.ToArray();next.Plan.ConfirmedCrew=next.Plan.Crew.Select(CampaignSaveCopy.Clone).ToArray();next.Plan.CartPaid=false;CampaignKitchenConfigurations.AdaptPlan(next.Plan,next.ShiftNumber);
            if(!CampaignSaveValidator.TryValidate(next,out reason))return Fail(FailureCode.InvalidData,reason);
            try
            {
                ResourceQuote quote;using(var attempt=new PlayableSession(next,workPolicy:workPolicy))quote=attempt.QuoteMinimum(upgrade);
                if(!quote.Allowed)return new CampaignDecision(new CommandResult(FailureCode.InsufficientMoney,"Minimum ingredients must remain affordable."),quote:quote);
                next.Checkpoint.Money=quote.RemainingMoney;next.Checkpoint.Upgrades|=(int)upgrade;
                if(!CampaignSaveValidator.TryValidate(next,out reason))return Fail(FailureCode.InvalidData,reason);
                return new CampaignDecision(new CommandResult(FailureCode.None),next,quote);
            }
            catch(InvalidOperationException exception){return Fail(FailureCode.Unreachable,exception.Message);}
            catch(ArgumentException exception){return Fail(FailureCode.InvalidData,exception.Message);}
        }
        public static CampaignDecision RecordResult(CampaignSave source,ShiftSnapshot snapshot,ShiftReport report)
        {
            if(snapshot==null||report==null||snapshot.Phase!=ShiftPhase.Closed||snapshot.AttemptId!=source.AttemptId)return Fail(FailureCode.InvalidPhase);
            var result=new ResultSave {AfterHoursDelivered=snapshot.AfterHoursDelivered,OnTimeDelivered=snapshot.OnTimeDelivered,LateDelivered=snapshot.LateDelivered,GoalDelivered=snapshot.GoalDelivered,LateDiscount=snapshot.LateDiscount,LateFines=snapshot.LateFines,LateWindowTicks=SimulationRules.DefaultLateWindowTicks,LateGoalPercent=0,ExperimentVersion="manual-symmetric-v1/manual-whole-order-v1/floor/symmetric-net-v2/on-time-goal-v1/after-hours-excluded-v1",SourceCommit="587a56f6c46218132d6de882a5a932a7f36a1b9d",ShiftNumber=source.ShiftNumber,AttemptId=snapshot.AttemptId,Seed=snapshot.Seed,Money=snapshot.Money,Delivered=snapshot.Delivered,Lost=snapshot.Lost,Missed=snapshot.Missed,StopListDeclined=snapshot.StopListDeclined,HasDemandBreakdown=true,DemandVersion=snapshot.DemandVersion,PotentialDemand=snapshot.PotentialDemand,Stars=snapshot.Stars,Revenue=snapshot.Revenue,PurchaseCost=snapshot.PurchaseCost,FixedCosts=snapshot.FixedCosts,Fines=snapshot.Fines,ConsumedIngredientCost=report.ConsumedIngredientCost,
                DeliveredElapsedTicks=snapshot.Orders.Where(o=>o.Status==OrderStatus.Delivered&&o.CompletedTick<=snapshot.CloseTick).Sum(o=>(long)o.CompletedTick-o.ArrivalTick),WaitingStationTicks=checked((int)report.OrderDelays.Sum(x=>x.WaitingStationTicks)),WaitingChefTicks=checked((int)report.OrderDelays.Sum(x=>x.WaitingChefTicks)),TransportTicks=checked((int)report.OrderDelays.Sum(x=>x.TransportTicks)),WorkingTicks=checked((int)report.OrderDelays.Sum(x=>x.WorkingTicks)),GoalReached=snapshot.GoalReached,
                AvailableStock=snapshot.Stock.Select(x=>new StockSave {ZoneId=x.ZoneId,IngredientId=x.IngredientId,Quantity=x.Available}).ToArray()};
            var next=CampaignProgression.ReplaceResult(source,result);next.Plan.CartPaid=false;CampaignKitchenConfigurations.AdaptPlan(next.Plan,next.ShiftNumber);
            var best=next.BestResults.FirstOrDefault(x=>x.ShiftNumber==result.ShiftNumber);
            if(IsBetterResult(result,best))next.BestResults=next.BestResults.Where(x=>x.ShiftNumber!=result.ShiftNumber).Concat(new[]{result}).OrderBy(x=>x.ShiftNumber).Select(CampaignSaveCopy.Clone).ToArray();
            if(!CampaignSaveValidator.TryValidate(next,out var reason))return Fail(FailureCode.InvalidData,reason);
            return new CampaignDecision(new CommandResult(FailureCode.None),next);
        }
        public static int ResultMoney(CampaignSave s)=>s.HasPostResultResources?s.PostResultMoney:s.CurrentResult.Money;
        public static StockSave[] ResultStock(CampaignSave s)=>s.HasPostResultResources?s.PostResultStock:s.CurrentResult.AvailableStock;
        public static void ClearResultResources(CampaignSave s){s.HasPostResultResources=false;s.PostResultMoney=0;s.PostResultStock=Array.Empty<StockSave>();}
        public static bool IsBetterResult(ResultSave result,ResultSave best)=>best==null||result.GoalReached&&!best.GoalReached||result.GoalReached==best.GoalReached&&(result.Stars>best.Stars||result.Stars==best.Stars&&(result.Delivered>best.Delivered||result.Delivered==best.Delivered&&result.Money>best.Money));
        private static CampaignDecision Fail(FailureCode failure,string detail=null)=>new CampaignDecision(new CommandResult(failure,detail));
    }
}
