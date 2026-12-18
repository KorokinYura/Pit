using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pit.Save.Records;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;

namespace Pit.Save
{
    /// <summary>
    /// Recreates a saved player state in a world whose bootstrap ran and that has no characters yet, through the same
    /// factories the simulation uses and one command buffer. Records that no longer match the content are skipped or
    /// repaired with a warning instead of failing the load. Not restored by design: positions, health, effects, enemies
    /// and ground items. Skill cooldowns are restored as many ticks from ready as at the save, at most the skill's longest cooldown. A group saved in a
    /// location goes back in through ReenterLocation (its fallen members stay fallen, their fall as long before the
    /// restored clock as before the saved one, with no body until the group's send lays it at the entry; a group saved
    /// with every member fallen goes back in the same way, only bodies arriving), and the watched group is watched
    /// again through an ObserveGroupRequest, as the player would ask for it.
    /// </summary>
    public sealed class SaveLoader
    {
        /// <exception cref="InvalidOperationException">The bootstrap has not run yet, or the world already has characters.</exception>
        public SaveLoadReport Load(World world, SaveGame save)
        {
            var entities = world.EntityManager;
            entities.CompleteAllTrackedJobs();
            using (var bootstrap = new EntityQueryBuilder(Allocator.Temp).WithAll<SharedStash>().Build(entities))
            {
                if (bootstrap.IsEmpty)
                {
                    throw new InvalidOperationException("A save is loaded after the simulation's first tick, which creates the player state.");
                }
            }

            using (var characters = new EntityQueryBuilder(Allocator.Temp).WithAll<Character>().Build(entities))
            {
                if (!characters.IsEmpty)
                {
                    throw new InvalidOperationException("A save is loaded only into a world without characters.");
                }
            }

            var warnings = new List<string>();
            var commands = new EntityCommandBuffer(Allocator.Temp);
            try
            {
                new LoadPass(entities, commands, warnings).Run(save);
                commands.Playback(entities);
            }
            finally
            {
                commands.Dispose();
            }

            return new SaveLoadReport(warnings);
        }

        /// <summary>The state of one load: what is already loaded and where the items that lost their place go.</summary>
        private sealed class LoadPass
        {
            /// <summary>A stash slot index at or above this is corrupt: its item goes to the first free stash slot instead.</summary>
            private const int MaxStashSlot = 100_000;

            /// <summary>
            /// A saved stack above its item's MaxStack sends the rest to the stash in full stacks; more stacks than this from
            /// one slot means a corrupt count, and the rest beyond them is dropped.
            /// </summary>
            private const int MaxOverflowStacks = 100;

            private readonly EntityManager _entities;
            private readonly EntityCommandBuffer _commands;
            private readonly List<string> _warnings;
            private readonly BlobAssetReference<ContentBlob> _content;
            private readonly SimConfig _config;
            private readonly DecisionRules _decisions;
            private readonly CombatRules _combat;
            private readonly StatRules _stats;
            private readonly Dictionary<ulong, ItemInstanceRecord> _instances = new Dictionary<ulong, ItemInstanceRecord>();
            private readonly HashSet<ulong> _usedInstances = new HashSet<ulong>();
            /// <summary>PersistentIds of every loaded character, group and item instance.</summary>
            private readonly HashSet<ulong> _loadedIds = new HashSet<ulong>();
            /// <summary>Ids of the saved characters, reserved first: an id clash costs an item its upgrades, never a character.</summary>
            private readonly HashSet<ulong> _characterIds = new HashSet<ulong>();
            private readonly Dictionary<ulong, Entity> _characters = new Dictionary<ulong, Entity>();
            private readonly Dictionary<ulong, Entity> _groups = new Dictionary<ulong, Entity>();
            private readonly List<FixedString32Bytes> _groupNames = new List<FixedString32Bytes>();
            /// <summary>The loaded groups saved without a name, in the save's order.</summary>
            private readonly List<Entity> _unnamedGroups = new List<Entity>();
            /// <summary>PersistentIds of the loaded groups that go back into a location.</summary>
            private readonly List<ulong> _fieldGroupIds = new List<ulong>();
            /// <summary>Loaded characters saved as fallen and not yet placed back into a group in a location.</summary>
            private readonly Dictionary<Entity, CharacterRecord> _fallen = new Dictionary<Entity, CharacterRecord>();
            /// <summary>Character items that no longer fit their slot; they go to the stash after its own slots.</summary>
            private readonly List<ItemStack> _toStash = new List<ItemStack>();
            private int _activeCharacterLimit;
            private int _activeCharacters;
            private uint _tick;

            public LoadPass(EntityManager entities, EntityCommandBuffer commands, List<string> warnings)
            {
                _entities = entities;
                _commands = commands;
                _warnings = warnings;
                _content = GetSingleton<ContentDatabase>().Blob;
                _config = GetSingleton<SimConfig>();
                _decisions = GetSingleton<DecisionRules>();
                _combat = GetSingleton<CombatRules>();
                _stats = GetSingleton<StatRules>();
            }

