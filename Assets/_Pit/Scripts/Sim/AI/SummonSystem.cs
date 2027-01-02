using System.Collections.Generic;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Makes the enemies that others called (SummonRequest) in the tick before: each at the center of a free cell of its own that
    /// a way leads to from the caller, a random one as far from it as the skill says (SimRandom), and where too few are
    /// free there, on the free ones nearest to the caller; with no free cell left the rest don't come. A living unit, a body or
    /// another called one holds a cell. They have no spawn slot, so nobody comes again in their place, and go for the caller's
    /// target as if it had attacked them (LastAttacker); without one that still lives they come calm. A caller that died
    /// meanwhile, or whose run ended, calls nobody. Callers by PersistentId, so the rolls are deterministic.
    /// </summary>
    [UpdateInGroup(typeof(SimInputGroup))]
    [UpdateAfter(typeof(EnemySpawnSystem))]
    [UpdateBefore(typeof(EnemyDecisionSystem))]
    public partial struct SummonSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityQuery _units;
        private EntityQuery _bodies;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SummonRequest>().Build();
            _units = SystemAPI.QueryBuilder().WithAll<Team, LocalTransform, LocationId>().WithDisabled<Dead>().Build();
            _bodies = SystemAPI.QueryBuilder().WithAll<FallenBody, LocalTransform, LocationId>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<SimClock>();
            state.RequireForUpdate<LocationRegistry>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<ColliderLibrary>();
            state.RequireForUpdate<PersistentIdAllocator>();
            state.RequireForUpdate<SimRandom>();
            state.RequireForUpdate<StatRules>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread reads of bodies.
            state.CompleteDependency();
            uint landedTick = SystemAPI.GetSingleton<SimClock>().Tick - 1;
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var registry = new LocationLookup(SystemAPI.GetSingletonBuffer<LocationEntry>(true));
            var colliders = new ColliderLibraryEditor(SystemAPI.GetSingletonBuffer<ColliderLibraryEntry>());
            var statRules = SystemAPI.GetSingleton<StatRules>();
            ref var persistentIds = ref SystemAPI.GetSingletonRW<PersistentIdAllocator>().ValueRW;
            ref var random = ref SystemAPI.GetSingletonRW<SimRandom>().ValueRW;
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var living = new LivingUnits(SystemAPI.GetComponentLookup<Team>(true), SystemAPI.GetComponentLookup<Dead>(true), state.EntityManager);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var units = new UnitFactory(commands);
            // (location, cell) pairs that somebody stands or lies on, or was called to in this tick.
            var held = new NativeHashSet<int3>(64, Allocator.Temp);
            var cells = new NativeList<int2>(ContentBlobBuilder.MaxSummonCount, Allocator.Temp);

            var requests = CollectFromLiving(living);
            requests.Sort(new CallerOrder(new PersistentIdComparer(SystemAPI.GetComponentLookup<PersistentId>(true))));
            for (int r = 0; r < requests.Length; r++)
            {
                var caller = requests[r].Caller;
                var filter = state.EntityManager.GetSharedComponent<LocationId>(caller);
                var location = SystemAPI.GetComponent<Location>(registry.GetLocation(filter.Index));
                var map = new NavGridView(content, location.ContentIndex, location.Origin);
                Hold(_units, filter, map, ref held);
                Hold(_bodies, filter, map, ref held);
                PickCells(SystemAPI.GetComponent<LocalTransform>(caller).Position.xy, requests[r], location.Index, map, ref held, ref random, ref cells);

                var target = SystemAPI.GetComponent<EnemyTarget>(caller).Value;
                bool hasTarget = living.IsStillAliveInLocationOf(target, caller, landedTick, fallen);
                ref var enemy = ref content.Value.Enemies[content.Value.FindEnemy(requests[r].EnemyId)];
                var collider = colliders.GetUnitSphere(enemy.BodyRadius, TeamKind.Enemies, passesUnits: false);
                for (int i = 0; i < cells.Length; i++)
                {
                    var unit = units.CreateEnemy(ref enemy, statRules, location.Index, -1, map.ToWorld(cells[i]), persistentIds.Allocate(), collider);
                    if (hasTarget)
                    {
                        // Dated back to the howl: an attack of this tick would call their clan (CallForHelpSystem).
                        commands.SetComponent(unit, new LastAttacker { Unit = target, Tick = landedTick });
                    }
                }
            }

            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            requests.Dispose();
            cells.Dispose();
            held.Dispose();
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private NativeList<SummonRequest> CollectFromLiving(in LivingUnits living)
        {
            var all = _requests.ToComponentDataArray<SummonRequest>(Allocator.Temp);
            var requests = new NativeList<SummonRequest>(all.Length, Allocator.Temp);
            for (int i = 0; i < all.Length; i++)
            {
                if (living.IsAlive(all[i].Caller))
                {
                    requests.Add(all[i]);
                }
            }

            all.Dispose();
            return requests;
        }

        /// <summary>Marks the cells under everything the query finds in the location.</summary>
        private void Hold(EntityQuery query, LocationId location, in NavGridView map, ref NativeHashSet<int3> held)
        {
            query.SetSharedComponentFilter(location);
            var transforms = query.ToComponentDataArray<LocalTransform>(Allocator.Temp);
            for (int i = 0; i < transforms.Length; i++)
            {
                held.Add(new int3(location.Index, map.ToCell(transforms[i].Position.xy)));
            }

            transforms.Dispose();
            query.ResetFilter();
        }

        /// <summary>Fills the list with a free cell for each called one, as long as there are any, and holds them.</summary>
        private void PickCells(float2 caller, in SummonRequest request, int locationIndex, in NavGridView map, ref NativeHashSet<int3> held, ref SimRandom random, ref NativeList<int2> cells)
        {
            cells.Clear();
            if (!map.TryFindWalkableCellNear(map.ToCell(caller), out var start))
            {
                return;
            }

            var around = new NativeList<int2>(Allocator.Temp);
            var first = math.max(map.ToCell(caller - request.MaxDistance), 0);
            var last = math.min(map.ToCell(caller + request.MaxDistance), map.Size - 1);
            for (int y = first.y; y <= last.y; y++)
            {
                for (int x = first.x; x <= last.x; x++)
                {
                    var cell = new int2(x, y);
                    float distance = math.distance(map.ToWorld(cell), caller);
                    if (distance >= request.MinDistance && distance <= request.MaxDistance && IsFree(cell, start, locationIndex, map, held))
                    {
                        around.Add(cell);
                    }
                }
            }

            while (cells.Length < request.Count && around.Length > 0)
            {
                int pick = around.Length == 1 ? 0 : random.Value.NextInt(0, around.Length);
                cells.Add(around[pick]);
                held.Add(new int3(locationIndex, around[pick]));
                around.RemoveAt(pick);
            }

            around.Dispose();
            while (cells.Length < request.Count && TryFindNearestFree(caller, start, locationIndex, map, held, out var nearest))
            {
                cells.Add(nearest);
                held.Add(new int3(locationIndex, nearest));
            }
        }

        /// <summary>Of equally near ones the first, row by row.</summary>
        private bool TryFindNearestFree(float2 caller, int2 start, int locationIndex, in NavGridView map, in NativeHashSet<int3> held, out int2 nearest)
        {
            nearest = default;
            float shortest = float.MaxValue;
            for (int y = 0; y < map.Size.y; y++)
            {
                for (int x = 0; x < map.Size.x; x++)
                {
                    var cell = new int2(x, y);
                    float distance = math.distancesq(map.ToWorld(cell), caller);
                    if (distance < shortest && IsFree(cell, start, locationIndex, map, held))
                    {
                        shortest = distance;
                        nearest = cell;
                    }
                }
            }

            return shortest < float.MaxValue;
        }

        private bool IsFree(int2 cell, int2 start, int locationIndex, in NavGridView map, in NativeHashSet<int3> held)
        {
            return map.AreConnected(start, cell) && !held.Contains(new int3(locationIndex, cell));
        }

        /// <summary>By the caller's PersistentId; a caller has one request at most, as one use lands in a tick.</summary>
        private struct CallerOrder : IComparer<SummonRequest>
        {
            private PersistentIdComparer _callers;

            public CallerOrder(PersistentIdComparer callers)
            {
                _callers = callers;
            }

            public int Compare(SummonRequest a, SummonRequest b)
            {
                return _callers.Compare(a.Caller, b.Caller);
            }
        }
    }
}
