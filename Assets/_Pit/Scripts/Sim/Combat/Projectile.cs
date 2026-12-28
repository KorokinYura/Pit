using Pit.Sim.Content;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// A shot in flight: SkillImpactSystem launches one per target of a skill with a ProjectileSpeed instead of its hit,
    /// EffectLaunchSystem the shots of an effect, both through <see cref="ProjectileLauncher"/>; ProjectileFlightSystem steers it
    /// after its target and lands the hit, or bursts, when it gets there. Its entity has LocalTransform, PhysicsVelocity,
    /// PhysicsWorldIndex and the shooter's LocationId, but no collider and no mass: physics moves it by its velocity and nothing
    /// touches it. It is no unit (no PersistentId, Team or Health) and is not saved.
    /// </summary>
    public struct Projectile : IComponentData
    {
        /// <summary>
        /// The unit it flies to, the only one it hits without an area. Entity.Null for a shot at a place, and once the unit is lost
        /// (dead, gone, or fallen since the launch), before the launch too (Swing.FollowsTarget): a skill's projectile then flies on
        /// to <see cref="TargetPlace"/> and never turns back to it.
        /// </summary>
        public Entity Target;
        /// <summary>The target's PersistentId, taken at the launch: a lost target has none any more; 0 for a shot that left for a place.</summary>
        public ulong TargetId;
        /// <summary>World position of the target's center when the flight last looked at it, or the place it was shot at.</summary>
        public float2 TargetPlace;
        /// <summary>The shooter, which may be dead, gone or destroyed by now.</summary>
        public Entity Source;
        /// <summary>The shooter's side, whose opponents a burst hits.</summary>
        public TeamKind SourceTeam;
        public ContentId SkillId;
        /// <summary>The level the use counts at (Swing.Level).</summary>
        public int Level;
        /// <summary>The shooter's final stats when it left; the target's defense counts at the arrival.</summary>
        public StatBlock SourceStats;
        /// <summary>The shooter's crit chance (x) and power (y) for this attack when it left (CombatRules.CritOf).</summary>
        public int2 Crit;
        /// <summary>The part of the shooter's attack its damage counts (HitOrigin.AttackShare).</summary>
        public int AttackShare;
        /// <summary>
        /// It bursts where it lands and hits every opponent of <see cref="SourceTeam"/> whose edge is within this distance of
        /// there, in tiles; 0: it hits its target alone. Fixed at the launch.
        /// </summary>
        public float AreaRadius;
        /// <summary>Swing.EffectUpgradeId of the use.</summary>
        public ContentId EffectUpgradeId;
        public uint LaunchTick;
        /// <summary>
        /// The shooter's PersistentId, kept because the shooter may be destroyed: after <see cref="LaunchTick"/> and before
        /// <see cref="TargetId"/> and <see cref="SkillId"/> the order projectiles are handled in. No two in flight share all four:
        /// one hit of a swing launches at most one projectile at a target, two hits of a unit never land in one tick, and what an
        /// effect launches is a skill that nobody uses by itself, one shot a tick.
        /// </summary>
        public ulong SourceId;
        /// <summary>
        /// The step it flies now was to end on its target's center (or a lost one's place), so it arrives at the next look
        /// wherever the target has moved in that same step: a target whose own step is longer than its body would outrun it for
        /// ever otherwise.
        /// </summary>
        public bool LastStep;
    }
}