            public void Run(SaveGame save)
            {
                RestorePlayer(save);
                IndexInstances(save.Instances);
                foreach (var character in save.Characters)
                {
                    if (character != null && character.Id != 0)
                    {
                        _characterIds.Add(character.Id);
                    }
                }

                foreach (var character in save.Characters)
                {
                    RestoreCharacter(character);
                }

                RestoreStash(save.Stash);
                RestoreBuyback(save.Buyback);
                RestoreQuests(save);
                foreach (var group in save.Groups)
                {
                    RestoreGroup(group);
                }

                NameUnnamedGroups();

                foreach (var record in _fallen.Values)
                {
                    Warn($"Character '{record.Name}' was saved as fallen outside a group in a location; it is loaded as living.");
                }

                RestoreObservedGroup(save.ObservedGroupId);
                RestorePersistentIds(save.NextPersistentId);
            }

            private void RestorePlayer(SaveGame save)
            {
                _tick = save.Tick;
                _commands.SetComponent(GetSingletonEntity<SimClock>(), new SimClock { Tick = save.Tick });
                if (save.RandomState == 0)
                {
                    Warn("The saved random state is invalid; the current one is kept.");
                }
                else
                {
                    _commands.SetComponent(GetSingletonEntity<SimRandom>(), new SimRandom { Value = new Random { state = save.RandomState } });
                }

                if (save.Gold < 0)
                {
                    Warn($"The saved gold {save.Gold} is negative; it is loaded as 0.");
                }

                _commands.SetComponent(GetSingletonEntity<PlayerWallet>(), new PlayerWallet { Gold = Math.Max(0, save.Gold) });
                _activeCharacterLimit = Math.Max(save.ActiveCharacterLimit, _config.StartingActiveCharacterLimit);
                _commands.SetComponent(GetSingletonEntity<ActiveCharacterLimit>(), new ActiveCharacterLimit { Value = _activeCharacterLimit });
            }

            private void IndexInstances(List<ItemInstanceRecord> records)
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

            private void RestoreCharacter(CharacterRecord? record)
            {
                if (record == null)
                {
                    Warn("An empty character record is skipped.");
                    return;
                }

                int classIndex = _content.Value.FindClass(new ContentId(record.ClassId));
                if (classIndex < 0)
                {
                    Warn($"Character '{record.Name}' has an unknown class {record.ClassId}; it is not loaded.");
                    return;
                }

                if (!TryMarkLoaded(record.Id))
                {
                    Warn($"Character '{record.Name}' has the id {record.Id} that is empty or already taken; it is not loaded.");
                    return;
                }

                ref var characterClass = ref _content.Value.Classes[classIndex];
                int level = Math.Max(1, record.Level);
                if (level != record.Level)
                {
                    Warn($"Character '{record.Name}' has level {record.Level}; it is loaded at level 1.");
                }

                var name = new FixedString64Bytes();
                name.CopyFromTruncated(record.Name ?? string.Empty);
                var stats = GetSingleton<LevelingRules>().CalculateBaseStats(characterClass.BaseStats, characterClass.GrowthPerLevel, level);
                var character = new CharacterFactory(_commands).Create(record.Id, name, ref characterClass, stats, AppearanceOf(record), _config, _decisions);
                _commands.SetComponent(character, new Character { ClassId = characterClass.Id, Level = level, Xp = Math.Max(0, record.Xp) });
                _commands.SetComponent(character, new Control { Mode = ControlOf(record) });
                _commands.SetComponent(character, new HealThreshold { Percent = HealThresholdOf(record) });
                _commands.SetComponent(character, new SearchRadius { Value = SearchRadiusOf(record) });

                var knownSkills = RestoreLearnedSkills(character, ref characterClass, record, out int slotBonus);
                RestoreInventory(character, record, _config.InventorySlotCount + slotBonus);
                RestoreEquipment(character, record, knownSkills);
                RestoreSkillBar(character, record, knownSkills);
                RestoreCooldowns(character, record, characterClass.BasicAttackSkillId);
                _commands.SetComponentEnabled<StatsDirty>(character, true);
                _commands.SetComponentEnabled<PermanentStatsChanged>(character, true);
                _characters.Add(record.Id, character);
                if (record.IsFallen)
                {
                    _fallen.Add(character, record);
                }
            }

