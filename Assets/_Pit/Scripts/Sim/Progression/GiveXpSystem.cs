#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using Pit.Sim.AI;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Progression
{
    /// <summary>
    /// A test tool, only in the editor and development builds: adds experience to a character anywhere, a dead one too.
    /// LevelUpSystem turns it into levels later in this tick, as it does with the experience of kills. An amount below 1 or
    /// above GiveXpRules.MaxAmount and a missing character are rejected. Requests are applied in an order derived from their
    /// content (character, amount), each on top of the one before. It runs right after the gives of items and gold.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(GiveGoldSystem))]
    [UpdateBefore(typeof(ManualCommandSystem))]
    public partial struct GiveXpSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<GiveXpRequest>().Build();
            state.RequireForUpdate(_requests);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread component writes.
            state.CompleteDependency();
            var characters = SystemAPI.GetComponentLookup<Character>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                if (request.Amount < 1 || request.Amount > GiveXpRules.MaxAmount)
                {
                    rejections.Reject("Invalid experience amount.");
                    continue;
                }

                if (!characters.TryGetComponent(request.Character, out var character))
                {
                    rejections.Reject("The character doesn't exist.");
                    continue;
                }

                character.Xp += request.Amount;
                characters[request.Character] = character;
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<GiveXpRequest>(Allocator.Temp);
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
            public GiveXpRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                return order != 0 ? order : Request.Amount.CompareTo(other.Request.Amount);
            }
        }
    }
}
#endif
