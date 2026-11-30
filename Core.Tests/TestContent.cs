using Pit.Core.Content;
using Pit.Core.Grid;
using Pit.Core.Stats;

namespace Pit.Core.Tests;

public static class TestContent
{
    public static ContentDb Create()
    {
        var db = new ContentDb();

        db.Add(new ClassDef
        {
            Id = "warrior",
            BaseStats = new Dictionary<StatType, int>
            {
                [StatType.MaxHp] = 100, [StatType.Attack] = 12, [StatType.Defense] = 4,
            },
            GrowthPerLevel = new Dictionary<StatType, int>
            {
                [StatType.MaxHp] = 10, [StatType.Attack] = 2, [StatType.Defense] = 1,
            },
            BasicAttackSkillId = "slash",
            SkillIds = new[] { "slash", "battle_cry" },
        });

        db.Add(new SkillDef { Id = "slash", Target = SkillTarget.Enemy, Range = 1, CooldownTicks = 10, DamagePercent = 100 });
        db.Add(new SkillDef { Id = "battle_cry", Target = SkillTarget.Group, Range = 0, CooldownTicks = 150, DamagePercent = 0, EffectId = "battle_cry_fx" });
        db.Add(new SkillDef { Id = "bite", Target = SkillTarget.Enemy, Range = 1, CooldownTicks = 12, DamagePercent = 100 });
        db.Add(new SkillDef { Id = "poison_bite", Target = SkillTarget.Enemy, Range = 1, CooldownTicks = 50, DamagePercent = 50, EffectId = "poison", EffectChancePermille = 500 });

        db.Add(new EffectDef
        {
            Id = "battle_cry_fx", IsDebuff = false, DurationTicks = 100,
            Modifiers = new[] { new StatModifier(StatType.Attack, 0, 20) },
        });
        db.Add(new EffectDef { Id = "poison", IsDebuff = true, DurationTicks = 50, DamagePerSecond = 3 });

        db.Add(new EnemyDef
        {
            Id = "rat",
            Stats = new Dictionary<StatType, int>
            {
                [StatType.MaxHp] = 30, [StatType.Attack] = 6, [StatType.Defense] = 0,
            },
            BasicAttackSkillId = "bite",
            SkillIds = new string[0],
            XpReward = 20, GoldMin = 1, GoldMax = 3, LootTableId = "rat_loot", AggroRange = 5,
        });
        db.Add(new EnemyDef
        {
            Id = "rat_king",
            Stats = new Dictionary<StatType, int>
            {
                [StatType.MaxHp] = 120, [StatType.Attack] = 10, [StatType.Defense] = 2,
            },
            BasicAttackSkillId = "bite",
            SkillIds = new[] { "poison_bite" },
            XpReward = 100, GoldMin = 10, GoldMax = 20, LootTableId = "rat_loot", AggroRange = 6,
        });

        db.Add(new ItemDef { Id = "rat_tail", Kind = ItemKind.Resource, MaxStack = 99 });
        db.Add(new ItemDef { Id = "rusty_sword", Kind = ItemKind.Equipment, MaxStack = 1 });
        db.Add(new LootTable
        {
            Id = "rat_loot",
            Entries = new[]
            {
                new LootEntry { ItemId = "rat_tail", ChancePermille = 1000, Min = 1, Max = 1 },
                new LootEntry { ItemId = "rusty_sword", ChancePermille = 100, Min = 1, Max = 1 },
            },
        });

        db.Add(new LocationDef
        {
            Id = "field", Width = 20, Height = 20,
            Blocked = new GridPos[0],
            Spawns = new[] { new SpawnPointDef { Pos = new GridPos(10, 10), EnemyId = "rat", RespawnTicks = 100 } },
            Entry = new GridPos(1, 1),
        });
        db.Add(new LocationDef
        {
            Id = "cellar", Width = 12, Height = 12,
            Blocked = new GridPos[0],
            Spawns = new[] { new SpawnPointDef { Pos = new GridPos(6, 6), EnemyId = "rat_king", RespawnTicks = 300 } },
            Entry = new GridPos(1, 1),
        });

        return db;
    }
}
