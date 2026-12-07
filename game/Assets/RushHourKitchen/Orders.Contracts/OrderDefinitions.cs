using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Kitchen.Contracts;
using RHK.Staff.Contracts;

namespace RHK.Orders.Contracts
{
    public sealed class IngredientRequirement
    {
        public string IngredientId { get; }
        public int Quantity { get; }
        public IngredientRequirement(string ingredientId, int quantity = 1)
        { if (string.IsNullOrWhiteSpace(ingredientId) || quantity <= 0) throw new ArgumentException("Invalid ingredient requirement."); IngredientId = ingredientId; Quantity = quantity; }
    }
    public sealed class RecipeStep
    {
        public StationKind Station { get; }
        public ChefSkill RequiredSkill { get; }
        public int BaseTicks { get; }
        public RecipeStep(StationKind station, ChefSkill requiredSkill, int baseTicks)
        { if (station != StationKind.Prep && station != StationKind.Stove && station != StationKind.Assembly || requiredSkill == ChefSkill.None || baseTicks <= 0) throw new ArgumentException("Invalid recipe operation."); Station = station; RequiredSkill = requiredSkill; BaseTicks = baseTicks; }
    }
    public sealed class RecipeDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public int Price { get; }
        public int UnlockedAfterShift { get; }
        public IReadOnlyList<IngredientRequirement> Ingredients { get; }
        public IReadOnlyList<RecipeStep> Steps { get; }
        public RecipeDefinition(string id, string name, int price, IEnumerable<IngredientRequirement> ingredients, IEnumerable<RecipeStep> steps, int unlockedAfterShift = 0)
        {
            if (string.IsNullOrWhiteSpace(id) || price <= 0 || unlockedAfterShift < 0) throw new ArgumentException("Invalid recipe.");
            Id = id; Name = name; Price = price; UnlockedAfterShift = unlockedAfterShift;
            Ingredients = Array.AsReadOnly(ingredients.OrderBy(i => i.IngredientId, StringComparer.Ordinal).ToArray()); Steps = Array.AsReadOnly(steps.ToArray());
            if (Ingredients.Count == 0 || Steps.Count == 0 || Ingredients.Select(i => i.IngredientId).Distinct().Count() != Ingredients.Count) throw new ArgumentException("Invalid recipe components.");
        }
    }
    public enum GuestPreference { Exact, Hot, Cold }
    public sealed class DemandRequest
    {
        public long Id { get; }
        public int AtTick { get; }
        public string RecipeId { get; }
        public string ServingTargetId {get;}
        public GuestPreference Preference {get;}
        public DemandRequest(long id, int atTick, string recipeId,string servingTargetId=null,GuestPreference preference=GuestPreference.Exact)
        { if (id <= 0 || atTick < 0 || string.IsNullOrWhiteSpace(recipeId)||!Enum.IsDefined(typeof(GuestPreference),preference)||servingTargetId!=null&&string.IsNullOrWhiteSpace(servingTargetId)) throw new ArgumentException("Invalid demand."); Id = id; AtTick = atTick; RecipeId = recipeId; ServingTargetId=servingTargetId;Preference=preference; }
    }
    public enum OrderStatus { Active, Delivered, Lost }
    public enum ProductLocation { ReservedRaw, Buffer, Carried, Processing, Discarded, Served }
}
