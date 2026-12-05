using System;
using System.Collections.Generic;
using RHK.Staff.Contracts;

namespace RHK.Staff
{
    public static class StaffRoster
    {
        public static IReadOnlyList<ChefDefinition> All { get; } = Array.AsReadOnly(new[] {
            new ChefDefinition("anya", RHK.Localization.DefaultText.Text("text.4e4ed7e0985d"), ChefSkill.Cold), new ChefDefinition("misha", RHK.Localization.DefaultText.Text("text.a2011a92f0f1"), ChefSkill.Cold),
            new ChefDefinition("timur", RHK.Localization.DefaultText.Text("text.6a478ff90e4b"), ChefSkill.Stove), new ChefDefinition("vera", RHK.Localization.DefaultText.Text("text.4c6baced4b05"), ChefSkill.Stove),
            new ChefDefinition("sonya", RHK.Localization.DefaultText.Text("text.21434f5be789"), ChefSkill.Universal), new ChefDefinition("lev", RHK.Localization.DefaultText.Text("text.0aa6b765f067"), ChefSkill.Universal) });
        public const string BalanceVersion = "staff-specialization-v1";
        // Skills describes specialization; hot chefs can also prepare and assemble.
        public static bool CanWork(ChefDefinition chef, ChefSkill required)
            => (((chef.Skills==ChefSkill.Stove?ChefSkill.Universal:chef.Skills)&required)==required);
        public static int OperationTenths(ChefDefinition chef,ChefSkill operation)
            => chef.IsUniversal?12:chef.Skills==ChefSkill.Stove?operation==ChefSkill.Prep?11:operation==ChefSkill.Assembly?14:10:10;
    }
}
