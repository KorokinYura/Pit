using System.Collections.Generic;
using Pit.Core.Stats;

namespace Pit.Core.Content
{
    public sealed class ClassDef
    {
        public string Id { get; init; } = "";
        public IReadOnlyDictionary<StatType, int> BaseStats { get; init; } = new Dictionary<StatType, int>();
        public IReadOnlyDictionary<StatType, int> GrowthPerLevel { get; init; } = new Dictionary<StatType, int>();
        public string BasicAttackSkillId { get; init; } = "";
        public IReadOnlyList<string> SkillIds { get; init; } = new string[0];
    }
}
