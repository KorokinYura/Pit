using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Save.Records;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Crafting;
using Pit.Sim.Discovery;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Save
{
    /// <summary>
    /// Reads the player state of a world into a <see cref="SaveGame"/>: only non-empty slots, characters, groups and
    /// item instances ordered by PersistentId, entities replaced by their PersistentIds. A group without members holds no
    /// state and is not written.
    /// </summary>
    public sealed class SaveWriter
    {
        public SaveGame Write(World world)
        {
            var entities = world.EntityManager;
            entities.CompleteAllTrackedJobs();
            var wallet = GetSingleton<PlayerWallet>(entities);
            var save = new SaveGame
            {
                Tick = GetSingleton<SimClock>(entities).Tick,
                NextPersistentId = GetSingleton<PersistentIdAllocator>(entities).NextValue,
                RandomState = GetSingleton<SimRandom>(entities).Value.state,
                Gold = wallet.Gold,
                FreeHires = wallet.FreeHires,
                HiredCount = wallet.HiredCount,
                ActiveCharacterLimit = GetSingleton<ActiveCharacterLimit>(entities).Value,
            };
            var contentBlob = GetSingleton<ContentDatabase>(entities).Blob;
            ref var content = ref contentBlob.Value;
            WriteCharacters(entities, ref content, save.Tick, save.Characters);
            WriteGroups(entities, save.Groups);
            save.ObservedGroupId = ObservedGroupIdOf(entities, save.Groups);
            WriteItemSlots(entities, entities.GetBuffer<InventorySlot>(GetSingletonEntity<SharedStash>(entities), true), save.Stash);
            WriteInstances(entities, save.Instances);
            WriteBuyback(entities, save.Buyback);
            WriteQuests(entities, ref content, save);
            save.OpenedLocations = OpenedLocationsOf(entities);
            save.LearnedRecipes = LearnedRecipesOf(entities);
            WriteDiscoveries(entities, save);
            return save;
        }

        private List<int> OpenedLocationsOf(EntityManager entities)
        {
            var opened = new List<int>();
            foreach (var location in entities.GetBuffer<OpenedLocation>(GetSingletonEntity<OpenedLocations>(entities), true))
            {
                opened.Add(location.LocationId.Value);
            }

            return opened;
        }

        private List<int> LearnedRecipesOf(EntityManager entities)
        {
            var learned = new List<int>();
            foreach (var recipe in entities.GetBuffer<LearnedRecipe>(GetSingletonEntity<LearnedRecipes>(entities), true))
            {
                learned.Add(recipe.RecipeId.Value);
            }

            learned.Sort();
            return learned;
        }

        /// <summary>The world's lists have no order of their own; the saved ones are ordered by their ids.</summary>
        private void WriteDiscoveries(EntityManager entities, SaveGame save)
        {
            var discoveries = GetSingletonEntity<Discoveries>(entities);
            save.MetEnemies = entities.GetBuffer<MetEnemy>(discoveries, true).AsNativeArray()
                .Select(met => new MetEnemyRecord { EnemyId = met.EnemyId.Value, Kills = met.Kills })
                .OrderBy(met => met.EnemyId).ToList();
            save.FoundDrops = entities.GetBuffer<FoundDrop>(discoveries, true).AsNativeArray()
                .Select(drop => new FoundDropRecord { EnemyId = drop.EnemyId.Value, ItemId = drop.ItemId.Value })
                .OrderBy(drop => drop.EnemyId).ThenBy(drop => drop.ItemId).ToList();
            save.FoundItems = entities.GetBuffer<FoundItem>(discoveries, true).AsNativeArray()
                .Select(item => item.ItemId.Value)
                .OrderBy(id => id).ToList();
        }

        private void WriteCharacters(EntityManager entities, ref ContentBlob content, uint tick, List<CharacterRecord> records)
        {
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<Character, PersistentId>().Build(entities);
            foreach (var character in SortByPersistentId(entities, query))
            {
                var data = entities.GetComponentData<Character>(character);
                var look = entities.GetComponentData<Appearance>(character);
                var record = new CharacterRecord
                {
                    Id = entities.GetComponentData<PersistentId>(character).Value,
                    Name = entities.GetComponentData<CharacterName>(character).Value.ToString(),
                    ClassId = data.ClassId.Value,
                    Level = data.Level,
                    Xp = data.Xp,
                    Control = entities.GetComponentData<Control>(character).Mode,
                    Body = look.Body,
                    Hair = look.Hair.Value,
                    Beard = look.Beard.Value,
                    Skin = look.Skin.Value,
                    HealThresholdPercent = entities.GetComponentData<HealThreshold>(character).Percent,
                    ManaThresholdPercent = entities.GetComponentData<ManaThreshold>(character).Percent,
                    SearchRadius = entities.GetComponentData<SearchRadius>(character).Value,
                    AutoAttacks = entities.GetComponentData<AutoAttack>(character).IsOn,
                    AutoLoots = entities.GetComponentData<AutoLoot>(character).IsOn,
                    IsFallen = entities.IsComponentEnabled<Fallen>(character),
                };
                if (record.IsFallen)
                {
                    // Relative to the saved clock, which the loader restores.
                    uint fellAt = entities.GetComponentData<Fallen>(character).Tick;
                    record.FallenTicks = tick > fellAt ? tick - fellAt : 0;
                }

                WriteLearnedSkills(entities, character, ref content, data.ClassId, record.LearnedSkills);
                WriteSkillLevels(entities.GetBuffer<KnownSkill>(character, true), record.SkillLevels);
                WriteItemSlots(entities, entities.GetBuffer<InventorySlot>(character, true), record.Inventory);
                WriteEquipment(entities, entities.GetBuffer<EquipmentSlot>(character, true), record.Equipment);
                WriteSkillBar(entities.GetBuffer<SkillBarSlot>(character, true), record.SkillBar);
                WriteToggles(entities.GetBuffer<ActiveToggle>(character, true), record.Toggles);
                WriteCooldowns(entities.GetBuffer<SkillCooldown>(character, true), tick, record.Cooldowns);
                records.Add(record);
            }
        }

        private void WriteLearnedSkills(EntityManager entities, Entity character, ref ContentBlob content, ContentId classId, List<int> records)
        {
            int classIndex = content.FindClass(classId);
            foreach (var known in entities.GetBuffer<KnownSkill>(character, true))
            {
                if (classIndex < 0 || !content.Classes[classIndex].HasStartingSkill(known.SkillId))
                {
                    records.Add(known.SkillId.Value);
                }
            }
        }

        /// <summary>Only skills above level 1, in the order the character knows them.</summary>
        private void WriteSkillLevels(DynamicBuffer<KnownSkill> known, List<SkillLevelRecord> records)
        {
            foreach (var skill in known)
            {
                if (skill.Level > 1)
                {
                    records.Add(new SkillLevelRecord { Skill = skill.SkillId.Value, Level = skill.Level });
                }
            }
        }

        private void WriteItemSlots(EntityManager entities, DynamicBuffer<InventorySlot> slots, List<ItemSlotRecord> records)
        {
            for (int slot = 0; slot < slots.Length; slot++)
            {
                var stack = slots[slot];
                if (!stack.IsEmpty)
                {
                    records.Add(new ItemSlotRecord
                    {
                        Slot = slot,
                        ItemId = stack.ItemId.Value,
                        Count = stack.Count,
                        InstanceId = InstanceIdOf(entities, stack.Instance),
                        IsLocked = stack.IsLocked,
                    });
                }
            }
        }

        private void WriteEquipment(EntityManager entities, DynamicBuffer<EquipmentSlot> slots, List<EquipmentSlotRecord> records)
        {
            for (int slot = 0; slot < slots.Length; slot++)
            {
                var equipped = slots[slot];
                if (!equipped.IsEmpty)
                {
                    records.Add(new EquipmentSlotRecord
                    {
                        Slot = slot,
                        ItemId = equipped.ItemId.Value,
                        InstanceId = InstanceIdOf(entities, equipped.Instance),
                        IsLocked = equipped.IsLocked,
                    });
                }
            }
        }

        private void WriteSkillBar(DynamicBuffer<SkillBarSlot> slots, List<SkillBarSlotRecord> records)
        {
            for (int slot = 0; slot < slots.Length; slot++)
            {
                var entry = slots[slot];
                if (!entry.SkillId.IsNone || !entry.ItemId.IsNone)
                {
                    records.Add(new SkillBarSlotRecord { Slot = slot, SkillId = entry.SkillId.Value, ItemId = entry.ItemId.Value, IsLooped = entry.IsLooped });
                }
            }
        }

        /// <summary>
        /// The switched-on toggles in their order, without whether they sleep: the living arrive with full mana after a load, and
        /// a dead character's that slept is awake then too, by the design's choice (skills.md, Toggles).
        /// </summary>
        private void WriteToggles(DynamicBuffer<ActiveToggle> toggles, List<int> records)
        {
            foreach (var toggle in toggles)
            {
                records.Add(toggle.SkillId.Value);
            }
        }

        /// <summary>Only skills not ready at the saved tick, as the ticks left (the loader restores the clock); ordered by skill id.</summary>
        private void WriteCooldowns(DynamicBuffer<SkillCooldown> cooldowns, uint tick, List<SkillCooldownRecord> records)
        {
            foreach (var cooldown in cooldowns)
            {
                if (cooldown.ReadyTick > tick)
                {
                    records.Add(new SkillCooldownRecord { SkillId = cooldown.SkillId.Value, RemainingTicks = cooldown.ReadyTick - tick });
                }
            }

            records.Sort((left, right) => left.SkillId.CompareTo(right.SkillId));
        }

        private void WriteGroups(EntityManager entities, List<GroupRecord> records)
        {
            var pendingSends = PendingSends(entities);
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<Group, PersistentId>().Build(entities);
            foreach (var group in SortByPersistentId(entities, query))
            {
                var members = entities.GetBuffer<GroupMemberEntry>(group, true);
                if (members.Length == 0)
                {
                    continue;
                }

                var record = new GroupRecord
                {
                    Id = entities.GetComponentData<PersistentId>(group).Value,
                    Name = entities.GetComponentData<GroupName>(group).Value.ToString(),
                    LocationId = LocationIdOf(entities, group, pendingSends),
                    TargetMode = entities.HasComponent<GroupTactics>(group) ? entities.GetComponentData<GroupTactics>(group).Mode : GroupTargetMode.Defend,
                };
                foreach (var member in members)
                {
                    record.Members.Add(entities.GetComponentData<PersistentId>(member.Character).Value);
                }

                records.Add(record);
            }
        }

        /// <summary>
        /// The location a group is in, or is on its way into (a reentry after a load, or a send request not handled yet), so
        /// a quit in the ticks right after a load doesn't bring a field group home; 0 for the hub.
        /// </summary>
        private int LocationIdOf(EntityManager entities, Entity group, Dictionary<Entity, int> pendingSends)
        {
            var location = entities.GetComponentData<Group>(group).Location;
            if (location != Entity.Null)
            {
                return entities.GetComponentData<Location>(location).DefinitionId.Value;
            }

            if (entities.HasComponent<ReenterLocation>(group))
            {
                return entities.GetComponentData<ReenterLocation>(group).LocationId.Value;
            }

            return pendingSends.TryGetValue(group, out int locationId) ? locationId : 0;
        }

        /// <summary>
        /// Send requests not handled yet, by group; of several for one group, the lowest location id, which SendGroupSystem
        /// tries first. One that isn't open doesn't count: it will be refused, and the load would open a location someone was
        /// saved in. The open hub, refused too, is written as is: the loader then warns and keeps the group in the hub, its
        /// dead members living.
        /// </summary>
        private Dictionary<Entity, int> PendingSends(EntityManager entities)
        {
            var sends = new Dictionary<Entity, int>();
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<SendGroupRequest>().Build(entities);
            using var requests = query.ToComponentDataArray<SendGroupRequest>(Allocator.Temp);
            var opened = OpenedLocationsOf(entities);
            foreach (var request in requests)
            {
                int locationId = request.LocationId.Value;
                if (!opened.Contains(locationId))
                {
                    continue;
                }

                if (!sends.TryGetValue(request.Group, out int earlier) || locationId < earlier)
                {
                    sends[request.Group] = locationId;
                }
            }

            return sends;
        }

        /// <summary>The PersistentId of the watched group; 0 for the hub view or a group that is gone or not written (no members left).</summary>
        private ulong ObservedGroupIdOf(EntityManager entities, List<GroupRecord> groups)
        {
            var group = ObservedGroupOf(entities);
            if (!entities.HasComponent<PersistentId>(group))
            {
                return 0;
            }

            ulong id = entities.GetComponentData<PersistentId>(group).Value;
            return groups.Any(record => record.Id == id) ? id : 0;
        }

        /// <summary>
        /// The group the player watches, or will watch once the observe requests not handled yet are (a load issues one):
        /// ObserveGroupSystem's own rule, <see cref="ObserveRequestOrder"/>.
        /// </summary>
        private Entity ObservedGroupOf(EntityManager entities)
        {
            var observed = GetSingleton<ObservedGroup>(entities).Group;
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<ObserveGroupRequest>().Build(entities);
            using var requests = query.ToComponentDataArray<ObserveGroupRequest>(Allocator.Temp);
            var groupIds = new NativeArray<ulong>(requests.Length, Allocator.Temp);
            var isGroup = new NativeArray<bool>(requests.Length, Allocator.Temp);
            try
            {
                for (int i = 0; i < requests.Length; i++)
                {
                    var group = requests[i].Group;
                    groupIds[i] = entities.HasComponent<PersistentId>(group) ? entities.GetComponentData<PersistentId>(group).Value : 0;
                    isGroup[i] = entities.HasComponent<Group>(group);
                }

                var opened = new OpenedLocationLookup(entities.GetBuffer<OpenedLocation>(GetSingletonEntity<OpenedLocations>(entities), true));
                bool isHubOpen = opened.IsHubOpen(ref GetSingleton<ContentDatabase>(entities).Blob.Value);
                return new ObserveRequestOrder().Apply(observed, requests, groupIds, isGroup, isHubOpen, out _, out _);
            }
            finally
            {
                groupIds.Dispose();
                isGroup.Dispose();
            }
        }

        private void WriteInstances(EntityManager entities, List<ItemInstanceRecord> records)
        {
            // A pending instance is not linked to its slot yet; the system that links it runs within the same tick.
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<ItemInstance, Enhancement, PersistentId>().WithNone<PendingItemInstance>().Build(entities);
            foreach (var instance in SortByPersistentId(entities, query))
            {
                records.Add(new ItemInstanceRecord
                {
                    Id = entities.GetComponentData<PersistentId>(instance).Value,
                    ItemId = entities.GetComponentData<ItemInstance>(instance).ItemId.Value,
                    EnhancementLevel = entities.GetComponentData<Enhancement>(instance).Level,
                });
            }
        }

        private void WriteBuyback(EntityManager entities, List<BuybackRecord> records)
        {
            foreach (var entry in entities.GetBuffer<BuybackEntry>(GetSingletonEntity<BuybackList>(entities), true))
            {
                records.Add(new BuybackRecord { ItemId = entry.ItemId.Value, Count = entry.Count, InstanceId = InstanceIdOf(entities, entry.Instance), Price = entry.Price });
            }
        }

        private void WriteQuests(EntityManager entities, ref ContentBlob content, SaveGame save)
        {
            var questLog = GetSingletonEntity<QuestLog>(entities);
            foreach (var active in entities.GetBuffer<ActiveQuest>(questLog, true))
            {
                int questIndex = content.FindQuest(active.QuestId);
                int objectives = questIndex < 0 ? ActiveQuest.MaxObjectives : content.Quests[questIndex].Objectives.Length;
                var record = new QuestRecord { QuestId = active.QuestId.Value };
                for (int o = 0; o < objectives; o++)
                {
                    record.Progress.Add(active.Progress[o]);
                }

                save.ActiveQuests.Add(record);
            }

            foreach (var completed in entities.GetBuffer<CompletedQuest>(questLog, true))
            {
                save.CompletedQuests.Add(completed.QuestId.Value);
            }
        }

        private ulong InstanceIdOf(EntityManager entities, Entity instance)
        {
            if (instance == Entity.Null)
            {
                return 0;
            }

            if (!entities.Exists(instance) || !entities.HasComponent<PersistentId>(instance))
            {
                throw new InvalidOperationException($"A slot points at {instance}, which is not a live item instance with a PersistentId.");
            }

            return entities.GetComponentData<PersistentId>(instance).Value;
        }

        private List<Entity> SortByPersistentId(EntityManager entities, EntityQuery query)
        {
            using var found = query.ToEntityArray(Allocator.Temp);
            using var ids = query.ToComponentDataArray<PersistentId>(Allocator.Temp);
            var order = new (ulong Id, Entity Entity)[found.Length];
            for (int i = 0; i < found.Length; i++)
            {
                order[i] = (ids[i].Value, found[i]);
            }

            Array.Sort(order, (left, right) => left.Id.CompareTo(right.Id));
            return order.Select(entry => entry.Entity).ToList();
        }

        private T GetSingleton<T>(EntityManager entities) where T : unmanaged, IComponentData
        {
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<T>().Build(entities);
            return query.GetSingleton<T>();
        }

        private Entity GetSingletonEntity<T>(EntityManager entities) where T : unmanaged, IComponentData
        {
            using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<T>().Build(entities);
            return query.GetSingletonEntity();
        }
    }
}
