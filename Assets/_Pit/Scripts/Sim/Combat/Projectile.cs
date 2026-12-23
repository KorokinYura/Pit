using Pit.Sim.Content;
using Pit.Sim.Stats;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// A shot in flight: SkillImpactSystem launches one per target of a skill with a ProjectileSpeed instead of its hit,
    /// ProjectileFlightSystem steers it after its target and lands the hit when it gets there. Its entity has
    /// LocalTransform, PhysicsVelocity, PhysicsWorldIndex and the shooter's LocationId, but no collider and no mass: physics
    /// moves it by its velocity and nothing touches it. It is no unit (no PersistentId, Team or Health) and is not saved.
    /// </summary>
    public struct Projectile : IComponentData
    {
        /// <summary>The one unit it flies to and can hit.</summary>
        public Entity Target;
        /// <summary>The shooter, which may be dead, gone or destroyed by now.</summary>
        public Entity Source;
        public ContentId SkillId;
        /// <summary>The level the use counts at (Swing.Level).</summary>
        public int Level;
        /// <summary>The shooter's final stats when it left; the target's defense counts at the arrival.</summary>
        public StatBlock SourceStats;
        /// <summary>The shooter's crit chance (x) and power (y) for this attack when it left (CombatRules.CritOf).</summary>
        public int2 Crit;
        public uint LaunchTick;
        /// <summary>
        /// The shooter's PersistentId, kept because the shooter may be destroyed: after <see cref="LaunchTick"/> and before
        /// the target's PersistentId the order projectiles are handled in. No two in flight share all three: a unit lands
        /// one swing a tick, and one swing never launches two projectiles at one target.
        /// </summary>
        public ulong SourceId;
        /// <summary>
        /// The step it flies now was to end on its target's center, so it arrives at the next look wherever the target has
        /// moved in that same step: a target whose own step is longer than its body would outrun it for ever otherwise.
        /// </summary>
        public bool LastStep;
    }
}
