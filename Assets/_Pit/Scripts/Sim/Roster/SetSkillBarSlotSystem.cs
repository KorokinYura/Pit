using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Fills or clears a skill-bar slot, anywhere, also in combat and for an item the character has none of right now.
    /// A slot out of range, a skill and an item together, a skill that is not a non-basic skill of the character's class,
    /// or an item that is not a consumable is rejected. The same skill or item in another slot is moved: that slot is
    /// cleared. Requests are applied in an order derived from their content.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(UnloadInventorySystem))]
    public partial struct SetSkillBarSlotSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<SetSkillBarSlotRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI reads skill bars.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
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
                if (request.Slot < 0 || request.Slot >= bar.Length)
                {
                    rejections.Reject("No such skill bar slot.");
                    continue;
                }

                if (!request.SkillId.IsNone && !request.ItemId.IsNone)
                {
                    rejections.Reject("A skill bar slot holds a skill or an item, not both.");
                    continue;
                }

                if (!request.SkillId.IsNone && !IsBarSkill(characters[request.Character].ClassId, request.SkillId, content))
                {
                    rejections.Reject("The character can't put this skill on its bar.");
                    continue;
                }

                if (!request.ItemId.IsNone && !IsConsumable(request.ItemId, content))
                {
                    rejections.Reject("Only a consumable can go on the skill bar.");
                    continue;
                }

                for (int slot = 0; slot < bar.Length; slot++)
                {
                    bool isSame = (!request.SkillId.IsNone && bar[slot].SkillId == request.SkillId)
                        || (!request.ItemId.IsNone && bar[slot].ItemId == request.ItemId);
                    if (isSame)
                    {
                        bar[slot] = default;
                    }
                }

                bar[request.Slot] = request.SkillId.IsNone && request.ItemId.IsNone
                    ? default
                    : new SkillBarSlot { SkillId = request.SkillId, ItemId = request.ItemId, IsLooped = request.IsLooped };
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>A skill of the class other than its basic attack, which autobattle uses on its own.</summary>
        private bool IsBarSkill(ContentId classId, ContentId skillId, BlobAssetReference<ContentBlob> content)
        {
            int classIndex = content.Value.FindClass(classId);
            if (classIndex < 0)
            {
                return false;
            }

            ref var characterClass = ref content.Value.Classes[classIndex];
            if (skillId == characterClass.BasicAttackSkillId)
            {
                return false;
            }

            for (int s = 0; s < characterClass.SkillIds.Length; s++)
            {
                if (characterClass.SkillIds[s] == skillId)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsConsumable(ContentId itemId, BlobAssetReference<ContentBlob> content)
        {
            int itemIndex = content.Value.FindItem(itemId);
            return itemIndex >= 0 && content.Value.Items[itemIndex].Kind == ItemKind.Consumable;
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<SetSkillBarSlotRequest>(Allocator.Temp);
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
            public SetSkillBarSlotRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                if (order == 0)
                {
                    order = Request.Slot.CompareTo(other.Request.Slot);
                }

                if (order == 0)
                {
                    order = Request.SkillId.Value.CompareTo(other.Request.SkillId.Value);
                }

                if (order == 0)
                {
                    order = Request.ItemId.Value.CompareTo(other.Request.ItemId.Value);
                }

                return order != 0 ? order : Request.IsLooped.CompareTo(other.Request.IsLooped);
            }
        }
    }
}
