using System;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// Sets a character's AutoAttack, anywhere. A non-character is rejected. Requests are applied by character
    /// PersistentId, then value, so of several for one character in one tick switching it on wins.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SetBasicAttackUseSystem))]
    public partial struct SetAutoAttackSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SetAutoAttackRequest>().Build();
            state.RequireForUpdate(_requests);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread component writes.
            state.CompleteDependency();
            var settings = SystemAPI.GetComponentLookup<AutoAttack>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                if (!settings.HasComponent(request.Character))
                {
                    rejections.Reject("Only a character has an auto-attack setting.");
                    continue;
                }

                settings[request.Character] = new AutoAttack { IsOn = request.IsOn };
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<SetAutoAttackRequest>(Allocator.Temp);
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
            public SetAutoAttackRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                return order != 0 ? order : Request.IsOn.CompareTo(other.Request.IsOn);
            }
        }
    }
}
