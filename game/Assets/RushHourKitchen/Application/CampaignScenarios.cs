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
        public const string Version = "campaign-planning-v2";
        public static readonly Cell RestrictedCell = new Cell(3, 4);
        private static readonly string[] Titles = { RHK.Localization.DefaultText.Text("text.3ef40716c408"), RHK.Localization.DefaultText.Text("text.eb5bda980973"), RHK.Localization.DefaultText.Text("text.5697a8c2aac9"), RHK.Localization.DefaultText.Text("text.46851501c97e"), RHK.Localization.DefaultText.Text("text.aa12c6fb81d2"), RHK.Localization.DefaultText.Text("text.cf3c91cee3bf") };
        private static readonly string[] Conditions = {
            RHK.Localization.DefaultText.Text("text.55b71745e429"),
            RHK.Localization.DefaultText.Text("text.c0e0022177a6"),
            RHK.Localization.DefaultText.Text("text.b988f822814a"),
            RHK.Localization.DefaultText.Text("text.6f9b56549e2d"),
            RHK.Localization.DefaultText.Text("text.9bded379cae6"),
            RHK.Localization.DefaultText.Text("text.c1f8c554a694") };
        private static ShiftDefinition Definition(int shiftNumber)
        {
            if (shiftNumber < 1 || shiftNumber > ShiftDefinition.Baseline.Count) throw new ArgumentOutOfRangeException(nameof(shiftNumber));
            return ShiftDefinition.Baseline[shiftNumber - 1];
        }
        public static uint Seed(int shiftNumber) { Definition(shiftNumber); return (uint)shiftNumber; }
        public static string Title(int shiftNumber) { Definition(shiftNumber); return Titles[shiftNumber - 1]; }
        public static string Condition(int shiftNumber) { Definition(shiftNumber); return Conditions[shiftNumber - 1]; }
        public static int MeatPurchaseLimit(int shiftNumber) { Definition(shiftNumber); return int.MaxValue; }
        public static KitchenLayout ApplyLayout(int shiftNumber, KitchenLayout plan, bool removePreviousScenarioRestriction = false)
        {
            Definition(shiftNumber);
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            return CampaignKitchenConfigurations.CreateLayout(shiftNumber,plan.Stations);
        }
        public static string MenuRequirement(int shiftNumber)
        {Definition(shiftNumber);return shiftNumber==5?RHK.Localization.DefaultText.Text("text.1cf564817e28"):shiftNumber==6?RHK.Localization.DefaultText.Text("text.801cf08b4961"):shiftNumber==3||shiftNumber==4?RHK.Localization.DefaultText.Text("text.0e78d68d5fc8"):RHK.Localization.DefaultText.Text("text.45f10eadb017");}
        public static bool MenuAllowed(int shiftNumber,IEnumerable<string> menu)
        {
            Definition(shiftNumber);var ids=menu.ToArray();if(ids.Length!=3||ids.Distinct().Count()!=3||ids.Any(id=>!PlanningRecipes.All.Any(r=>r.Id==id)))return false;
            int hot=ids.Count(id=>PlanningRecipes.All.Single(r=>r.Id==id).Steps.Any(s=>s.Station==StationKind.Stove));
            return shiftNumber==5?hot==0:shiftNumber==6?hot>0&&hot<3:shiftNumber==3||shiftNumber==4?hot>=2:true;
        }
        private static IReadOnlyList<DemandRequest> AssignTargets(int shiftNumber,IEnumerable<DemandRequest> requests)
            =>Array.AsReadOnly(requests.Select(r=>new DemandRequest(r.Id,r.AtTick,r.RecipeId,shiftNumber>=5?(r.Id%2==1?"serving-hatch-west":"serving-hatch-east"):"serving-hatch")).ToArray());
        public static IReadOnlyList<DemandRequest> Generate(int shiftNumber, uint seed, IEnumerable<string> selectedMenu)
        {
            var definition = Definition(shiftNumber);
            if (selectedMenu == null) throw new ArgumentNullException(nameof(selectedMenu));
            var ids = selectedMenu.OrderBy(s => s, StringComparer.Ordinal).ToArray();
            if (ids.Length != 3 || ids.Distinct(StringComparer.Ordinal).Count() != 3 || ids.Any(id => !PlanningRecipes.All.Any(r => r.Id == id)))
                throw new ArgumentException("A campaign schedule requires three distinct known recipe IDs.", nameof(selectedMenu));
            if (shiftNumber == 3)
            {
                var weights = ids.ToDictionary(id => id, id => PlanningRecipes.All.Single(r => r.Id == id).Steps.Any(s => s.Station == StationKind.Stove) ? 2 : 1, StringComparer.Ordinal);
                return AssignTargets(shiftNumber,DemandSchedule.Generate(seed, ids, definition.DemandCount, weights: weights));
            }
            if (shiftNumber != 2 && shiftNumber != 6) return AssignTargets(shiftNumber,DemandSchedule.Generate(seed, ids, definition.DemandCount));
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
            return AssignTargets(shiftNumber,requests);
        }
    }
}
