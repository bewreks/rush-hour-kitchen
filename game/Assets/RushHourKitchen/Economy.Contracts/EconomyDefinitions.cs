using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;

namespace RHK.Economy.Contracts
{
    [Flags] public enum UpgradeFlags { None = 0, SharpKnife = 1, PowerfulBurner = 2, Assembly = 4, Training = 8 }
    public sealed class ResourceAllocationChoice
    {
        public RecipeDefinition Recipe { get; }
        public IReadOnlyList<string> ZoneIds { get; }
        public ResourceAllocationChoice(RecipeDefinition recipe,IEnumerable<string> zoneIds)
        {
            Recipe=recipe??throw new ArgumentNullException(nameof(recipe));
            var ids=zoneIds.Distinct().OrderBy(z=>z,StringComparer.Ordinal).ToArray();
            if(ids.Length==0||ids.Any(string.IsNullOrWhiteSpace))throw new ArgumentException("At least one eligible zone required.");
            ZoneIds=Array.AsReadOnly(ids);
        }
    }
    public sealed class ResourceQuote
    {
        public int MinimumCost { get; }
        public int ForecastCost { get; }
        public int RemainingMoney { get; }
        public bool Allowed => RemainingMoney >= MinimumCost;
        public bool WarnForecast => RemainingMoney < ForecastCost;
        public IReadOnlyList<StockItem> Missing { get; }
        public ResourceQuote(int minimumCost,int forecastCost,int remainingMoney,StockItem[] missing)
        { MinimumCost = minimumCost; ForecastCost = forecastCost; RemainingMoney = remainingMoney; Missing = Array.AsReadOnly((StockItem[])missing.Clone()); }
    }
}
