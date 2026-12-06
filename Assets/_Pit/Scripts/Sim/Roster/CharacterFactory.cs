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
    /// Records, into a command buffer, a level 1 character in the pool, not fallen: stats from the given base stats, auto
    /// control, empty inventory and equipment, the default heal threshold, no skill cooldowns, the class skills except the
    /// basic attack as known skills, and a skill bar with them, looped, from slot 0.
    /// </summary>
    public struct CharacterFactory
    {
        private EntityCommandBuffer _commands;

        public CharacterFactory(EntityCommandBuffer commands)
        {
            _commands = commands;
        }

        public Entity Create(ulong persistentId, in FixedString64Bytes name, ref ClassBlob characterClass, in StatBlock baseStats, in SimConfig config)
        {
            var character = _commands.CreateEntity();
            _commands.AddComponent(character, new PersistentId { Value = persistentId });
            _commands.AddComponent(character, new CharacterName { Value = name });
            _commands.AddComponent(character, new Character { ClassId = characterClass.Id, Level = 1, Xp = 0 });
            _commands.AddComponent(character, new BaseStats { Value = baseStats });
            _commands.AddComponent(character, new FinalStats { Value = baseStats });
            _commands.AddBuffer<StatModifier>(character);
            _commands.AddComponent<StatsDirty>(character);
            _commands.AddComponent(character, new Control { Mode = ControlMode.Auto });
            _commands.AddComponent(character, new GroupMember { Group = Entity.Null });
            _commands.AddComponent<Fallen>(character);
            _commands.SetComponentEnabled<Fallen>(character, false);
            _commands.AddComponent(character, new HealThreshold { Percent = config.DefaultHealThresholdPercent });
            // Ready ticks of used skills; kept across trips into and out of locations (Yura, 2026-12-06).
            _commands.AddBuffer<SkillCooldown>(character);

            var inventory = _commands.AddBuffer<InventorySlot>(character);
            inventory.Resize(config.InventorySlotCount, NativeArrayOptions.ClearMemory);

            AddEquipment(character);
            AddKnownSkills(character, ref characterClass);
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
                    known.Add(new KnownSkill { SkillId = characterClass.SkillIds[s] });
                }
            }
        }

        private void AddEquipment(Entity character)
        {
            var layout = default(EquipmentLayout);
            var equipment = _commands.AddBuffer<EquipmentSlot>(character);
            equipment.Resize(layout.Count, NativeArrayOptions.ClearMemory);
            for (int slot = 0; slot < layout.Count; slot++)
            {
                equipment[slot] = new EquipmentSlot { Kind = layout.KindAt(slot) };
            }

            _commands.AddComponent<PermanentStatsChanged>(character);
            _commands.SetComponentEnabled<PermanentStatsChanged>(character, false);
        }

        private void AddSkillBar(Entity character, ref ClassBlob characterClass, int slotCount)
        {
            var skillBar = _commands.AddBuffer<SkillBarSlot>(character);
            skillBar.Resize(slotCount, NativeArrayOptions.ClearMemory);
            int slot = 0;
            for (int s = 0; s < characterClass.SkillIds.Length && slot < skillBar.Length; s++)
            {
                var skillId = characterClass.SkillIds[s];
                if (skillId == characterClass.BasicAttackSkillId)
                {
                    continue;
                }

                skillBar[slot++] = new SkillBarSlot { SkillId = skillId, IsLooped = true };
            }
        }
    }
}
