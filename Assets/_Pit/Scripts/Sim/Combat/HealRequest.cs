using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>Request to restore <see cref="Amount"/> health to <see cref="Target"/>, capped at its MaxHp; applied before damage.</summary>
    public struct HealRequest : IComponentData
    {
        public Entity Target;
        public Entity Source;
        /// <summary>In hundredths of a point (StatRules.Point).</summary>
        public int Amount;
        /// <summary>The effect whose healing over time this is (EffectTickSystem); none for any other heal.</summary>
        public ContentId EffectId;
    }
}
