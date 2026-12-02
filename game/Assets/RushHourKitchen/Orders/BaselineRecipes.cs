using System;
using System.Collections.Generic;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using RHK.Staff.Contracts;

namespace RHK.Orders
{
    public static class BaselineRecipes
    {
        public const string Version = "gdd-0.14-v1";
        public static IReadOnlyList<RecipeDefinition> All { get; } = Array.AsReadOnly(new[] {
            Create("salad", "Салат",14,0,new[]{"vegetables","greens"},70,0,30),
            Create("burger", "Бургер",24,0,new[]{"bun","meat","vegetables"},30,100,40),
            Create("soup", "Суп",20,0,new[]{"vegetables","broth"},50,120,20),
            Create("sandwich", "Горячий сэндвич",16,2,new[]{"bun","cheese"},0,70,30),
            Create("stew", "Овощное рагу",22,3,new[]{"vegetables","broth"},80,90,20),
            Create("cheese-salad", "Сырный салат",19,4,new[]{"vegetables","greens","cheese"},50,0,50) });
        private static RecipeDefinition Create(string id,string name,int price,int unlock,string[] ingredients,int prep,int stove,int assembly)
        {
            var raw = new List<IngredientRequirement>(); foreach (var ingredient in ingredients) raw.Add(new IngredientRequirement(ingredient));
            var steps = new List<RecipeStep>();
            if (prep > 0) steps.Add(new RecipeStep(StationKind.Prep, ChefSkill.Prep, prep));
            if (stove > 0) steps.Add(new RecipeStep(StationKind.Stove, ChefSkill.Stove, stove));
            steps.Add(new RecipeStep(StationKind.Assembly, ChefSkill.Assembly, assembly));
            return new RecipeDefinition(id,name,price,raw,steps,unlock);
        }
    }
}
