using System.Collections.Generic;
using Pit.Core.Content;
using Pit.Core.Stats;

namespace Pit.Core.Characters
{
    public static class Leveling
    {
        public const int InventorySlots = 20;

        public static long XpToNext(int level) => 50L * level * (level + 1);

        /// <summary>Adds experience, applying level-ups. Returns the number of levels gained.</summary>
        public static int AddXp(Character c, long amount)
        {
            c.Xp += amount;
            int gained = 0;
            while (c.Xp >= XpToNext(c.Level))
            {
                c.Xp -= XpToNext(c.Level);
                c.Level++;
                gained++;
            }
            return gained;
        }

        public static StatBlock ComputeStats(ClassDef cls, int level, IEnumerable<StatModifier> extra)
        {
            var baseStats = new Dictionary<StatType, int>();
            foreach (var kv in cls.BaseStats) baseStats[kv.Key] = kv.Value;
            foreach (var kv in cls.GrowthPerLevel)
            {
                baseStats.TryGetValue(kv.Key, out int b);
                baseStats[kv.Key] = b + kv.Value * (level - 1);
            }
            return StatBlock.Compute(baseStats, extra);
        }
    }
}