            /// <summary>
            /// The saved look, part by part, the body first: a missing part (id 0, a save written before looks were kept)
            /// loads as its default (the body's first hairstyle, the first skin tone, no beard) silently; an unknown body loads
            /// as the male body, an unknown option as that default, a hairstyle of the other body (a save from before each
            /// hairstyle had one body, decision 57) as the body's first, and a beard on a female body as none, each with a
            /// warning.
            /// </summary>
            private Appearance AppearanceOf(CharacterRecord record)
            {
                ref var options = ref _content.Value.Appearance;
                var look = options.Default;
                if (options.IsKnownBody(record.Body))
                {
                    look.Body = record.Body;
                }
                else
                {
                    Warn($"Character '{record.Name}' has an unknown body {(int)record.Body}; it is loaded as {look.Body}.");
                }

                look.Hair = options.FirstHairstyle(look.Body);
                var hair = new ContentId(record.Hair);
                if (options.HasHairstyle(look.Body, hair))
                {
                    look.Hair = hair;
                }
                else if (options.IsKnownHairstyle(hair))
                {
                    Warn($"Character '{record.Name}' has hairstyle {record.Hair}, not one of its body's ({look.Body}); it is loaded with the body's first.");
                }
                else if (!hair.IsNone)
                {
                    Warn($"Character '{record.Name}' has an unknown hairstyle {record.Hair}; it is loaded with the body's first.");
                }

                var skin = new ContentId(record.Skin);
                if (options.HasSkinTone(skin))
                {
                    look.Skin = skin;
                }
                else if (!skin.IsNone)
                {
                    Warn($"Character '{record.Name}' has an unknown skin tone {record.Skin}; it is loaded with the first one.");
                }

                var beard = new ContentId(record.Beard);
                if (!beard.IsNone && !options.HasBeard(beard))
                {
                    Warn($"Character '{record.Name}' has an unknown beard {record.Beard}; it is loaded without one.");
                }
                else if (!beard.IsNone && look.Body == BodyType.Female)
                {
                    Warn($"Character '{record.Name}' has a beard on a female body; it is loaded without one.");
                }
                else
                {
                    look.Beard = beard;
                }

                return look;
            }

            /// <summary>An unknown mode (the loader takes any SaveGame, not only parsed JSON) loads as Auto, with a warning.</summary>
            private ControlMode ControlOf(CharacterRecord record)
            {
                if (Enum.IsDefined(typeof(ControlMode), record.Control))
                {
                    return record.Control;
                }

                Warn($"Character '{record.Name}' has an unknown control mode {(int)record.Control}; it is loaded as {ControlMode.Auto}.");
                return ControlMode.Auto;
            }

            /// <summary>An unknown mode (the loader takes any SaveGame, not only parsed JSON) loads as Defend, with a warning.</summary>
            private GroupTargetMode TargetModeOf(GroupRecord record)
            {
                if (Enum.IsDefined(typeof(GroupTargetMode), record.TargetMode))
                {
                    return record.TargetMode;
                }

                Warn($"Group {record.Id} has an unknown target mode {(int)record.TargetMode}; it is loaded as {GroupTargetMode.Defend}.");
                return GroupTargetMode.Defend;
            }

            /// <summary>
            /// 0 (a save written before the distance was kept) or not a number loads as the default, silently; any other
            /// value outside MinSearchRadius…MaxSearchRadius is clamped into it, with a warning.
            /// </summary>
            private float SearchRadiusOf(CharacterRecord record)
            {
                if (record.SearchRadius == 0f || float.IsNaN(record.SearchRadius))
                {
                    return _decisions.DefaultSearchRadius;
                }

                float radius = Math.Clamp(record.SearchRadius, _decisions.MinSearchRadius, _decisions.MaxSearchRadius);
                if (radius != record.SearchRadius)
                {
                    Warn($"Character '{record.Name}' has a search distance of {record.SearchRadius.ToString(CultureInfo.InvariantCulture)}; it is loaded as {radius.ToString(CultureInfo.InvariantCulture)}.");
                }

                return radius;
            }

            private int HealThresholdOf(CharacterRecord record)
            {
                int percent = Math.Clamp(record.HealThresholdPercent, 0, 100);
                if (percent != record.HealThresholdPercent)
                {
                    Warn($"Character '{record.Name}' has a heal threshold of {record.HealThresholdPercent}%; it is loaded as {percent}%.");
                }

                return percent;
            }

            /// <summary>
            /// Appends the learned skills that still exist to the class skills the factory added, and returns every skill
            /// the character knows (the basic attack aside) and the inventory slots the learned passives give.
            /// </summary>
            private HashSet<int> RestoreLearnedSkills(Entity character, ref ClassBlob characterClass, CharacterRecord record, out int slotBonus)
            {
                var known = new HashSet<int>();
                for (int s = 0; s < characterClass.SkillIds.Length; s++)
                {
                    if (characterClass.SkillIds[s] != characterClass.BasicAttackSkillId)
                    {
                        known.Add(characterClass.SkillIds[s].Value);
                    }
                }

                slotBonus = 0;
                foreach (int skillId in record.LearnedSkills)
                {
                    int skillIndex = _content.Value.FindSkill(new ContentId(skillId));
                    if (skillIndex < 0)
                    {
                        Warn($"Character '{record.Name}' knew an unknown skill {skillId}; it is forgotten.");
                        continue;
                    }

                    if (skillId == characterClass.BasicAttackSkillId.Value || !known.Add(skillId))
                    {
                        continue;
                    }

                    _commands.AppendToBuffer(character, new KnownSkill { SkillId = new ContentId(skillId) });
                    slotBonus += _content.Value.Skills[skillIndex].InventorySlotBonus;
                }

                return known;
            }

