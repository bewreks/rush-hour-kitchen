using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;

namespace RHK.Application
{
    /// <summary>Versioned technical authoring, subject to playtesting; baseline counts/goals are unchanged.</summary>
    public static class CampaignScenarios
    {
        public const string Version = "campaign-technical-v1";
        public static readonly Cell RestrictedCell = new Cell(3, 4);
        private static readonly string[] Titles = { "Первый вечер", "Обеденный поток", "Горячее меню", "Мало места", "Ограниченная поставка", "Вечер открытия" };
        private static readonly string[] Conditions = {
            "Равномерный поток. Освойте роли, подходы и очередь.",
            "Один наплыв заказов. Срочный приоритет помогает выбрать следующий заказ.",
            "Гости чаще выбирают горячие блюда. Следите за очередью у плиты.",
            "Одна клетка кухни закрыта. Проверьте расстановку и доступность станций.",
            "Можно купить не более 5 единиц мяса за подготовку. Остатки прошлой смены доступны.",
            "Два наплыва заказов. Используйте меню, команду, улучшения и приоритеты." };
        private static ShiftDefinition Definition(int shiftNumber)
        {
            if (shiftNumber < 1 || shiftNumber > ShiftDefinition.Baseline.Count) throw new ArgumentOutOfRangeException(nameof(shiftNumber));
            return ShiftDefinition.Baseline[shiftNumber - 1];
        }
        public static uint Seed(int shiftNumber) { Definition(shiftNumber); return (uint)shiftNumber; }
        public static string Title(int shiftNumber) { Definition(shiftNumber); return Titles[shiftNumber - 1]; }
        public static string Condition(int shiftNumber) { Definition(shiftNumber); return Conditions[shiftNumber - 1]; }
        public static int MeatPurchaseLimit(int shiftNumber) { Definition(shiftNumber); return shiftNumber == 5 ? 5 : int.MaxValue; }
        public static KitchenLayout ApplyLayout(int shiftNumber, KitchenLayout plan, bool removePreviousScenarioRestriction = false)
        {
            Definition(shiftNumber);
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            // Only a caller that owns a previous scenario restriction may remove it.
            // Ordinary/custom walls must survive when a layout is used by another scenario.
            var blocked = plan.Blocked.Where(c => !removePreviousScenarioRestriction || c != RestrictedCell).ToList();
            if (shiftNumber == 4) blocked.Add(RestrictedCell);
            return new KitchenLayout(plan.Width, plan.Height, plan.Zones, plan.Stations, blocked);
        }
        public static IReadOnlyList<DemandRequest> Generate(int shiftNumber, uint seed, IEnumerable<string> selectedMenu)
        {
            var definition = Definition(shiftNumber);
            if (selectedMenu == null) throw new ArgumentNullException(nameof(selectedMenu));
            var ids = selectedMenu.OrderBy(s => s, StringComparer.Ordinal).ToArray();
            if (ids.Length != 3 || ids.Distinct(StringComparer.Ordinal).Count() != 3 || ids.Any(id => !BaselineRecipes.All.Any(r => r.Id == id)))
                throw new ArgumentException("A campaign schedule requires three distinct known recipe IDs.", nameof(selectedMenu));
            if (shiftNumber == 3)
            {
                var weights = ids.ToDictionary(id => id, id => BaselineRecipes.All.Single(r => r.Id == id).Steps.Any(s => s.Station == StationKind.Stove) ? 2 : 1, StringComparer.Ordinal);
                return DemandSchedule.Generate(seed, ids, definition.DemandCount, weights: weights);
            }
            if (shiftNumber != 2 && shiftNumber != 6) return DemandSchedule.Generate(seed, ids, definition.DemandCount);
            uint state = seed;
            uint Next() { state = unchecked(state * 1664525u + 1013904223u); return state; }
            var requests = new List<DemandRequest>();
            void Segment(int from, int until, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    int begin = from + (until - from) * i / count;
                    int end = from + (until - from) * (i + 1) / count;
                    int tick = begin + (int)(Next() % (uint)(end - begin));
                    string recipe = ids[Next() % (uint)ids.Length];
                    requests.Add(new DemandRequest(requests.Count + 1, tick, recipe));
                }
            }
            if (shiftNumber == 2) { Segment(0, 700, 3); Segment(700, 1050, 7); Segment(1050, 2100, 4); }
            else { Segment(0, 400, 3); Segment(400, 700, 6); Segment(700, 1200, 3); Segment(1200, 1500, 6); Segment(1500, 2100, 2); }
            if (requests.Count != definition.DemandCount) throw new InvalidOperationException("Authored demand count differs from the baseline.");
            return requests.AsReadOnly();
        }
    }
}
