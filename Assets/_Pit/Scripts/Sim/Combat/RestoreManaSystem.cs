using System;
using Pit.Sim.Core;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Gives living targets the mana the tick's skills restore, up to their MaxMana (RegenRules.Restore). A target without
    /// Mana (an enemy), a dead one and an amount below 1 get nothing. Runs with the tick's heals: after the stat
    /// recalculation, so the maximum is this tick's, and before the damage and the deaths. Each request that restored at
    /// least a point emits a ManaEvent (with SimEvent). Requests are destroyed.
    /// </summary>
    [UpdateInGroup(typeof(SimResolveGroup))]
    [UpdateAfter(typeof(RecalculateStatsSystem))]
    [UpdateBefore(typeof(ApplyDamageSystem))]
    public partial struct RestoreManaSystem : ISystem
    {
        private EntityQuery _requests;
        private EntityArchetype _eventArchetype;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<RestoreManaRequest>().Build();
            // An event entity is created with its whole archetype: one structural change instead of three.
            Span<ComponentType> manaEvent = stackalloc ComponentType[] { ComponentType.ReadWrite<ManaEvent>(), ComponentType.ReadWrite<SimEvent>() };
            _eventArchetype = state.EntityManager.CreateArchetype(manaEvent);
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<RegenRules>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // RecalculateStatsSystem's job writes Mana earlier in this tick.
            state.CompleteDependency();
            var rules = SystemAPI.GetSingleton<RegenRules>();
            var manas = SystemAPI.GetComponentLookup<Mana>();
            var finalStats = SystemAPI.GetComponentLookup<FinalStats>(true);
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var target = requests[i].Target;
                bool isAlive = dead.HasComponent(target) && !dead.IsComponentEnabled(target);
                if (requests[i].Amount <= 0 || !isAlive || !manas.HasComponent(target) || !finalStats.HasComponent(target))
                {
                    continue;
                }

                var mana = manas[target];
                var restored = rules.Restore(mana, requests[i].Amount, finalStats[target].Value.MaxMana);
                if (restored.Current <= mana.Current)
                {
                    continue;
                }

                manas[target] = restored;
                var place = new EventPlace(target, state.EntityManager, transforms);
                var manaEvent = commands.CreateEntity(_eventArchetype);
                commands.SetComponent(manaEvent, new ManaEvent
                {
                    Target = target,
                    Amount = restored.Current - mana.Current,
                    LocationIndex = place.LocationIndex,
                    Position = place.Position,
                });
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Requests by target PersistentId, then amount: an order that depends only on their content, never on entity indices
        /// (guidelines/requests.md). The sum is the same in any order; the events' amounts are not.
        /// </summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<RestoreManaRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var target = requests[i].Target;
                ordered[i] = new OrderedRequest
                {
                    TargetId = persistentIds.HasComponent(target) ? persistentIds[target].Value : 0,
                    Target = target,
                    Amount = requests[i].Amount,
                };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public ulong TargetId;
            public Entity Target;
            public int Amount;

            public int CompareTo(OrderedRequest other)
            {
                int order = TargetId.CompareTo(other.TargetId);
                return order != 0 ? order : Amount.CompareTo(other.Amount);
            }
        }
    }
}
