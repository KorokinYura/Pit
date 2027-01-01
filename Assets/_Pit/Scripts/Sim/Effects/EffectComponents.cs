using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// Request to put an effect on <see cref="Target"/>. A debuff lands with <see cref="ChancePermille"/> reduced by the
    /// target's DebuffResist; a buff always lands.
    /// </summary>
    public struct ApplyEffectRequest : IComponentData
    {
        public Entity Target;
        public Entity Source;
        public ContentId EffectId;
        public int ChancePermille;
        /// <summary>The level of the use that applies it (the swing's).</summary>
        public int Level;
        /// <summary>The effect's strength: a percent of its asset's modifiers and damage or healing over time (the level's EffectPowerPercent).</summary>
        public int PowerPercent;
        /// <summary>
        /// The source's physical attack that damage over time counts from: now's, a shot's when it left. 0 for an effect without
        /// it, as a toggle's always is.
        /// </summary>
        public int Attack;
        /// <summary>The same of its magic attack.</summary>
        public int MagicAttack;
        /// <summary>The same of its StatType.HealDealt, read for an effect whose hits heal (EffectBlob.HitsHeal).</summary>
        public int HealDealt;
    }
}
