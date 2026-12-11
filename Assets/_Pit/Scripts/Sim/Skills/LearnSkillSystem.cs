using System;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// Teaches skills, in the hub and in a location. Rejects a non-character, a dead character, a skill its class can't
    /// learn, a known skill, a level below the requirement, gold below the cost, or a missing book. Otherwise pays the
    /// gold, takes one book (the character's own first, else the stash's while the character is in the hub; a locked
    /// stack too) and appends the skill to KnownSkill; a passive skill also adds its empty
    /// inventory slots and flags the permanent stats for its modifiers. A learned active skill is not put on the bar.
    /// Requests are applied by character PersistentId, then skill id.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(RenameGroupSystem))]
    public partial struct LearnSkillSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<LearnSkillRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<PlayerWallet>();
            state.RequireForUpdate<SharedStash>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI jobs read inventories.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            ref var wallet = ref SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW;
            var containers = new ItemContainers(
                SystemAPI.GetBufferLookup<InventorySlot>(),
                SystemAPI.GetBufferLookup<EquipmentSlot>(true),
                SystemAPI.GetComponentLookup<SharedStash>(true),
                SystemAPI.GetComponentLookup<GroupMember>(true),
                SystemAPI.GetComponentLookup<Group>(true));
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var knownSkills = SystemAPI.GetBufferLookup<KnownSkill>();
            var statsChanged = SystemAPI.GetComponentLookup<PermanentStatsChanged>();
            var stash = new ItemContainerRef { Owner = SystemAPI.GetSingletonEntity<SharedStash>(), Kind = ContainerKind.Inventory };
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var character = request.Character;
                var inventory = new ItemContainerRef { Owner = character, Kind = ContainerKind.Inventory };
                if (!characters.HasComponent(character) || !knownSkills.HasBuffer(character) || !containers.Exists(inventory))
                {
                    rejections.Reject("Only a character can learn skills.");
                    continue;
                }

                if (containers.IsFallen(character, fallen))
                {
                    rejections.Reject("A dead character can't learn skills.");
                    continue;
                }

                int classIndex = content.Value.FindClass(characters[character].ClassId);
                int learnableIndex = classIndex < 0 ? -1 : content.Value.Classes[classIndex].FindLearnable(request.SkillId);
                int skillIndex = content.Value.FindSkill(request.SkillId);
                if (learnableIndex < 0 || skillIndex < 0)
                {
                    rejections.Reject("This class can't learn this skill.");
                    continue;
                }

                var known = knownSkills[character];
                if (Knows(known, request.SkillId))
                {
                    rejections.Reject("The skill is already known.");
                    continue;
                }

                var learnable = content.Value.Classes[classIndex].Learnable[learnableIndex];
                if (characters[character].Level < learnable.Level)
                {
                    rejections.Reject("The character's level is too low.");
                    continue;
                }

                if (wallet.Gold < learnable.GoldCost)
                {
                    rejections.Reject("Not enough gold.");
                    continue;
                }

                var bookSource = containers.GetInventory(inventory, content);
                if (!learnable.BookItemId.IsNone && bookSource.CountOf(learnable.BookItemId) < 1)
                {
                    if (containers.IsReachable(stash, character))
                    {
                        bookSource = containers.GetInventory(stash, content);
                    }

                    if (bookSource.CountOf(learnable.BookItemId) < 1)
                    {
                        rejections.Reject("The skill book is missing.");
                        continue;
                    }
                }

                wallet.Gold -= learnable.GoldCost;
                if (!learnable.BookItemId.IsNone)
                {
                    bookSource.TryRemove(learnable.BookItemId, 1);
                }

                known.Add(new KnownSkill { SkillId = request.SkillId });

                ref var skill = ref content.Value.Skills[skillIndex];
                if (skill.InventorySlotBonus > 0)
                {
                    containers.GetInventory(inventory, content).AddSlots(skill.InventorySlotBonus);
                }

                if (skill.PassiveModifiers.Length > 0 && statsChanged.HasComponent(character))
                {
                    statsChanged.SetComponentEnabled(character, true);
                }
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        private bool Knows(DynamicBuffer<KnownSkill> known, ContentId skillId)
        {
            for (int i = 0; i < known.Length; i++)
            {
                if (known[i].SkillId == skillId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<LearnSkillRequest>(Allocator.Temp);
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
            public LearnSkillRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                return order != 0 ? order : Request.SkillId.Value.CompareTo(other.Request.SkillId.Value);
            }
        }
    }
}
