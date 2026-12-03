using System;
using System.Linq;
using RHK.Application;
using RHK.Campaign.Contracts;
using RHK.Economy.Contracts;

namespace RHK.Tests.G4
{
    internal static class CampaignFixtures
    {
        public static CampaignSave Initial() => CampaignRules.NewCampaign("qa-stable-campaign");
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
