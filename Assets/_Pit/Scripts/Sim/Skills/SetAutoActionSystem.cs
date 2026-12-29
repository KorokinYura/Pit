using System;
using Pit.Sim.AI;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// Sets a character's AutoAttack or AutoLoot, anywhere. A non-character or an unknown kind is rejected. Requests are ordered by
    /// character PersistentId, then kind, then value, and only a character's last one of a kind counts, so of several in one tick
    /// switching it on wins. Its auto-attack switched off under manual control, a character forgets at once whom it attacked by
    /// itself and went round something after.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SetSearchRadiusSystem))]
    public partial struct SetAutoActionSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SetAutoActionRequest>().Build();
            state.RequireForUpdate(_requests);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread component writes.
            state.CompleteDependency();
            var attacks = SystemAPI.GetComponentLookup<AutoAttack>();
            var loots = SystemAPI.GetComponentLookup<AutoLoot>();
            var controls = SystemAPI.GetComponentLookup<Control>(true);
            var orders = SystemAPI.GetComponentLookup<ManualOrder>();
            var chased = SystemAPI.GetComponentLookup<ChasedTarget>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                bool isLast = i + 1 == requests.Length || requests[i + 1].Request.Character != request.Character || requests[i + 1].Request.Kind != request.Kind;
                switch (request.Kind)
                {
                    case AutoActionKind.Attack when !attacks.HasComponent(request.Character):
                        rejections.Reject("Only a character has an auto-attack setting.");
                        break;

                    case AutoActionKind.Loot when !loots.HasComponent(request.Character):
                        rejections.Reject("Only a character has an auto-loot setting.");
                        break;

                    case AutoActionKind.Attack when isLast:
                        attacks[request.Character] = new AutoAttack { IsOn = request.IsOn };
                        // On autobattle the chase may be for the looped attack skills, so the next decision sees to it; in the hub, or dead, the character is no unit and attacks nobody.
                        if (!request.IsOn && controls[request.Character].Mode == ControlMode.Manual && orders.HasComponent(request.Character))
                        {
                            var order = orders[request.Character];
                            order.AutoTarget = Entity.Null;
                            orders[request.Character] = order;
                            chased[request.Character] = default;
                        }

                        break;

                    case AutoActionKind.Loot when isLast:
                        loots[request.Character] = new AutoLoot { IsOn = request.IsOn };
                        break;

                    case AutoActionKind.Attack:
                    case AutoActionKind.Loot:
                        // A later one of the tick wins.
                        break;

                    default:
                        rejections.Reject("Unknown automatic action.");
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
            var requests = _requests.ToComponentDataArray<SetAutoActionRequest>(Allocator.Temp);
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
            public SetAutoActionRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                if (order == 0)
                {
                    order = ((int)Request.Kind).CompareTo((int)other.Request.Kind);
                }

                return order != 0 ? order : Request.IsOn.CompareTo(other.Request.IsOn);
            }
        }
    }
}
