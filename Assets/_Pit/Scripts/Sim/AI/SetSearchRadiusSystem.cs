using System;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Sets a character's SearchRadius, anywhere, clamped to DecisionRules.MinSearchRadius…MaxSearchRadius. A
    /// non-character or a value that is not a number is rejected. Requests are applied by character PersistentId, then
    /// value, so the largest of several for one character wins. One made smaller ends the chase of a target the character
    /// remembers.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SetThresholdSystem))]
    public partial struct SetSearchRadiusSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SetSearchRadiusRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<DecisionRules>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread component writes.
            state.CompleteDependency();
            var rules = SystemAPI.GetSingleton<DecisionRules>();
            var radii = SystemAPI.GetComponentLookup<SearchRadius>();
            var chased = SystemAPI.GetComponentLookup<ChasedTarget>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                if (!radii.HasComponent(request.Character))
                {
                    rejections.Reject("Only a character has a search distance.");
                    continue;
                }

                if (math.isnan(request.Value))
                {
                    rejections.Reject("The search distance must be a number.");
                    continue;
                }

                if (i + 1 < requests.Length && requests[i + 1].Request.Character == request.Character)
                {
                    // The last one of a character is the largest: only that is set, and compared with what was.
                    continue;
                }

                float radius = math.clamp(request.Value, rules.MinSearchRadius, rules.MaxSearchRadius);
                // In the hub, or dead, it is no unit and remembers nobody.
                if (radius < radii[request.Character].Value && chased.HasComponent(request.Character))
                {
                    chased[request.Character] = default;
                }

                radii[request.Character] = new SearchRadius { Value = radius };
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<SetSearchRadiusRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedRequest>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                ordered[i] = new OrderedRequest
                {
                    CharacterId = persistentIds.HasComponent(request.Character) ? persistentIds[request.Character].Value : 0,
                    Request = request,
                };
            }

            requests.Dispose();
            ordered.Sort();
            return ordered;
        }

        private struct OrderedRequest : IComparable<OrderedRequest>
        {
            public ulong CharacterId;
            public SetSearchRadiusRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                return order != 0 ? order : Request.Value.CompareTo(other.Request.Value);
            }
        }
    }
}
