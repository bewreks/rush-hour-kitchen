using System;
using System.Linq;
using RHK.Campaign.Contracts;

namespace RHK.Application
{
    /// <summary>Completed-shift attempts share resources while preserving the main progression.</summary>
    public static class CampaignReplayRules
    {
        public static bool Available(CampaignSave source,int shift)=>source!=null&&shift<=source.ShiftNumber&&string.IsNullOrEmpty(source.ReplayResumeJson)&&
            (source.BestResults.Any(r=>r.ShiftNumber==shift&&r.GoalReached)||source.CompletedResults.Any(r=>r.ShiftNumber==shift&&r.GoalReached)||source.CurrentResult?.ShiftNumber==shift&&source.CurrentResult.GoalReached);
        public static CampaignSave Begin(CampaignSave source,int shift,string resumeWire,int money,StockSave[] stock)
        {
            if(!Available(source,shift)||string.IsNullOrEmpty(resumeWire))throw new ArgumentException("Shift is not available for replay.");
            var next=CampaignSaveCopy.Clone(source);next.ReplayResumeJson=resumeWire;next.ReplayProgressShift=source.ShiftNumber;
            next.ShiftNumber=shift;next.Seed=CampaignScenarios.Seed(shift);next.AttemptId=source.NextAttemptId;next.NextAttemptId=checked(next.AttemptId+1);
            next.Revision=checked(source.Revision+1);next.Phase=0;next.ResultPending=false;next.CampaignComplete=false;next.CurrentResult=null;next.NextPlan=null;
            next.PreviousAttempts=Array.Empty<ResultSave>();next.CompletedResults=source.CompletedResults.Take(shift-1).Select(CampaignSaveCopy.Clone).ToArray();
            next.Plan=CampaignPlans.Empty(shift);
            if(CampaignKitchenConfigurations.Id(shift)==CampaignKitchenConfigurations.Id(source.ShiftNumber))next.Plan.Stations=source.Plan.Stations.Select(CampaignSaveCopy.Clone).ToArray();
            if(shift==7){next.Plan.Menu=new[]{"salad","soup","cheese-salad"};next.Plan.ConfirmedMenu=next.Plan.Menu.ToArray();}
            if(shift>1){next.Plan.Crew=source.Plan.ConfirmedCrew.Select(CampaignSaveCopy.Clone).ToArray();next.Plan.ConfirmedCrew=next.Plan.Crew.Select(CampaignSaveCopy.Clone).ToArray();}
            CampaignRules.ClearResultResources(next);next.TutorialCompleted=7;next.Checkpoint.Money=money;next.Checkpoint.AllowDebt=money<0;next.Checkpoint.Stock=stock.Select(CampaignSaveCopy.Clone).ToArray();
            if(!CampaignSaveValidator.TryValidate(next,out var reason))throw new ArgumentException(reason);
            return next;
        }
        public static CampaignSave Return(CampaignSave replay,CampaignSave resume,int money,StockSave[] stock)
        {
            if(string.IsNullOrEmpty(replay.ReplayResumeJson)||!string.IsNullOrEmpty(resume.ReplayResumeJson)||resume.CampaignId!=replay.CampaignId||resume.ShiftNumber!=replay.ReplayProgressShift)throw new ArgumentException("Replay return context differs.");
            var next=CampaignSaveCopy.Clone(resume);next.Revision=checked(replay.Revision+1);next.NextAttemptId=Math.Max(next.NextAttemptId,replay.NextAttemptId);
            next.Checkpoint.Equipment=replay.Checkpoint.Equipment.Select(CampaignSaveCopy.Clone).ToArray();next.Checkpoint.NextEquipmentId=replay.Checkpoint.NextEquipmentId;
            if(next.ResultPending){next.HasPostResultResources=true;next.PostResultMoney=money;next.PostResultStock=stock.Select(CampaignSaveCopy.Clone).ToArray();}
            else {next.Checkpoint.Money=money;next.Checkpoint.AllowDebt=money<0;next.Checkpoint.Stock=stock.Select(CampaignSaveCopy.Clone).ToArray();next.Plan.CartPaid=false;next.Plan.Cart=Array.Empty<StockSave>();CampaignRules.ClearResultResources(next);}
            foreach(var result in replay.BestResults)
            {
                var previous=next.BestResults.FirstOrDefault(r=>r.ShiftNumber==result.ShiftNumber);
                if(CampaignRules.IsBetterResult(result,previous))next.BestResults=next.BestResults.Where(r=>r.ShiftNumber!=result.ShiftNumber).Concat(new[]{CampaignSaveCopy.Clone(result)}).OrderBy(r=>r.ShiftNumber).ToArray();
            }
            if(!CampaignSaveValidator.TryValidate(next,out var reason))throw new ArgumentException(reason);
            return next;
        }
    }
}
