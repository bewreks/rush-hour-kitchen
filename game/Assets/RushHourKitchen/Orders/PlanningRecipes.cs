using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Orders.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Staff.Contracts;
namespace RHK.Orders
{
    public static class PlanningRecipes
    {
        public const string Version="gdd-planning-v2";
        public static IReadOnlyList<RecipeDefinition> All {get;}=Array.AsReadOnly(BaselineRecipes.All.Select(r=>r.Id!="sandwich"?r:
            new RecipeDefinition("sandwich",RHK.Localization.DefaultText.Text("text.abad8eaafef2"),16,r.Ingredients,new[]{new RecipeStep(StationKind.Prep,ChefSkill.Prep,70),new RecipeStep(StationKind.Assembly,ChefSkill.Assembly,30)},2)).ToArray());
    }
}
