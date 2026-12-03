using System;
using System.Linq;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Staff;

namespace RHK.Application
{
    public static class CampaignSaveValidator
    {
        public static bool TryValidate(CampaignSave save,out string reason)
        {
            reason=null;
            try
            {
                if(save==null||save.SchemaVersion!=1||save.GridVersion!=6||save.CatalogVersion!=BaselineRecipes.Version||save.ScenarioVersion!=CampaignScenarios.Version)throw new ArgumentException("Unsupported save version.");
                if(string.IsNullOrWhiteSpace(save.CampaignId)||save.CampaignId.Length>128||save.Revision<0||save.Revision==long.MaxValue||save.AttemptId<=0||save.NextAttemptId<=save.AttemptId||save.NextAttemptId==long.MaxValue||save.ShiftNumber<1||save.ShiftNumber>6||save.Phase<0||save.Phase>2||save.Seed!=CampaignScenarios.Seed(save.ShiftNumber))throw new ArgumentException("Invalid campaign context.");
                if(save.Checkpoint==null||save.Checkpoint.Money<0||save.Checkpoint.Money>1000000||save.Checkpoint.Upgrades<0||save.Checkpoint.Upgrades>15||!save.Checkpoint.IntershiftChoiceCommitted||save.TutorialCompleted<0||save.TutorialCompleted>5)throw new ArgumentException("Invalid checkpoint.");
                ValidateStock(save.Checkpoint.Stock);
                if(save.CompletedResults==null||save.CompletedResults.Length!=save.ShiftNumber-1||save.BestResults==null||save.BestResults.Length>6)throw new ArgumentException("Invalid progression.");
                for(int i=0;i<save.CompletedResults.Length;i++){ValidateResult(save.CompletedResults[i]);if(save.CompletedResults[i].ShiftNumber!=i+1||!save.CompletedResults[i].GoalReached)throw new ArgumentException("Unsuccessful committed progression.");}
                foreach(var best in save.BestResults)ValidateResult(best);
                if(save.PreviousAttempts==null||save.PreviousAttempts.Length>1)throw new ArgumentException("Invalid previous attempt.");
                foreach(var previous in save.PreviousAttempts){ValidateResult(previous);if(previous.ShiftNumber!=save.ShiftNumber||previous.AttemptId>=save.AttemptId)throw new ArgumentException("Previous attempt context differs.");}
                if(save.BestResults.Select(x=>x.ShiftNumber).Distinct().Count()!=save.BestResults.Length)throw new ArgumentException("Duplicate best result.");
                if(save.ResultPending!=(save.Phase==2)||save.ResultPending!=(save.CurrentResult!=null))throw new ArgumentException("Inconsistent pending result.");
                if(save.CurrentResult!=null)
                {
                    ValidateResult(save.CurrentResult);
                    if(save.CurrentResult.ShiftNumber!=save.ShiftNumber||save.CurrentResult.AttemptId!=save.AttemptId||save.CurrentResult.Seed!=save.Seed||save.CurrentResult.Money!=checked(save.Checkpoint.Money-save.CurrentResult.PurchaseCost+save.CurrentResult.Revenue-save.CurrentResult.FixedCosts-save.CurrentResult.Fines))throw new ArgumentException("Result ledger/context differs.");
                }
                if(save.CampaignComplete!=(save.ResultPending&&save.ShiftNumber==6&&save.CurrentResult.GoalReached))throw new ArgumentException("Invalid campaign completion.");
                int completed=save.CompletedResults.Length+(save.ResultPending&&save.CurrentResult.GoalReached?1:0);
                ValidatePlan(save.Plan,completed);
                if(save.NextPlan!=null){if(!save.ResultPending||!save.CurrentResult.GoalReached||save.ShiftNumber==6)throw new ArgumentException("Next-plan outside an intershift transition.");ValidatePlan(save.NextPlan,completed);}
                if(save.Phase!=0&&save.Plan.CartPaid)throw new ArgumentException("Non-preparation saves cannot retain a paid cart.");
                return true;
            }
            catch(Exception exception) when(exception is ArgumentException||exception is OverflowException||exception is InvalidOperationException)
            {reason=exception.Message;return false;}
        }
        public static bool TryMigrate(CampaignSave source,out CampaignSave migrated,out string reason)
        {
            migrated=CampaignSaveCopy.Clone(source);
            if(migrated!=null&&migrated.SchemaVersion==1&&migrated.GridVersion==3&&migrated.Plan!=null)
            {migrated.GridVersion=6;migrated.Plan.Stations=CampaignPlans.Default().Stations;}
            if(TryValidate(migrated,out reason))return true;
            migrated=null;return false;
        }
        private static void ValidateStock(StockSave[] stock)
        {
            if(stock==null||stock.Length>6||stock.Any(x=>x==null||x.ZoneId!="kitchen"||string.IsNullOrWhiteSpace(x.IngredientId)||!EconomyRules.Prices.ContainsKey(x.IngredientId)||x.Quantity<0||x.Quantity>1000000)||stock.Select(x=>x.IngredientId).Distinct().Count()!=stock.Length)throw new ArgumentException("Invalid local stock.");
        }
        private static void ValidateResult(ResultSave result)
        {
            if(result==null||result.ShiftNumber<1||result.ShiftNumber>6||result.AttemptId<=0||result.Seed!=CampaignScenarios.Seed(result.ShiftNumber)||result.Delivered<0||result.Lost<0||result.Missed<0||result.Delivered>result.PotentialDemand||result.Lost>result.PotentialDemand||result.Missed>result.PotentialDemand||result.PotentialDemand!=ShiftDefinition.Baseline[result.ShiftNumber-1].DemandCount||(long)result.Delivered+result.Lost+result.Missed!=result.PotentialDemand||result.Stars<0||result.Stars>3||result.Revenue<0||result.Revenue>24L*result.PotentialDemand||result.PurchaseCost<0||result.FixedCosts!=50||result.Fines!=checked(result.Lost*2)||result.ConsumedIngredientCost<0||result.DeliveredElapsedTicks<0||result.DeliveredElapsedTicks>(long)result.Delivered*650||result.WaitingStationTicks<0||result.WaitingChefTicks<0||result.TransportTicks<0||result.WorkingTicks<0||result.WaitingStationTicks>2400L*result.PotentialDemand||result.WaitingChefTicks>2400L*result.PotentialDemand||result.TransportTicks>2400L*result.PotentialDemand||result.WorkingTicks>2400L*result.PotentialDemand)throw new ArgumentException("Invalid result counters.");
            bool goal=result.Delivered>=ShiftDefinition.Baseline[result.ShiftNumber-1].Goal&&result.Money>=0;
            int stars=(goal?1:0)+((long)result.Delivered*5>=(long)result.PotentialDemand*4?1:0)+(result.Delivered>0&&result.DeliveredElapsedTicks<=400L*result.Delivered?1:0);
            if(result.GoalReached!=goal||result.Stars!=stars)throw new ArgumentException("Invalid result criteria.");
            ValidateStock(result.AvailableStock);
        }
        private static void ValidatePlan(PlanSave plan,int completed)
        {
            if(plan==null||plan.Menu==null||plan.Menu.Length>3||plan.Menu.Distinct().Count()!=plan.Menu.Length||plan.ConfirmedMenu==null||plan.ConfirmedMenu.Length!=3||plan.ConfirmedMenu.Distinct().Count()!=3)throw new ArgumentException("Invalid menu plan.");
            foreach(var id in plan.Menu.Concat(plan.ConfirmedMenu))if(!BaselineRecipes.All.Any(r=>r.Id==id&&r.UnlockedAfterShift<=completed))throw new ArgumentException("Unknown or locked recipe.");
            if(plan.Crew==null||plan.Crew.Length>2||plan.ConfirmedCrew==null||plan.ConfirmedCrew.Length!=2)throw new ArgumentException("Invalid crew plan.");
            foreach(var group in new[]{plan.Crew,plan.ConfirmedCrew})
            {
                if(group.Any(c=>c==null||!StaffRoster.All.Any(x=>x.Id==c.ChefId)||c.ZoneId!="kitchen"||c.X<0||c.X>=10||c.Y<0||c.Y>=8)||group.Select(c=>c.ChefId).Distinct().Count()!=group.Length)throw new ArgumentException("Unknown crew assignment.");
            }
            ValidateStock(plan.Cart);
            var baseline=BaselineKitchen.CreateLayout();
            if(plan.Stations==null||plan.Stations.Length!=baseline.Stations.Count||plan.Stations.Any(s=>s==null)||plan.Stations.Select(s=>s.Id).Distinct().Count()!=plan.Stations.Length)throw new ArgumentException("Invalid station identity set.");
            var stations=plan.Stations.Select(s=>new StationPlacement(s.Id,s.ZoneId,(StationKind)s.Kind,new Cell(s.X,s.Y),s.Rotation)).ToArray();
            foreach(var station in stations)
            {
                var expected=baseline.Stations.SingleOrDefault(x=>x.Id==station.Id);var dto=plan.Stations.Single(x=>x.Id==station.Id);
                if(expected==null||expected.Kind!=station.Kind||expected.ZoneId!=station.ZoneId||expected.IsFixed!=dto.IsFixed||expected.IsFixed&&(expected.Anchor!=station.Anchor||expected.Rotation!=station.Rotation))throw new ArgumentException("Station identity/mount differs.");
            }
            var layout=new KitchenLayout(10,8,baseline.Zones,stations);
            if(stations.Any(s=>!PlacementRules.Validate(layout,s).Allowed))throw new ArgumentException("Invalid placement geometry.");
        }
    }
    public static class CampaignPlans
    {
        public static PlanSave Default()
        {
            var menu=new[]{"salad","burger","soup"};var crew=new[]{new CrewSave {ChefId="anya",ZoneId="kitchen",X=2,Y=0},new CrewSave {ChefId="timur",ZoneId="kitchen",X=3,Y=0}};
            return new PlanSave {Menu=menu,ConfirmedMenu=menu.ToArray(),Crew=crew,ConfirmedCrew=crew.Select(CampaignSaveCopy.Clone).ToArray(),Stations=BaselineKitchen.CreateLayout().Stations.Select(s=>new StationSave {Id=s.Id,ZoneId=s.ZoneId,Kind=(int)s.Kind,X=s.Anchor.X,Y=s.Anchor.Y,Rotation=s.Rotation,IsFixed=s.IsFixed}).ToArray(),Cart=Array.Empty<StockSave>()};
        }
    }
}
