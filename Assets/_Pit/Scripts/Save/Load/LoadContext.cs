using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Save.Load
{
    /// <summary>
    /// The state of one load that its restorers share: the world and the command buffer it writes to, the warnings, what is
    /// already loaded and where the items that lost their place go.
    /// </summary>
    internal sealed class LoadContext
    {
        /// <summary>
        /// A saved stack above its item's MaxStack sends the rest to the stash in full stacks; more stacks than this from
        /// one slot means a corrupt count, and the rest beyond them is dropped.
        /// </summary>
        private const int MaxOverflowStacks = 100;

        private readonly List<string> _warnings;
        private readonly Dictionary<ulong, ItemInstanceRecord> _instances = new Dictionary<ulong, ItemInstanceRecord>();
        private readonly HashSet<ulong> _usedInstances = new HashSet<ulong>();
        /// <summary>PersistentIds of every loaded character, group and item instance.</summary>
        private readonly HashSet<ulong> _loadedIds = new HashSet<ulong>();
        /// <summary>Ids of the saved characters, reserved first: an id clash costs an item its upgrades, never a character.</summary>
        private readonly HashSet<ulong> _characterIds = new HashSet<ulong>();
        private readonly Dictionary<ulong, Entity> _characters = new Dictionary<ulong, Entity>();
        /// <summary>Loaded characters saved as fallen and not yet placed back into a group in a location.</summary>
        private readonly Dictionary<Entity, CharacterRecord> _fallen = new Dictionary<Entity, CharacterRecord>();
        private readonly List<ItemStack> _toStash = new List<ItemStack>();

        /// <param name="tick">The saved clock, which the load restores.</param>
        public LoadContext(EntityManager entities, EntityCommandBuffer commands, List<string> warnings, uint tick)
        {
            Entities = entities;
            Commands = commands;
            _warnings = warnings;
            Tick = tick;
            Content = GetSingleton<ContentDatabase>().Blob;
            Config = GetSingleton<SimConfig>();
        }

        public EntityManager Entities { get; }
        public EntityCommandBuffer Commands { get; }
        public BlobAssetReference<ContentBlob> Content { get; }
        public SimConfig Config { get; }
        /// <summary>The restored clock.</summary>
        public uint Tick { get; }
        /// <summary>The first id after every loaded one.</summary>
        public ulong NextFreeId => _loadedIds.Count == 0 ? 1UL : _loadedIds.Max() + 1;
        /// <summary>Items that lost their place, in the order they lost it; they go to the stash after its own slots.</summary>
        public IReadOnlyList<ItemStack> ToStash => _toStash;
        /// <summary>The characters saved as fallen that no restored group has taken.</summary>
        public IReadOnlyCollection<CharacterRecord> FallenLeft => _fallen.Values;
        /// <summary>How many loaded characters are in no group yet: all of them before the groups are restored.</summary>
        public int CharacterCount => _characters.Count;
        /// <summary>Whether a loaded character is in no group.</summary>
        public bool HasCharacterLeft => _characters.Count > 0;

        public void IndexInstances(List<ItemInstanceRecord> records)
        {
            foreach (var record in records)
            {
                if (record == null || record.Id == 0 || _instances.ContainsKey(record.Id))
                {
                    Warn($"An item upgrade record is empty or repeats id {record?.Id}; it is skipped.");
                    continue;
                }

                _instances.Add(record.Id, record);
            }
        }

        /// <summary>Reserves the ids of the saved characters; called before anything that loads an item.</summary>
        public void ReserveCharacterIds(List<CharacterRecord> records)
        {
            foreach (var record in records)
            {
                if (record != null && record.Id != 0)
                {
                    _characterIds.Add(record.Id);
                }
            }
        }

        public void AddCharacter(ulong id, Entity character)
        {
            _characters.Add(id, character);
        }

        /// <summary>A loaded character that is in no group yet.</summary>
        public bool TryGetCharacter(ulong id, out Entity character)
        {
            return _characters.TryGetValue(id, out character);
        }

        /// <summary>Takes a character a group now holds out of the ones a later group may list.</summary>
        public void RemoveCharacter(ulong id)
        {
            _characters.Remove(id);
        }

        public void AddFallen(Entity character, CharacterRecord record)
        {
            _fallen.Add(character, record);
        }

        /// <summary>Takes the character out of the fallen set; false when it is not in it.</summary>
        public bool TryTakeFallen(Entity character, [MaybeNullWhen(false)] out CharacterRecord record)
        {
            return _fallen.Remove(character, out record);
        }

        /// <summary>Checks a saved stack against the content and loads its upgrades; false (with a warning) when it can't be loaded.</summary>
        public bool TryReadStack(ItemSlotRecord? slot, string place, out ItemStack stack)
        {
            stack = default;
            if (slot == null || slot.Count < 1)
            {
                Warn($"{place} is empty or holds no items; it is cleared.");
                return false;
            }

            var itemId = new ContentId(slot.ItemId);
            if (Content.Value.FindItem(itemId) < 0)
            {
                Warn($"{place} holds an unknown item {slot.ItemId}; it is cleared.");
                return false;
            }

            int maxStack = Content.Value.Items[Content.Value.FindItem(itemId)].MaxStack;
            int count = Math.Min(slot.Count, maxStack);
            if (count < slot.Count)
            {
                int rest = slot.Count - count;
                int overflowStacks = rest / maxStack + (rest % maxStack > 0 ? 1 : 0);
                if (overflowStacks > MaxOverflowStacks)
                {
                    Warn($"{place} holds {slot.Count} items, far more than a stack takes ({maxStack}); {MaxOverflowStacks} full stacks go to the stash and the rest is dropped as corrupt.");
                    overflowStacks = MaxOverflowStacks;
                }
                else
                {
                    Warn($"{place} holds {slot.Count} items, but a stack now takes {maxStack}; the rest is moved to the stash.");
                }

                for (int added = 0; added < overflowStacks; added++, rest -= maxStack)
                {
                    AddToStash(new ItemStack { ItemId = itemId, Count = Math.Min(rest, maxStack), IsLocked = slot.IsLocked });
                }
            }

            stack = new ItemStack { ItemId = itemId, Count = count, Instance = ResolveInstance(slot.InstanceId, itemId, place), IsLocked = slot.IsLocked };
            return true;
        }

        /// <summary>Creates the saved upgrades of an item the first time a slot points at them; Entity.Null for a fresh item.</summary>
        public Entity ResolveInstance(ulong instanceId, ContentId itemId, string place)
        {
            if (instanceId == 0)
            {
                return Entity.Null;
            }

            if (!_instances.TryGetValue(instanceId, out var record) || record.ItemId != itemId.Value || !_usedInstances.Add(instanceId) || _characterIds.Contains(instanceId) || !TryMarkLoaded(instanceId))
            {
                Warn($"{place}: the item's upgrades {instanceId} are missing, belong to another item or are already used; it is loaded without them.");
                return Entity.Null;
            }

            int maxLevel = Content.Value.Items[Content.Value.FindItem(itemId)].MaxEnhancementLevel;
            int level = Math.Clamp(record.EnhancementLevel, 0, maxLevel);
            if (level != record.EnhancementLevel)
            {
                Warn($"{place}: enhancement +{record.EnhancementLevel} is out of range; it is loaded as +{level}.");
            }

            return new ItemInstanceFactory(Commands).Create(itemId, instanceId, level);
        }

        public void MoveToStash(ItemStack stack, string reason)
        {
            Warn($"{reason}; the item is moved to the stash.");
            AddToStash(stack);
        }

        /// <summary>Sends the item to the stash without a warning; the caller gives its own.</summary>
        public void AddToStash(ItemStack stack)
        {
            _toStash.Add(stack);
        }

        public bool TryMarkLoaded(ulong id)
        {
            return id != 0 && _loadedIds.Add(id);
        }

        public void Warn(string warning)
        {
            _warnings.Add(warning);
        }

        public T GetSingleton<T>() where T : unmanaged, IComponentData
        {
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<T>().Build(Entities);
            return query.GetSingleton<T>();
        }

        public Entity GetSingletonEntity<T>() where T : unmanaged, IComponentData
        {
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<T>().Build(Entities);
            return query.GetSingletonEntity();
        }
    }
}
