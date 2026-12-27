using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Raises fallen characters where their bodies lie, in two steps. A <see cref="ReviveRequest"/> for a body that still lies
    /// starts the rise: the body gets its RiseTick, SimConfig.RiseTicks from now, and a <see cref="RiseEvent"/> tells of it. A
    /// body whose RiseTick has come becomes its character's unit in that place, its home at the entry, with the request's
    /// percent of its max health and mana (CombatRules.CalculateRiseShare); it is on its way back to its group (Rejoining),
    /// which ends in the same tick when it stands near it (RejoinArrivalSystem). Its Fallen keeps the tick of the fall.
    /// Until it stands the character is fallen for every rule, so what ends a fall ends the rise with the body: Rejoin and Recall
    /// run before this system and win a tie. A request whose character is no longer fallen, or already gets up, is dropped
    /// without a word: that cast was wasted. Requests are handled by the character's PersistentId, the higher percent first;
    /// the characters that stand up, by PersistentId. Runs before every later command of the tick, as Rejoin does.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(RejoinGroupSystem))]
    [UpdateBefore(typeof(ObserveGroupSystem))]
    public partial struct ReviveSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _bodies;
        private EntityArchetype _riseArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<ReviveRequest>().Build();
            _bodies = SystemAPI.QueryBuilder().WithAll<FallenBody, LocalTransform, LocationId>().Build();
            // Either of the two is work: a request left waiting without any body would raise its character's next one.
            state.RequireForUpdate(SystemAPI.QueryBuilder().WithAny<ReviveRequest, FallenBody>().Build());
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<SimConfig>();
            state.RequireForUpdate<CombatRules>();
            state.RequireForUpdate<MovementRules>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibrary>();
            state.RequireForUpdate<LocationRegistry>();
            Span<ComponentType> rise = stackalloc ComponentType[] { ComponentType.ReadWrite<RiseEvent>(), ComponentType.ReadWrite<SimEvent>() };
            _riseArchetype = state.EntityManager.CreateArchetype(rise);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            uint tick = SystemAPI.GetSingleton<SimClock>().Tick;
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var standing = CollectStanding(tick, persistentIds);
            bool hasRequests = !_requests.IsEmpty;
            if (!hasRequests && standing.Length == 0)
            {
                standing.Dispose();
                return;
            }

            // Main-thread reads of transforms and final stats; physics and the stat recalculation job write them.
            state.CompleteDependency();
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var bodies = SystemAPI.GetComponentLookup<FallenBody>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            if (hasRequests)
            {
                StartRises(ref state, tick + (uint)SystemAPI.GetSingleton<SimConfig>().RiseTicks, fallen, persistentIds, transforms, bodies, commands);
                commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            }

            var finalStats = SystemAPI.GetComponentLookup<FinalStats>(true);
            var formation = new EntryFormation(
                SystemAPI.GetSingleton<ContentDatabase>().Blob,
                new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>()),
                new UnitFactory(commands),
                SystemAPI.GetComponentLookup<Character>(true),
                finalStats,
                SystemAPI.GetSingleton<MovementRules>().FormationGap);
            var fallenMembers = new FallenMembers(commands, fallen);
            var rules = SystemAPI.GetSingleton<CombatRules>();
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var locations = SystemAPI.GetComponentLookup<Location>(true);
            for (int i = 0; i < standing.Length; i++)
            {
                var character = standing[i];
                var body = fallen[character].Body;
                int percent = bodies[body].RisePercent;
                int locationIndex = state.EntityManager.GetSharedComponent<LocationId>(body).Index;
                var stats = finalStats[character].Value;
                int health = rules.CalculateRiseShare(stats.MaxHp, percent, atLeast: StatRules.Point);
                int mana = rules.CalculateRiseShare(stats.MaxMana, percent, atLeast: 0);
                formation.PlaceOne(character, locations[registry.GetLocation(locationIndex)], transforms[body].Position.xy, health, mana);
                fallenMembers.Raise(character);
                commands.SetComponentEnabled<Rejoining>(character, true);
            }

            standing.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>The tick's requests: each body that still lies begins to get up; written in place, so a second request finds it rising.</summary>
        private void StartRises(ref SystemState state, uint riseTick, in ComponentLookup<Fallen> fallen, in ComponentLookup<PersistentId> persistentIds, in ComponentLookup<LocalTransform> transforms, ComponentLookup<FallenBody> bodies, EntityCommandBuffer commands)
        {
            var requests = _requests.ToComponentDataArray<ReviveRequest>(Allocator.Temp);
            var keys = new NativeArray<ReviveKey>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                keys[i] = new ReviveKey { CharacterId = persistentIds[requests[i].Character].Value, Percent = requests[i].Percent, Index = i };
            }

            keys.Sort();
            for (int k = 0; k < keys.Length; k++)
            {
                var request = requests[keys[k].Index];
                if (!fallen.IsComponentEnabled(request.Character))
                {
                    continue;
                }

                var body = fallen[request.Character].Body;
                if (!bodies.TryGetComponent(body, out var lying) || lying.IsRising)
                {
                    continue;
                }

                lying.RiseTick = riseTick;
                lying.RisePercent = request.Percent;
                bodies[body] = lying;
                commands.SetComponent(commands.CreateEntity(_riseArchetype), new RiseEvent
                {
                    Character = request.Character,
                    LocationIndex = state.EntityManager.GetSharedComponent<LocationId>(body).Index,
                    Position = transforms[body].Position.xy,
                });
            }

            requests.Dispose();
            keys.Dispose();
        }

        /// <summary>The characters whose bodies stand up in this tick, by PersistentId.</summary>
        private NativeList<Entity> CollectStanding(uint tick, in ComponentLookup<PersistentId> persistentIds)
        {
            var bodies = _bodies.ToComponentDataArray<FallenBody>(Allocator.Temp);
            var standing = new NativeList<Entity>(bodies.Length, Allocator.Temp);
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i].IsRising && bodies[i].RiseTick <= tick)
                {
                    standing.Add(bodies[i].Character);
                }
            }

            bodies.Dispose();
            standing.Sort(new PersistentIdComparer(persistentIds));
            return standing;
        }

        /// <summary>
        /// The order of the tick's requests: by character, then the higher percent; two alike are the same request, so their
        /// place in memory decides nothing.
        /// </summary>
        private struct ReviveKey : IComparable<ReviveKey>
        {
            public ulong CharacterId;
            public int Percent;
            public int Index;

            public int CompareTo(ReviveKey other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                return order != 0 ? order : other.Percent.CompareTo(Percent);
            }
        }
    }
}
