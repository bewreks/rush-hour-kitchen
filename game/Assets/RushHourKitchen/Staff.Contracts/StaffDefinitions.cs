using System;
using RHK.Core;

namespace RHK.Staff.Contracts
{
    [Flags] public enum ChefSkill { None = 0, Prep = 1, Stove = 2, Assembly = 4, Cold = Prep | Assembly, Universal = Cold | Stove }
    public sealed class ChefDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public ChefSkill Skills { get; }
        public bool IsUniversal => Skills == ChefSkill.Universal;
        public ChefDefinition(string id, string name, ChefSkill skills)
        { if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) || skills == ChefSkill.None || (skills & ~ChefSkill.Universal) != 0) throw new ArgumentException("Invalid chef."); Id = id; Name = name; Skills = skills; }
    }
    public sealed class ChefAssignment
    {
        public string ChefId { get; }
        public string ZoneId { get; }
        public Cell Spawn { get; }
        public ChefAssignment(string chefId, string zoneId, Cell spawn)
        { if (string.IsNullOrWhiteSpace(chefId) || string.IsNullOrWhiteSpace(zoneId)) throw new ArgumentException("Invalid assignment."); ChefId = chefId; ZoneId = zoneId; Spawn = spawn; }
    }
}
