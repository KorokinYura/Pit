using System;
using Pit.Sim.Core;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Subtracts requested damage from living targets (never below 0) and remembers who dealt it, so the kill can be
    /// credited. Requests are handled in a stable order (see OrderRequests); once a target's health reaches 0, later
    /// requests are ignored, so the killing blow keeps the credit. Amounts below 1 are not damage and are ignored.
    /// Requests are destroyed.
    /// </summary>
    [UpdateInGroup(typeof(SimResolveGroup))]
    [UpdateAfter(typeof(RecalculateStatsSystem))]
    public partial struct ApplyDamageSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<DamageRequest>().Build();
            state.RequireForUpdate(_requests);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // RecalculateStatsSystem's job writes Health earlier in this tick.
            state.CompleteDependency();
            var healths = SystemAPI.GetComponentLookup<Health>();
            var lastDamagedBy = SystemAPI.GetComponentLookup<LastDamagedBy>();
            var dead = SystemAPI.GetComponentLookup<Dead>(true);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var target = request.Target;
                if (request.Amount <= 0 || !IsAlive(target, healths, dead) || !lastDamagedBy.HasComponent(target))
                {
                    continue;
                }

                healths[target] = new Health { Current = math.max(0, healths[target].Current - request.Amount) };
                lastDamagedBy[target] = new LastDamagedBy { Source = request.Source };
            }

            requests.Dispose();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Has health left and is not marked Dead (DeathSystem marks it later in the tick).</summary>
        private bool IsAlive(Entity target, ComponentLookup<Health> healths, ComponentLookup<Dead> dead)
        {
            return healths.HasComponent(target) && healths[target].Current > 0
                && dead.HasComponent(target) && !dead.IsComponentEnabled(target);
        }

        /// <summary>
        /// Requests in an order that depends only on their content (target, source, amount), never on entity indices,
        /// which are reused and would let unrelated entity churn change who gets the kill. Sources without a PersistentId
        /// (none, or already destroyed) share id 0; their relative order is not defined.
        /// </summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<DamageRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                ordered[i] = new OrderedRequest
                {
                    TargetId = persistentIds.HasComponent(request.Target) ? persistentIds[request.Target].Value : 0,
                    SourceId = persistentIds.HasComponent(request.Source) ? persistentIds[request.Source].Value : 0,
                    Request = request,
                };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public ulong TargetId;
            public ulong SourceId;
            public DamageRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = TargetId.CompareTo(other.TargetId);
                if (order == 0)
                {
                    order = SourceId.CompareTo(other.SourceId);
                }

                return order != 0 ? order : Request.Amount.CompareTo(other.Request.Amount);
            }
        }
    }
}
