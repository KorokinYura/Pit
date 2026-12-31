using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// The quick unload: moves every filled, unlocked inventory slot of a character to the stash in slot order (stackables
    /// merge into stash stacks, instanced and equipment items take the first empty stash slot). As many as fit go, the rest
    /// stays in its slot; a character with something to unload of which nothing fits is refused. Allowed anywhere, also in
    /// a location; equipment and locked slots stay, and so does an item that a training quest taken, or to be taken next, asks to wear. Characters are handled in PersistentId order.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SetItemLockSystem))]
    public partial struct UnloadInventorySystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<UnloadInventoryRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<SharedStash>();
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<QuestLog>();
            state.RequireForUpdate<SimConfig>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; AI jobs read inventories.
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            // Read through read-only lookups until the first item that has room in the stash, so an unload that moves
            // nothing leaves the stash's and the bag's change versions as they were (requests.md).
            var seenInventories = SystemAPI.GetBufferLookup<InventorySlot>(true);
            var inventories = SystemAPI.GetBufferLookup<InventorySlot>();
            var equipment = SystemAPI.GetBufferLookup<EquipmentSlot>(true);
            var characters = SystemAPI.GetComponentLookup<Character>(true);
            var stashes = SystemAPI.GetComponentLookup<SharedStash>(true);
            var members = SystemAPI.GetComponentLookup<GroupMember>(true);
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var seen = new ItemContainers(seenInventories, equipment, stashes, members, groups);
            var containers = new ItemContainers(inventories, equipment, stashes, members, groups);
            var stashInventory = new ItemContainerRef { Owner = SystemAPI.GetSingletonEntity<SharedStash>(), Kind = ContainerKind.Inventory };
            var log = SystemAPI.GetSingletonEntity<QuestLog>();
            var quests = new QuestTakeRule(SystemAPI.GetBufferLookup<ActiveQuest>(true)[log], SystemAPI.GetBufferLookup<CompletedQuest>(true)[log], SystemAPI.GetSingleton<SimConfig>());
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);

            var requests = OrderRequests(SystemAPI.GetComponentLookup<PersistentId>(true));
            for (int i = 0; i < requests.Length; i++)
            {
                var character = requests[i];
                if (!characters.HasComponent(character) || !seenInventories.HasBuffer(character))
                {
                    rejections.Reject("Only a character can unload its inventory.");
                    continue;
                }

                var seenStash = seen.GetInventory(stashInventory, content);
                var seenInventory = seenInventories[character];
                var stash = default(InventoryEditor);
                var inventory = default(DynamicBuffer<InventorySlot>);
                bool hasItems = false;
                bool isAnyMoved = false;
                for (int slot = 0; slot < seenInventory.Length; slot++)
                {
                    var held = seenInventory[slot];
                    // An item missing from content never fits; it stays where it is.
                    if (held.IsEmpty || held.IsLocked || content.Value.FindItem(held.ItemId) < 0 || IsToBeWorn(held.ItemId, quests, ref content.Value))
                    {
                        continue;
                    }

                    hasItems = true;
                    if (!isAnyMoved)
                    {
                        if (!seenStash.CanAcceptAny(held.ItemId))
                        {
                            continue;
                        }

                        stash = containers.GetInventory(stashInventory, content);
                        inventory = inventories[character];
                    }

                    int moved = held.Instance == Entity.Null
                        ? stash.TryAdd(held.ItemId, held.Count)
                        : stash.TryPlace(new ItemStack { ItemId = held.ItemId, Count = held.Count, Instance = held.Instance }) ? held.Count : 0;
                    if (moved > 0)
                    {
                        isAnyMoved = true;
                        held.Count -= moved;
                        inventory[slot] = held.Count > 0 ? held : default;
                    }
                }

                if (hasItems && !isAnyMoved)
                {
                    rejections.Reject(ItemRefusals.StashFull);
                }
            }

            requests.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }

        /// <summary>
        /// Whether a training quest taken, or that could be now but for the log's room, asks to wear the item: until the training
        /// opens the hub nothing brings it back from the stash.
        /// </summary>
        private bool IsToBeWorn(ContentId itemId, in QuestTakeRule quests, ref ContentBlob content)
        {
            for (int q = 0; q < content.Quests.Length; q++)
            {
                ref var quest = ref content.Quests[q];
                if (!quest.IsTraining)
                {
                    continue;
                }

                for (int o = 0; o < quest.Objectives.Length; o++)
                {
                    ref var objective = ref quest.Objectives[o];
                    // Level 0: a training quest asks for none.
                    if (objective.Kind == QuestObjectiveKind.WearItem && objective.ItemId == itemId
                        && quests.Check(quest.Id, 0, ref content) is QuestTake.Taken or QuestTake.Allowed or QuestTake.LogFull)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>The requested characters in PersistentId order (unknown entities first), so stash slots are deterministic.</summary>
        private NativeArray<Entity> OrderRequests(ComponentLookup<PersistentId> persistentIds)
        {
            var requests = _requests.ToComponentDataArray<UnloadInventoryRequest>(Allocator.Temp);
            var ordered = new NativeArray<OrderedCharacter>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                var character = requests[i].Character;
                ordered[i] = new OrderedCharacter
                {
                    PersistentId = persistentIds.HasComponent(character) ? persistentIds[character].Value : 0,
                    Character = character,
                };
            }

            requests.Dispose();
            ordered.Sort();
            var characters = new NativeArray<Entity>(ordered.Length, Allocator.Temp);
            for (int i = 0; i < ordered.Length; i++)
            {
                characters[i] = ordered[i].Character;
            }

            ordered.Dispose();
            return characters;
        }

        private struct OrderedCharacter : IComparable<OrderedCharacter>
        {
            public ulong PersistentId;
            public Entity Character;

            public int CompareTo(OrderedCharacter other)
            {
                return PersistentId.CompareTo(other.PersistentId);
            }
        }
    }
}
