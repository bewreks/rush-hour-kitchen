namespace RHK.Staff.Contracts
{
    // Immutable for the entire attempt. Recipe heat comes from its actual operation chain.
    public interface IChefWorkPolicy
    {
        string Version { get; }
        bool CanWork(ChefDefinition chef, ChefSkill operation, bool recipeUsesStove);
        int DurationTenths(ChefDefinition chef, ChefSkill operation, bool recipeUsesStove);
    }
}
