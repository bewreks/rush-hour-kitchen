using System;
using System.Collections.Generic;
using RHK.Staff.Contracts;

namespace RHK.Staff
{
    public static class StaffRoster
    {
        public static IReadOnlyList<ChefDefinition> All { get; } = Array.AsReadOnly(new[] {
            new ChefDefinition("anya", "Аня", ChefSkill.Cold), new ChefDefinition("misha", "Миша", ChefSkill.Cold),
            new ChefDefinition("timur", "Тимур", ChefSkill.Stove), new ChefDefinition("vera", "Вера", ChefSkill.Stove),
            new ChefDefinition("sonya", "Соня", ChefSkill.Universal), new ChefDefinition("lev", "Лев", ChefSkill.Universal) });
        public const string BalanceVersion = "staff-specialization-v1";
        // Skills describes specialization; hot chefs can also prepare and assemble.
        public static bool CanWork(ChefDefinition chef, ChefSkill required)
            => (((chef.Skills==ChefSkill.Stove?ChefSkill.Universal:chef.Skills)&required)==required);
        public static int OperationTenths(ChefDefinition chef,ChefSkill operation)
            => chef.IsUniversal?12:chef.Skills==ChefSkill.Stove?operation==ChefSkill.Prep?11:operation==ChefSkill.Assembly?14:10:10;
    }
}