            private void RestoreInventory(Entity character, CharacterRecord record, int size)
            {
                var inventory = _commands.SetBuffer<InventorySlot>(character);
                inventory.Resize(size, NativeArrayOptions.ClearMemory);
                foreach (var slot in record.Inventory)
                {
                    string place = $"Character '{record.Name}' inventory slot {slot?.Slot}";
                    if (!TryReadStack(slot, place, out var stack))
                    {
                        continue;
                    }

                    if (slot!.Slot < 0 || slot.Slot >= size || !inventory[slot.Slot].IsEmpty)
                    {
                        MoveToStash(stack, $"{place} no longer exists or is taken");
                        continue;
                    }

                    inventory[slot.Slot] = new InventorySlot { ItemId = stack.ItemId, Count = stack.Count, Instance = stack.Instance, IsLocked = stack.IsLocked };
                }
            }

            /// <param name="knownSkills">Every skill the character knows, as RestoreLearnedSkills returns them.</param>
            private void RestoreEquipment(Entity character, CharacterRecord record, HashSet<int> knownSkills)
            {
                var layout = default(EquipmentLayout);
                var fit = default(EquipmentFit);
                var equipment = _commands.SetBuffer<EquipmentSlot>(character);
                equipment.Resize(layout.Count, NativeArrayOptions.ClearMemory);
                for (int slot = 0; slot < layout.Count; slot++)
                {
                    equipment[slot] = new EquipmentSlot { Kind = layout.KindAt(slot) };
                }

                foreach (var slot in record.Equipment)
                {
                    string place = $"Character '{record.Name}' equipment slot {slot?.Slot}";
                    var asStack = slot == null ? null : new ItemSlotRecord { Slot = slot.Slot, ItemId = slot.ItemId, Count = 1, InstanceId = slot.InstanceId, IsLocked = slot.IsLocked };
                    if (!TryReadStack(asStack, place, out var stack))
                    {
                        continue;
                    }

                    ref var item = ref _content.Value.Items[_content.Value.FindItem(stack.ItemId)];
                    bool fits = slot!.Slot >= 0 && slot.Slot < layout.Count && equipment[slot.Slot].IsEmpty
                        && item.Kind == ItemKind.Equipment && fit.Fits(item.Equipment, layout.KindAt(slot.Slot));
                    if (!fits)
                    {
                        MoveToStash(stack, $"{place} no longer fits its item");
                        continue;
                    }

                    equipment[slot.Slot] = new EquipmentSlot { Kind = layout.KindAt(slot.Slot), ItemId = stack.ItemId, Instance = stack.Instance, IsLocked = stack.IsLocked };
                }

                FreeOffHand(equipment, layout, record.Name, MayDualWield(knownSkills));
            }

            /// <summary>
            /// The hands as EquipmentFit.AreHandsValid has them, else the off hand's item goes to the stash (not the bag,
            /// which may be full): content may have made a weapon two-handed since the save, and a weapon in the off hand
            /// needs a known dual-wield skill.
            /// </summary>
            private void FreeOffHand(DynamicBuffer<EquipmentSlot> equipment, EquipmentLayout layout, string characterName, bool mayDualWield)
            {
                int mainHand = SlotOfKind(layout, EquipmentSlotKind.MainHand);
                int offHand = SlotOfKind(layout, EquipmentSlotKind.OffHand);
                var fit = default(EquipmentFit);
                var mainType = TypeOf(equipment[mainHand].ItemId);
                var offType = TypeOf(equipment[offHand].ItemId);
                if (fit.AreHandsValid(mainType, offType, mayDualWield))
                {
                    return;
                }

                Warn(fit.BlocksOffHand(mainType)
                    ? $"Character '{characterName}' holds a two-handed weapon; its off-hand item is moved to the stash."
                    : $"Character '{characterName}' knows no skill for a weapon in the off hand (Dual wield); its off-hand weapon is moved to the stash.");
                var offHandItem = equipment[offHand];
                _toStash.Add(new ItemStack { ItemId = offHandItem.ItemId, Count = 1, Instance = offHandItem.Instance, IsLocked = offHandItem.IsLocked });
                equipment[offHand] = new EquipmentSlot { Kind = EquipmentSlotKind.OffHand };
            }

            /// <summary>None for an empty slot.</summary>
            private EquipmentType TypeOf(ContentId itemId)
            {
                int item = itemId.IsNone ? -1 : _content.Value.FindItem(itemId);
                return item < 0 ? EquipmentType.None : _content.Value.Items[item].Equipment;
            }

