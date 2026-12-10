using System;
using Pit.Sim.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Swaps two skill-bar slots with everything each holds, anywhere, also in combat. Both are swapped or neither: a
    /// slot out of range, or one that no longer holds what the player saw in it, rejects the swap. Requests are applied
    /// in an order derived from their content.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SetSkillBarSlotSystem))]
    public partial struct SwapSkillBarSlotsSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SwapSkillBarSlotsRequest>().Build();
            state.RequireForUpdate(_requests);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI reads skill bars.
            state.CompleteDependency();
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var skillBars = SystemAPI.GetBufferLookup<SkillBarSlot>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                if (!characters.HasComponent(request.Character) || !skillBars.HasBuffer(request.Character))
                {
                    rejections.Reject("Only a character has a skill bar.");
                    continue;
                }

                var bar = skillBars[request.Character];
                if (!IsSlot(request.From, bar) || !IsSlot(request.To, bar))
                {
                    rejections.Reject("No such skill bar slot.");
                    continue;
                }

                var from = bar[request.From];
                var to = bar[request.To];
                if (from.SkillId != request.FromSkillId || from.ItemId != request.FromItemId || to.SkillId != request.ToSkillId || to.ItemId != request.ToItemId)
                {
                    rejections.Reject("The skill bar changed.");
                    continue;
                }

                bar[request.From] = to;
                bar[request.To] = from;
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private bool IsSlot(int slot, DynamicBuffer<SkillBarSlot> bar)
        {
            return slot >= 0 && slot < bar.Length;
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<SwapSkillBarSlotsRequest>(Allocator.Temp);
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
            public SwapSkillBarSlotsRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                order = order != 0 ? order : Request.From.CompareTo(other.Request.From);
                order = order != 0 ? order : Request.To.CompareTo(other.Request.To);
                order = order != 0 ? order : Request.FromSkillId.Value.CompareTo(other.Request.FromSkillId.Value);
                order = order != 0 ? order : Request.FromItemId.Value.CompareTo(other.Request.FromItemId.Value);
                order = order != 0 ? order : Request.ToSkillId.Value.CompareTo(other.Request.ToSkillId.Value);
                return order != 0 ? order : Request.ToItemId.Value.CompareTo(other.Request.ToItemId.Value);
            }
        }
    }
}
