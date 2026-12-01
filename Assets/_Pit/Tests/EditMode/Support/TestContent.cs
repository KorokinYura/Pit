using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>The fixed content set used by all simulation tests (see plan 01, Task 3).</summary>
    public sealed class TestContent
    {
        private const float UnitRadius = 0.3f;

        public ContentDefinitions Create()
        {
            var content = new ContentDefinitions();
            AddClasses(content);
            AddSkills(content);
            AddEffects(content);
            AddEnemies(content);
            AddItems(content);
            AddLocations(content);
            return content;
        }

        private void AddClasses(ContentDefinitions content)
        {
            content.Classes.Add(new ClassDefinition
            {
                Key = "warrior",
                BodyRadius = UnitRadius,
                BaseStats = new StatBlock { MaxHp = 100, Attack = 12, Defense = 4, DebuffResist = 0, AttackSpeed = 100, MoveSpeed = 100 },
                GrowthPerLevel = new StatBlock { MaxHp = 10, Attack = 2, Defense = 1 },
                BasicAttackSkill = "slash",
                Skills = new List<string> { "slash", "battle_cry" },
            });
        }

        private void AddSkills(ContentDefinitions content)
        {
            content.Skills.Add(new SkillDefinition { Key = "slash", Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 10, DamagePercent = 100 });
            content.Skills.Add(new SkillDefinition { Key = "battle_cry", Target = SkillTarget.Group, Range = 0f, CooldownTicks = 150, DamagePercent = 0, Effect = "battle_cry_fx" });
            content.Skills.Add(new SkillDefinition { Key = "bite", Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 12, DamagePercent = 100 });
            content.Skills.Add(new SkillDefinition { Key = "poison_bite", Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 50, DamagePercent = 50, Effect = "poison", EffectChancePermille = 500 });
        }

        private void AddEffects(ContentDefinitions content)
        {
            content.Effects.Add(new EffectDefinition
            {
                Key = "battle_cry_fx",
                IsDebuff = false,
                DurationTicks = 100,
                Modifiers = new List<StatModifier> { new StatModifier { Stat = StatType.Attack, Percent = 20 } },
            });
            content.Effects.Add(new EffectDefinition { Key = "poison", IsDebuff = true, DurationTicks = 50, DamagePerSecond = 3 });
        }

        private void AddEnemies(ContentDefinitions content)
        {
            content.Enemies.Add(new EnemyDefinition
            {
                Key = "rat",
                BodyRadius = UnitRadius,
                Stats = new StatBlock { MaxHp = 30, Attack = 6, Defense = 0, AttackSpeed = 100, MoveSpeed = 100 },
                BasicAttackSkill = "bite",
                XpReward = 20,
                GoldMin = 1,
                GoldMax = 3,
                LootTable = "rat_loot",
                AggroRange = 5f,
            });
            content.Enemies.Add(new EnemyDefinition
            {
                Key = "rat_king",
                BodyRadius = UnitRadius,
                Stats = new StatBlock { MaxHp = 120, Attack = 10, Defense = 2, AttackSpeed = 100, MoveSpeed = 100 },
                BasicAttackSkill = "bite",
                Skills = new List<string> { "poison_bite" },
                XpReward = 100,
                GoldMin = 10,
                GoldMax = 20,
                LootTable = "rat_loot",
                AggroRange = 6f,
            });
        }

        private void AddItems(ContentDefinitions content)
        {
            content.Items.Add(new ItemDefinition { Key = "rat_tail", Kind = ItemKind.Resource, MaxStack = 99 });
            content.Items.Add(new ItemDefinition { Key = "rusty_sword", Kind = ItemKind.Equipment, MaxStack = 1 });
            content.LootTables.Add(new LootTableDefinition
            {
                Key = "rat_loot",
                Entries = new List<LootEntryDefinition>
                {
                    new LootEntryDefinition { Item = "rat_tail", ChancePermille = 1000, Min = 1, Max = 1 },
                    new LootEntryDefinition { Item = "rusty_sword", ChancePermille = 100, Min = 1, Max = 1 },
                },
            });
        }

        private void AddLocations(ContentDefinitions content)
        {
            // Order matters: registry indices are field 0, cellar 1, arena 2, hub 3.
            var entry = new float2(1.5f, 1.5f);
            content.Locations.Add(new LocationDefinition
            {
                Key = "field",
                Size = new int2(20, 20),
                EntryPosition = entry,
                SpawnPoints = new List<SpawnPointDefinition> { new SpawnPointDefinition { Position = new float2(10.5f, 10.5f), Enemy = "rat", RespawnTicks = 100 } },
            });
            content.Locations.Add(new LocationDefinition
            {
                Key = "cellar",
                Size = new int2(12, 12),
                EntryPosition = entry,
                SpawnPoints = new List<SpawnPointDefinition> { new SpawnPointDefinition { Position = new float2(6.5f, 6.5f), Enemy = "rat_king", RespawnTicks = 300 } },
            });
            content.Locations.Add(new LocationDefinition { Key = "arena", Size = new int2(10, 10), EntryPosition = entry });
            content.Locations.Add(new LocationDefinition { Key = "hub", Size = new int2(8, 8), EntryPosition = entry, IsHub = true });
        }
    }
}