            /// <summary>Whether a known skill allows dual wielding (EquipmentFit.AllowsDualWield).</summary>
            private bool MayDualWield(HashSet<int> knownSkills)
            {
                var fit = default(EquipmentFit);
                foreach (int skillId in knownSkills)
                {
                    if (fit.AllowsDualWield(ref _content.Value, new ContentId(skillId)))
                    {
                        return true;
                    }
                }

                return false;
            }

            private int SlotOfKind(EquipmentLayout layout, EquipmentSlotKind kind)
            {
                int slot = layout.SlotOf(kind);
                return slot >= 0 ? slot : throw new InvalidOperationException($"The equipment layout has no {kind} slot.");
            }

            private void RestoreSkillBar(Entity character, CharacterRecord record, HashSet<int> knownSkills)
            {
                var skillBar = _commands.SetBuffer<SkillBarSlot>(character);
                skillBar.Resize(_config.SkillBarSlotCount, NativeArrayOptions.ClearMemory);
                foreach (var slot in record.SkillBar)
                {
                    string place = $"Character '{record.Name}' skill bar slot {slot?.Slot}";
                    if (slot == null || slot.Slot < 0 || slot.Slot >= skillBar.Length || slot.SkillId != 0 && slot.ItemId != 0)
                    {
                        Warn($"{place} is empty, out of range or holds both a skill and an item; it is cleared.");
                        continue;
                    }

                    var fit = default(SkillBarFit);
                    bool isValid = slot.SkillId != 0
                        ? knownSkills.Contains(slot.SkillId) && fit.CanHoldSkill(_content, new ContentId(slot.SkillId))
                        : fit.CanHoldItem(_content, new ContentId(slot.ItemId));
                    if (!isValid || !skillBar[slot.Slot].SkillId.IsNone || !skillBar[slot.Slot].ItemId.IsNone || HoldsAlready(skillBar, slot))
                    {
                        Warn($"{place} holds a skill or item the bar can't hold, or repeats a slot, skill or item; it is cleared.");
                        continue;
                    }

                    skillBar[slot.Slot] = new SkillBarSlot { SkillId = new ContentId(slot.SkillId), ItemId = new ContentId(slot.ItemId), IsLooped = slot.IsLooped };
                }
            }

            /// <summary>
            /// Ready ticks from the restored clock; an older save without cooldowns leaves every skill ready. A cooldown
            /// longer than its skill's longest (a clock that ran backwards) is cut to that longest, with a warning.
            /// </summary>
            private void RestoreCooldowns(Entity character, CharacterRecord record, ContentId basicAttackId)
            {
                var editor = new SkillCooldownEditor(_commands.SetBuffer<SkillCooldown>(character));
                var restored = new HashSet<int>();
                foreach (var cooldown in record.Cooldowns ?? new List<SkillCooldownRecord>())
                {
                    int skillIndex = cooldown == null ? -1 : _content.Value.FindSkill(new ContentId(cooldown.SkillId));
                    if (skillIndex < 0 || !restored.Add(cooldown!.SkillId))
                    {
                        Warn($"Character '{record.Name}' has a cooldown of an unknown or repeated skill {cooldown?.SkillId}; it is skipped.");
                        continue;
                    }

                    var skillId = new ContentId(cooldown.SkillId);
                    uint longest = LongestCooldownOf(ref _content.Value.Skills[skillIndex], skillId == basicAttackId);
                    uint remaining = Math.Min(cooldown.RemainingTicks, longest);
                    if (remaining != cooldown.RemainingTicks)
                    {
                        Warn($"Character '{record.Name}' has a cooldown of {cooldown.RemainingTicks} ticks for skill {cooldown.SkillId}, longer than the skill's longest of {longest}; it is loaded as {longest}.");
                    }

                    editor.SetReadyTick(skillId, _tick + Math.Min(remaining, uint.MaxValue - _tick));
                }
            }

            /// <summary>The skill's cooldown at the slowest attack speed (only the basic attack's depends on it).</summary>
            private uint LongestCooldownOf(ref SkillBlob skill, bool isBasicAttack)
            {
                return (uint)Math.Max(0, _combat.CalculateCooldownTicks(skill.CooldownTicks, isBasicAttack, _stats.MinSpeedPercent));
            }

            private bool HoldsAlready(DynamicBuffer<SkillBarSlot> skillBar, SkillBarSlotRecord slot)
            {
                for (int i = 0; i < skillBar.Length; i++)
                {
                    if ((slot.SkillId != 0 && skillBar[i].SkillId.Value == slot.SkillId) || (slot.ItemId != 0 && skillBar[i].ItemId.Value == slot.ItemId))
                    {
                        return true;
                    }
                }

                return false;
            }

