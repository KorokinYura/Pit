using System;
using System.Collections.Generic;
using System.Globalization;
using Pit.Save.Records;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Save.Load
{
    /// <summary>
    /// Restores the saved characters with all they carry: look, learned skills and skill levels, inventory, equipment,
    /// skill bar, switched-on toggles and cooldowns. Their groups are restored by <see cref="GroupRestorer"/>,
    /// which also marks the fallen ones fallen again.
    /// </summary>
    internal sealed class CharacterRestorer
    {
        private const string Warrior = "warrior";
        private const string BattleCry = "battle_cry";

        private readonly LoadContext _context;
        private readonly EntityCommandBuffer _commands;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly SimConfig _config;
        private readonly DecisionRules _decisions;
        private readonly CombatRules _combat;
        private readonly StatRules _stats;
        private readonly bool _isOldSave;

        /// <param name="isOldSave">A save from before the demo, whose warriors had Battle cry from the hire.</param>
        public CharacterRestorer(LoadContext context, bool isOldSave)
        {
            _context = context;
            _isOldSave = isOldSave;
            _commands = context.Commands;
            _content = context.Content;
            _config = context.Config;
            _decisions = context.GetSingleton<DecisionRules>();
            _combat = context.GetSingleton<CombatRules>();
            _stats = context.GetSingleton<StatRules>();
        }

        public void RestoreCharacter(CharacterRecord? record)
        {
            if (record == null)
            {
                _context.Warn("An empty character record is skipped.");
                return;
            }

            int classIndex = _content.Value.FindClass(new ContentId(record.ClassId));
            if (classIndex < 0)
            {
                _context.Warn($"Character '{record.Name}' has an unknown class {record.ClassId}; it is not loaded.");
                return;
            }

            if (!_context.TryMarkLoaded(record.Id))
            {
                _context.Warn($"Character '{record.Name}' has the id {record.Id} that is empty or already taken; it is not loaded.");
                return;
            }

            ref var characterClass = ref _content.Value.Classes[classIndex];
            int level = Math.Max(1, record.Level);
            if (level != record.Level)
            {
                _context.Warn($"Character '{record.Name}' has level {record.Level}; it is loaded at level 1.");
            }

            var name = new FixedString64Bytes();
            name.CopyFromTruncated(record.Name ?? string.Empty);
            var stats = _context.GetSingleton<LevelingRules>().CalculateBaseStats(characterClass.BaseStats, characterClass.GrowthPerLevel, level);
            var character = new CharacterFactory(_commands, _content, _context.GetSingleton<StatRules>()).Create(record.Id, name, ref characterClass, level, stats, AppearanceOf(record), _config, _decisions);
            _commands.SetComponent(character, new Character { ClassId = characterClass.Id, Level = level, Xp = Math.Max(0, record.Xp) });
            _commands.SetComponent(character, new Control { Mode = ControlOf(record) });
            _commands.SetComponent(character, new HealThreshold { Percent = HealThresholdOf(record) });
            _commands.SetComponent(character, new ManaThreshold { Percent = ManaThresholdOf(record) });
            _commands.SetComponent(character, new SearchRadius { Value = SearchRadiusOf(record) });
            bool? savedAutoAttack = record.HoldsBackBasicAttack.HasValue ? !record.HoldsBackBasicAttack.Value : record.AutoAttacks;
            _commands.SetComponent(character, new AutoAttack { IsOn = savedAutoAttack ?? characterClass.AutoAttacks });
            _commands.SetComponent(character, new AutoLoot { IsOn = record.AutoLoots ?? true });

            var knownOrder = KnownSkillsOf(ref characterClass, record, out int slotBonus);
            var knownSkills = new HashSet<int>(knownOrder);
            var levels = LevelsOf(record, knownSkills);
            RestoreKnownSkills(character, knownOrder, levels);
            RestoreInventory(character, record, _config.InventorySlotCount + slotBonus);
            RestoreEquipment(character, record, knownSkills);
            var skillBar = RestoreSkillBar(character, record, knownSkills);
            RestoreToggles(character, record, knownSkills, skillBar);
            RestoreCooldowns(character, record, levels);
            _commands.SetComponentEnabled<StatsDirty>(character, true);
            _commands.SetComponentEnabled<PermanentStatsChanged>(character, true);
            _context.AddCharacter(record.Id, character);
            if (record.IsFallen)
            {
                _context.AddFallen(character, record);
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
                _context.Warn($"Character '{record.Name}' has an unknown body {(int)record.Body}; it is loaded as {look.Body}.");
            }

            look.Hair = options.FirstHairstyle(look.Body);
            var hair = new ContentId(record.Hair);
            if (options.HasHairstyle(look.Body, hair))
            {
                look.Hair = hair;
            }
            else if (options.IsKnownHairstyle(hair))
            {
                _context.Warn($"Character '{record.Name}' has hairstyle {record.Hair}, not one of its body's ({look.Body}); it is loaded with the body's first.");
            }
            else if (!hair.IsNone)
            {
                _context.Warn($"Character '{record.Name}' has an unknown hairstyle {record.Hair}; it is loaded with the body's first.");
            }

            var skin = new ContentId(record.Skin);
            if (options.HasSkinTone(skin))
            {
                look.Skin = skin;
            }
            else if (!skin.IsNone)
            {
                _context.Warn($"Character '{record.Name}' has an unknown skin tone {record.Skin}; it is loaded with the first one.");
            }

            var beard = new ContentId(record.Beard);
            if (!beard.IsNone && !options.HasBeard(beard))
            {
                _context.Warn($"Character '{record.Name}' has an unknown beard {record.Beard}; it is loaded without one.");
            }
            else if (!beard.IsNone && look.Body == BodyType.Female)
            {
                _context.Warn($"Character '{record.Name}' has a beard on a female body; it is loaded without one.");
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

            _context.Warn($"Character '{record.Name}' has an unknown control mode {(int)record.Control}; it is loaded as {ControlMode.Auto}.");
            return ControlMode.Auto;
        }

        /// <summary>
        /// 0 (a save written before the distance was kept) or not a number loads as the default, silently. One above 0 and
        /// below MinSearchRadius loads as that minimum, silently too: it was valid before the minimum was raised. A negative
        /// one or one above MaxSearchRadius is clamped into the range, with a warning.
        /// </summary>
        private float SearchRadiusOf(CharacterRecord record)
        {
            if (record.SearchRadius == 0f || float.IsNaN(record.SearchRadius))
            {
                return _decisions.DefaultSearchRadius;
            }

            float radius = Math.Clamp(record.SearchRadius, _decisions.MinSearchRadius, _decisions.MaxSearchRadius);
            if (record.SearchRadius < 0f || record.SearchRadius > radius)
            {
                _context.Warn($"Character '{record.Name}' has a search distance of {record.SearchRadius.ToString(CultureInfo.InvariantCulture)}; it is loaded as {radius.ToString(CultureInfo.InvariantCulture)}.");
            }

            return radius;
        }

        private int HealThresholdOf(CharacterRecord record)
        {
            int percent = Math.Clamp(record.HealThresholdPercent, 0, 100);
            if (percent != record.HealThresholdPercent)
            {
                _context.Warn($"Character '{record.Name}' has a heal threshold of {record.HealThresholdPercent}%; it is loaded as {percent}%.");
            }

            return percent;
        }

        /// <summary>The config's for a save from before Plan 06 M4, which has none.</summary>
        private int ManaThresholdOf(CharacterRecord record)
        {
            int saved = record.ManaThresholdPercent ?? _config.DefaultManaThresholdPercent;
            int percent = Math.Clamp(saved, 0, 100);
            if (percent != saved)
            {
                _context.Warn($"Character '{record.Name}' has a mana threshold of {saved}%; it is loaded as {percent}%.");
            }

            return percent;
        }

        /// <summary>
        /// Every skill the character knows (basic attacks aside) in the order it knows them: the class skills, as the
        /// factory adds them, then an old save's warrior's Battle cry, then the learned skills that still exist and are nobody's basic attack now (each other one is
        /// forgotten with a warning, but for the class's own basic attack, which was never learned); and the inventory slots
        /// the learned passives give.
        /// </summary>
        private List<int> KnownSkillsOf(ref ClassBlob characterClass, CharacterRecord record, out int slotBonus)
        {
            var order = new List<int>();
            var known = new HashSet<int>();
            for (int s = 0; s < characterClass.SkillIds.Length; s++)
            {
                if (characterClass.SkillIds[s] != characterClass.BasicAttackSkillId)
                {
                    known.Add(characterClass.SkillIds[s].Value);
                    order.Add(characterClass.SkillIds[s].Value);
                }
            }

            // A class skill was never saved as learned: without this the skill, its paid levels and its place on the bar would go.
            var battleCry = new ContentId(BattleCry);
            if (_isOldSave && characterClass.Id == new ContentId(Warrior) && _content.Value.FindSkill(battleCry) >= 0 && known.Add(battleCry.Value))
            {
                order.Add(battleCry.Value);
            }

            slotBonus = 0;
            foreach (int skillId in record.LearnedSkills)
            {
                int skillIndex = _content.Value.FindSkill(new ContentId(skillId));
                if (skillIndex < 0)
                {
                    _context.Warn($"Character '{record.Name}' knew an unknown skill {skillId}; it is forgotten.");
                    continue;
                }

                bool isOwnAttack = skillId == characterClass.BasicAttackSkillId.Value;
                if (_content.Value.Skills[skillIndex].IsBasicAttack && !isOwnAttack)
                {
                    _context.Warn($"Character '{record.Name}' knew skill {skillId}, which is a basic attack now; it is forgotten.");
                    continue;
                }

                if (isOwnAttack || !known.Add(skillId))
                {
                    continue;
                }

                order.Add(skillId);
                slotBonus += _content.Value.Skills[skillIndex].InventorySlotBonus;
            }

            return order;
        }

        /// <summary>
        /// The saved levels of the known skills; a skill without one is at level 1, so an older save without levels loads
        /// every skill at level 1, silently. A level of a skill the character doesn't know (also one no longer in content)
        /// and a repeated one are skipped, a level below 1 loads as 1 and one above the skill's maximum (content that lost
        /// levels) as that maximum, each with a warning.
        /// </summary>
        private Dictionary<int, int> LevelsOf(CharacterRecord record, HashSet<int> knownSkills)
        {
            var levels = new Dictionary<int, int>();
            foreach (var saved in record.SkillLevels ?? new List<SkillLevelRecord>())
            {
                // A learned skill that was forgotten was warned about with the learned skills.
                if (saved != null && !knownSkills.Contains(saved.Skill) && record.LearnedSkills.Contains(saved.Skill))
                {
                    continue;
                }

                if (saved == null || !knownSkills.Contains(saved.Skill) || levels.ContainsKey(saved.Skill))
                {
                    _context.Warn($"Character '{record.Name}' has a level of skill {saved?.Skill} that it doesn't know or that repeats; it is skipped.");
                    continue;
                }

                ref var skill = ref _content.Value.Skills[_content.Value.FindSkill(new ContentId(saved.Skill))];
                int maxLevel = skill.MaxLevel;
                // The range is the skill's (ClampLevel); the comparisons below only choose the warning.
                int level = skill.ClampLevel(saved.Level);
                if (saved.Level > maxLevel)
                {
                    _context.Warn($"Character '{record.Name}' knows skill {saved.Skill} at level {saved.Level}, above its maximum of {maxLevel}; it is loaded at level {maxLevel}.");
                }
                else if (saved.Level < 1)
                {
                    _context.Warn($"Character '{record.Name}' knows skill {saved.Skill} at level {saved.Level}; it is loaded at level 1.");
                }

                levels.Add(saved.Skill, level);
            }

            return levels;
        }

        /// <summary>Rewrites the known skills the factory added (the class skills at level 1) with every known skill at its level.</summary>
        private void RestoreKnownSkills(Entity character, List<int> knownOrder, Dictionary<int, int> levels)
        {
            var known = _commands.SetBuffer<KnownSkill>(character);
            foreach (int skillId in knownOrder)
            {
                known.Add(new KnownSkill { SkillId = new ContentId(skillId), Level = levels.TryGetValue(skillId, out int level) ? level : 1 });
            }
        }

        private void RestoreInventory(Entity character, CharacterRecord record, int size)
        {
            var inventory = _commands.SetBuffer<InventorySlot>(character);
            inventory.Resize(size, NativeArrayOptions.ClearMemory);
            foreach (var slot in record.Inventory)
            {
                string place = $"Character '{record.Name}' inventory slot {slot?.Slot}";
                if (!_context.TryReadStack(slot, place, out var stack))
                {
                    continue;
                }

                if (slot!.Slot < 0 || slot.Slot >= size || !inventory[slot.Slot].IsEmpty)
                {
                    _context.MoveToStash(stack, $"{place} no longer exists or is taken");
                    continue;
                }

                inventory[slot.Slot] = new InventorySlot { ItemId = stack.ItemId, Count = stack.Count, Instance = stack.Instance, IsLocked = stack.IsLocked };
            }
        }

        /// <param name="knownSkills">Every skill the character knows, as KnownSkillsOf returns them.</param>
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
                if (!_context.TryReadStack(asStack, place, out var stack))
                {
                    continue;
                }

                ref var item = ref _content.Value.Items[_content.Value.FindItem(stack.ItemId)];
                bool fits = slot!.Slot >= 0 && slot.Slot < layout.Count && equipment[slot.Slot].IsEmpty
                    && item.Kind == ItemKind.Equipment && fit.Fits(item.Equipment, layout.KindAt(slot.Slot));
                if (!fits)
                {
                    _context.MoveToStash(stack, $"{place} no longer fits its item");
                    continue;
                }

                equipment[slot.Slot] = new EquipmentSlot { Kind = layout.KindAt(slot.Slot), ItemId = stack.ItemId, Instance = stack.Instance, IsLocked = stack.IsLocked };
            }

            FreeOffHand(equipment, layout, record.Name, RightsOf(knownSkills));
        }

        /// <summary>
        /// The hands as EquipmentFit.AreHandsValid has them, else the off hand's item goes to the stash (not the bag,
        /// which may be full): content may have made a weapon two-handed since the save, and a shield beside one and a
        /// weapon in the off hand each need a known skill that allows it.
        /// </summary>
        private void FreeOffHand(DynamicBuffer<EquipmentSlot> equipment, EquipmentLayout layout, string characterName, in HandRights rights)
        {
            int mainHand = SlotOfKind(layout, EquipmentSlotKind.MainHand);
            int offHand = SlotOfKind(layout, EquipmentSlotKind.OffHand);
            var fit = default(EquipmentFit);
            var mainWeapon = WeaponOf(equipment[mainHand].ItemId);
            if (fit.AreHandsValid(mainWeapon, WeaponOf(equipment[offHand].ItemId), rights))
            {
                return;
            }

            _context.Warn(DescribeFreedOffHand(characterName, fit.BlocksOffHand(fit.EquipmentTypeOf(mainWeapon)), rights));
            var offHandItem = equipment[offHand];
            _context.AddToStash(new ItemStack { ItemId = offHandItem.ItemId, Count = 1, Instance = offHandItem.Instance, IsLocked = offHandItem.IsLocked });
            equipment[offHand] = new EquipmentSlot { Kind = EquipmentSlotKind.OffHand };
        }

        private string DescribeFreedOffHand(string characterName, bool isMainTwoHanded, in HandRights rights)
        {
            if (isMainTwoHanded)
            {
                return $"Character '{characterName}' holds a two-handed weapon; its off-hand item is moved to the stash.";
            }

            if (rights.Paired == WeaponType.None)
            {
                return $"Character '{characterName}' knows no skill for a weapon in the off hand (Dual wield); its off-hand weapon is moved to the stash.";
            }

            return $"Character '{characterName}' can't hold its off-hand weapon there, or not beside the main hand's; it is moved to the stash.";
        }

        /// <summary>None for an empty slot.</summary>
        private WeaponType WeaponOf(ContentId itemId)
        {
            int item = itemId.IsNone ? -1 : _content.Value.FindItem(itemId);
            return item < 0 ? WeaponType.None : _content.Value.Items[item].Weapon;
        }

        /// <summary>What the known skills, each one of the content's, allow the hands.</summary>
        private HandRights RightsOf(HashSet<int> knownSkills)
        {
            var rights = default(HandRights);
            foreach (int skillId in knownSkills)
            {
                rights = rights.With(ref _content.Value.Skills[_content.Value.FindSkill(new ContentId(skillId))]);
            }

            return rights;
        }

        private int SlotOfKind(EquipmentLayout layout, EquipmentSlotKind kind)
        {
            int slot = layout.SlotOf(kind);
            return slot >= 0 ? slot : throw new InvalidOperationException($"The equipment layout has no {kind} slot.");
        }

        /// <summary>The bar as restored: each saved slot it can't hold is cleared, with a warning.</summary>
        private DynamicBuffer<SkillBarSlot> RestoreSkillBar(Entity character, CharacterRecord record, HashSet<int> knownSkills)
        {
            var skillBar = _commands.SetBuffer<SkillBarSlot>(character);
            skillBar.Resize(_config.SkillBarSlotCount, NativeArrayOptions.ClearMemory);
            foreach (var slot in record.SkillBar)
            {
                string place = $"Character '{record.Name}' skill bar slot {slot?.Slot}";
                if (slot == null || slot.Slot < 0 || slot.Slot >= skillBar.Length || slot.SkillId != 0 && slot.ItemId != 0)
                {
                    _context.Warn($"{place} is empty, out of range or holds both a skill and an item; it is cleared.");
                    continue;
                }

                var fit = default(SkillBarFit);
                bool isValid = slot.SkillId != 0
                    ? knownSkills.Contains(slot.SkillId) && fit.CanHoldSkill(_content, new ContentId(slot.SkillId))
                    : fit.CanHoldItem(_content, new ContentId(slot.ItemId));
                if (!isValid || !skillBar[slot.Slot].SkillId.IsNone || !skillBar[slot.Slot].ItemId.IsNone || HoldsAlready(skillBar, slot))
                {
                    _context.Warn($"{place} holds a skill or item the bar can't hold, or repeats a slot, skill or item; it is cleared.");
                    continue;
                }

                bool isLooped = slot.IsLooped && fit.CanLoop(_content, new ContentId(slot.SkillId));
                if (isLooped != slot.IsLooped)
                {
                    _context.Warn($"{place} loops a toggle; it is loaded unlooped.");
                }

                skillBar[slot.Slot] = new SkillBarSlot { SkillId = new ContentId(slot.SkillId), ItemId = new ContentId(slot.ItemId), IsLooped = isLooped };
            }

            return skillBar;
        }

        /// <summary>
        /// Switches the saved toggles back on, none asleep. One that is gone from content, that the character doesn't know,
        /// that is no toggle any more or that repeats is dropped, and so is one on no slot of the restored bar (the player
        /// couldn't switch it off) and one beside an earlier toggle of its group, each with a warning. A save from before
        /// toggles has none.
        /// </summary>
        private void RestoreToggles(Entity character, CharacterRecord record, HashSet<int> knownSkills, DynamicBuffer<SkillBarSlot> skillBar)
        {
            var toggles = _commands.SetBuffer<ActiveToggle>(character);
            foreach (int skillId in record.Toggles ?? new List<int>())
            {
                var id = new ContentId(skillId);
                int skillIndex = _content.Value.FindSkill(id);
                bool isKnownToggle = skillIndex >= 0 && knownSkills.Contains(skillId) && _content.Value.Skills[skillIndex].IsToggle;
                if (!isKnownToggle || new ActiveToggleEditor(toggles).IndexOf(id) >= 0)
                {
                    _context.Warn($"Character '{record.Name}' has skill {skillId} switched on, which it doesn't know, is no toggle or repeats; it is switched off.");
                    continue;
                }

                if (!default(SkillBarFit).Holds(skillBar, id))
                {
                    _context.Warn($"Character '{record.Name}' has skill {skillId} switched on, which is on no slot of its skill bar; it is switched off.");
                    continue;
                }

                if (new ActiveToggleEditor(toggles).IndexOfGroup(_content.Value.Skills[skillIndex].ToggleGroupId, ref _content.Value) >= 0)
                {
                    _context.Warn($"Character '{record.Name}' has skill {skillId} switched on beside another toggle of its group; it is switched off.");
                    continue;
                }

                toggles.Add(new ActiveToggle { SkillId = id });
            }
        }

        /// <summary>
        /// Ready ticks from the restored clock; an older save without cooldowns leaves every skill ready. A cooldown
        /// longer than its skill's longest on any level up to the one the character knows (it may have started before a
        /// raise; a longer one comes from a clock that ran backwards, or content that shortened it) is cut to that
        /// longest, with a warning.
        /// </summary>
        /// <param name="levels">The known skills' levels, as LevelsOf returns them; a skill missing from them is at level 1.</param>
        private void RestoreCooldowns(Entity character, CharacterRecord record, Dictionary<int, int> levels)
        {
            var editor = new SkillCooldownEditor(_commands.SetBuffer<SkillCooldown>(character));
            var restored = new HashSet<int>();
            foreach (var cooldown in record.Cooldowns ?? new List<SkillCooldownRecord>())
            {
                int skillIndex = cooldown == null ? -1 : _content.Value.FindSkill(new ContentId(cooldown.SkillId));
                if (skillIndex < 0 || !restored.Add(cooldown!.SkillId))
                {
                    _context.Warn($"Character '{record.Name}' has a cooldown of an unknown or repeated skill {cooldown?.SkillId}; it is skipped.");
                    continue;
                }

                var skillId = new ContentId(cooldown.SkillId);
                int level = levels.TryGetValue(cooldown.SkillId, out int known) ? known : 1;
                uint longest = LongestCooldownOf(ref _content.Value.Skills[skillIndex], level);
                uint remaining = Math.Min(cooldown.RemainingTicks, longest);
                if (remaining != cooldown.RemainingTicks)
                {
                    _context.Warn($"Character '{record.Name}' has a cooldown of {cooldown.RemainingTicks} ticks for skill {cooldown.SkillId}, longer than the skill's longest of {longest}; it is loaded as {longest}.");
                }

                editor.SetReadyTick(skillId, _context.Tick + Math.Min(remaining, uint.MaxValue - _context.Tick));
            }
        }

        /// <summary>
        /// The skill's longest cooldown on levels 1 up to <paramref name="knownLevel"/> (a cooldown started before a raise
        /// keeps its level's length) at the slowest attack speed and, where it is the longer, with a pair of weapons (only a basic
        /// attack's depends on either, and a pair doesn't shoot).
        /// </summary>
        private uint LongestCooldownOf(ref SkillBlob skill, int knownLevel)
        {
            int longest = 0;
            for (int level = 1; level <= skill.ClampLevel(knownLevel); level++)
            {
                int ticks = _combat.CalculateCooldownTicks(skill.AtLevel(level).CooldownTicks, skill.IsBasicAttack, _stats.MinSpeedPercent);
                int pairTicks = skill.IsBasicBlow ? _stats.CalculatePairTicks(ticks) : ticks;
                longest = Math.Max(longest, Math.Max(ticks, pairTicks));
            }

            return (uint)longest;
        }

        /// <summary>For a slot with a skill or an item: whether an earlier slot has the same one.</summary>
        private bool HoldsAlready(DynamicBuffer<SkillBarSlot> skillBar, SkillBarSlotRecord slot)
        {
            if (slot.SkillId != 0)
            {
                return default(SkillBarFit).Holds(skillBar, new ContentId(slot.SkillId));
            }

            for (int i = 0; i < skillBar.Length; i++)
            {
                if (skillBar[i].ItemId.Value == slot.ItemId)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
