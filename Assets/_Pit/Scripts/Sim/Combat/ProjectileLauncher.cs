using System;
using Pit.Sim.Locations;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// The one way a projectile comes into a location, for whoever shoots (SkillImpactSystem a swing's shot, EffectLaunchSystem an
    /// effect's): an entity of what a flight needs (<see cref="Projectile"/>), made in one structural change. A system creates it
    /// in OnCreate.
    /// </summary>
    public readonly struct ProjectileLauncher
    {
        private readonly EntityArchetype _archetype;

        public ProjectileLauncher(EntityManager entities)
        {
            // No collider and no mass: physics moves the body by its velocity and nothing touches it.
            Span<ComponentType> types = stackalloc ComponentType[]
            {
                ComponentType.ReadWrite<Projectile>(),
                ComponentType.ReadWrite<LocalTransform>(),
                ComponentType.ReadWrite<PhysicsVelocity>(),
                ComponentType.ReadWrite<PhysicsWorldIndex>(),
                ComponentType.ReadWrite<LocationId>(),
            };
            _archetype = entities.CreateArchetype(types);
        }

        /// <param name="from">The world position it leaves from; it stands there until ProjectileFlightSystem gives it its way.</param>
        public void Launch(in Projectile projectile, float3 from, LocationId location, ref EntityCommandBuffer commands)
        {
            var entity = commands.CreateEntity(_archetype);
            commands.SetComponent(entity, projectile);
            commands.SetComponent(entity, LocalTransform.FromPosition(from));
            commands.SetSharedComponent(entity, location);
        }
    }
}
