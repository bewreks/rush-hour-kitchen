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
    /// <summary>Versioned technical authoring, subject to playtesting; the first six counts/goals are unchanged.</summary>
    public static class CampaignScenarios
    {
        public const string Version = "campaign-eight-shifts-v7";
        public static RHK.Application.Contracts.DemandOutlook Outlook(int shift,int tick)=>ShiftDemandProfiles.Outlook(shift,tick);
        public static RHK.Application.Contracts.DemandOutlook Outlook(int shift,uint seed,IEnumerable<string> menu,int tick)
        {
            var view=Outlook(shift,tick);var selected=menu?.ToArray();
            if(selected==null||selected.Length!=3||selected.Distinct(StringComparer.Ordinal).Count()!=3||selected.Any(id=>!PlanningRecipes.All.Any(r=>r.Id==id)))return view;
            var potential=Generate(shift,seed,selected);var hot=PlanningRecipes.All.Where(r=>r.Steps.Any(s=>s.Station==StationKind.Stove)).Select(r=>r.Id).ToHashSet(StringComparer.Ordinal);
            DemandBias Bias(int from,int until)
            {var requests=potential.Where(r=>r.AtTick>=from&&r.AtTick<until).ToArray();int n=requests.Count(r=>hot.Contains(r.RecipeId));return requests.Length==0?DemandBias.Balanced:n*3>=requests.Length*2?DemandBias.Hot:(requests.Length-n)*3>=requests.Length*2?DemandBias.Cold:DemandBias.Balanced;}
            int nextEnd=ShiftDemandProfiles.CloseTick(shift);if(view.NextBurstTick.HasValue){var phases=ShiftDemandProfiles.Phases(shift).Where(p=>p.FromTick>=view.NextBurstTick.Value).SkipWhile(p=>p.FromTick!=view.NextBurstTick.Value).TakeWhile(p=>p.IsBurst).ToArray();nextEnd=phases.Last().UntilTick;}
            return new RHK.Application.Contracts.DemandOutlook(view.FromTick,view.UntilTick,view.IsBurst,view.IsFinishing,Bias(view.FromTick,view.UntilTick),view.NextBurstTick,view.NextBurstTick.HasValue?Bias(view.NextBurstTick.Value,nextEnd):DemandBias.Balanced,view.WarningLeadTicks,tick,view.LastArrivalTick);
        }

        public static readonly Cell RestrictedCell = new Cell(3, 4);
        private static readonly string[] Titles = { RHK.Localization.DefaultText.Text("text.3ef40716c408"), RHK.Localization.DefaultText.Text("text.eb5bda980973"), RHK.Localization.DefaultText.Text("text.5697a8c2aac9"), RHK.Localization.DefaultText.Text("text.46851501c97e"), RHK.Localization.DefaultText.Text("text.aa12c6fb81d2"), RHK.Localization.DefaultText.Text("text.cf3c91cee3bf"), RHK.Localization.DefaultText.Text("text.5ad310f9de02"), RHK.Localization.DefaultText.Text("text.bf1f9e60b996") };
        private static readonly string[] Conditions = {
            RHK.Localization.DefaultText.Text("text.55b71745e429"),
            RHK.Localization.DefaultText.Text("text.c0e0022177a6"),
            RHK.Localization.DefaultText.Text("text.b988f822814a"),
            RHK.Localization.DefaultText.Text("text.6f9b56549e2d"),
            RHK.Localization.DefaultText.Text("text.9bded379cae6"),
            RHK.Localization.DefaultText.Text("text.c1f8c554a694"), RHK.Localization.DefaultText.Text("text.775ffc81b1d3"), RHK.Localization.DefaultText.Text("text.8167e26296f9") };
        private static ShiftDefinition Definition(int shiftNumber)
        {
            if (shiftNumber < 1 || shiftNumber > ShiftDefinition.Baseline.Count) throw new ArgumentOutOfRangeException(nameof(shiftNumber));
            return ShiftDefinition.Baseline[shiftNumber - 1];
        }
        public static uint Seed(int shiftNumber) { Definition(shiftNumber); return (uint)shiftNumber; }
        public static string Title(int shiftNumber) { Definition(shiftNumber); return Titles[shiftNumber - 1]; }
        public static string Condition(int shiftNumber) { Definition(shiftNumber); return Conditions[shiftNumber - 1]+(shiftNumber==1?" · Длительность 3 минуты.":" · Часть гостей выбирает горячее или холодное. Спрос по блюдам — ориентир."); }
        public static int MeatPurchaseLimit(int shiftNumber) { Definition(shiftNumber); return shiftNumber==5?ShiftDemandProfiles.MeatLimitShift5:int.MaxValue; }
        public static KitchenLayout ApplyLayout(int shiftNumber, KitchenLayout plan, bool removePreviousScenarioRestriction = false)
        {
            Definition(shiftNumber);
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            return CampaignKitchenConfigurations.CreateLayout(shiftNumber,plan.Stations);
        }
        public static string MenuRequirement(int shiftNumber)
        {Definition(shiftNumber);return shiftNumber==7?RHK.Localization.DefaultText.Text("text.c22420d6c646"):shiftNumber==5?RHK.Localization.DefaultText.Text("text.1cf564817e28"):shiftNumber==6||shiftNumber==8?RHK.Localization.DefaultText.Text("text.801cf08b4961"):shiftNumber==3||shiftNumber==4?RHK.Localization.DefaultText.Text("text.0e78d68d5fc8"):RHK.Localization.DefaultText.Text("text.45f10eadb017");}
        public static bool MenuAllowed(int shiftNumber,IEnumerable<string> menu)
        {
            Definition(shiftNumber);var ids=menu.ToArray();if(ids.Length!=3||ids.Distinct().Count()!=3||ids.Any(id=>!PlanningRecipes.All.Any(r=>r.Id==id)))return false;
            int hot=ids.Count(id=>PlanningRecipes.All.Single(r=>r.Id==id).Steps.Any(s=>s.Station==StationKind.Stove));
            return shiftNumber==7?hot<=1:shiftNumber==5?hot<3:shiftNumber==6||shiftNumber==8?hot>0&&hot<3:shiftNumber==3||shiftNumber==4?hot>=2:true;
        }
        private static IReadOnlyList<DemandRequest> AssignTargets(int shiftNumber,IEnumerable<DemandRequest> requests)
            =>Array.AsReadOnly(requests.Select(r=>new DemandRequest(r.Id,r.AtTick,r.RecipeId,shiftNumber>=5?(r.Id%2==1?"serving-hatch-west":"serving-hatch-east"):"serving-hatch",r.Preference)).ToArray());
        public static IReadOnlyList<DemandRequest> Generate(int shiftNumber, uint seed, IEnumerable<string> selectedMenu)
        {
            var definition = Definition(shiftNumber);
            if (selectedMenu == null) throw new ArgumentNullException(nameof(selectedMenu));
            var ids = selectedMenu.OrderBy(s => s, StringComparer.Ordinal).ToArray();
            if (ids.Length != 3 || ids.Distinct(StringComparer.Ordinal).Count() != 3 || ids.Any(id => !PlanningRecipes.All.Any(r => r.Id == id)))
                throw new ArgumentException("A campaign schedule requires three distinct known recipe IDs.", nameof(selectedMenu));
            if(shiftNumber==1){var teaching=FirstShiftDemand.Generate(ids);if(teaching!=null)return teaching;}
            var hot=PlanningRecipes.All.Where(r=>r.Steps.Any(s=>s.Station==StationKind.Stove)).Select(r=>r.Id).ToHashSet(StringComparer.Ordinal);
            var weights=ids.ToDictionary(id=>id,id=>shiftNumber==7&&!hot.Contains(id)?3:shiftNumber==3&&hot.Contains(id)?2:1,StringComparer.Ordinal);
            var requests=DemandSchedule.GeneratePhased(seed,ids,ShiftDemandProfiles.Phases(shiftNumber),hot,weights).Select(q=>new DemandRequest(q.Id,q.AtTick,q.RecipeId,q.ServingTargetId,shiftNumber>=2&&q.Id%3==0?(hot.Contains(q.RecipeId)?GuestPreference.Hot:GuestPreference.Cold):GuestPreference.Exact));
            return AssignTargets(shiftNumber,requests);
        }
    }
}
