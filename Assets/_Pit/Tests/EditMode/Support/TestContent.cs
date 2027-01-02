using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Quests;
using Pit.Sim.Stats;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The fixed content set used by all simulation tests (see plan 01, Task 3). Its defenses keep hits in whole points: a hit on
    /// a rat takes the attack as it is, the warrior's basic attack takes 10 from a rat king, and a rat's bite 2 from a warrior.
    /// Every weapon is as fast as its holder; its attack takes the place of the warrior's bare 12.
    /// </summary>
    public sealed class TestContent
    {
        /// <summary>A LeashRange that covers every test map, so that no enemy of the tests gives up a target for where it stands.</summary>
        public const float WholeMapLeash = 100f;
        /// <summary>A two-handed weapon of the starting rank, in <see cref="CreateWithGuardian"/>.</summary>
        public const string Spear = "spear";
        /// <summary>The spear's own basic attack: the slash from 0.9 tiles.</summary>
        public const string SpearJab = "spear_jab";
        /// <summary>The passive that lets a shield stand beside a spear, in <see cref="CreateWithGuardian"/>.</summary>
        public const string SpearAndShield = "spear_and_shield";
        /// <summary>A passive of two swords; known and learnable as dual_wield is.</summary>
        public const string Parry = "parry";
        /// <summary>A one-handed axe of the starting rank, in <see cref="CreateWithAxeAndStaff"/>.</summary>
        public const string Hatchet = "hatchet";
        /// <summary>A one-handed staff of the starting rank, in <see cref="CreateWithAxeAndStaff"/>.</summary>
        public const string Staff = "wooden_staff";
        /// <summary>A boss location of 12 by 12 cells with a rat king, in <see cref="CreateWithDen"/>.</summary>
        public const string Den = "den";
        /// <summary>The boss key that opens <see cref="Den"/>.</summary>
        public const string DenKey = "den_key";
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
            AddQuests(content);
            AddAppearance(content);
            return content;
        }

        /// <summary>The test content with Whirlwind tied to swords and axes, as shipped (Plan 06 M2).</summary>
        public ContentDefinitions CreateWithBoundWhirlwind()
        {
            var content = Create();
            BindWhirlwind(content);
            return content;
        }

        /// <summary>Ties Whirlwind to one- and two-handed swords and axes, as shipped.</summary>
        public void BindWhirlwind(ContentDefinitions content)
        {
            content.Skills.Find(skill => skill.Key == "whirlwind").Weapons = WeaponType.OneHandedSword | WeaponType.TwoHandedSword | WeaponType.OneHandedAxe | WeaponType.TwoHandedAxe;
        }

        /// <summary>
        /// The test content with a spear, the passive that lets a shield stand beside it, and a class "guardian", no starter,
        /// that knows the passive from the hire, before its active skill, and starts with both in its hands. For the rest a warrior.
        /// </summary>
        public ContentDefinitions CreateWithGuardian()
        {
            var content = Create();
            content.Skills.Add(new SkillDefinition { Key = SpearJab, Target = SkillTarget.Enemy, Range = 0.9f, CooldownTicks = 10, DamagePercent = 100 });
            var spear = AddEquipment(content, Spear, EquipmentType.TwoHandedWeapon, 0, 300, Flat(StatType.Attack, 16), Flat(StatType.MagicAttack, 1));
            Weapon(spear, WeaponType.Spear);
            spear.BasicAttackSkill = SpearJab;
            content.Skills.Add(new SkillDefinition { Key = SpearAndShield, IsPassive = true, ShieldBeside = WeaponType.Spear });
            content.Classes.Add(new ClassDefinition
            {
                Key = "guardian",
                BodyRadius = UnitRadius,
                BaseStats = WarriorStats(),
                GrowthPerLevel = new StatBlock { MaxHp = 10, MaxMana = 5 },
                CharacterStats = NeutralStats(),
                BasicAttackSkill = "slash",
                Skills = new List<string> { "slash", SpearAndShield, "battle_cry" },
                StartingGear = new List<string> { Spear, "wooden_shield" },
            });
            return content;
        }

        /// <summary>The test content with the one-handed weapons that make no pair beside its one-handed swords, which do.</summary>
        public ContentDefinitions CreateWithAxeAndStaff()
        {
            var content = Create();
            Weapon(AddEquipment(content, Hatchet, EquipmentType.OneHandedWeapon, 0, 300, Flat(StatType.Attack, 15), Flat(StatType.MagicAttack, 1)), WeaponType.OneHandedAxe);
            Weapon(AddEquipment(content, Staff, EquipmentType.OneHandedWeapon, 0, 300, Flat(StatType.Attack, 1), Flat(StatType.MagicAttack, 15)), WeaponType.OneHandedStaff);
            return content;
        }

        /// <summary>The test content with the den of <see cref="AddDen"/>.</summary>
        public ContentDefinitions CreateWithDen()
        {
            return AddDen(Create());
        }

        /// <summary>
        /// Adds a boss location, last in the order, and its key: a rat king alone, out of sight of the entry, and a wall of two cells
        /// at (5, 2).
        /// </summary>
        public ContentDefinitions AddDen(ContentDefinitions content)
        {
            content.Items.Add(new ItemDefinition { Key = DenKey, Kind = ItemKind.BossKey, MaxStack = 99, Price = 500, IsSellable = false });
            content.Locations.Add(new LocationDefinition
            {
                Key = Den,
                Size = new int2(12, 12),
                BlockedCells = new List<int2> { new int2(5, 2), new int2(6, 2) },
                EntryPosition = new float2(1.5f, 1.5f),
                KeyItem = DenKey,
                SpawnZones = new List<SpawnZoneDefinition> { Zone("rat_king", 0, new int2(8, 8)) },
            });
            return content;
        }

        /// <summary>
        /// Content with only a starter class (the warrior's stats, its basic attack and nothing else) for a test that adds
        /// its own definitions: the build refuses content without a starter class.
        /// </summary>
        public ContentDefinitions CreateStarterOnly()
        {
            var content = new ContentDefinitions();
            content.Skills.Add(Slash());
            content.Classes.Add(new ClassDefinition
            {
                Key = "warrior",
                IsStarter = true,
                BodyRadius = UnitRadius,
                BaseStats = WarriorStats(),
                CharacterStats = NeutralStats(),
                BasicAttackSkill = "slash",
            });
            return content;
        }

        /// <summary>The test content with a field that has no spawn zone and a one-cell pocket at (15, 15) walled in on every side.</summary>
        public ContentDefinitions CreateFieldWithPocket()
        {
            var content = Create();
            var field = content.Locations.Find(l => l.Key == "field");
            field.SpawnZones.Clear();
            for (int x = 14; x <= 16; x++)
            {
                for (int y = 14; y <= 16; y++)
                {
                    if (x != 15 || y != 15)
                    {
                        field.BlockedCells.Add(new int2(x, y));
                    }
                }
            }

            return content;
        }

        /// <summary>The test content with the wall of <see cref="AddFieldWall"/>.</summary>
        public ContentDefinitions CreateFieldWithWall()
        {
            return AddFieldWall(Create());
        }

        /// <summary>Walls off the field's column 8, between the rat's home (10.5, 10.5) and the entry's side.</summary>
        public ContentDefinitions AddFieldWall(ContentDefinitions content)
        {
            var field = content.Locations.Find(location => location.Key == "field");
            for (int y = 0; y < field.Size.y; y++)
            {
                field.BlockedCells.Add(new int2(8, y));
            }

            return content;
        }

        private void AddClasses(ContentDefinitions content)
        {
            content.Classes.Add(new ClassDefinition
            {
                Key = "warrior",
                IsStarter = true,
                BodyRadius = UnitRadius,
                BaseStats = WarriorStats(),
                GrowthPerLevel = new StatBlock { MaxHp = 10, MaxMana = 5 },
                CharacterStats = NeutralStats(),
                BasicAttackSkill = "slash",
                Skills = new List<string> { "slash", "battle_cry" },
                Learnable = new List<LearnableSkillDefinition>
                {
                    new LearnableSkillDefinition { Skill = "pack_mule", Level = 1, GoldCost = 500 },
                    new LearnableSkillDefinition { Skill = "toughness", Level = 2, GoldCost = 300 },
                    new LearnableSkillDefinition { Skill = "whirlwind", Level = 5, Book = "rare_spellbook" },
                    new LearnableSkillDefinition { Skill = "second_wind", Level = 3 },
                },
            });

            // A warrior copy that is not a starter class; it learns second_wind with the same book as the warrior's whirlwind.
            content.Classes.Add(new ClassDefinition
            {
                Key = "cleric",
                BodyRadius = UnitRadius,
                BaseStats = new StatBlock { MaxHp = 100, Attack = 12, Defense = 300, MagicDefense = 100, DebuffResist = 0, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100, MaxMana = 100 },
                GrowthPerLevel = new StatBlock { MaxHp = 10, MaxMana = 5 },
                CharacterStats = NeutralStats(),
                BasicAttackSkill = "slash",
                Skills = new List<string> { "slash", "battle_cry" },
                Learnable = new List<LearnableSkillDefinition>
                {
                    new LearnableSkillDefinition { Skill = "second_wind", Level = 1, Book = "rare_spellbook" },
                },
            });
        }

        /// <summary>Base stats that multiply nothing (TestConfig's NeutralBaseStat), so a test counts with the plain numbers.</summary>
        public BaseStatBlock NeutralStats()
        {
            return new BaseStatBlock { Strength = 30, Dexterity = 30, Vitality = 30, Intelligence = 30, Wisdom = 30, Willpower = 30 };
        }

        private StatBlock WarriorStats()
        {
            return new StatBlock { MaxHp = 100, Attack = 12, Defense = 300, MagicDefense = 100, DebuffResist = 0, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100, MaxMana = 100 };
        }

        private SkillDefinition Slash()
        {
            return new SkillDefinition { Key = "slash", Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 10, DamagePercent = 100 };
        }

        private void AddSkills(ContentDefinitions content)
        {
            content.Skills.Add(Slash());
            content.Skills.Add(new SkillDefinition { Key = "battle_cry", Target = SkillTarget.Group, Range = 6f, CooldownTicks = 150, DamagePercent = 0, Effect = "battle_cry_fx" });
            content.Skills.Add(new SkillDefinition { Key = "bite", Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 12, DamagePercent = 100 });
            content.Skills.Add(new SkillDefinition { Key = "drink_rage", Target = SkillTarget.Self, Range = 0f, CooldownTicks = 30, DamagePercent = 0, Effect = "rage_fx" });
            content.Skills.Add(new SkillDefinition { Key = "drink_heal", Target = SkillTarget.Self, Range = 0f, CooldownTicks = 30, DamagePercent = 0, HealPercent = 40 });
            content.Skills.Add(new SkillDefinition { Key = "drink_mana", Target = SkillTarget.Self, Range = 0f, CooldownTicks = 30, ManaPercent = 40 });
            content.Skills.Add(new SkillDefinition { Key = "drink_bandage", Target = SkillTarget.Self, Range = 0f, CooldownTicks = 30, HealAmount = 30 });
            content.Skills.Add(new SkillDefinition { Key = "whirlwind", Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 100, DamagePercent = 150 });
            content.Skills.Add(new SkillDefinition { Key = "spark", Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 20, DamagePercent = 100, Kind = SkillKind.Magic });
            content.Skills.Add(new SkillDefinition { Key = "second_wind", Target = SkillTarget.Self, Range = 0f, CooldownTicks = 300, DamagePercent = 0, HealPercent = 30 });
            content.Skills.Add(new SkillDefinition { Key = "pack_mule", IsPassive = true, InventorySlotBonus = 10 });
            // Known by no class and learnable by none: a test gives it to a character itself.
            content.Skills.Add(new SkillDefinition { Key = "dual_wield", IsPassive = true, PairedWeapons = WeaponType.OneHandedSword });
            content.Skills.Add(new SkillDefinition { Key = Parry, IsPassive = true, Weapons = WeaponType.OneHandedSword, NeedsPair = true, ParryChancePermille = 150, CounterChancePermille = 500 });
            content.Skills.Add(new SkillDefinition
            {
                Key = "toughness",
                IsPassive = true,
                PassiveModifiers = new List<StatModifier> { new StatModifier { Stat = StatType.MaxHp, Percent = 10 } },
            });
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
            content.Effects.Add(new EffectDefinition
            {
                Key = "rage_fx",
                IsDebuff = false,
                DurationTicks = 200,
                Modifiers = new List<StatModifier> { new StatModifier { Stat = StatType.Attack, Percent = 30 } },
            });
            content.Effects.Add(new EffectDefinition { Key = "poison", IsDebuff = true, DurationTicks = 50, HitAttackPercent = 30, HitIntervalTicks = 10 });
        }

        private void AddEnemies(ContentDefinitions content)
        {
            content.Enemies.Add(new EnemyDefinition
            {
                Key = "rat",
                BodyRadius = UnitRadius,
                Stats = new StatBlock { MaxHp = 30, Attack = 6, Defense = 100, MagicDefense = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 },
                BasicAttackSkill = "bite",
                XpReward = 20,
                GoldMin = 1,
                GoldMax = 3,
                LootTable = "rat_loot",
                AggroRange = 5f,
                LeashRange = WholeMapLeash,
            });
            content.Enemies.Add(new EnemyDefinition
            {
                Key = "rat_king",
                BodyRadius = UnitRadius,
                Stats = new StatBlock { MaxHp = 120, Attack = 10, Defense = 120, MagicDefense = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 },
                BasicAttackSkill = "bite",
                Skills = new List<string> { "poison_bite" },
                XpReward = 100,
                GoldMin = 10,
                GoldMax = 20,
                LootTable = "rat_king_loot",
                AggroRange = 6f,
                LeashRange = WholeMapLeash,
            });
        }

        private void AddItems(ContentDefinitions content)
        {
            content.Items.Add(new ItemDefinition { Key = "rat_tail", Kind = ItemKind.Trophy, MaxStack = 999, Price = 4 });
            content.Items.Add(new ItemDefinition { Key = "rage_potion", Kind = ItemKind.Consumable, MaxStack = 20, Price = 50, UseSkill = "drink_rage", UseTrigger = ConsumableTrigger.EffectMissing });
            content.Items.Add(new ItemDefinition { Key = "heal_potion", Kind = ItemKind.Consumable, MaxStack = 20, Price = 40, UseSkill = "drink_heal", UseTrigger = ConsumableTrigger.LowHealth });
            content.Items.Add(new ItemDefinition { Key = "mana_potion", Kind = ItemKind.Consumable, MaxStack = 20, Price = 40, UseSkill = "drink_mana", UseTrigger = ConsumableTrigger.LowMana });
            content.Items.Add(new ItemDefinition { Key = "bandage", Kind = ItemKind.Consumable, MaxStack = 20, Price = 15, UseSkill = "drink_bandage", UseTrigger = ConsumableTrigger.LowHealth });
            content.Items.Add(new ItemDefinition { Key = "crystal", Kind = ItemKind.Resource, MaxStack = 999, Price = 500 });
            content.Items.Add(new ItemDefinition { Key = "iron_ore", Kind = ItemKind.Resource, MaxStack = 999, Price = 2 });
            content.Items.Add(new ItemDefinition { Key = "coal", Kind = ItemKind.Resource, MaxStack = 999, Price = 1 });
            content.Items.Add(new ItemDefinition { Key = "leather", Kind = ItemKind.Resource, MaxStack = 999, Price = 2 });
            content.Items.Add(new ItemDefinition { Key = "treated_leather", Kind = ItemKind.Resource, MaxStack = 999, Price = 15 });
            content.Items.Add(new ItemDefinition { Key = "rare_spellbook", Kind = ItemKind.SkillBook, Rarity = ItemRarity.Rare, MaxStack = 99, Price = 20000 });
            content.Items.Add(new ItemDefinition { Key = "long_sword_blade", Kind = ItemKind.Part, MaxStack = 99, Price = 50 });
            AddScroll(content, "weapon_scroll", ScrollCategory.Weapon, ScrollType.Normal, 300);
            AddScroll(content, "stable_weapon_scroll", ScrollCategory.Weapon, ScrollType.Stable, 3000);
            AddScroll(content, "armor_scroll", ScrollCategory.Armor, ScrollType.Normal, 250);
            Weapon(AddEquipment(content, "rusty_sword", EquipmentType.OneHandedWeapon, 0, 300, Flat(StatType.Attack, 15), Flat(StatType.MagicAttack, 1)), WeaponType.OneHandedSword);
            AddEquipment(content, "wooden_shield", EquipmentType.Shield, 0, 250, Flat(StatType.BlockChance, 1), Flat(StatType.BlockDefense, 2)).Weapon = WeaponType.Shield;
            AddEquipment(content, "leather_cap", EquipmentType.Helmet, 0, 250, Flat(StatType.Defense, 1), Flat(StatType.MaxHp, 5)).Armor = ArmorType.Light;
            AddEquipment(content, "cloth_armor", EquipmentType.Armor, 0, 300, Flat(StatType.Defense, 1), Flat(StatType.MaxHp, 5)).Armor = ArmorType.Robe;
            AddEquipment(content, "cloth_cloak", EquipmentType.Cloak, 0, 200, Flat(StatType.Defense, 1));
            AddEquipment(content, "cloth_hood", EquipmentType.Helmet, 0, 200, Flat(StatType.Defense, 1)).Armor = ArmorType.Robe;
            Weapon(Enhanceable(AddEquipment(content, "iron_sword", EquipmentType.OneHandedWeapon, 1, 1500, Flat(StatType.Attack, 18), Flat(StatType.MagicAttack, 1)), 10, Flat(StatType.Attack, 1)), WeaponType.OneHandedSword);
            Enhanceable(AddEquipment(content, "iron_helmet", EquipmentType.Helmet, 1, 1200, Flat(StatType.Defense, 3)), 5, Flat(StatType.MaxHp, 5)).Armor = ArmorType.Heavy;
            Enhanceable(AddEquipment(content, "fur_cloak", EquipmentType.Cloak, 1, 1200, Flat(StatType.Defense, 2)), 5, Flat(StatType.Defense, 1));
            Weapon(Enhanceable(AddEquipment(content, "great_axe", EquipmentType.TwoHandedWeapon, 1, 3000, Flat(StatType.Attack, 22), Flat(StatType.MagicAttack, 1)), 10, Flat(StatType.Attack, 2)), WeaponType.TwoHandedAxe);
            Weapon(Enhanceable(AddEquipment(content, "long_sword", EquipmentType.OneHandedWeapon, 1, 4000, Flat(StatType.Attack, 20), Flat(StatType.MagicAttack, 1)), 10, Flat(StatType.Attack, 2)), WeaponType.OneHandedSword);
            AddEquipment(content, "copper_ring", EquipmentType.Ring, 0, 800, new StatModifier { Stat = StatType.Attack, Percent = 10 }).IsSellable = false;
            content.LootTables.Add(new LootTableDefinition
            {
                Key = "rat_loot",
                Entries = new List<LootEntryDefinition>
                {
                    new LootEntryDefinition { Item = "rat_tail", ChancePermille = 1000, Min = 1, Max = 1 },
                    new LootEntryDefinition { Item = "rusty_sword", ChancePermille = 100, Min = 1, Max = 1 },
                },
            });
            content.LootTables.Add(new LootTableDefinition
            {
                Key = "rat_king_loot",
                Entries = new List<LootEntryDefinition>
                {
                    new LootEntryDefinition { Item = "rat_tail", ChancePermille = 1000, Min = 1, Max = 1 },
                    new LootEntryDefinition { Item = "rusty_sword", ChancePermille = 100, Min = 1, Max = 1 },
                },
            });
            content.Recipes.Add(Recipe("treated_leather", "treated_leather", 1, ("leather", 5)));
            content.Recipes.Add(Recipe("long_sword", "long_sword", 1, ("long_sword_blade", 1), ("iron_ore", 3), ("coal", 2), ("crystal", 10)));
            content.Shops.Add(new ShopDefinition
            {
                Key = "general_store",
                Items = new List<string>
                {
                    "rusty_sword", "wooden_shield", "leather_cap", "iron_sword", "iron_helmet", "rage_potion",
                    "weapon_scroll", "stable_weapon_scroll", "armor_scroll", "rare_spellbook",
                },
            });
        }

        private RecipeDefinition Recipe(string key, string result, int resultCount, params (string Item, int Count)[] ingredients)
        {
            var recipe = new RecipeDefinition { Key = key, Result = result, ResultCount = resultCount, IsKnownFromStart = true };
            foreach (var (item, count) in ingredients)
            {
                recipe.Ingredients.Add(new RecipeIngredientDefinition { Item = item, Count = count });
            }

            return recipe;
        }

        private ItemDefinition AddEquipment(ContentDefinitions content, string key, EquipmentType type, int rank, int price, params StatModifier[] modifiers)
        {
            var item = new ItemDefinition
            {
                Key = key,
                Kind = ItemKind.Equipment,
                MaxStack = 1,
                Equipment = type,
                Rank = rank,
                Price = price,
                Modifiers = new List<StatModifier>(modifiers),
            };
            content.Items.Add(item);
            return item;
        }

        private void Weapon(ItemDefinition item, WeaponType type)
        {
            item.Weapon = type;
            item.AttackSpeed = 100;
        }

        private ItemDefinition Enhanceable(ItemDefinition item, int maxLevel, params StatModifier[] perLevel)
        {
            item.MaxEnhancementLevel = maxLevel;
            item.EnhancementModifiers = new List<StatModifier>(perLevel);
            return item;
        }

        private void AddScroll(ContentDefinitions content, string key, ScrollCategory category, ScrollType type, int price)
        {
            content.Items.Add(new ItemDefinition { Key = key, Kind = ItemKind.Scroll, MaxStack = 99, Rank = 1, ScrollCategory = category, ScrollType = type, Price = price });
        }

        private StatModifier Flat(StatType stat, int value)
        {
            return new StatModifier { Stat = stat, Flat = value };
        }

        /// <summary>
        /// The shipped appearance options, in the shipped order (each body's first hairstyle and the first skin tone are the
        /// defaults).
        /// </summary>
        private void AddAppearance(ContentDefinitions content)
        {
            content.Appearance = new AppearanceDefinition
            {
                Key = "appearance",
                MaleHairstyles = new List<string> { "hair_short", "hair_cropped", "hair_shaved", "hair_topknot", "hair_shaggy" },
                FemaleHairstyles = new List<string> { "hair_long", "hair_tail", "hair_braids", "hair_pixie", "hair_bob" },
                Beards = new List<string> { "beard_full", "beard_short", "beard_mustache" },
                SkinTones = new List<string> { "skin_light", "skin_fair", "skin_tan", "skin_dark" },
            };
        }

        private void AddQuests(ContentDefinitions content)
        {
            content.Quests.Add(new QuestDefinition
            {
                Key = "rat_hunt",
                Objectives = new List<QuestObjectiveDefinition> { Kill("rat", 3, "field") },
                IsRepeatable = true,
                RewardGold = 30,
                RewardItems = new List<QuestRewardDefinition> { new QuestRewardDefinition { Item = "rage_potion", Count = 1 } },
            });
            content.Quests.Add(new QuestDefinition
            {
                Key = "king_slayer",
                Objectives = new List<QuestObjectiveDefinition> { Kill("rat_king", 1) },
                Requires = "rat_hunt",
                RewardGold = 100,
                RewardActiveCharacterSlots = 1,
                RewardItems = new List<QuestRewardDefinition> { new QuestRewardDefinition { Item = "long_sword_blade", Count = 1 } },
            });
            content.Quests.Add(new QuestDefinition
            {
                Key = "tail_collector",
                Objectives = new List<QuestObjectiveDefinition>
                {
                    Kill("rat", 2),
                    new QuestObjectiveDefinition { Kind = QuestObjectiveKind.BringItems, Item = "rat_tail", Count = 3 },
                },
                IsRepeatable = true,
                RewardGold = 40,
            });
            content.Quests.Add(new QuestDefinition
            {
                Key = "veteran",
                Objectives = new List<QuestObjectiveDefinition> { new QuestObjectiveDefinition { Kind = QuestObjectiveKind.ReachLevel, Count = 3 } },
                RewardGold = 200,
            });
        }

        private QuestObjectiveDefinition Kill(string enemy, int count, string? location = null)
        {
            return new QuestObjectiveDefinition { Kind = QuestObjectiveKind.Kill, Enemy = enemy, Location = location, Count = count };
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
                SpawnZones = new List<SpawnZoneDefinition> { Zone("rat", 100, new int2(10, 10)) },
            });
            content.Locations.Add(new LocationDefinition
            {
                Key = "cellar",
                Size = new int2(12, 12),
                EntryPosition = entry,
                SpawnZones = new List<SpawnZoneDefinition> { Zone("rat_king", 300, new int2(6, 6)) },
            });
            content.Locations.Add(new LocationDefinition { Key = "arena", Size = new int2(10, 10), EntryPosition = entry });
            content.Locations.Add(new LocationDefinition { Key = "hub", Size = new int2(8, 8), EntryPosition = entry, IsHub = true });
        }

        /// <summary>Puts something low on these cells of the location, deep water or a fence, as the map reader gives it: blocked, and low.</summary>
        public void AddLow(LocationDefinition location, params int2[] cells)
        {
            location.BlockedCells.AddRange(cells);
            location.LowCells.AddRange(cells);
        }

        /// <summary>A spawn zone of one enemy (set <see cref="SpawnZoneDefinition.Count"/> for more) over the given cells.</summary>
        public SpawnZoneDefinition Zone(string enemy, int respawnTicks, params int2[] cells)
        {
            return new SpawnZoneDefinition { Enemy = enemy, Count = 1, RespawnTicks = respawnTicks, Cells = new List<int2>(cells) };
        }
    }
}
