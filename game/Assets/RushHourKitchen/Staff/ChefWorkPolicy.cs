using RHK.Staff.Contracts;
namespace RHK.Staff
{
    public sealed class ChefWorkPolicy : IChefWorkPolicy
    {
        public string Version => StaffRoster.BalanceVersion;
        public bool CanWork(ChefDefinition chef, ChefSkill operation, bool recipeUsesStove)
            => StaffRoster.CanWork(chef, operation);
        public int DurationTenths(ChefDefinition chef, ChefSkill operation, bool recipeUsesStove)
        {
            if(operation!=ChefSkill.Prep&&operation!=ChefSkill.Stove&&operation!=ChefSkill.Assembly)
                throw new System.ArgumentOutOfRangeException(nameof(operation));
            if(!CanWork(chef,operation,recipeUsesStove))throw new System.InvalidOperationException("Chef cannot perform this operation.");
            if(chef.IsUniversal)return 12;
            return chef.Skills==ChefSkill.Stove&&operation!=ChefSkill.Stove&&!recipeUsesStove?13:10;
        }
    }
}
