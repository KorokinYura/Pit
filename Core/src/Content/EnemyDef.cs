using System.Collections.Generic;
using Pit.Core.Stats;

namespace Pit.Core.Content
{
    public sealed class EnemyDef
    {
        public string Id { get; init; } = "";
        public IReadOnlyDictionary<StatType, int> Stats { get; init; } = new Dictionary<StatType, int>();
        public string BasicAttackSkillId { get; init; } = "";
        public IReadOnlyList<string> SkillIds { get; init; } = new string[0];
        public int XpReward { get; init; }
        public int GoldMin { get; init; }
        public int GoldMax { get; init; }
        public string? LootTableId { get; init; }
        public int AggroRange { get; init; }
    }
}
