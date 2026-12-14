using System;
using System.Linq;
using RHK.Campaign.Contracts;

namespace RHK.Campaign
{
    public static class CampaignProgression
    {
        public static int CompletedCount(CampaignSave state)=>state.CompletedResults.Length+(state.ResultPending&&state.CurrentResult!=null&&state.CurrentResult.GoalReached?1:0);
        public static bool CanReplay(CampaignSave state)=>state.ResultPending&&state.CurrentResult!=null;
        public static bool CanAdvance(CampaignSave state)=>string.IsNullOrEmpty(state.ReplayResumeJson)&&state.ShiftNumber<ShiftDefinition.Count&&state.ResultPending&&state.CurrentResult!=null&&state.CurrentResult.GoalReached&&(!state.HasPostResultResources||state.PostResultMoney>=0);
        public static bool IsRecipeUnlocked(int unlockedAfterShift,CampaignSave state)=>unlockedAfterShift<=CompletedCount(state);
        // Only a closed, internally validated result reaches this domain transition.
        public static CampaignSave ReplaceResult(CampaignSave state,ResultSave result)
        {
            if(result==null||result.ShiftNumber!=state.ShiftNumber||result.AttemptId!=state.AttemptId)throw new ArgumentException("Result context differs from the active attempt.");
            var next=CampaignSaveCopy.Clone(state);next.CurrentResult=CampaignSaveCopy.Clone(result);next.ResultPending=true;next.Phase=2;
            next.CampaignComplete=next.ShiftNumber==ShiftDefinition.Count&&result.GoalReached;next.Revision=checked(state.Revision+1);return next;
        }
        public static CampaignSave Retry(CampaignSave state)
        {
            var next=CampaignSaveCopy.Clone(state);
            if(!string.IsNullOrEmpty(state.ReplayResumeJson)&&state.CurrentResult!=null){next.Checkpoint.Money=state.CurrentResult.Money;next.Checkpoint.AllowDebt=state.CurrentResult.Money<0;next.Checkpoint.Stock=state.CurrentResult.AvailableStock.Select(CampaignSaveCopy.Clone).ToArray();next.Plan.Cart=Array.Empty<StockSave>();}
            if(state.HasPostResultResources){next.Checkpoint.Money=state.PostResultMoney;next.Checkpoint.AllowDebt=state.PostResultMoney<0;next.Checkpoint.Stock=state.PostResultStock.Select(CampaignSaveCopy.Clone).ToArray();next.Plan.Cart=Array.Empty<StockSave>();next.HasPostResultResources=false;next.PostResultMoney=0;next.PostResultStock=Array.Empty<StockSave>();}
            next.AttemptId=state.NextAttemptId;next.NextAttemptId=checked(state.NextAttemptId+1);
            next.PreviousAttempts=state.CurrentResult!=null?new[]{CampaignSaveCopy.Clone(state.CurrentResult)}:state.PreviousAttempts.Select(CampaignSaveCopy.Clone).ToArray();next.NextPlan=null;next.Phase=0;next.ResultPending=false;next.CampaignComplete=false;next.CurrentResult=null;next.Plan.CartPaid=false;next.Revision=checked(state.Revision+1);return next;
        }
    }
}
