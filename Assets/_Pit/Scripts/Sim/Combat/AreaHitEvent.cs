using Pit.Sim.Content;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Event (with SimEvent) for one area hit that landed, also when it hurt nobody; the damage it dealt comes as its
    /// targets' own HitEvents.
    /// </summary>
    public struct AreaHitEvent : IComponentData
    {
        /// <summary>The unit whose skill it is; a burst's may be dead, gone or destroyed by now.</summary>
        public Entity Source;
        public ContentId SkillId;
        public int LocationIndex;
        /// <summary>
        /// World position of the area's middle: the user's for EnemiesAround and EnemiesInCone (the cone's tip), else the target's,
        /// the place where a burst's lost target last was, or the place the player aimed at.
        /// </summary>
        public float2 Position;
        /// <summary>The way a cone points, a unit vector along the ground; zero for a round area.</summary>
        public float2 Direction;
        /// <summary>A projectile burst there, as HitEvent.IsShot; else a swing landed it.</summary>
        public bool IsShot;
    }
}
