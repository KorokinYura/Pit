using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Sim.Items;
using Pit.Sim.Stats;

namespace Pit.UI.Common
{
    /// <summary>What an item gives a stat.</summary>
    public readonly struct ItemModifiers
    {
        /// <summary>Its modifiers of the stat as one, with those its enhancement adds at a level.</summary>
        public StatModifier SumOf(ItemAsset item, StatType stat, int level)
        {
            var sum = SumOf(item.Modifiers, stat);
            var enhanced = default(EnhancementRules).CalculateEnhancedModifier(SumOf(item.EnhancementModifiers, stat), level);
            sum.Flat += enhanced.Flat;
            sum.Percent += enhanced.Percent;
            return sum;
        }

        private StatModifier SumOf(List<StatModifierEntry> modifiers, StatType stat)
        {
            var sum = new StatModifier { Stat = stat };
            foreach (var modifier in modifiers)
            {
                if (modifier.Stat == stat)
                {
                    sum.Flat += modifier.Flat;
                    sum.Percent += modifier.Percent;
                }
            }

            return sum;
        }
    }
}
