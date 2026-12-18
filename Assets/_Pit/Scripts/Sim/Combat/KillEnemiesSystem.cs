#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using Pit.Sim.AI;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// A test tool, only in the editor and development builds: kills every living enemy of the location a group is in, as
    /// damage of the health each has now, so ApplyDamageSystem, DeathSystem and the reward group handle the kills later in
    /// this tick as they do a fight's (hit numbers, credit, loot, quest progress, respawn timers). The killer is the
    /// damage's source only while it is alive in that location, as for damage over time (EffectTickSystem); otherwise
    /// nobody is credited. Rejected: a missing group, one in the hub, a location with no living enemy, and a second request
    /// for a group this tick. Requests are handled in group PersistentId order, then by killer (KillKey).
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(GiveXpSystem))]
    [UpdateBefore(typeof(ManualCommandSystem))]
    public partial struct KillEnemiesSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _livingEnemies;
        private EntityArchetype _damageArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<KillEnemiesRequest>().Build();
            _livingEnemies = SystemAPI.QueryBuilder().WithAll<EnemyUnit, Health, LocationId>().WithDisabled<Dead>().Build();
            state.RequireForUpdate(_requests);
            // A request entity is created with its archetype: one structural change instead of two.
            Span<ComponentType> damage = stackalloc ComponentType[1];
            damage[0] = ComponentType.ReadWrite<DamageRequest>();
            _damageArchetype = state.EntityManager.CreateArchetype(damage);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = _requests.ToComponentDataArray<KillEnemiesRequest>(Allocator.Temp);
            var keys = new NativeArray<KillKey>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                keys[i] = new KillKey(requests[i], i, persistentIds);
            }

            keys.Sort();
            // The enemies still live after a request of this tick: their damage is applied in SimResolveGroup.
            var handled = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            for (int k = 0; k < keys.Length; k++)
            {
                var request = requests[keys[k].GroupKey.Index];
                if (!groups.HasComponent(request.Group))
                {
                    rejections.Reject("Group does not exist.");
                    continue;
                }

                if (handled.Contains(request.Group))
                {
                    rejections.Reject("The enemies were already killed this tick.");
                    continue;
                }

                var locationEntity = groups[request.Group].Location;
                if (!locations.HasComponent(locationEntity))
                {
                    rejections.Reject(TestToolRefusals.GroupInVillage);
                    continue;
                }

                int locationIndex = locations[locationEntity].Index;
                var killer = living.IsAliveIn(request.Killer, locationIndex) ? request.Killer : Entity.Null;
                if (!TryKillEnemiesIn(locationIndex, killer, commands))
                {
                    rejections.Reject("No enemies to kill.");
                    continue;
                }

                handled.Add(request.Group);
            }

            requests.Dispose();
            keys.Dispose();
            handled.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Requests the lethal damage of every living enemy of the location (alive as ApplyDamageSystem has it: health left
        /// and not Dead); false when there is none. ApplyDamageSystem orders the requests by their content.
        /// </summary>
        private bool TryKillEnemiesIn(int locationIndex, Entity killer, EntityCommandBuffer commands)
        {
            _livingEnemies.SetSharedComponentFilter(new LocationId { Index = locationIndex });
            var enemies = _livingEnemies.ToEntityArray(Allocator.Temp);
            var healths = _livingEnemies.ToComponentDataArray<Health>(Allocator.Temp);
            bool hasLiving = false;
            for (int i = 0; i < enemies.Length; i++)
            {
                int health = healths[i].Current;
                if (health <= 0)
                {
                    continue;
                }

                hasLiving = true;
                var damage = commands.CreateEntity(_damageArchetype);
                commands.SetComponent(damage, new DamageRequest { Target = enemies[i], Source = killer, Amount = health });
            }

            enemies.Dispose();
            healths.Dispose();
            return hasLiving;
        }

        /// <summary>
        /// The order of the tick's requests: by group, then by the killer's PersistentId; a request without a killer comes
        /// after every one with it, as sourceless damage does.
        /// </summary>
        private struct KillKey : IComparable<KillKey>
        {
            public GroupRequestKey GroupKey;
            public ulong KillerId;

            public KillKey(in KillEnemiesRequest request, int index, ComponentLookup<PersistentId> persistentIds)
            {
                GroupKey = new GroupRequestKey(request.Group, 0, index, persistentIds);
                KillerId = persistentIds.HasComponent(request.Killer) ? persistentIds[request.Killer].Value : ulong.MaxValue;
            }

            public int CompareTo(KillKey other)
            {
                int order = GroupKey.CompareTo(other.GroupKey);
                return order != 0 ? order : KillerId.CompareTo(other.KillerId);
            }
        }
    }
}
#endif
