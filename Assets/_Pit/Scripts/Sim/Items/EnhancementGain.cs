using Pit.Sim.Stats;

namespace Pit.Sim.Items
{
    /// <summary>
    /// What an enhanced item gains: the one rule the character's stats and the interface share. <c>default(EnhancementGain)</c>
    /// is enough to call it.
    /// </summary>
    public struct EnhancementGain
    {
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
