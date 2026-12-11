using Pit.Sim.Stats;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>Scroll enhancement balance (singleton): one success chance table for every main slot.</summary>
    public struct EnhancementRules : IComponentData
    {
        /// <summary>Index = the item's current level.</summary>
        public FixedList128Bytes<int> SuccessChancePermille;

        /// <summary>The chance to go from <paramref name="level"/> to the next one; 0 past the table.</summary>
        public int CalculateSuccessChancePermille(int level)
        {
            return level >= 0 && level < SuccessChancePermille.Length ? SuccessChancePermille[level] : 0;
        }

        /// <summary>What one of an item's enhancement modifiers adds at a level: itself once per level.</summary>
        public StatModifier CalculateEnhancedModifier(in StatModifier modifier, int level)
        {
            var enhanced = modifier;
            enhanced.Flat *= level;
            enhanced.Percent *= level;
            return enhanced;
        }
    }
}
