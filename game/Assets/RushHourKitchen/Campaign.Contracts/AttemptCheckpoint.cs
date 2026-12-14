using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Kitchen.Contracts;
using RHK.Economy.Contracts;

namespace RHK.Campaign.Contracts
{
    public sealed class AttemptCheckpoint
    {
        public int Money { get; }
        public IReadOnlyList<StockItem> Stock { get; }
        public UpgradeFlags Upgrades { get; }
        public bool IntershiftChoiceCommitted { get; }
        public AttemptCheckpoint(int money = 220,IEnumerable<StockItem> stock = null,UpgradeFlags upgrades = UpgradeFlags.None,bool intershiftChoiceCommitted = true,bool allowDebt=false)
        { if ((!allowDebt&&money < 0) || money < -1000000 || (upgrades & ~(UpgradeFlags)15) != 0) throw new ArgumentException("Invalid checkpoint."); Money = money; Stock = Array.AsReadOnly((stock ?? Array.Empty<StockItem>()).ToArray()); Upgrades = upgrades; IntershiftChoiceCommitted = intershiftChoiceCommitted; }
    }
    public sealed class ShiftDefinition
    {
        public int Number { get; }
        public int DemandCount { get; }
        public int Goal { get; }
        public ShiftDefinition(int number,int demandCount,int goal) { Number = number; DemandCount = demandCount; Goal = goal; }
        public static IReadOnlyList<ShiftDefinition> Baseline { get; } = Array.AsReadOnly(new[] {
            new ShiftDefinition(1,10,6),new ShiftDefinition(2,14,9),new ShiftDefinition(3,16,10),
            new ShiftDefinition(4,17,11),new ShiftDefinition(5,18,12),new ShiftDefinition(6,20,14),
            new ShiftDefinition(7,20,14),new ShiftDefinition(8,22,16) });
        public static int Count => Baseline.Count;
    }
}
