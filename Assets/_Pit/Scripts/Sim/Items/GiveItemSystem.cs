#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// A test tool, only in the editor and development builds: puts the count of an item into a character's inventory as
    /// loot and buying do (InventoryEditor.TryAdd: a fresh unlocked item, topping up stacks first), anywhere and for a
    /// dead character too, past the rules of where items reach a character from another owner (in the hub, or by a
    /// hand-over in a location, HandOverRule). An unknown
    /// item, a count below 1, a missing character or nothing fitting is rejected; of a give that fits in part the rest is
    /// dropped and the rejection says how many were added. Requests are applied in an order derived from their content
    /// (character, item, count). It runs before anything of the tick reads or moves an inventory.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(ObserveGroupSystem))]
    [UpdateBefore(typeof(ManualCommandSystem))]
    public partial struct GiveItemSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<GiveItemRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI jobs read inventories.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var inventories = SystemAPI.GetBufferLookup<InventorySlot>();
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                if (content.Value.FindItem(request.ItemId) < 0)
                {
                    rejections.Reject("The item doesn't exist.");
                    continue;
                }

                if (request.Count < 1)
                {
                    rejections.Reject("Invalid item count.");
                    continue;
                }

                if (!characters.HasComponent(request.Character) || !inventories.HasBuffer(request.Character))
                {
                    rejections.Reject("The character doesn't exist.");
                    continue;
                }

                int added = new InventoryEditor(inventories[request.Character], content).TryAdd(request.ItemId, request.Count);
                if (added == 0)
                {
                    rejections.Reject("The inventory is full.");
                }
                else if (added < request.Count)
                {
                    // Literals assigned, not passed to a constructor: Burst converts only those.
                    FixedString128Bytes reason = "The inventory is full: ";
                    FixedString32Bytes of = " of ";
                    FixedString32Bytes end = " added.";
                    reason.Append(added);
                    reason.Append(of);
                    reason.Append(request.Count);
                    reason.Append(end);
                    rejections.Reject(reason);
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
            var requests = _requests.ToComponentDataArray<GiveItemRequest>(Allocator.Temp);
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
            public GiveItemRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                if (order == 0)
                {
                    order = Request.ItemId.Value.CompareTo(other.Request.ItemId.Value);
                }

                return order != 0 ? order : Request.Count.CompareTo(other.Request.Count);
            }
        }
    }
}
#endif
