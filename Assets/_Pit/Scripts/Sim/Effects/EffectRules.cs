using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>Singleton with effect balance values and formulas.</summary>
    public struct EffectRules : IComponentData
    {
        /// <summary>DebuffResist at which a debuff lands half as often as its base chance.</summary>
        public int HalfChanceResist;

        /// <summary>chancePermille * HalfChanceResist / (HalfChanceResist + debuffResist).</summary>
        public int CalculateLandChancePermille(int chancePermille, int debuffResist)
        {
            return chancePermille * HalfChanceResist / (HalfChanceResist + debuffResist);
        }
    }
}
