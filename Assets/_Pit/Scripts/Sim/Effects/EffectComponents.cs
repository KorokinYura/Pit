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
        /// <summary>The effect's strength: a percent of its asset's modifiers and damage per second (the level's EffectPowerPercent).</summary>
        public int PowerPercent;
    }
}
