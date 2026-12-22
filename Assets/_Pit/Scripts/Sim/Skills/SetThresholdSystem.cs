using System;
using Pit.Sim.Core;
using Pit.Sim.Crafting;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// Sets a character's HealThreshold or ManaThreshold, anywhere. A non-character or a percent outside 0…100 is rejected.
    /// Requests are applied by character PersistentId, then kind, then percent, so the highest of several for one threshold
    /// wins.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(CraftItemSystem))]
    public partial struct SetThresholdSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SetThresholdRequest>().Build();
            state.RequireForUpdate(_requests);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread component writes.
            state.CompleteDependency();
            var heals = SystemAPI.GetComponentLookup<HealThreshold>();
            var manas = SystemAPI.GetComponentLookup<ManaThreshold>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                bool isInRange = request.Percent >= 0 && request.Percent <= 100;
                switch (request.Kind)
                {
                    case ThresholdKind.Heal when !heals.HasComponent(request.Character):
                        rejections.Reject("Only a character has a heal threshold.");
                        break;

                    case ThresholdKind.Heal when !isInRange:
                        rejections.Reject("The heal threshold must be 0…100.");
                        break;

                    case ThresholdKind.Heal:
                        heals[request.Character] = new HealThreshold { Percent = request.Percent };
                        break;

                    case ThresholdKind.Mana when !manas.HasComponent(request.Character):
                        rejections.Reject("Only a character has a mana threshold.");
                        break;

                    case ThresholdKind.Mana when !isInRange:
                        rejections.Reject("The mana threshold must be 0…100.");
                        break;

                    case ThresholdKind.Mana:
                        manas[request.Character] = new ManaThreshold { Percent = request.Percent };
                        break;

                    default:
                        rejections.Reject("Unknown threshold.");
                        break;
                }
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<SetThresholdRequest>(Allocator.Temp);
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
            public SetThresholdRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                if (order == 0)
                {
                    order = ((int)Request.Kind).CompareTo((int)other.Request.Kind);
                }

                return order != 0 ? order : Request.Percent.CompareTo(other.Request.Percent);
            }
        }
    }
}
