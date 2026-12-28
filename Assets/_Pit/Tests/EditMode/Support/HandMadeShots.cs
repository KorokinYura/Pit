using System.Linq;
using Pit.Sim.Combat;
using Pit.Sim.Locations;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>Puts a projectile that nobody shot into the air, as the simulation's own launcher makes it, and gives its entity.</summary>
    public sealed class HandMadeShots
    {
        private readonly EntityManager _entities;
        private readonly ProjectileLauncher _launcher;

        public HandMadeShots(EntityManager entities)
        {
            _entities = entities;
            _launcher = new ProjectileLauncher(entities);
        }

        /// <param name="from">World position.</param>
        public Entity Launch(in Projectile projectile, float3 from, LocationId location)
        {
            using var query = _entities.CreateEntityQuery(ComponentType.ReadOnly<Projectile>());
            var before = query.ToEntityArray(Allocator.Temp).ToArray();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            _launcher.Launch(projectile, from, location, ref commands);
            commands.Playback(_entities);
            commands.Dispose();
            return query.ToEntityArray(Allocator.Temp).ToArray().Except(before).Single();
        }
    }
}
