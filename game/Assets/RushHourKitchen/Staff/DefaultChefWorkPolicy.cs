using RHK.Staff.Contracts;
namespace RHK.Staff
{
    public sealed class DefaultChefWorkPolicy : IChefWorkPolicy
    {
        public string Version => StaffRoster.BalanceVersion;
        public bool CanWork(ChefDefinition chef, ChefSkill operation, bool recipeUsesStove)
            => StaffRoster.CanWork(chef, operation);
        public int DurationTenths(ChefDefinition chef, ChefSkill operation, bool recipeUsesStove)
            => StaffRoster.OperationTenths(chef, operation);
    }
}