            private void RestoreStash(List<ItemSlotRecord> records)
            {
                var stash = _commands.SetBuffer<InventorySlot>(GetSingletonEntity<SharedStash>());
                int size = records.Where(slot => slot != null && slot.Slot >= 0 && slot.Slot < MaxStashSlot).Select(slot => slot.Slot + 1).DefaultIfEmpty(0).Max();
                stash.Resize(size, NativeArrayOptions.ClearMemory);
                foreach (var slot in records)
                {
                    string place = $"Stash slot {slot?.Slot}";
                    if (!TryReadStack(slot, place, out var stack))
                    {
                        continue;
                    }

                    if (slot!.Slot < 0 || slot.Slot >= size || !stash[slot.Slot].IsEmpty)
                    {
                        MoveToStash(stack, $"{place} is out of range or taken");
                        continue;
                    }

                    stash[slot.Slot] = new InventorySlot { ItemId = stack.ItemId, Count = stack.Count, Instance = stack.Instance, IsLocked = stack.IsLocked };
                }

                foreach (var stack in _toStash)
                {
                    PlaceInStash(stash, stack);
                }

                while (stash.Length > 0 && stash[stash.Length - 1].IsEmpty)
                {
                    stash.RemoveAt(stash.Length - 1);
                }
            }

            private void PlaceInStash(DynamicBuffer<InventorySlot> stash, ItemStack stack)
            {
                var slot = new InventorySlot { ItemId = stack.ItemId, Count = stack.Count, Instance = stack.Instance, IsLocked = stack.IsLocked };
                for (int i = 0; i < stash.Length; i++)
                {
                    if (stash[i].IsEmpty)
                    {
                        stash[i] = slot;
                        return;
                    }
                }

                stash.Add(slot);
            }

            private void RestoreBuyback(List<BuybackRecord> records)
            {
                int capacity = GetSingleton<EconomyRules>().BuybackCapacity;
                var valid = records.Where(entry => entry != null && entry.Count > 0 && entry.Price >= 0 && _content.Value.FindItem(new ContentId(entry.ItemId)) >= 0).ToList();
                if (valid.Count != records.Count)
                {
                    Warn($"{records.Count - valid.Count} recent sales hold an unknown item or invalid numbers; they can't be bought back.");
                }

                if (valid.Count > capacity)
                {
                    Warn($"Only the last {capacity} of {valid.Count} recent sales are kept.");
                    valid = valid.Skip(valid.Count - capacity).ToList();
                }

                // Sale ids aren't saved; the restored entries continue this world's counter, so an id seen before the
                // load can never name one of them.
                var list = GetSingletonEntity<BuybackList>();
                var buyback = _commands.SetBuffer<BuybackEntry>(list);
                ulong saleId = GetSingleton<BuybackList>().LastSaleId;
                foreach (var entry in valid)
                {
                    var itemId = new ContentId(entry.ItemId);
                    int maxStack = _content.Value.Items[_content.Value.FindItem(itemId)].MaxStack;
                    int count = entry.Count;
                    long price = entry.Price;
                    if (count > maxStack)
                    {
                        Warn($"A recent sale holds {count} items, but a stack now takes {maxStack}; only {maxStack} can be bought back, for their share of the price.");
                        price = entry.Price / count * maxStack + entry.Price % count * maxStack / count;
                        count = maxStack;
                    }

                    var instance = ResolveInstance(entry.InstanceId, itemId, "A recent sale");
                    buyback.Add(new BuybackEntry { SaleId = ++saleId, ItemId = itemId, Count = count, Instance = instance, Price = price });
                }

                _commands.SetComponent(list, new BuybackList { LastSaleId = saleId });
            }

            private void RestoreQuests(SaveGame save)
            {
                var questLog = GetSingletonEntity<QuestLog>();
                var active = _commands.SetBuffer<ActiveQuest>(questLog);
                var taken = new HashSet<int>();
                foreach (var record in save.ActiveQuests)
                {
                    int questIndex = record == null ? -1 : _content.Value.FindQuest(new ContentId(record.QuestId));
                    if (questIndex < 0 || !taken.Add(record!.QuestId))
                    {
                        Warn($"A taken quest {record?.QuestId} is unknown or repeated; it is dropped.");
                        continue;
                    }

                    if (active.Length >= _config.MaxActiveQuests)
                    {
                        Warn($"Only {_config.MaxActiveQuests} quests can be taken at once; quest {record.QuestId} is dropped.");
                        continue;
                    }

                    var progress = default(int4);
                    int objectives = Math.Min(_content.Value.Quests[questIndex].Objectives.Length, record.Progress.Count);
                    for (int o = 0; o < objectives; o++)
                    {
                        progress[o] = Math.Max(0, record.Progress[o]);
                    }

                    active.Add(new ActiveQuest { QuestId = new ContentId(record.QuestId), Progress = progress });
                }

                var completed = _commands.SetBuffer<CompletedQuest>(questLog);
                var done = new HashSet<int>();
                foreach (int questId in save.CompletedQuests)
                {
                    if (_content.Value.FindQuest(new ContentId(questId)) < 0)
                    {
                        Warn($"A completed quest {questId} is unknown; it is dropped.");
                        continue;
                    }

                    if (done.Add(questId))
                    {
                        completed.Add(new CompletedQuest { QuestId = new ContentId(questId) });
                    }
                }
            }

