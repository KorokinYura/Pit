using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Quests;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Sets a character's whole look, anywhere (fallen or not, in the hub or a location): no rule reads it. A request for
    /// something that is not a character, a look the content's options don't allow (AppearanceOptions.IsValid: an unknown
    /// body or option, no hairstyle or skin tone, a beard on a female body) or a request for a character whose look was
    /// already changed this tick is rejected. Requests are handled in character PersistentId order, then by the look, so
    /// which of two looks for one character wins never depends on entity indices (guidelines 4.2). It runs last among the
    /// commands: a look changes no rule, so nothing later in the tick needs it.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(TurnInQuestSystem))]
    public partial struct SetAppearanceSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SetAppearanceRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread component writes.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var appearances = SystemAPI.GetComponentLookup<Appearance>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            var changed = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                if (!characters.HasComponent(request.Character) || !appearances.HasComponent(request.Character))
                {
                    rejections.Reject("Only a character has a look.");
                    continue;
                }

                if (changed.Contains(request.Character))
                {
                    rejections.Reject("The character's look was already changed this tick.");
                    continue;
                }

                if (!content.Value.Appearance.IsValid(request.Value))
                {
                    rejections.Reject("No such look: an unknown option, or a beard on a female body.");
                    continue;
                }

                appearances[request.Character] = request.Value;
                changed.Add(request.Character);
            }

            changed.Dispose();
            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<SetAppearanceRequest>(Allocator.Temp);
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
            public SetAppearanceRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                if (order == 0)
                {
                    order = ((byte)Request.Value.Body).CompareTo((byte)other.Request.Value.Body);
                }

                if (order == 0)
                {
                    order = Request.Value.Hair.Value.CompareTo(other.Request.Value.Hair.Value);
                }

                if (order == 0)
                {
                    order = Request.Value.Beard.Value.CompareTo(other.Request.Value.Beard.Value);
                }

                return order != 0 ? order : Request.Value.Skin.Value.CompareTo(other.Request.Value.Skin.Value);
            }
        }
    }
}
