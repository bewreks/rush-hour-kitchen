using System;
using System.Linq;
using RHK.Application;
using RHK.Campaign.Contracts;
using RHK.Economy.Contracts;

namespace RHK.Tests.G4
{
    internal static class CampaignFixtures
    {
        // These G4 regressions intentionally begin from the old paid-for equipment kit.
        // New planning-v2 tests call NewCampaign directly and must start empty.
        public static CampaignSave Initial()
        {
            if(!CampaignSaveValidator.TryMigrate(LegacyInitial(),out var migrated,out var reason))throw new InvalidOperationException(reason);
            return migrated;
        }
        public static CampaignSave LegacyInitial()
        {
            var menu=new[]{"salad","burger","soup"};
            var people=new[]{new CrewSave{ChefId="anya",ZoneId="kitchen",X=2,Y=0},new CrewSave{ChefId="timur",ZoneId="kitchen",X=3,Y=0}};
            return new CampaignSave
            {
                SchemaVersion=1,GridVersion=6,CatalogVersion="gdd-0.14-v1",ScenarioVersion="campaign-technical-v1",CampaignId="qa-stable-campaign",
                Checkpoint=new CheckpointSave{Money=220},Seed=1,
                Plan=new PlanSave{Menu=menu,ConfirmedMenu=menu.ToArray(),Crew=people,ConfirmedCrew=people.Select(CampaignSaveCopy.Clone).ToArray(),
                    Stations=new[]{
                        new StationSave{Id="fridge",ZoneId="kitchen",Kind=0,X=0,Y=6},
                        new StationSave{Id="prep-counter",ZoneId="kitchen",Kind=1,X=0,Y=2},
                        new StationSave{Id="single-stove",ZoneId="kitchen",Kind=2,X=4,Y=6},
                        new StationSave{Id="assembly-counter",ZoneId="kitchen",Kind=3,X=4,Y=1},
                        new StationSave{Id="serving-hatch",ZoneId="kitchen",Kind=4,X=6,Y=8,IsFixed=true}},Cart=Array.Empty<StockSave>()}
            };
        }
        public static CampaignSave Closed(int money = 254, params StockSave[] available)
        {
            var state = Initial();
            // Six delivered salads (84), 4 refused requests, no fines, 50 fixed.
            // The chosen purchase amount keeps the requested ending wallet exact.
            state.CurrentResult = new ResultSave { ShiftNumber = 1, AttemptId = state.AttemptId, Seed = 1,
                Delivered = 6, Lost = 0, Missed = 4, PotentialDemand = 10,
                Revenue = 84, PurchaseCost = 254 - money, FixedCosts = 50, Fines = 0, Money = money,
                GoalReached = money >= 0, Stars = money >= 0 ? 1 : 0, DeliveredElapsedTicks = 3000,
                AvailableStock = available ?? Array.Empty<StockSave>() };
            state.ResultPending = true; state.Phase = 2; state.Plan.CartPaid = false;
            return state;
        }
        public static StockSave Stock(string ingredient,int count) => new StockSave { ZoneId = "kitchen", IngredientId = ingredient, Quantity = count };
        public static CampaignSave NegativeResult()
        {
            var state = Initial(); state.Phase = 2; state.ResultPending = true;
            state.CurrentResult = new ResultSave { ShiftNumber = 1, AttemptId = state.AttemptId, Seed = 1,
                Delivered = 0, Lost = 10, Missed = 0, PotentialDemand = 10, Revenue = 0, PurchaseCost = 220,
                FixedCosts = 50, Fines = 20, Money = -70, GoalReached = false, Stars = 0,
                ConsumedIngredientCost = 67, AvailableStock = new[] { Stock("vegetables",40), Stock("meat",5), Stock("greens",4) } };
            return state;
        }
    }
}
