using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// A charge in progress (enabled): UnitMovementSystem runs the unit straight at the target, and ChargeSystem, the only one
    /// that ends it, starts its blow on arrival. Whoever has it starts nothing new (BusyUnits). On characters only.
    /// </summary>
    public struct Charge : IComponentData, IEnableableComponent
    {
        public Entity Target;
        public ContentId SkillId;
        /// <summary>The skill's level when it started: its blow's (Swing.Level).</summary>
        public int Level;
        /// <summary>The tick in which it gives up, wherever the target is.</summary>
        public uint EndTick;
        /// <summary>
        /// Something broke it off (ActionBreaker): it moves nobody and holds nobody busy any more, and ChargeSystem ends it in its
        /// next update.
        /// </summary>
        public bool IsCancelled;
    }
}