            private void RestoreGroup(GroupRecord? record)
            {
                if (record == null || !TryMarkLoaded(record.Id))
                {
                    Warn($"A group record is empty or has the id {record?.Id} that is empty or already taken; it is skipped.");
                    return;
                }

                var members = new List<Entity>();
                foreach (ulong memberId in record.Members)
                {
                    if (!_characters.TryGetValue(memberId, out var character) || members.Contains(character))
                    {
                        Warn($"Group {record.Id} lists character {memberId}, which was not loaded or is listed twice; the group goes on without it.");
                        continue;
                    }

                    if (_activeCharacters >= _activeCharacterLimit)
                    {
                        Warn($"Group {record.Id} would exceed the active character limit of {_activeCharacterLimit}; character {memberId} stays in the pool.");
                        continue;
                    }

                    members.Add(character);
                    _activeCharacters++;
                    _characters.Remove(memberId);
                }

                if (members.Count == 0)
                {
                    Warn($"Group {record.Id} has no members left; it is skipped.");
                    return;
                }

                var group = _commands.CreateEntity();
                _groups.Add(record.Id, group);
                _commands.AddComponent(group, new PersistentId { Value = record.Id });
                _commands.AddComponent(group, new Group { Location = Entity.Null });
                _commands.AddComponent(group, new GroupTactics { Mode = TargetModeOf(record) });
                RestoreGroupName(group, record.Name);
                var entries = _commands.AddBuffer<GroupMemberEntry>(group);
                foreach (var character in members)
                {
                    entries.Add(new GroupMemberEntry { Character = character });
                    _commands.SetComponent(character, new GroupMember { Group = group });
                }

                if (record.LocationId == 0)
                {
                    return;
                }

                var locationId = new ContentId(record.LocationId);
                int locationIndex = _content.Value.FindLocation(locationId);
                if (locationIndex < 0)
                {
                    Warn($"Group {record.Id} was in an unknown location {record.LocationId}; it stays in the hub.{TakeFallenAsLiving(members)}");
                    return;
                }

                if (_content.Value.Locations[locationIndex].IsHub)
                {
                    // A pending send to the hub is written as is; a reentry there would be refused and leave the dead
                    // members fallen in a hub group, so it is repaired like an unknown location.
                    Warn($"Group {record.Id} was saved going into the hub location {record.LocationId}; it stays in the hub.{TakeFallenAsLiving(members)}");
                    return;
                }

                RestoreFallen(members);
                _commands.AddComponent(group, new ReenterLocation { LocationId = locationId });
                _fieldGroupIds.Add(record.Id);
            }

            private void RestoreGroupName(Entity group, string? saved)
            {
                var name = default(GroupNames).Trim(default(GroupNames).Cut(saved ?? string.Empty));
                if (name.IsEmpty)
                {
                    _unnamedGroups.Add(group);
                    return;
                }

                _groupNames.Add(name);
                _commands.AddComponent(group, new GroupName { Value = name });
            }

            /// <summary>Gives each group saved without a name (by a game from before names) its default one, once every saved name is known.</summary>
            private void NameUnnamedGroups()
            {
                using var taken = new NativeHashSet<FixedString32Bytes>(_groupNames.Count + _unnamedGroups.Count, Allocator.Temp);
                foreach (var name in _groupNames)
                {
                    taken.Add(name);
                }

                foreach (var group in _unnamedGroups)
                {
                    var name = default(GroupNames).FindDefault(taken);
                    taken.Add(name);
                    _commands.AddComponent(group, new GroupName { Value = name });
                }
            }

            /// <summary>
            /// For a repaired group that stays in the hub: takes its members saved as fallen out of the fallen set, so they
            /// load as living and are not warned about again at the end of the load; returns the sentence naming them for
            /// the group's own warning, empty when nobody was fallen.
            /// </summary>
            private string TakeFallenAsLiving(List<Entity> members)
            {
                var names = new List<string>();
                foreach (var character in members)
                {
                    if (_fallen.Remove(character, out var record))
                    {
                        names.Add($"'{record.Name}'");
                    }
                }

                return names.Count == 0 ? string.Empty : $" Fallen {string.Join(", ", names)} loaded as living.";
            }

