using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Records, into a command buffer, a character in the pool, not fallen and not on its way back (Rejoining),
    /// with the given look (the caller rolls or loads it; the factory only adds it): stats from the given base stats,
    /// autobattle (the systems that hire switch it to manual control), empty inventory and equipment, the default heal and
    /// mana thresholds and search distance, its class's auto-attack setting, auto-loot on, no skill cooldowns, the class
    /// skills except the basic attack as known skills, none of its toggles switched on, and a skill bar with them, looped but
    /// for a toggle, from slot 0. <see cref="CreateNew"/> also dresses it in its class's starting gear;
    /// <see cref="Create"/> leaves it bare for a caller that fills the equipment itself.
    /// </summary>
    public struct CharacterFactory
    {
        private EntityCommandBuffer _commands;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly StatRules _rules;

        /// <param name="commands">Records the characters.</param>
        /// <param name="content">The content the classes given to the methods come from.</param>
        /// <param name="rules">Give a character its final stats, those of its level with bare hands, before RecalculateStatsSystem first counts it.</param>
        public CharacterFactory(EntityCommandBuffer commands, BlobAssetReference<ContentBlob> content, in StatRules rules)
        {
            _commands = commands;
            _content = content;
            _rules = rules;
        }

        /// <summary>
        /// A newly hired character: it wears fresh copies (no instance, so enhancement 0, as a bought item) of its class's
        /// starting gear, free and outside the inventory; its permanent stats are flagged, so the gear counts from the hire.
        /// </summary>
        public Entity CreateNew(ulong persistentId, in FixedString64Bytes name, ref ClassBlob characterClass, in StatBlock baseStats, in Appearance appearance, in SimConfig config, in DecisionRules decisions)
        {
            return Build(persistentId, name, ref characterClass, 1, baseStats, appearance, config, decisions, true);
        }

        /// <summary>A character with empty equipment, for a caller that restores its own (a loaded save).</summary>
        /// <param name="baseStats">Those of <paramref name="level"/>.</param>
        public Entity Create(ulong persistentId, in FixedString64Bytes name, ref ClassBlob characterClass, int level, in StatBlock baseStats, in Appearance appearance, in SimConfig config, in DecisionRules decisions)
        {
            return Build(persistentId, name, ref characterClass, level, baseStats, appearance, config, decisions, false);
        }

        private Entity Build(ulong persistentId, in FixedString64Bytes name, ref ClassBlob characterClass, int level, in StatBlock baseStats, in Appearance appearance, in SimConfig config, in DecisionRules decisions, bool wearsStartingGear)
        {
            var character = _commands.CreateEntity();
            _commands.AddComponent(character, new PersistentId { Value = persistentId });
            _commands.AddComponent(character, new CharacterName { Value = name });
            _commands.AddComponent(character, new Character { ClassId = characterClass.Id, Level = level, Xp = 0 });
            _commands.AddComponent(character, appearance);
            _commands.AddComponent(character, new BaseStats { Value = baseStats });
            _commands.AddComponent(character, new CharacterStats { Value = characterClass.CharacterStats });
            // Bare hands until ApplyPermanentStatsSystem first reads the equipment.
            _commands.AddComponent<HeldWeapons>(character);
            _commands.AddComponent<Parry>(character);
            _commands.AddComponent<Counter>(character);
            _commands.SetComponentEnabled<Counter>(character, false);
            _commands.AddComponent(character, new FinalStats { Value = _rules.CalculateFinalStats(baseStats, characterClass.CharacterStats, level) });
            _commands.AddBuffer<StatModifier>(character);
            _commands.AddComponent<StatsDirty>(character);
            _commands.AddComponent(character, new Control { Mode = ControlMode.Auto });
            _commands.AddComponent(character, new GroupMember { Group = Entity.Null });
            _commands.AddComponent<Fallen>(character);
            _commands.SetComponentEnabled<Fallen>(character, false);
            _commands.AddComponent<Rejoining>(character);
            _commands.SetComponentEnabled<Rejoining>(character, false);
            _commands.AddComponent(character, new HealThreshold { Percent = config.DefaultHealThresholdPercent });
            _commands.AddComponent(character, new ManaThreshold { Percent = config.DefaultManaThresholdPercent });
            _commands.AddComponent(character, new SearchRadius { Value = decisions.DefaultSearchRadius });
            _commands.AddComponent(character, new AutoAttack { IsOn = characterClass.AutoAttacks });
            _commands.AddComponent(character, new AutoLoot { IsOn = true });
            // Ready ticks of used skills; kept across trips into and out of locations (Yura, 2026-12-06).
            _commands.AddBuffer<SkillCooldown>(character);

            var inventory = _commands.AddBuffer<InventorySlot>(character);
            inventory.Resize(config.InventorySlotCount, NativeArrayOptions.ClearMemory);

            AddEquipment(character, ref characterClass, wearsStartingGear);
            AddKnownSkills(character, ref characterClass);
            // Every toggle is off; a loaded save switches its own back on (CharacterRestorer).
            _commands.AddBuffer<ActiveToggle>(character);
            AddSkillBar(character, ref characterClass, config.SkillBarSlotCount);
            return character;
        }

        private void AddKnownSkills(Entity character, ref ClassBlob characterClass)
        {
            var known = _commands.AddBuffer<KnownSkill>(character);
            for (int s = 0; s < characterClass.SkillIds.Length; s++)
            {
                if (characterClass.SkillIds[s] != characterClass.BasicAttackSkillId)
                {
                    known.Add(new KnownSkill { SkillId = characterClass.SkillIds[s], Level = 1 });
                }
            }
        }

        /// <summary>Every layout slot, empty or with the starting gear (StartingGear).</summary>
        private void AddEquipment(Entity character, ref ClassBlob characterClass, bool wearsStartingGear)
        {
            var equipment = _commands.AddBuffer<EquipmentSlot>(character);
            equipment.ResizeUninitialized(default(EquipmentLayout).Count);
            var gear = default(StartingGear);
            if (wearsStartingGear)
            {
                gear.Wear(ref characterClass, equipment.AsNativeArray());
            }
            else
            {
                gear.Empty(equipment.AsNativeArray());
            }

            _commands.AddComponent<PermanentStatsChanged>(character);
            _commands.SetComponentEnabled<PermanentStatsChanged>(character, wearsStartingGear && characterClass.StartingGear.Length > 0);
        }

        /// <summary>The class's skills in its order but the basic attack and the passive ones, which a bar doesn't hold.</summary>
        private void AddSkillBar(Entity character, ref ClassBlob characterClass, int slotCount)
        {
            var skillBar = _commands.AddBuffer<SkillBarSlot>(character);
            skillBar.Resize(slotCount, NativeArrayOptions.ClearMemory);
            int slot = 0;
            for (int s = 0; s < characterClass.SkillIds.Length && slot < skillBar.Length; s++)
            {
                var skillId = characterClass.SkillIds[s];
                if (skillId == characterClass.BasicAttackSkillId || !default(SkillBarFit).CanHoldSkill(_content, skillId))
                {
                    continue;
                }

                skillBar[slot++] = new SkillBarSlot { SkillId = skillId, IsLooped = default(SkillBarFit).CanLoop(_content, skillId) };
            }
        }
    }
}
