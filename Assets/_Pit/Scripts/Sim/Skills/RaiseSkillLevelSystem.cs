using System;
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
    /// Raises known skills by one level, where and when learning is allowed. Rejects, in order, a non-character, a dead
    /// character, a skill it doesn't know, a skill at its maximum level, then what SkillPurchase refuses for the next level's
    /// needs (the character's level, the gold, the book). Otherwise pays through SkillPurchase and adds 1 to the skill's
    /// KnownSkill level; a raised skill that gives stat modifiers (SkillBlob.ChangesStats, the rule learning flags by too)
    /// flags the permanent stats, so its new level's modifiers apply in this tick. Any
    /// known skill with a next level is raised, a starting one too: the class's Learnable list is learning's alone.
    /// Requests are applied by character PersistentId, then skill id, as learning's; two raises of one skill in a tick
    /// raise it twice when both are paid.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(LearnSkillSystem))]
    public partial struct RaiseSkillLevelSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<RaiseSkillLevelRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<PlayerWallet>();
            state.RequireForUpdate<SharedStash>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI jobs read inventories and known skills.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            var equipment = SystemAPI.GetBufferLookup<EquipmentSlot>(true);
            var stashes = SystemAPI.GetComponentLookup<SharedStash>(true);
            var members = SystemAPI.GetComponentLookup<GroupMember>(true);
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            // Checked through read-only lookups; the book's container, the known skills and the wallet are taken
            // read-write only for a raise paid, so a refusal moves no change version (requests.md).
            var seen = new ItemContainers(SystemAPI.GetBufferLookup<InventorySlot>(true), equipment, stashes, members, groups);
            var containers = new ItemContainers(SystemAPI.GetBufferLookup<InventorySlot>(), equipment, stashes, members, groups);
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var seenSkills = SystemAPI.GetBufferLookup<KnownSkill>(true);
            var knownSkills = SystemAPI.GetBufferLookup<KnownSkill>();
            var statsChanged = SystemAPI.GetComponentLookup<PermanentStatsChanged>();
            var stash = new ItemContainerRef { Owner = SystemAPI.GetSingletonEntity<SharedStash>(), Kind = ContainerKind.Inventory };
            var purchase = new SkillPurchase(seen, containers, stash, content);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i].Request;
                var character = request.Character;
                var inventory = new ItemContainerRef { Owner = character, Kind = ContainerKind.Inventory };
                if (!characters.HasComponent(character) || !seenSkills.HasBuffer(character) || !seen.Exists(inventory))
                {
                    rejections.Reject("Only a character can raise skills.");
                    continue;
                }

                if (seen.IsFallen(character, fallen))
                {
                    rejections.Reject("A dead character can't raise skills.");
                    continue;
                }

                int skillIndex = content.Value.FindSkill(request.SkillId);
                int entry = IndexOf(seenSkills[character], request.SkillId);
                if (skillIndex < 0 || entry < 0)
                {
                    rejections.Reject("The skill is not known.");
                    continue;
                }

                ref var skill = ref content.Value.Skills[skillIndex];
                int level = default(KnownLevels).LevelIn(seenSkills[character], ref skill);
                if (level >= skill.MaxLevel)
                {
                    rejections.Reject("The skill is at its maximum level.");
                    continue;
                }

                // A struct copy: the blob's needs are plain values.
                var needs = skill.AtLevel(level + 1).Needs;
                if (!purchase.CanPay(character, characters[character].Level, SystemAPI.GetSingleton<PlayerWallet>().Gold, needs, out var refusal))
                {
                    rejections.Reject(refusal);
                    continue;
                }

                // Taken read-write only to pay.
                var wallet = SystemAPI.GetSingletonRW<PlayerWallet>();
                purchase.Pay(character, needs, ref wallet.ValueRW);
                var known = knownSkills[character];
                known[entry] = new KnownSkill { SkillId = request.SkillId, Level = level + 1 };
                if (skill.ChangesStats && statsChanged.HasComponent(character))
                {
                    statsChanged.SetComponentEnabled(character, true);
                }
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>The skill's entry in the known skills; -1 when it isn't known.</summary>
        private int IndexOf(DynamicBuffer<KnownSkill> known, ContentId skillId)
        {
            for (int i = 0; i < known.Length; i++)
            {
                if (known[i].SkillId == skillId)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Requests in an order that depends only on their content, never on entity indices (guidelines 4.2).</summary>
        private NativeArray<OrderedRequest> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<RaiseSkillLevelRequest>(Allocator.Temp);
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
            public RaiseSkillLevelRequest Request;

            public int CompareTo(OrderedRequest other)
            {
                int order = CharacterId.CompareTo(other.CharacterId);
                return order != 0 ? order : Request.SkillId.Value.CompareTo(other.Request.SkillId.Value);
            }
        }
    }
}
