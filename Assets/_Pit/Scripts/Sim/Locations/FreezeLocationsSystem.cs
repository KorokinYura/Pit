using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Loot;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// Freezes a location no group has been in for SimConfig.FreezeDelayTicks, and thaws one as soon as a group is there, before
    /// its due enemies are made. A group is there while its Group.Location says so, the living and the dead alike. What waits
    /// gets Disabled, so no other query finds it and the physics world leaves it out: no system but this one and EnemySpawnSystem
    /// knows of frozen locations. Loot lies on after the thaw for as long as it had left. A delay of 0 freezes nothing and
    /// thaws whatever is frozen.
    /// </summary>
    [UpdateInGroup(typeof(SimInputGroup), OrderFirst = true)]
    [UpdateBefore(typeof(EnemySpawnSystem))]
    public partial struct FreezeLocationsSystem : ISystem
    {
        private EntityQuery _groups;
        // No enableable component in either, so whole chunks change at once.
        private EntityQuery _awake;
        private EntityQuery _waiting;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _groups = SystemAPI.QueryBuilder().WithAll<Group>().Build();
            _awake = SystemAPI.QueryBuilder().WithAll<LocationId>().WithAny<EnemyUnit, GroundItem, Projectile>().Build();
            _waiting = SystemAPI.QueryBuilder().WithAll<LocationId, Disabled>().WithAny<EnemyUnit, GroundItem, Projectile>()
                .WithOptions(EntityQueryOptions.IncludeDisabledEntities).Build();
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<LocationRegistry>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            uint delay = (uint)SystemAPI.GetSingleton<SimConfig>().FreezeDelayTicks;
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            // Copied: a freeze or a thaw is a structural change, which ends the buffer.
            var entries = SystemAPI.GetSingletonBuffer<LocationEntry>(true).ToNativeArray(Allocator.Temp);
            var groups = _groups.ToComponentDataArray<Group>(Allocator.Temp);
            for (int index = 0; index < entries.Length; index++)
            {
                var location = entries[index].Location;
                // Written only on a change, so a quiet tick moves no change version.
                var rest = SystemAPI.GetComponent<LocationRest>(location);
                bool isFrozen = SystemAPI.IsComponentEnabled<Frozen>(location);
                // With a delay of 0 as if somebody were everywhere: a new bake may set it while locations are frozen.
                if (delay == 0 || IsHeld(location, groups))
                {
                    if (isFrozen)
                    {
                        Thaw(ref state, index, tick - rest.FrozenTick);
                        SystemAPI.SetComponentEnabled<Frozen>(location, false);
                    }

                    if (rest.LeftTick != 0)
                    {
                        rest.LeftTick = 0;
                        SystemAPI.SetComponent(location, rest);
                    }
                }
                else if (!isFrozen && rest.LeftTick == 0)
                {
                    rest.LeftTick = tick;
                    SystemAPI.SetComponent(location, rest);
                }
                else if (!isFrozen && tick - rest.LeftTick >= delay)
                {
                    Freeze(ref state, index);
                    rest.FrozenTick = tick;
                    SystemAPI.SetComponent(location, rest);
                    SystemAPI.SetComponentEnabled<Frozen>(location, true);
                }
            }

            entries.Dispose();
            groups.Dispose();
        }

        private bool IsHeld(Entity location, in NativeArray<Group> groups)
        {
            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i].Location == location)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Played back here, not with the other locations': the query, and so its filter, is read at the playback.</summary>
        private void Freeze(ref SystemState state, int locationIndex)
        {
            var commands = new EntityCommandBuffer(Allocator.Temp);
            _awake.SetSharedComponentFilter(new LocationId { Index = locationIndex });
            commands.AddComponent<Disabled>(_awake, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>As <see cref="Freeze"/>, with the ticks the location stood still added to its loot's time.</summary>
        private void Thaw(ref SystemState state, int locationIndex, uint frozenTicks)
        {
            var place = new LocationId { Index = locationIndex };
            foreach (var item in SystemAPI.Query<RefRW<GroundItem>>().WithAll<Disabled>().WithSharedComponentFilter(place))
            {
                item.ValueRW.DespawnTick += frozenTicks;
            }

            var commands = new EntityCommandBuffer(Allocator.Temp);
            _waiting.SetSharedComponentFilter(place);
            commands.RemoveComponent<Disabled>(_waiting, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
