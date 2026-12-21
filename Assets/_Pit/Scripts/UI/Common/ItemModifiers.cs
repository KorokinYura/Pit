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
            var sum = BaseOf(item, stat);
            var enhanced = EnhancementOf(item, stat, level);
            sum.Flat += enhanced.Flat;
            sum.Percent += enhanced.Percent;
            return sum;
        }

        /// <summary>Its own modifiers of the stat as one, without the enhancement's.</summary>
        public StatModifier BaseOf(ItemAsset item, StatType stat)
        {
            return SumOf(item.Modifiers, stat);
        }

        /// <summary>What its enhancement adds to the stat at a level (the simulation's EnhancementGain); nothing at level 0.</summary>
        public StatModifier EnhancementOf(ItemAsset item, StatType stat, int level)
        {
            return default(EnhancementGain).CalculateEnhancedModifier(SumOf(item.EnhancementModifiers, stat), level);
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
