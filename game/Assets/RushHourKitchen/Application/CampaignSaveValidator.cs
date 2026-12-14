using RHK.Application.Contracts;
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
                if(save==null||save.GridVersion!=6||!(save.SchemaVersion==1&&save.CatalogVersion==BaselineRecipes.Version&&save.ScenarioVersion=="campaign-technical-v1"||save.SchemaVersion==2&&save.CatalogVersion==PlanningRecipes.Version&&(save.ScenarioVersion==CampaignScenarios.Version||save.ScenarioVersion=="campaign-single-layout-v6"||save.ScenarioVersion=="campaign-hybrid-net-v5"||save.ScenarioVersion=="campaign-training-room-v4"||save.ScenarioVersion=="campaign-roster-v3"||save.ScenarioVersion=="campaign-training-v2"||save.ScenarioVersion=="campaign-waves-v1"||save.ScenarioVersion=="campaign-planning-v2")))throw new ArgumentException("Unsupported save version.");
                if(string.IsNullOrWhiteSpace(save.CampaignId)||save.CampaignId.Length>128||save.Revision<0||save.Revision==long.MaxValue||save.AttemptId<=0||save.NextAttemptId<=save.AttemptId||save.NextAttemptId==long.MaxValue||save.ShiftNumber<1||save.ShiftNumber>ShiftDefinition.Count||save.Phase<0||save.Phase>2||save.Seed!=CampaignScenarios.Seed(save.ShiftNumber))throw new ArgumentException("Invalid campaign context.");
                if(save.Checkpoint==null||(!save.Checkpoint.AllowDebt&&save.Checkpoint.Money<0)||save.Checkpoint.Money< -1000000||save.Checkpoint.Money>1000000||save.Checkpoint.Upgrades<0||save.Checkpoint.Upgrades>15||!save.Checkpoint.IntershiftChoiceCommitted||save.TutorialCompleted<0||save.TutorialCompleted>7)throw new ArgumentException("Invalid checkpoint.");
                if(string.IsNullOrEmpty(save.ReplayResumeJson)?save.ReplayProgressShift!=0:save.ReplayResumeJson.Length>524288||save.ReplayProgressShift<save.ShiftNumber||save.ReplayProgressShift>ShiftDefinition.Count)throw new ArgumentException("Invalid replay context.");
                if(save.HasPostResultResources){if(!save.ResultPending||save.PostResultMoney< -1000000||save.PostResultMoney>1000000)throw new ArgumentException("Invalid current result resources.");ValidateStock(save.PostResultStock);}
                else if(save.PostResultMoney!=0||save.PostResultStock?.Length>0)throw new ArgumentException("Unexpected current result resources.");
                ValidateStock(save.Checkpoint.Stock);
                if(save.SchemaVersion==2)
                {
                    var equipment=save.Checkpoint.Equipment;
                    if(equipment==null||equipment.Length>EquipmentRules.MaximumEquipment||save.Checkpoint.NextEquipmentId<1||save.Checkpoint.NextEquipmentId>1000000||equipment.Any(e=>e==null||string.IsNullOrWhiteSpace(e.Id)||e.Id.Length>128||e.Id=="serving-hatch"||e.Id=="serving-hatch-west"||e.Id=="serving-hatch-east"||!EquipmentRules.Kinds.Contains((StationKind)e.Kind))||equipment.Select(e=>e.Id).Distinct().Count()!=equipment.Length)throw new ArgumentException("Invalid equipment ownership.");
                    if(equipment.Any(e=>e.Id.StartsWith("equipment-",StringComparison.Ordinal)&&(!int.TryParse(e.Id.Substring(10),out var n)||n<1||n>=save.Checkpoint.NextEquipmentId)))throw new ArgumentException("Invalid equipment identity sequence.");
                }
                if(save.CompletedResults==null||save.CompletedResults.Length!=save.ShiftNumber-1||save.BestResults==null||save.BestResults.Length>ShiftDefinition.Count)throw new ArgumentException("Invalid progression.");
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
                int lastShift=save.ScenarioVersion==CampaignScenarios.Version?ShiftDefinition.Count:6;
                if(save.ShiftNumber>lastShift||save.BestResults.Any(r=>r.ShiftNumber>lastShift))throw new ArgumentException("Legacy campaign exceeds its content version.");
                if(save.CampaignComplete!=(save.ResultPending&&save.ShiftNumber==lastShift&&save.CurrentResult.GoalReached))throw new ArgumentException("Invalid campaign completion.");
                int completed=save.CompletedResults.Length+(save.ResultPending&&save.CurrentResult.GoalReached?1:0);
                ValidatePlan(save.Plan,completed,save,save.ShiftNumber);
                if(save.NextPlan!=null){if(!save.ResultPending||!save.CurrentResult.GoalReached||save.ShiftNumber==lastShift)throw new ArgumentException("Next-plan outside an intershift transition.");ValidatePlan(save.NextPlan,completed,save,save.ShiftNumber+1);}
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
            if(migrated?.SchemaVersion==2&&migrated.ShiftNumber==1&&migrated.ScenarioVersion=="campaign-roster-v3"&&migrated.Plan?.Stations!=null)
            {
                try
                {
                    var original=BaselineKitchen.CreateLayout();var oldStations=migrated.Plan.Stations.Select(CampaignKitchenConfigurations.FromSave).ToArray();
                    if(oldStations.Any(s=>s.IsFixed&&s.Anchor==new Cell(6,8)))
                    {
                        var oldRoom=new KitchenLayout(10,8,original.Zones,oldStations);if(oldStations.Any(s=>!PlacementRules.Validate(oldRoom,s).Allowed))throw new ArgumentException("Invalid legacy layout.");
                        var placed=oldStations.Where(s=>!s.IsFixed).GroupBy(s=>s.Kind).Select(g=>TutorialKitchen.Slots(g.First().Id,g.Key).First()).ToArray();migrated.Plan.Stations=TutorialKitchen.Create(placed).Stations.Select(CampaignKitchenConfigurations.ToSave).ToArray();
                    }
                }
                catch(ArgumentException e){reason=e.Message;migrated=null;return false;}
            }
            if(migrated?.SchemaVersion==2&&migrated.ShiftNumber==1&&(migrated.ScenarioVersion=="campaign-hybrid-net-v5"||migrated.ScenarioVersion=="campaign-training-room-v4")&&migrated.Plan?.Stations!=null)
            {
                try
                {
                    var old=migrated.Plan.Stations.Select(CampaignKitchenConfigurations.FromSave).ToArray();var room=TutorialKitchen.Create(old);
                    bool PreviousSlot(StationPlacement station)=>TutorialKitchen.Allows(room,station)||
                        station.Kind==StationKind.Fridge&&station.Anchor==new Cell(0,4)&&station.Rotation==3||
                        station.Kind==StationKind.Prep&&station.Anchor==new Cell(0,2)&&station.Rotation==0||
                        station.Kind==StationKind.Assembly&&station.Anchor==new Cell(5,0)&&station.Rotation==2;
                    if(old.Any(station=>!PlacementRules.Validate(room,station).Allowed||!PreviousSlot(station)))throw new ArgumentException("Invalid previous teaching layout.");
                    migrated.Plan.Stations=old.Select(station=>station.IsFixed?station:TutorialKitchen.Slots(station.Id,station.Kind).Single()).Select(CampaignKitchenConfigurations.ToSave).ToArray();
                }
                catch(ArgumentException e){reason=e.Message;migrated=null;return false;}
            }
            if(!TryValidate(migrated,out reason)){migrated=null;return false;}
            if(migrated.SchemaVersion==1)
            {
                migrated.SchemaVersion=2;migrated.CatalogVersion=PlanningRecipes.Version;migrated.ScenarioVersion=CampaignScenarios.Version;
                migrated.Checkpoint.Equipment=migrated.Plan.Stations.Where(s=>!s.IsFixed).Select(s=>new EquipmentSave {Id=s.Id,Kind=s.Kind}).ToArray();
                migrated.Checkpoint.NextEquipmentId=1;
                CampaignKitchenConfigurations.AdaptPlan(migrated.Plan,migrated.ShiftNumber);
                if(migrated.NextPlan!=null)CampaignKitchenConfigurations.AdaptPlan(migrated.NextPlan,migrated.ShiftNumber+1);
                // A former restriction or changed room may intersect an old placement: store it, never confiscate it.
                NormalizeLegacyGeometry(migrated.Plan,migrated.ShiftNumber);
                if(migrated.NextPlan!=null)NormalizeLegacyGeometry(migrated.NextPlan,migrated.ShiftNumber+1);
            }
            if(migrated.SchemaVersion==2&&migrated.ScenarioVersion=="campaign-planning-v2")
            {
                migrated.ScenarioVersion=CampaignScenarios.Version;
                // The checkpoint predates procurement: preserve all owned raw and cash.
                void CapMeat(PlanSave plan){if(plan==null)return;plan.CartPaid=false;foreach(var line in plan.Cart.Where(i=>i.IngredientId=="meat"))line.Quantity=Math.Min(line.Quantity,ShiftDemandProfiles.MeatLimitShift5);}
                if(migrated.ShiftNumber==5)CapMeat(migrated.Plan);
                if(migrated.ShiftNumber==4)CapMeat(migrated.NextPlan);
            }
            if(migrated.SchemaVersion==2&&migrated.ScenarioVersion=="campaign-waves-v1")migrated.ScenarioVersion=CampaignScenarios.Version;
            if(migrated.SchemaVersion==2){if(migrated.ShiftNumber==1){CampaignStaffRules.NormalizeFirst(migrated.Plan);if(migrated.TutorialCompleted==1)migrated.TutorialCompleted=2;}migrated.ScenarioVersion=CampaignScenarios.Version;migrated.CampaignComplete=migrated.ResultPending&&migrated.ShiftNumber==ShiftDefinition.Count&&migrated.CurrentResult.GoalReached;}
            if(TryValidate(migrated,out reason))return true;
            migrated=null;return false;
        }
        private static void NormalizeLegacyGeometry(PlanSave plan,int shift)
        {
            var layout=CampaignKitchenConfigurations.CreateLayout(shift,plan.Stations.Select(CampaignKitchenConfigurations.FromSave));
            if(layout.Stations.Any(s=>!PlacementRules.Validate(layout,s).Allowed))plan.Stations=CampaignKitchenConfigurations.CreateLayout(shift).Stations.Select(CampaignKitchenConfigurations.ToSave).ToArray();
        }
        private static void ValidateStock(StockSave[] stock)
        {
            if(stock==null||stock.Length>6||stock.Any(x=>x==null||x.ZoneId!="kitchen"||string.IsNullOrWhiteSpace(x.IngredientId)||!EconomyRules.Prices.ContainsKey(x.IngredientId)||x.Quantity<0||x.Quantity>1000000)||stock.Select(x=>x.IngredientId).Distinct().Count()!=stock.Length)throw new ArgumentException("Invalid local stock.");
        }
        private static void ValidateResult(ResultSave result)
        {
            if(result==null||result.ShiftNumber<1||result.ShiftNumber>ShiftDefinition.Count||result.AttemptId<=0||result.Seed!=CampaignScenarios.Seed(result.ShiftNumber)||result.AfterHoursDelivered<0||result.AfterHoursDelivered>result.PotentialDemand||result.Delivered<0||result.Lost<0||result.Missed<0||result.Delivered>result.PotentialDemand||result.Lost>result.PotentialDemand||result.Missed>result.PotentialDemand||result.PotentialDemand!=ShiftDefinition.Baseline[result.ShiftNumber-1].DemandCount||(long)result.Delivered+result.AfterHoursDelivered+result.Lost+result.Missed!=result.PotentialDemand||result.Stars<0||result.Stars>3||result.Revenue<0||result.Revenue>24L*result.PotentialDemand||result.PurchaseCost<0||result.FixedCosts!=50||result.LateFines<0||result.LateFines>24L*(result.Delivered+result.AfterHoursDelivered)||result.Fines!=checked(result.Lost*2+result.LateFines)||result.ConsumedIngredientCost<0||result.DeliveredElapsedTicks<0||result.DeliveredElapsedTicks>(long)result.Delivered*(650+SimulationRules.DefaultLateWindowTicks)||result.WaitingStationTicks<0||result.WaitingChefTicks<0||result.TransportTicks<0||result.WorkingTicks<0||result.WaitingStationTicks>(long)ShiftDemandProfiles.CloseTick(result.ShiftNumber)*result.PotentialDemand||result.WaitingChefTicks>(long)ShiftDemandProfiles.CloseTick(result.ShiftNumber)*result.PotentialDemand||result.TransportTicks>(long)ShiftDemandProfiles.CloseTick(result.ShiftNumber)*result.PotentialDemand||result.WorkingTicks>(long)ShiftDemandProfiles.CloseTick(result.ShiftNumber)*result.PotentialDemand)throw new ArgumentException("Invalid result counters.");
            if(result.StopListDeclined<0||result.StopListDeclined>result.Missed||!result.HasDemandBreakdown&&result.StopListDeclined!=0||result.DemandVersion!=null&&result.DemandVersion.Length>128)throw new ArgumentException("Invalid demand breakdown");
            if(result.OnTimeDelivered<0||result.LateDelivered<0||result.OnTimeDelivered+result.LateDelivered!=result.Delivered||result.GoalDelivered!=result.OnTimeDelivered||result.LateWindowTicks!=SimulationRules.DefaultLateWindowTicks||result.LateDiscount<0)throw new ArgumentException("Invalid experiment result.");
            bool goal=result.GoalDelivered>=ShiftDefinition.Baseline[result.ShiftNumber-1].Goal&&result.Money>=0;
            int stars=(goal?1:0)+((long)result.GoalDelivered*5>=(long)result.PotentialDemand*4?1:0)+(result.Delivered>0&&result.DeliveredElapsedTicks<=400L*result.Delivered?1:0);
            if(result.GoalReached!=goal||result.Stars!=stars)throw new ArgumentException("Invalid result criteria.");
            ValidateStock(result.AvailableStock);
        }
        private static void ValidatePlan(PlanSave plan,int completed,CampaignSave save,int shift)
        {
            if(plan==null||plan.Menu==null||plan.Menu.Length>3||plan.Menu.Distinct().Count()!=plan.Menu.Length||plan.ConfirmedMenu==null||plan.ConfirmedMenu.Length!=3||plan.ConfirmedMenu.Distinct().Count()!=3)throw new ArgumentException("Invalid menu plan.");
            foreach(var id in plan.Menu.Concat(plan.ConfirmedMenu))if(!BaselineRecipes.All.Any(r=>r.Id==id&&r.UnlockedAfterShift<=completed))throw new ArgumentException("Unknown or locked recipe.");
            if(plan.Crew==null||plan.Crew.Length>2||plan.ConfirmedCrew==null||plan.ConfirmedCrew.Length!=2)throw new ArgumentException("Invalid crew plan.");
            foreach(var group in new[]{plan.Crew,plan.ConfirmedCrew})
            {
                if(group.Any(c=>c==null||!StaffRoster.All.Any(x=>x.Id==c.ChefId)||c.ZoneId!="kitchen"||c.X<0||c.X>=10||c.Y<0||c.Y>=8)||group.Select(c=>c.ChefId).Distinct().Count()!=group.Length)throw new ArgumentException("Unknown crew assignment.");
            }
            if(save.ScenarioVersion==CampaignScenarios.Version&&shift==1&&(!CampaignStaffRules.ValidFirst(plan.Crew.Select(c=>c.ChefId))||!CampaignStaffRules.ValidFirst(plan.ConfirmedCrew.Select(c=>c.ChefId))))throw new ArgumentException("First shift crew is fixed.");
            ValidateStock(plan.Cart);
            var baseline=save.SchemaVersion==1?BaselineKitchen.CreateLayout():CampaignKitchenConfigurations.CreateLayout(shift);
            if(plan.Stations==null||plan.Stations.Length>(save.SchemaVersion==1?baseline.Stations.Count:save.Checkpoint.Equipment.Length+baseline.Stations.Count)||plan.Stations.Any(s=>s==null)||plan.Stations.Select(s=>s.Id).Distinct().Count()!=plan.Stations.Length)throw new ArgumentException("Invalid station identity set.");
            var stations=plan.Stations.Select(s=>new StationPlacement(s.Id,s.ZoneId,(StationKind)s.Kind,new Cell(s.X,s.Y),s.Rotation)).ToArray();
            foreach(var station in stations)
            {
                var dto=plan.Stations.Single(x=>x.Id==station.Id);
                if(station.IsFixed)
                {
                    var expected=baseline.Stations.SingleOrDefault(x=>x.Id==station.Id);
                    if(expected==null||expected.Kind!=station.Kind||expected.ZoneId!=station.ZoneId||!dto.IsFixed||expected.Anchor!=station.Anchor||expected.Rotation!=station.Rotation)throw new ArgumentException("Fixed mount differs.");
                }
                else
                {
                    if(dto.IsFixed||station.ZoneId!="kitchen")throw new ArgumentException("Invalid movable station.");
                    if(save.SchemaVersion==1){if(!baseline.Stations.Any(x=>x.Id==station.Id&&x.Kind==station.Kind))throw new ArgumentException("Unknown legacy station.");}
                    else if(!save.Checkpoint.Equipment.Any(e=>e.Id==station.Id&&e.Kind==(int)station.Kind))throw new ArgumentException("Unowned equipment.");
                }
            }
            if(baseline.Stations.Where(s=>s.IsFixed).Any(s=>!stations.Any(x=>x.Id==s.Id&&x.IsFixed))||save.SchemaVersion==1&&stations.Length!=baseline.Stations.Count)throw new ArgumentException("Incomplete fixed/legacy identity set.");
            var layout=new KitchenLayout(baseline.Width,baseline.Height,baseline.Zones,stations,baseline.Blocked);
            if(stations.Any(s=>!PlacementRules.Validate(layout,s).Allowed||!TutorialKitchen.Allows(layout,s)))throw new ArgumentException("Invalid placement geometry.");
        }
    }
    public static class CampaignPlans
    {
        public static PlanSave Empty(int shiftNumber)
        {var plan=Default();plan.Stations=CampaignKitchenConfigurations.CreateLayout(shiftNumber).Stations.Select(CampaignKitchenConfigurations.ToSave).ToArray();return plan;}
        public static PlanSave Default()
        {
            var menu=new[]{"salad","burger","soup"};var crew=new[]{new CrewSave {ChefId="anya",ZoneId="kitchen",X=2,Y=0},new CrewSave {ChefId="timur",ZoneId="kitchen",X=3,Y=0}};
            return new PlanSave {Menu=menu,ConfirmedMenu=menu.ToArray(),Crew=crew,ConfirmedCrew=crew.Select(CampaignSaveCopy.Clone).ToArray(),Stations=BaselineKitchen.CreateLayout().Stations.Select(s=>new StationSave {Id=s.Id,ZoneId=s.ZoneId,Kind=(int)s.Kind,X=s.Anchor.X,Y=s.Anchor.Y,Rotation=s.Rotation,IsFixed=s.IsFixed}).ToArray(),Cart=Array.Empty<StockSave>()};
        }
    }
}
