using System.Linq;

namespace RHK.Campaign.Contracts
{
    public static class CampaignSaveCopy
    {
        public static CampaignSave Clone(CampaignSave s)=>s==null?null:new CampaignSave {
            SchemaVersion=s.SchemaVersion,GridVersion=s.GridVersion,CatalogVersion=s.CatalogVersion,ScenarioVersion=s.ScenarioVersion,CampaignId=s.CampaignId,Revision=s.Revision,
            AttemptId=s.AttemptId,NextAttemptId=s.NextAttemptId,Seed=s.Seed,Phase=s.Phase,ShiftNumber=s.ShiftNumber,CampaignComplete=s.CampaignComplete,ResultPending=s.ResultPending,
            Checkpoint=Clone(s.Checkpoint),Plan=Clone(s.Plan),NextPlan=Clone(s.NextPlan),CurrentResult=Clone(s.CurrentResult),CompletedResults=s.CompletedResults?.Select(Clone).ToArray(),BestResults=s.BestResults?.Select(Clone).ToArray(),PreviousAttempts=s.PreviousAttempts?.Select(Clone).ToArray(),TutorialCompleted=s.TutorialCompleted,ReplayResumeJson=s.ReplayResumeJson,ReplayProgressShift=s.ReplayProgressShift,HasPostResultResources=s.HasPostResultResources,PostResultMoney=s.PostResultMoney,PostResultStock=s.PostResultStock?.Select(Clone).ToArray() };
        public static CheckpointSave Clone(CheckpointSave s)=>s==null?null:new CheckpointSave {Equipment=s.Equipment?.Select(Clone).ToArray(),NextEquipmentId=s.NextEquipmentId,Money=s.Money,Upgrades=s.Upgrades,IntershiftChoiceCommitted=s.IntershiftChoiceCommitted,AllowDebt=s.AllowDebt,Stock=s.Stock?.Select(Clone).ToArray()};
        public static EquipmentSave Clone(EquipmentSave s)=>s==null?null:new EquipmentSave {Id=s.Id,Kind=s.Kind};
        public static PlanSave Clone(PlanSave s)=>s==null?null:new PlanSave {Menu=s.Menu?.ToArray(),ConfirmedMenu=s.ConfirmedMenu?.ToArray(),Crew=s.Crew?.Select(Clone).ToArray(),ConfirmedCrew=s.ConfirmedCrew?.Select(Clone).ToArray(),Stations=s.Stations?.Select(Clone).ToArray(),Cart=s.Cart?.Select(Clone).ToArray(),CartPaid=s.CartPaid};
        public static StockSave Clone(StockSave s)=>s==null?null:new StockSave {ZoneId=s.ZoneId,IngredientId=s.IngredientId,Quantity=s.Quantity};
        public static CrewSave Clone(CrewSave s)=>s==null?null:new CrewSave {ChefId=s.ChefId,ZoneId=s.ZoneId,X=s.X,Y=s.Y};
        public static StationSave Clone(StationSave s)=>s==null?null:new StationSave {Id=s.Id,ZoneId=s.ZoneId,Kind=s.Kind,X=s.X,Y=s.Y,Rotation=s.Rotation,IsFixed=s.IsFixed};
        public static ResultSave Clone(ResultSave s)=>s==null?null:new ResultSave {AfterHoursDelivered=s.AfterHoursDelivered,OnTimeDelivered=s.OnTimeDelivered,LateDelivered=s.LateDelivered,GoalDelivered=s.GoalDelivered,LateDiscount=s.LateDiscount,LateFines=s.LateFines,LateWindowTicks=s.LateWindowTicks,LateGoalPercent=s.LateGoalPercent,ExperimentVersion=s.ExperimentVersion,SourceCommit=s.SourceCommit,ShiftNumber=s.ShiftNumber,AttemptId=s.AttemptId,Seed=s.Seed,Money=s.Money,Delivered=s.Delivered,Lost=s.Lost,Missed=s.Missed,StopListDeclined=s.StopListDeclined,HasDemandBreakdown=s.HasDemandBreakdown,DemandVersion=s.DemandVersion,PotentialDemand=s.PotentialDemand,Stars=s.Stars,Revenue=s.Revenue,PurchaseCost=s.PurchaseCost,FixedCosts=s.FixedCosts,Fines=s.Fines,ConsumedIngredientCost=s.ConsumedIngredientCost,DeliveredElapsedTicks=s.DeliveredElapsedTicks,WaitingStationTicks=s.WaitingStationTicks,WaitingChefTicks=s.WaitingChefTicks,TransportTicks=s.TransportTicks,WorkingTicks=s.WorkingTicks,GoalReached=s.GoalReached,AvailableStock=s.AvailableStock?.Select(Clone).ToArray()};
    }
}
