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
        public static bool CanWork(ChefDefinition chef, ChefSkill required) => (chef.Skills & required) == required;
    }
}