            /// <summary>
            /// Marks the members saved as fallen fallen again, their fall as many ticks before the restored clock as the
            /// save says (at most back to tick 0). Body stays Entity.Null: SendGroupSystem lays the body at the entry when
            /// the group goes back in. Besides FallenMembers, the one writer of Fallen.
            /// </summary>
            private void RestoreFallen(List<Entity> members)
            {
                foreach (var character in members)
                {
                    if (!_fallen.Remove(character, out var record))
                    {
                        continue;
                    }

                    uint fellAt = _tick - Math.Min(record.FallenTicks, _tick);
                    _commands.SetComponent(character, new Fallen { Tick = fellAt });
                    _commands.SetComponentEnabled<Fallen>(character, true);
                }
            }

            /// <summary>
            /// Watches the saved group again, wherever it is; when the save names none (the hub view, or an older save) or
            /// a group that was not loaded, the group with the lowest id among those going back into a location; with
            /// none, nothing (the world starts in the hub view). Asked for with the request the player's command makes,
            /// so ObserveGroupSystem stays the one place that switches the watched group.
            /// </summary>
            private void RestoreObservedGroup(ulong savedId)
            {
                if (savedId != 0 && !_groups.ContainsKey(savedId))
                {
                    Warn($"The watched group {savedId} was not loaded; the first group in a location, if any, is watched instead.");
                }

                if (!_groups.TryGetValue(savedId, out var group))
                {
                    if (_fieldGroupIds.Count == 0)
                    {
                        return;
                    }

                    group = _groups[_fieldGroupIds.Min()];
                }

                var request = _commands.CreateEntity();
                _commands.AddComponent(request, new ObserveGroupRequest { Group = group });
            }

            /// <summary>
            /// Continues the allocator after every loaded id and gives the entities the world made before the load (the
            /// enemies of its first tick) fresh ids after them, so no two entities share one.
            /// </summary>
            private void RestorePersistentIds(ulong savedNextId)
            {
                ulong next = Math.Max(Math.Max(savedNextId, 1UL), _loadedIds.Count == 0 ? 1UL : _loadedIds.Max() + 1);
                using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<PersistentId>().Build(_entities);
                using var existing = query.ToEntityArray(Allocator.Temp);
                using var existingIds = query.ToComponentDataArray<PersistentId>(Allocator.Temp);
                foreach (int index in Enumerable.Range(0, existing.Length).OrderBy(i => existingIds[i].Value))
                {
                    _commands.SetComponent(existing[index], new PersistentId { Value = next++ });
                }

                _commands.SetComponent(GetSingletonEntity<PersistentIdAllocator>(), new PersistentIdAllocator { NextValue = next });
            }

            /// <summary>Checks a saved stack against the content and loads its upgrades; false (with a warning) when it can't be loaded.</summary>
            private bool TryReadStack(ItemSlotRecord? slot, string place, out ItemStack stack)
            {
                stack = default;
                if (slot == null || slot.Count < 1)
                {
                    Warn($"{place} is empty or holds no items; it is cleared.");
                    return false;
                }

                var itemId = new ContentId(slot.ItemId);
                if (_content.Value.FindItem(itemId) < 0)
                {
                    Warn($"{place} holds an unknown item {slot.ItemId}; it is cleared.");
                    return false;
                }

                int maxStack = _content.Value.Items[_content.Value.FindItem(itemId)].MaxStack;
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
                        _toStash.Add(new ItemStack { ItemId = itemId, Count = Math.Min(rest, maxStack), IsLocked = slot.IsLocked });
                    }
                }

                stack = new ItemStack { ItemId = itemId, Count = count, Instance = ResolveInstance(slot.InstanceId, itemId, place), IsLocked = slot.IsLocked };
                return true;
            }

            /// <summary>Creates the saved upgrades of an item the first time a slot points at them; Entity.Null for a fresh item.</summary>
            private Entity ResolveInstance(ulong instanceId, ContentId itemId, string place)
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

                int maxLevel = _content.Value.Items[_content.Value.FindItem(itemId)].MaxEnhancementLevel;
                int level = Math.Clamp(record.EnhancementLevel, 0, maxLevel);
                if (level != record.EnhancementLevel)
                {
                    Warn($"{place}: enhancement +{record.EnhancementLevel} is out of range; it is loaded as +{level}.");
                }

                return new ItemInstanceFactory(_commands).Create(itemId, instanceId, level);
            }

            private void MoveToStash(ItemStack stack, string reason)
            {
                Warn($"{reason}; the item is moved to the stash.");
                _toStash.Add(stack);
            }

            private bool TryMarkLoaded(ulong id)
            {
                return id != 0 && _loadedIds.Add(id);
            }

            private void Warn(string warning)
            {
                _warnings.Add(warning);
            }

            private T GetSingleton<T>() where T : unmanaged, IComponentData
            {
                using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<T>().Build(_entities);
                return query.GetSingleton<T>();
            }

            private Entity GetSingletonEntity<T>() where T : unmanaged, IComponentData
            {
                using var query = new EntityQueryBuilder(Allocator.Temp).WithAll<T>().Build(_entities);
                return query.GetSingletonEntity();
            }
        }
    }
}
