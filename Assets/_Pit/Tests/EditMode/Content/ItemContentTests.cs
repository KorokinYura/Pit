using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Content
{
    public sealed class ItemContentTests
    {
        private const WeaponType Swords = WeaponType.OneHandedSword | WeaponType.TwoHandedSword;
        private const WeaponType Axes = WeaponType.OneHandedAxe | WeaponType.TwoHandedAxe;

        /// <summary>The weapons and shields of rank 0, a row a step from the weakest; every row has the kinds of <see cref="_stepKinds"/> in their order.</summary>
        private readonly string[][] _steps =
        {
            new[] { "rusty_sword", "hatchet", "notched_greatsword", "felling_axe", "old_spear", "short_bow", "wooden_staff", "tall_staff", "wooden_shield" },
            new[] { "militia_sword", "militia_axe", "militia_greatsword", "militia_great_axe", "militia_spear", "hunting_bow", "ash_staff", "tall_ash_staff", "militia_shield" },
            new[] { "fang_sword", "fang_axe", "fang_greatsword", "fang_great_axe", "fang_spear", "fang_bow", "fang_staff", "fang_tall_staff", "boarhide_shield" },
            new[] { "greywatch_sword", "greywatch_axe", "greywatch_greatsword", "greywatch_great_axe", "greywatch_spear", "greywatch_bow", "greywatch_staff", "greywatch_tall_staff", "greywatch_shield" },
        };

        private readonly WeaponType[] _stepKinds =
        {
            WeaponType.OneHandedSword, WeaponType.OneHandedAxe, WeaponType.TwoHandedSword, WeaponType.TwoHandedAxe, WeaponType.Spear,
            WeaponType.PhysicalBow, WeaponType.OneHandedStaff, WeaponType.TwoHandedStaff, WeaponType.Shield,
        };

        /// <summary>The armor of rank 0, a row a step from the weakest; every row has the pieces of <see cref="_armorKinds"/> in their order.</summary>
        private readonly string[][] _armorSteps =
        {
            new[] { "cloth_armor", "cloth_hood", "leather_armor", "leather_cap", "battered_cuirass", "battered_helmet", "cloth_gloves", "cloth_boots", "cloth_cloak" },
            new[] { "militia_robe", "militia_hood", "boarhide_armor", "boarhide_cap", "militia_armor", "militia_helmet", "militia_gloves", "militia_boots", "militia_cloak" },
            new[] { "greywatch_robe", "greywatch_hood", "greywatch_leathers", "greywatch_cap", "greywatch_armor", "greywatch_helmet", "greywatch_gloves", "greywatch_boots", "greywatch_cloak" },
        };

        private readonly (EquipmentType Equipment, ArmorType Type)[] _armorKinds =
        {
            (EquipmentType.Armor, ArmorType.Robe), (EquipmentType.Helmet, ArmorType.Robe), (EquipmentType.Armor, ArmorType.Light), (EquipmentType.Helmet, ArmorType.Light),
            (EquipmentType.Armor, ArmorType.Heavy), (EquipmentType.Helmet, ArmorType.Heavy), (EquipmentType.Gloves, ArmorType.None), (EquipmentType.Boots, ArmorType.None), (EquipmentType.Cloak, ArmorType.None),
        };

        [Test]
        public void Build_EquipmentKeepsTypeRankAndTaggedModifiers()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var sword = ref blob.Value.Items[blob.Value.FindItem(new ContentId("iron_sword"))];
            Assert.That(sword.Equipment, Is.EqualTo(EquipmentType.OneHandedWeapon));
            Assert.That(sword.Rank, Is.EqualTo(1));
            Assert.That(sword.Modifiers.Length, Is.EqualTo(2));
            Assert.That(sword.Modifiers[0].Stat, Is.EqualTo(StatType.Attack));
            Assert.That(sword.Modifiers[0].Flat, Is.EqualTo(18));
            Assert.That(sword.Modifiers[0].SourceItemId, Is.EqualTo(new ContentId("iron_sword")));
            Assert.That(sword.Modifiers[0].SourceEffectId.IsNone, Is.True);
        }

        [Test]
        public void Build_ResourceHasNoEquipment()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var tail = ref blob.Value.Items[blob.Value.FindItem(new ContentId("rat_tail"))];
            Assert.That(tail.Equipment, Is.EqualTo(EquipmentType.None));
            Assert.That(tail.Rank, Is.EqualTo(0));
            Assert.That(tail.Modifiers.Length, Is.EqualTo(0));
        }

        [Test]
        public void Build_EquipmentWithoutType_Throws()
        {
            var definitions = new TestContent().Create();
            Item(definitions, "rusty_sword").Equipment = EquipmentType.None;
            AssertBuildThrows(definitions, "rusty_sword");
        }

        [Test]
        public void Build_ResourceWithType_Throws()
        {
            var definitions = new TestContent().Create();
            Item(definitions, "rat_tail").Equipment = EquipmentType.Ring;
            AssertBuildThrows(definitions, "rat_tail");
        }

        [Test]
        public void Build_ResourceWithModifiers_Throws()
        {
            var definitions = new TestContent().Create();
            Item(definitions, "rat_tail").Modifiers.Add(new StatModifier { Stat = StatType.Attack, Flat = 1 });
            AssertBuildThrows(definitions, "rat_tail");
        }

        [Test]
        public void Build_StackedEquipment_Throws()
        {
            var definitions = new TestContent().Create();
            Item(definitions, "leather_cap").MaxStack = 2;
            AssertBuildThrows(definitions, "leather_cap");
        }

        [Test]
        public void Build_ZeroMaxStack_Throws()
        {
            var definitions = new TestContent().Create();
            Item(definitions, "rat_tail").MaxStack = 0;
            AssertBuildThrows(definitions, "rat_tail");
        }

        [Test]
        public void Build_RankedJewelry_Throws()
        {
            var definitions = new TestContent().Create();
            Item(definitions, "copper_ring").Rank = 1;
            AssertBuildThrows(definitions, "copper_ring");
        }

        [Test]
        public void Build_NegativeRank_Throws()
        {
            var definitions = new TestContent().Create();
            Item(definitions, "rusty_sword").Rank = -1;
            AssertBuildThrows(definitions, "rusty_sword");
        }

        [Test]
        public void Build_StartingGear_ListedOnTheClassWithItsSlot()
        {
            var definitions = new TestContent().Create();
            Class(definitions, "warrior").StartingGear.AddRange(new[] { "cloth_armor", "rusty_sword", "wooden_shield" });

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var gear = ref blob.Value.Classes[blob.Value.FindClass(new ContentId("warrior"))].StartingGear;
            var layout = default(EquipmentLayout);
            Assert.That(gear.Length, Is.EqualTo(3));
            Assert.That((gear[0].ItemId, gear[0].Slot), Is.EqualTo((new ContentId("cloth_armor"), layout.SlotOf(EquipmentSlotKind.Armor))));
            Assert.That((gear[1].ItemId, gear[1].Slot), Is.EqualTo((new ContentId("rusty_sword"), layout.SlotOf(EquipmentSlotKind.MainHand))));
            Assert.That((gear[2].ItemId, gear[2].Slot), Is.EqualTo((new ContentId("wooden_shield"), layout.SlotOf(EquipmentSlotKind.OffHand))));
            Assert.That(blob.Value.Classes[blob.Value.FindClass(new ContentId("cleric"))].StartingGear.Length, Is.Zero);
        }

        [Test]
        public void Build_StartingCloakAndHood_TakeTheCloakAndHelmetSlots()
        {
            var definitions = new TestContent().Create();
            Class(definitions, "warrior").StartingGear.AddRange(new[] { "cloth_cloak", "cloth_hood" });

            using var blob = new ContentBlobBuilder().Build(definitions);

            ref var gear = ref blob.Value.Classes[blob.Value.FindClass(new ContentId("warrior"))].StartingGear;
            var layout = default(EquipmentLayout);
            Assert.That((gear[0].Slot, gear[1].Slot), Is.EqualTo((layout.SlotOf(EquipmentSlotKind.Cloak), layout.SlotOf(EquipmentSlotKind.Helmet))));
        }

        /// <summary>Starting gear puts a weapon into the off hand only for a class that starts with a passive that allows it.</summary>
        [Test]
        public void Content_StartingGearTwoWeapons_OnlyWithAStartingPassiveForIt()
        {
            var definitions = new TestContent().Create();
            Class(definitions, "warrior").StartingGear.AddRange(new[] { "rusty_sword", "rusty_sword" });

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>()
                .With.Message.StartsWith("Class 'warrior' starts with 'rusty_sword' in the off hand, but with no skill that allows it there (PairedWeapons)."));

            Class(definitions, "warrior").Skills.Add("dual_wield");
            Assert.That(StartingSlots(definitions, "warrior"), Is.EqualTo(new[] { 0, 1 }));
        }

        /// <summary>The starting passive pairs swords alone: an axe beside one or another axe is refused, whichever is listed first.</summary>
        [Test]
        public void Content_StartingGearWithAnAxe_NoPairOfIt()
        {
            foreach (var gear in new[] { new[] { "rusty_sword", TestContent.Hatchet }, new[] { TestContent.Hatchet, "rusty_sword" }, new[] { TestContent.Hatchet, TestContent.Hatchet } })
            {
                var definitions = new TestContent().CreateWithAxeAndStaff();
                Class(definitions, "warrior").Skills.Add("dual_wield");
                Class(definitions, "warrior").StartingGear.AddRange(gear);

                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'warrior'").And.Message.Contains("PairedWeapons"), string.Join(", ", gear));
            }
        }

        /// <summary>The hands of the starting gear follow the class's starting skills, in either order of the list.</summary>
        [Test]
        public void Content_StartingSpearAndShield_OnlyWithAStartingPassiveForIt()
        {
            var definitions = new TestContent().CreateWithGuardian();
            Assert.That(StartingSlots(definitions, "guardian"), Is.EqualTo(new[] { 0, 1 }));

            Class(definitions, "guardian").StartingGear = new List<string> { "wooden_shield", "leather_cap", TestContent.Spear };
            Assert.That(StartingSlots(definitions, "guardian"), Is.EqualTo(new[] { 1, 2, 0 }));

            Class(definitions, "warrior").StartingGear.AddRange(new[] { TestContent.Spear, "wooden_shield" });
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'warrior'").And.Message.Contains("no free slot"));

            var greatAxe = new TestContent().CreateWithGuardian();
            Item(greatAxe, TestContent.Spear).Weapon = WeaponType.TwoHandedAxe;
            Assert.That(() => new ContentBlobBuilder().Build(greatAxe), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("'guardian'").And.Message.Contains("no free slot"), "a type the passive doesn't name");
        }

        [Test]
        public void Content_PairedWeaponsOnActiveSkill_Refused()
        {
            var definitions = new TestContent().Create();
            definitions.Skills.Add(new SkillDefinition { Key = "twin_strike", Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 10, DamagePercent = 100, PairedWeapons = WeaponType.OneHandedSword });

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("twin_strike"));
            Assert.That(() => new ContentBlobBuilder().Build(new TestContent().Create()), Throws.Nothing, "the passive dual_wield");
        }

        [Test]
        public void Builder_RejectsStartingGearOutsideMainSlots()
        {
            foreach (var key in new[] { "copper_ring", "rat_tail", "heal_potion" })
            {
                var definitions = new TestContent().Create();
                Class(definitions, "warrior").StartingGear.Add(key);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(key), key);
            }
        }

        /// <summary>Starting gear is basic: of the starting rank (0).</summary>
        [Test]
        public void Builder_RejectsStartingGearAboveTheStartingRank()
        {
            foreach (var key in new[] { "iron_sword", "iron_helmet" })
            {
                var definitions = new TestContent().Create();
                Class(definitions, "warrior").StartingGear.Add(key);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("warrior").And.Message.Contains(key).And.Message.Contains("rank"), key);
            }
        }

        [Test]
        public void Builder_RejectsTwoStartingItemsForOneSlot()
        {
            foreach (var gear in new[] { new[] { "leather_cap", "leather_cap" }, new[] { "rusty_sword", "wooden_shield", "rusty_sword" }, new[] { "club", "wooden_shield" }, new[] { "wooden_shield", "club" } })
            {
                var definitions = new TestContent().Create();
                // A two-handed weapon of the starting rank (the test content's great_axe ranks above it).
                definitions.Items.Add(new ItemDefinition { Key = "club", Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.TwoHandedWeapon, Weapon = WeaponType.TwoHandedSword, AttackSpeed = 100, Price = 100, Modifiers = { new StatModifier { Stat = StatType.Attack, Flat = 1 }, new StatModifier { Stat = StatType.MagicAttack, Flat = 1 } } });
                Class(definitions, "warrior").StartingGear.AddRange(gear);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("warrior").And.Message.Contains("no free slot"), string.Join(", ", gear));
            }
        }

        [Test]
        public void Builder_RejectsUnknownStartingGear()
        {
            var definitions = new TestContent().Create();
            Class(definitions, "warrior").StartingGear.Add("no_such_item");
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.Collections.Generic.KeyNotFoundException>().With.Message.Contains("no_such_item"));
        }

        /// <summary>The shipped trophies: sellable and priced, stacking alike and as high as the highest-stacking materials (Yura, 2026-12-14).</summary>
        [Test]
        public void ShippedTrophies_RatTailAndWolfTail_SellablePricedTrophies()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int ratTail = content.FindItem(new ContentId("rat_tail"));
            int wolfTail = content.FindItem(new ContentId("wolf_tail"));
            Assert.That(ratTail, Is.GreaterThanOrEqualTo(0), "rat_tail ships");
            Assert.That(wolfTail, Is.GreaterThanOrEqualTo(0), "wolf_tail ships");

            int materialStack = 0;
            for (int i = 0; i < content.Items.Length; i++)
            {
                // Materials are resources and parts (decision 19).
                if (content.Items[i].Kind is ItemKind.Resource or ItemKind.Part)
                {
                    materialStack = Math.Max(materialStack, content.Items[i].MaxStack);
                }
            }

            foreach (int index in new[] { ratTail, wolfTail })
            {
                ref var item = ref content.Items[index];
                string key = item.Key.ToString();
                Assert.That(item.Kind, Is.EqualTo(ItemKind.Trophy), key);
                Assert.That(item.IsSellable, Is.True, key);
                Assert.That(item.Price, Is.GreaterThan(0), key);
                Assert.That(item.MaxStack, Is.EqualTo(materialStack), $"{key}: trophies stack as high as the highest-stacking material");
            }

            Assert.That(content.Items[wolfTail].MaxStack, Is.EqualTo(content.Items[ratTail].MaxStack), "wolf_tail stacks as rat_tail");
            Assert.That(content.Items[wolfTail].Rarity, Is.EqualTo(content.Items[ratTail].Rarity), "wolf_tail's rarity is rat_tail's");
        }

        [Test]
        public void ShippedWolfTail_InTheWolfLoot_BesideThePelt()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var tail = new ContentId("wolf_tail");
            var pelt = new ContentId("wolf_pelt");
            var wolfLoot = content.Enemies[content.FindEnemy(new ContentId("wolf"))].LootTableId;

            for (int t = 0; t < content.LootTables.Length; t++)
            {
                ref var table = ref content.LootTables[t];
                bool dropsTail = false;
                bool dropsPelt = false;
                for (int i = 0; i < table.Entries.Length; i++)
                {
                    dropsTail |= table.Entries[i].ItemId == tail && table.Entries[i].ChancePermille > 0;
                    dropsPelt |= table.Entries[i].ItemId == pelt && table.Entries[i].ChancePermille > 0;
                }

                if (table.Id == wolfLoot)
                {
                    Assert.That((dropsTail, dropsPelt), Is.EqualTo((true, true)), "the wolf drops its tail beside its pelt");
                }
                else
                {
                    Assert.That(dropsTail, Is.False, $"only the wolf drops wolf_tail, not {table.Id}");
                }
            }
        }

        /// <summary>A beast's trophy is its own, like the tails in all but the price; no other enemy drops it.</summary>
        [TestCase("viper", "viper_skin")]
        [TestCase("fox", "fox_tail")]
        [TestCase("big_rat", "rat_skull")]
        [TestCase("wild_dog", "torn_collar")]
        [TestCase("boar", "boar_tusk")]
        [TestCase("bear", "bear_hide")]
        public void ShippedBeast_AloneDropsItsTrophy(string enemy, string trophy)
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindItem(new ContentId(trophy));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{trophy} ships");
            ref var item = ref content.Items[index];
            ref var tail = ref content.Items[content.FindItem(new ContentId("rat_tail"))];
            Assert.That((item.Kind, item.MaxStack, item.Rarity), Is.EqualTo((ItemKind.Trophy, tail.MaxStack, tail.Rarity)));

            var droppedBy = new List<ContentId>();
            for (int t = 0; t < content.LootTables.Length; t++)
            {
                ref var table = ref content.LootTables[t];
                for (int i = 0; i < table.Entries.Length; i++)
                {
                    if (table.Entries[i].ItemId == item.Id && table.Entries[i].ChancePermille > 0)
                    {
                        droppedBy.Add(table.Id);
                    }
                }
            }

            Assert.That(droppedBy, Is.EqualTo(new[] { content.Enemies[content.FindEnemy(new ContentId(enemy))].LootTableId }));
        }

        /// <summary>A beast of the outpost, the fields and the old forest drops a whole item of rank 0 as rarely as every ordinary enemy (docs/design/demo.md): one kill in a thousand, all such items together.</summary>
        [TestCase("viper")]
        [TestCase("fox")]
        [TestCase("big_rat")]
        [TestCase("young_boar")]
        [TestCase("wild_dog")]
        [TestCase("boar")]
        [TestCase("wolf")]
        [TestCase("spider")]
        [TestCase("bear")]
        public void ShippedBeast_RarelyDropsAWholeItemOfRankZero(string enemy)
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var table = ref content.LootTables[content.FindLootTable(content.Enemies[content.FindEnemy(new ContentId(enemy))].LootTableId)];

            Assert.That(table.Rolls.Length, Is.EqualTo(1));
            Assert.That(table.Rolls[0].ChancePerMillion, Is.EqualTo(1000));
            foreach (var id in table.Rolls[0].ItemIds.ToArray())
            {
                ref var item = ref content.Items[content.FindItem(id)];
                Assert.That((item.Kind, item.Rank), Is.EqualTo((ItemKind.Equipment, 0)), id.ToString());
            }
        }

        /// <summary>Meat from every boar, young or grown; a grown one leaves a tusk or leather now and then, and rarely a crystal or a thick hide.</summary>
        [Test]
        public void ShippedFieldsBeasts_TheirLoot()
        {
            var content = new ShippedContent().Create();

            Assert.That(LootEntriesOf(content, "young_boar"), Is.EqualTo(new[] { ("boar_meat", 1000, 1, 1) }));
            Assert.That(LootEntriesOf(content, "wild_dog"), Is.EqualTo(new[] { ("torn_collar", 1000, 1, 1) }));
            Assert.That(LootEntriesOf(content, "boar"), Is.EqualTo(new[] { ("boar_meat", 1000, 1, 1), ("boar_tusk", 400, 1, 1), ("leather", 300, 1, 1), ("crystal", 5, 1, 1), ("thick_hide", 3, 1, 1) }));
            var things = new[] { "boar_meat", "torn_collar", "boar_tusk" }.Select(key => content.Items.Find(item => item.Key == key)).Select(item => (item.Kind, item.Price, item.IsSellable));
            Assert.That(things, Is.EqualTo(new[] { (ItemKind.Resource, 8, true), (ItemKind.Trophy, 12, true), (ItemKind.Trophy, 20, true) }));
        }

        /// <summary>Silk from spiders, hides from bears, each rarely a finer one, ore and now and then a potion from looters, who alone have Greywatch steel, twice in a thousand (Yura).</summary>
        [Test]
        public void ShippedForestEnemies_TheirLoot()
        {
            var content = new ShippedContent().Create();

            Assert.That(LootEntriesOf(content, "wolf"), Is.EqualTo(new[] { ("wolf_pelt", 1000, 1, 1), ("wolf_tail", 500, 1, 1), ("wolf_lure", 5, 1, 1) }));
            Assert.That(LootEntriesOf(content, "spider"), Is.EqualTo(new[] { ("spider_silk", 600, 1, 1), ("fine_silk", 3, 1, 1) }));
            Assert.That(LootEntriesOf(content, "looter"), Is.EqualTo(new[] { ("iron_ore", 600, 1, 3), ("heal_potion", 200, 1, 1), ("greywatch_steel", 2, 1, 1) }));
            Assert.That(LootEntriesOf(content, "bear"), Is.EqualTo(new[] { ("bear_hide", 1000, 1, 1), ("crystal", 10, 1, 1), ("thick_bear_hide", 10, 1, 1) }));
            var things = new[] { "wolf_pelt", "spider_silk", "bear_hide" }.Select(key => content.Items.Find(item => item.Key == key)).Select(item => (item.Kind, item.Price, item.IsSellable));
            Assert.That(things, Is.EqualTo(new[] { (ItemKind.Resource, 20, true), (ItemKind.Resource, 12, true), (ItemKind.Trophy, 60, true) }));
        }

        /// <summary>Always its claw, two crystals and pelts, and one time in ten the Rare spellbook (Yura), which no other enemy drops.</summary>
        [Test]
        public void ShippedPackLeader_ItsLoot()
        {
            var content = new ShippedContent().Create();

            Assert.That(LootEntriesOf(content, "pack_leader"), Is.EqualTo(new[] { ("leaders_claw", 1000, 1, 1), ("crystal", 1000, 2, 2), ("rare_spellbook", 100, 1, 1), ("wolf_pelt", 1000, 3, 5) }));
            Assert.That(content.LootTables.Single(table => table.Key == "pack_leader_loot").Rolls, Is.Empty);
            Assert.That(TablesWith(content, "rare_spellbook"), Is.EqualTo(new[] { "pack_leader_loot" }));
        }

        [Test]
        public void ShippedTailCollector_BringsATrophy()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int quest = content.FindQuest(new ContentId("tail_collector"));
            Assert.That(quest, Is.GreaterThanOrEqualTo(0), "tail_collector ships");

            ref var objectives = ref content.Quests[quest].Objectives;
            bool bringsTrophy = false;
            for (int i = 0; i < objectives.Length; i++)
            {
                if (objectives[i].Kind == QuestObjectiveKind.BringItems)
                {
                    Assert.That(objectives[i].ItemId, Is.EqualTo(new ContentId("rat_tail")));
                    bringsTrophy |= content.Items[content.FindItem(objectives[i].ItemId)].Kind == ItemKind.Trophy;
                }
            }

            Assert.That(bringsTrophy, Is.True, "tail_collector brings rat tails, a trophy");
        }

        [Test]
        public void Build_TrophyNotSellableOrFree_Throws()
        {
            var unsellable = new TestContent().Create();
            Item(unsellable, "rat_tail").IsSellable = false;
            AssertBuildThrows(unsellable, "rat_tail");

            var free = new TestContent().Create();
            Item(free, "rat_tail").Price = 0;
            AssertBuildThrows(free, "rat_tail");
        }

        [Test]
        public void Build_TrophyAsIngredient_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Recipes.Find(recipe => recipe.Key == "treated_leather").Ingredients.Add(new RecipeIngredientDefinition { Item = "rat_tail", Count = 1 });
            AssertBuildThrows(definitions, "rat_tail");
        }

        [Test]
        public void Build_RecipeMakingATrophy_Throws()
        {
            var definitions = new TestContent().Create();
            var recipe = new RecipeDefinition { Key = "tail_maker", Result = "rat_tail", ResultCount = 1 };
            recipe.Ingredients.Add(new RecipeIngredientDefinition { Item = "leather", Count = 1 });
            definitions.Recipes.Add(recipe);

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("tail_maker").And.Message.Contains("rat_tail"));
        }

        /// <summary>Yura 2026-12-14: a quest may ask for a trophy but never gives one.</summary>
        [Test]
        public void Build_QuestRewardsTrophy_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Quests.Find(quest => quest.Key == "rat_hunt").RewardItems.Add(new QuestRewardDefinition { Item = "rat_tail", Count = 1 });

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat_hunt").And.Message.Contains("rat_tail"));
        }

        [Test]
        public void Build_BadBossKey_Throws()
        {
            var cases = new (string Name, Action<ContentDefinitions, ItemDefinition> Break)[]
            {
                ("sold", (definitions, key) => key.IsSellable = true),
                ("one to a slot", (definitions, key) => key.MaxStack = 1),
                ("used", (definitions, key) => key.UseSkill = "drink_heal"),
                ("an ingredient", (definitions, key) => definitions.Recipes[0].Ingredients.Add(new RecipeIngredientDefinition { Item = key.Key, Count = 1 })),
                ("bought", (definitions, key) => definitions.Shops[0].Items.Add(key.Key)),
            };

            foreach (var (name, change) in cases)
            {
                var definitions = new TestContent().CreateWithDen();
                change(definitions, Item(definitions, TestContent.DenKey));
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(TestContent.DenKey), name);
            }
        }

        /// <summary>Keys come from quests and crafting too.</summary>
        [Test]
        public void Build_BossKeyRewardedAndCrafted_Builds()
        {
            var definitions = new TestContent().CreateWithDen();
            definitions.Quests.Find(quest => quest.Key == "rat_hunt").RewardItems.Add(new QuestRewardDefinition { Item = TestContent.DenKey, Count = 1 });
            var recipe = new RecipeDefinition { Key = "key_maker", Result = TestContent.DenKey, ResultCount = 1 };
            recipe.Ingredients.Add(new RecipeIngredientDefinition { Item = "leather", Count = 1 });
            definitions.Recipes.Add(recipe);

            Assert.That(() => new ContentBlobBuilder().Build(definitions).Dispose(), Throws.Nothing);
        }

        /// <summary>The existing bake checks refuse for a trophy what they refuse for a resource.</summary>
        [Test]
        public void Build_TrophyWithEquipmentModifiersRankEnhancementOrUseSkill_Throws()
        {
            var cases = new (string Name, Action<ItemDefinition> Change)[]
            {
                ("an equipment type", trophy => trophy.Equipment = EquipmentType.Ring),
                ("modifiers", trophy => trophy.Modifiers.Add(new StatModifier { Stat = StatType.Attack, Flat = 1 })),
                ("rank 1", trophy => trophy.Rank = 1),
                ("enhancement", trophy =>
                {
                    trophy.MaxEnhancementLevel = 5;
                    trophy.EnhancementModifiers.Add(new StatModifier { Stat = StatType.Attack, Flat = 1 });
                }),
                ("a use skill", trophy => trophy.UseSkill = "drink_heal"),
            };

            foreach (var (name, change) in cases)
            {
                var definitions = new TestContent().Create();
                change(Item(definitions, "rat_tail"));
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat_tail"), name);
            }
        }

        [Test]
        public void Build_RecipeItemWithoutAKnownRecipe_Throws([Values(null, "no_such_recipe")] string? recipe)
        {
            var definitions = new RecipeContent().Create();
            Item(definitions, RecipeContent.CapPage).TaughtRecipe = recipe;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains(RecipeContent.CapPage));
        }

        [Test]
        public void Build_AnotherItemTeachesARecipe_Throws()
        {
            var definitions = new RecipeContent().Create();
            Item(definitions, "rare_spellbook").TaughtRecipe = RecipeContent.Old;

            AssertBuildThrows(definitions, "rare_spellbook");
        }

        [Test]
        public void Build_TwoItemsTeachOneRecipe_Throws()
        {
            var definitions = new RecipeContent().Create();
            Item(definitions, RecipeContent.ShieldPage).TaughtRecipe = RecipeContent.Cap;

            AssertBuildThrows(definitions, $"'{RecipeContent.Cap}'");
        }

        [Test]
        public void Build_ItemTeachesARecipeKnownFromTheStart_Throws()
        {
            var definitions = new RecipeContent().Create();
            Item(definitions, RecipeContent.CapPage).TaughtRecipe = "treated_leather";

            AssertBuildThrows(definitions, RecipeContent.CapPage);
        }

        /// <summary>Every recipe is known from the start or taught by one item, but the long sword's, whose item comes with rank 1.</summary>
        [Test]
        public void ShippedRecipes_KnownOrTaught()
        {
            var content = new ShippedContent().Create();
            foreach (var recipe in content.Recipes)
            {
                int ways = content.Items.Count(item => item.TaughtRecipe == recipe.Key) + (recipe.IsKnownFromStart ? 1 : 0);
                Assert.That(ways, Is.EqualTo(recipe.Key == "long_sword" ? 0 : 1), recipe.Key);
            }

            Assert.That(content.Recipes.Where(recipe => recipe.IsKnownFromStart).Select(recipe => recipe.Key), Is.SupersetOf(_steps[2].Concat(_armorSteps[1]).Append("treated_leather")), "those of the steps before the last and the refining");
            Assert.That(content.Recipes.Where(recipe => recipe.IsKnownToOldSaves).Select(recipe => recipe.Key), Is.EqualTo(new[] { "long_sword" }));
        }

        /// <summary>The wolf drops its pelt: a stackable, sellable resource.</summary>
        [Test]
        public void ShippedWolfPelt_SellableResourceInTheWolfLoot()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int pelt = content.FindItem(new ContentId("wolf_pelt"));
            int wolf = content.FindEnemy(new ContentId("wolf"));

            Assert.That(pelt, Is.GreaterThanOrEqualTo(0), "wolf_pelt ships");
            Assert.That(wolf, Is.GreaterThanOrEqualTo(0), "the wolf ships");
            ref var item = ref content.Items[pelt];
            Assert.That(item.Kind, Is.EqualTo(ItemKind.Resource));
            Assert.That(item.IsSellable, Is.True);
            Assert.That(item.Price, Is.GreaterThan(0));
            Assert.That(item.MaxStack, Is.GreaterThan(1), "a stackable resource");
            ref var loot = ref content.LootTables[content.FindLootTable(content.Enemies[wolf].LootTableId)];
            bool drops = false;
            for (int i = 0; i < loot.Entries.Length; i++)
            {
                drops |= loot.Entries[i].ItemId == item.Id && loot.Entries[i].ChancePermille > 0;
            }

            Assert.That(drops, Is.True, "the wolf drops its pelt");
        }

        /// <summary>
        /// The first exclusive group (Yura, 2026-12-21, M3 answer 5): Battle cry's and the rage potion's effects share the
        /// group "attack", and the potion counts as level 3. The heal potion keeps the default priority.
        /// </summary>
        [Test]
        public void ShippedExclusiveBuffs_CryAndRageInAttack_PotionAtThree()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var attack = new ContentId("attack");

            Assert.That(content.Effects[content.FindEffect(new ContentId("battle_cry_fx"))].GroupId, Is.EqualTo(attack));
            Assert.That(content.Effects[content.FindEffect(new ContentId("rage_fx"))].GroupId, Is.EqualTo(attack));
            Assert.That(content.Effects[content.FindEffect(new ContentId("poison"))].GroupId.IsNone, Is.True);
            Assert.That(content.Items[content.FindItem(new ContentId("rage_potion"))].EffectPriority, Is.EqualTo(3));
            Assert.That(content.Items[content.FindItem(new ContentId("heal_potion"))].EffectPriority, Is.EqualTo(1));
        }

        /// <summary>The shipped items' types (Yura, 2026-12-20, M2 answer 1), and the warrior starts with the Rusty sword in the light leather_armor (answer 2).</summary>
        [Test]
        public void ShippedGear_HasItsTypes_WarriorStartsWithSwordInLeatherArmor()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var rankOne = new (string Key, WeaponType Type)[]
            {
                ("iron_sword", WeaponType.OneHandedSword), ("long_sword", WeaponType.OneHandedSword), ("great_axe", WeaponType.TwoHandedAxe), ("rune_bow", WeaponType.MagicBow),
            };
            var weapons = _steps.SelectMany(step => step.Zip(_stepKinds, (key, type) => (Key: key, Type: type))).Concat(rankOne);
            var rankOneArmor = new (string Key, ArmorType Type)[] { ("iron_helmet", ArmorType.Heavy), ("iron_armor", ArmorType.Heavy) };
            var armor = _armorSteps.SelectMany(step => step.Zip(_armorKinds, (key, kind) => (Key: key, kind.Type))).Concat(rankOneArmor);

            foreach (var (key, type) in weapons)
            {
                int index = content.FindItem(new ContentId(key));
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{key} ships");
                Assert.That((content.Items[index].Weapon, content.Items[index].Armor), Is.EqualTo((type, ArmorType.None)), key);
            }

            foreach (var (key, type) in armor)
            {
                int index = content.FindItem(new ContentId(key));
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{key} ships");
                Assert.That((content.Items[index].Weapon, content.Items[index].Armor), Is.EqualTo((WeaponType.None, type)), key);
            }

            var fit = default(EquipmentFit);
            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var item = ref content.Items[i];
                bool isWeapon = fit.HasWeaponType(item.Equipment);
                Assert.That(item.Weapon != WeaponType.None, Is.EqualTo(isWeapon), $"{item.Key}: a weapon type on every weapon and shield only");
                Assert.That(item.Armor != ArmorType.None || !fit.NeedsArmorType(item.Equipment), Is.True, $"{item.Key}: an armor type on every helmet and armor");
                Assert.That(item.Armor == ArmorType.None || fit.HasArmorType(item.Equipment), Is.True, $"{item.Key}: an armor type on a helmet, armor, gloves and boots only");
                if (isWeapon)
                {
                    Assert.That(fit.EquipmentTypeOf(item.Weapon), Is.EqualTo(item.Equipment), $"{item.Key}: its type decides its hands");
                }
            }

            ref var leather = ref content.Items[content.FindItem(new ContentId("leather_armor"))];
            ref var cloth = ref content.Items[content.FindItem(new ContentId("cloth_armor"))];
            Assert.That((leather.Kind, leather.Equipment, leather.Rank), Is.EqualTo((ItemKind.Equipment, EquipmentType.Armor, 0)), "starting-rank body armor");
            Assert.That(leather.Price, Is.EqualTo(cloth.Price), "the type costs nothing");
            Assert.That(FlatOf(ref leather, StatType.Defense), Is.GreaterThan(FlatOf(ref cloth, StatType.Defense)), "Defense a bit above cloth_armor's");
            Assert.That(FlatOf(ref leather, StatType.MaxHp), Is.GreaterThan(FlatOf(ref cloth, StatType.MaxHp)), "MaxHp a bit above cloth_armor's");
            Assert.That(content.Shops[content.FindShop(new ContentId("general_store"))].Sells(leather.Id), Is.True, "the general store sells it");

            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            var layout = default(EquipmentLayout);
            Assert.That(warrior.StartingGear.ToArray().Select(gear => (gear.ItemId, gear.Slot)), Is.EqualTo(new[]
            {
                (new ContentId("rusty_sword"), layout.SlotOf(EquipmentSlotKind.MainHand)),
                (leather.Id, layout.SlotOf(EquipmentSlotKind.Armor)),
            }));
        }

        /// <summary>
        /// Every weapon's own numbers (placeholders); how the kinds of one step stand to each other: ShippedStepsOfRankZero_KindsAgainstTheOneHanded.
        /// </summary>
        [Test]
        public void ShippedWeapons_AttackMagicAttackAndSpeed()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var expected = new (string Key, int Attack, int MagicAttack, int Speed, int AttackPerLevel, int MagicPerLevel)[]
            {
                ("rusty_sword", 15, 5, 100, 0, 0), ("hatchet", 15, 5, 100, 0, 0), ("notched_greatsword", 22, 8, 80, 0, 0), ("felling_axe", 22, 8, 80, 0, 0), ("old_spear", 19, 6, 80, 0, 0),
                ("short_bow", 30, 12, 50, 0, 0), ("wooden_staff", 5, 16, 100, 0, 0), ("tall_staff", 6, 18, 80, 0, 0),
                ("militia_sword", 17, 6, 100, 0, 0), ("militia_axe", 17, 6, 100, 0, 0), ("militia_greatsword", 25, 9, 80, 0, 0), ("militia_great_axe", 25, 9, 80, 0, 0), ("militia_spear", 21, 7, 80, 0, 0),
                ("hunting_bow", 34, 13, 50, 0, 0), ("ash_staff", 5, 18, 100, 0, 0), ("tall_ash_staff", 7, 20, 80, 0, 0),
                ("fang_sword", 18, 6, 100, 0, 0), ("fang_axe", 18, 6, 100, 0, 0), ("fang_greatsword", 27, 9, 80, 0, 0), ("fang_great_axe", 27, 9, 80, 0, 0), ("fang_spear", 23, 8, 80, 0, 0),
                ("fang_bow", 36, 14, 50, 0, 0), ("fang_staff", 5, 19, 100, 0, 0), ("fang_tall_staff", 7, 21, 80, 0, 0),
                ("greywatch_sword", 20, 7, 100, 0, 0), ("greywatch_axe", 20, 7, 100, 0, 0), ("greywatch_greatsword", 30, 10, 80, 0, 0), ("greywatch_great_axe", 30, 10, 80, 0, 0), ("greywatch_spear", 25, 9, 80, 0, 0),
                ("greywatch_bow", 40, 16, 50, 0, 0), ("greywatch_staff", 6, 21, 100, 0, 0), ("greywatch_tall_staff", 7, 23, 80, 0, 0),
                ("iron_sword", 22, 8, 100, 1, 0), ("long_sword", 24, 9, 100, 2, 0), ("great_axe", 33, 11, 80, 3, 0), ("rune_bow", 44, 26, 50, 3, 1),
            };
            foreach (var (key, attack, magicAttack, speed, attackPerLevel, magicPerLevel) in expected)
            {
                ref var item = ref content.Items[ItemIndex(ref content, key)];
                Assert.That((FlatOf(ref item, StatType.Attack), FlatOf(ref item, StatType.MagicAttack), item.AttackSpeed), Is.EqualTo((attack, magicAttack, speed)), key);
                var perLevel = item.EnhancementModifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat));
                var levels = new[] { (StatType.Attack, attackPerLevel), (StatType.MagicAttack, magicPerLevel) }.Where(level => level.Item2 > 0);
                Assert.That(perLevel, Is.EquivalentTo(levels), key);
            }

            int weapons = 0;
            for (int i = 0; i < content.Items.Length; i++)
            {
                weapons += content.Items[i].AttackSpeed > 0 ? 1 : 0;
            }

            Assert.That(weapons, Is.EqualTo(expected.Length), "every weapon is listed here");
        }

        /// <summary>
        /// The four steps of rank 0 (placeholders), one weapon of each kind but the magic bow: a step has one price, its
        /// shield a price and a block defense of its own, and every shield one chance, every bow shoots as the short bow and every spear jabs as the old one. The table names every weapon and shield of the rank.
        /// </summary>
        [Test]
        public void ShippedStepsOfRankZero_PricesShieldsAndShots()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var numbers = new (int Price, int ShieldPrice, int BlockDefense)[] { (500, 500, 90), (2000, 1500, 102), (8000, 6000, 108), (50000, 42000, 120) };
            var attacks = new Dictionary<WeaponType, ContentId> { [WeaponType.PhysicalBow] = new ContentId("bow_shot"), [WeaponType.Spear] = new ContentId("spear_jab") };
            for (int step = 0; step < _steps.Length; step++)
            {
                foreach (string key in _steps[step])
                {
                    ref var item = ref content.Items[ItemIndex(ref content, key)];
                    bool isShield = item.Weapon == WeaponType.Shield;
                    Assert.That((item.Kind, item.Rank, item.MaxEnhancementLevel, item.IsSellable), Is.EqualTo((ItemKind.Equipment, 0, 0, true)), key);
                    Assert.That(item.Price, Is.EqualTo(isShield ? numbers[step].ShieldPrice : numbers[step].Price), key);
                    Assert.That(item.BasicAttackSkillId, Is.EqualTo(attacks.GetValueOrDefault(item.Weapon)), key);
                    var stats = item.Modifiers.ToArray().Select(modifier => modifier.Stat);
                    Assert.That(stats, Is.EqualTo(isShield ? new[] { StatType.BlockChance, StatType.BlockDefense } : new[] { StatType.Attack, StatType.MagicAttack }), key);
                    Assert.That((FlatOf(ref item, StatType.BlockChance), FlatOf(ref item, StatType.BlockDefense)), Is.EqualTo(isShield ? (200, numbers[step].BlockDefense) : (0, 0)), key);
                }
            }

            var shipped = new List<string>();
            for (int i = 0; i < content.Items.Length; i++)
            {
                if (content.Items[i].Weapon != WeaponType.None && content.Items[i].Rank == 0)
                {
                    shipped.Add(content.Items[i].Key.ToString());
                }
            }

            Assert.That(shipped, Is.EquivalentTo(_steps.SelectMany(step => step)));
        }

        /// <summary>
        /// In each step of rank 0 the axe equals the sword, a two-handed weapon has one and a half times their attack and a bow twice,
        /// and a two-handed staff only a tenth more magic attack than the one-handed (the staff's tenth: Yura). A spear, which reaches
        /// farther, deals about the sword's damage in the same time.
        /// </summary>
        [Test]
        public void ShippedStepsOfRankZero_KindsAgainstTheOneHanded()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            foreach (var step in _steps)
            {
                var attacks = new Dictionary<WeaponType, (int Physical, int Magic)>();
                foreach (string key in step)
                {
                    ref var item = ref content.Items[ItemIndex(ref content, key)];
                    attacks.Add(item.Weapon, (FlatOf(ref item, StatType.Attack), FlatOf(ref item, StatType.MagicAttack)));
                }

                var sword = attacks[WeaponType.OneHandedSword];
                Assert.That(attacks[WeaponType.OneHandedAxe], Is.EqualTo(sword), step[0]);
                Assert.That(attacks[WeaponType.TwoHandedSword].Physical, Is.EqualTo(sword.Physical * 3 / 2), step[0]);
                Assert.That(attacks[WeaponType.TwoHandedAxe], Is.EqualTo(attacks[WeaponType.TwoHandedSword]), step[0]);
                Assert.That(attacks[WeaponType.PhysicalBow].Physical, Is.EqualTo(sword.Physical * 2), step[0]);
                Assert.That(attacks[WeaponType.TwoHandedStaff].Magic, Is.EqualTo(attacks[WeaponType.OneHandedStaff].Magic * 1.1).Within(0.5), step[0]);
                double perSwordTime = attacks[WeaponType.Spear].Physical * SpeedOf(ref content, step, WeaponType.Spear) / (double)SpeedOf(ref content, step, WeaponType.OneHandedSword);
                Assert.That(perSwordTime, Is.EqualTo(sword.Physical).Within(10).Percent, step[0]);
            }

            int SpeedOf(ref ContentBlob items, string[] step, WeaponType kind) => items.Items[ItemIndex(ref items, step[Array.IndexOf(_stepKinds, kind)])].AttackSpeed;
        }

        /// <summary>The spears' blow: the slash in everything the simulation reads, from farther.</summary>
        [Test]
        public void ShippedSpearJab_ASlashThatReachesFarther()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var jab = ref content.Skills[SkillIndex(ref content, "spear_jab")];
            ref var slash = ref content.Skills[SkillIndex(ref content, "slash")];

            Assert.That((jab.AtLevel(1).Range, slash.AtLevel(1).Range), Is.EqualTo((0.9f, 0.5f)));
            Assert.That((jab.Target, jab.Kind, jab.ImpactTicks, jab.ProjectileSpeed, jab.IsBasicAttack), Is.EqualTo((slash.Target, slash.Kind, slash.ImpactTicks, slash.ProjectileSpeed, true)));
            Assert.That((jab.AtLevel(1).CooldownTicks, jab.AtLevel(1).DamagePercent, jab.AtLevel(1).MagicDamagePercent), Is.EqualTo((slash.AtLevel(1).CooldownTicks, slash.AtLevel(1).DamagePercent, 0)));
        }

        /// <summary>The Guardian's passive: a shield beside a spear, and nothing else.</summary>
        [Test]
        public void ShippedSpearAndShield_AShieldBesideASpear()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var passive = ref content.Skills[SkillIndex(ref content, "spear_and_shield")];

            Assert.That((passive.IsPassive, passive.ShieldBeside, passive.PairedWeapons, passive.MaxLevel), Is.EqualTo((true, WeaponType.Spear, WeaponType.None, 1)));
            Assert.That(passive.AtLevel(1).PassiveModifiers.Length, Is.Zero);
        }

        /// <summary>The plain heavy armor of the starting rank: better than the leather armor at keeping blows off, and sold.</summary>
        [Test]
        public void ShippedBatteredCuirass_HeavyArmorOfTheStartingRank()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var cuirass = ref content.Items[ItemIndex(ref content, "battered_cuirass")];

            Assert.That((cuirass.Kind, cuirass.Equipment, cuirass.Armor, cuirass.Rank), Is.EqualTo((ItemKind.Equipment, EquipmentType.Armor, ArmorType.Heavy, 0)));
            Assert.That(cuirass.Modifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(new[] { (StatType.Defense, 40, 0), (StatType.MaxHp, 10, 0) }));
            Assert.That((cuirass.Price, cuirass.IsSellable, cuirass.MaxStack), Is.EqualTo((600, true, 1)));
            Assert.That(content.Shops[content.FindShop(new ContentId("general_store"))].Sells(cuirass.Id), Is.True);
        }

        /// <summary>The ranks don't overlap (Yura): every weapon of rank 1 is better in both attacks than each of its kind in rank 0, the magic bow than the physical ones, and dearer.</summary>
        [Test]
        public void ShippedRankOneWeapons_BetterThanTheirKindInRankZero()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int compared = 0;
            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var better = ref content.Items[i];
                if (better.AttackSpeed == 0 || better.Rank != 1)
                {
                    continue;
                }

                int kind = Array.IndexOf(_stepKinds, better.Weapon == WeaponType.MagicBow ? WeaponType.PhysicalBow : better.Weapon);
                foreach (var step in _steps)
                {
                    ref var weaker = ref content.Items[ItemIndex(ref content, step[kind])];
                    string pair = $"{better.Key} over {step[kind]}";
                    Assert.That(FlatOf(ref better, StatType.Attack), Is.GreaterThan(FlatOf(ref weaker, StatType.Attack)), pair);
                    Assert.That(FlatOf(ref better, StatType.MagicAttack), Is.GreaterThan(FlatOf(ref weaker, StatType.MagicAttack)), pair);
                    Assert.That(better.Price, Is.GreaterThan(weaker.Price), pair);
                    compared++;
                }
            }

            Assert.That(compared, Is.EqualTo(4 * _steps.Length), "iron_sword, long_sword, great_axe and rune_bow");
        }

        /// <summary>The steps and the ranks are as far apart in price: a weapon of rank 1 costs more than the top one of rank 0, and the long sword most.</summary>
        [Test]
        public void ShippedRankOneWeapons_Prices()
        {
            var content = new ShippedContent().Create();

            var prices = new[] { "iron_sword", "great_axe", "rune_bow", "long_sword" }.Select(key => content.Items.Single(item => item.Key == key).Price);

            Assert.That(prices, Is.EqualTo(new[] { 65000, 65000, 65000, 100000 }));
        }

        /// <summary>
        /// Every step of rank 0 is sold, and each is in the rolls of ordinary enemies, the later ones only in those of stronger enemies.
        /// The top step drops from the looters of the old forest alone (docs/design/demo.md), and they drop no other.
        /// </summary>
        [Test]
        public void ShippedStepsOfRankZero_SoldAndDropped()
        {
            var content = new ShippedContent().Create();
            Assert.That(content.Shops.Single(shop => shop.Key == "general_store").Items, Is.SupersetOf(_steps.SelectMany(step => step)));

            var stepsOf = new Dictionary<string, Range>
            {
                ["rat"] = ..1, ["big_rat"] = ..1, ["young_boar"] = ..2, ["wild_dog"] = ..2, ["boar"] = ..3, ["bandit"] = ..3, ["bandit_archer"] = ..3, ["fox"] = ..0, ["viper"] = ..0, ["wolf"] = ..0,
                ["spider"] = 2..3, ["bear"] = 2..3, ["looter"] = 3..4,
            };
            foreach (var (enemy, steps) in stepsOf)
            {
                var loot = content.Enemies.Single(definition => definition.Key == enemy).LootTable;
                var rolled = content.LootTables.Single(table => table.Key == loot).Rolls.SelectMany(roll => roll.Items);
                Assert.That(rolled.Intersect(_steps.SelectMany(step => step)), Is.EquivalentTo(_steps[steps].SelectMany(step => step)), enemy);
            }

            Assert.That(_steps[3].SelectMany(key => TablesWith(content, key)).Distinct(), Is.EqualTo(new[] { "looter_loot" }));
        }

        /// <summary>
        /// The three steps of rank 0's armor (placeholders), one piece of each kind: what it gives and a price of its step's, the body armor's
        /// above the others' (Yura). The table names every armor piece of the rank.
        /// </summary>
        [Test]
        public void ShippedArmorSteps_DefenseHealthAndPrices()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var gives = new (int Defense, int MaxHp)[][]
            {
                new[] { (22, 5), (12, 0), (30, 8), (15, 5), (40, 10), (20, 0), (8, 0), (10, 0), (8, 0) },
                new[] { (24, 6), (13, 0), (33, 9), (17, 5), (44, 11), (22, 0), (9, 0), (11, 0), (9, 0) },
                new[] { (26, 7), (15, 0), (36, 10), (18, 6), (48, 12), (24, 0), (10, 0), (12, 0), (10, 0) },
            };
            var prices = new (int Body, int Other)[] { (600, 400), (6000, 3500), (25000, 15000) };
            for (int step = 0; step < _armorSteps.Length; step++)
            {
                for (int kind = 0; kind < _armorKinds.Length; kind++)
                {
                    string key = _armorSteps[step][kind];
                    ref var item = ref content.Items[ItemIndex(ref content, key)];
                    Assert.That((item.Kind, item.Equipment, item.Armor, item.Rank), Is.EqualTo((ItemKind.Equipment, _armorKinds[kind].Equipment, _armorKinds[kind].Type, 0)), key);
                    Assert.That((item.MaxStack, item.MaxEnhancementLevel, item.IsSellable), Is.EqualTo((1, 0, true)), key);
                    Assert.That(item.Price, Is.EqualTo(item.Equipment == EquipmentType.Armor ? prices[step].Body : prices[step].Other), key);
                    var (defense, maxHp) = gives[step][kind];
                    var modifiers = new[] { (StatType.Defense, defense, 0), (StatType.MaxHp, maxHp, 0) }.Where(modifier => modifier.Item2 > 0);
                    Assert.That(item.Modifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(modifiers), key);
                }
            }

            var shipped = new List<string>();
            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var item = ref content.Items[i];
                if (item.Rank == 0 && item.Equipment is EquipmentType.Armor or EquipmentType.Helmet or EquipmentType.Gloves or EquipmentType.Boots or EquipmentType.Cloak)
                {
                    shipped.Add(item.Key.ToString());
                }
            }

            Assert.That(shipped, Is.EquivalentTo(_armorSteps.SelectMany(step => step)));
        }

        /// <summary>A piece gives more defense and no less health than the same piece of the step before, and a piece of rank 1, dearer than the top step's, more than that (Yura: the ranks don't overlap).</summary>
        [Test]
        public void ShippedArmorSteps_RiseUpToRankOne()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var pairs = _armorSteps.Zip(_armorSteps.Skip(1), (lower, upper) => lower.Zip(upper, (worse, better) => (worse, better))).SelectMany(step => step)
                .Concat(new[] { ("greywatch_armor", "iron_armor"), ("greywatch_helmet", "iron_helmet") });

            foreach (var (worse, better) in pairs)
            {
                ref var lower = ref content.Items[ItemIndex(ref content, worse)];
                ref var upper = ref content.Items[ItemIndex(ref content, better)];
                Assert.That((upper.Equipment, upper.Armor), Is.EqualTo((lower.Equipment, lower.Armor)), $"precondition: {better} is as {worse}");
                Assert.That(FlatOf(ref upper, StatType.Defense), Is.GreaterThan(FlatOf(ref lower, StatType.Defense)), $"{better} over {worse}");
                Assert.That(FlatOf(ref upper, StatType.MaxHp), Is.GreaterThanOrEqualTo(FlatOf(ref lower, StatType.MaxHp)), $"{better}'s health over {worse}'s");
                Assert.That(upper.Price, Is.GreaterThan(lower.Price), $"{better}'s price over {worse}'s");
            }

            Assert.That((content.Items[ItemIndex(ref content, "iron_armor")].Price, content.Items[ItemIndex(ref content, "iron_helmet")].Price), Is.EqualTo((35000, 20000)));
        }

        /// <summary>
        /// Every step of armor is sold. Each is in the rolls of ordinary enemies with the weapons of its strength, all the whole items together as rare as
        /// before: the plain step with the plain weapons, the second with the fang's, the top one the looters' alone.
        /// </summary>
        [Test]
        public void ShippedArmorSteps_SoldAndDropped()
        {
            var content = new ShippedContent().Create();
            var armor = _armorSteps.SelectMany(step => step).ToList();
            Assert.That(content.Shops.Single(shop => shop.Key == "general_store").Items, Is.SupersetOf(armor));

            var stepsOf = new Dictionary<string, Range>
            {
                ["rat"] = ..1, ["big_rat"] = ..1, ["fox"] = ..1, ["viper"] = ..1, ["young_boar"] = ..1, ["wild_dog"] = ..1, ["boar"] = ..2, ["wolf"] = ..2, ["bandit"] = ..2, ["bandit_archer"] = ..2,
                ["bear"] = 1..2, ["spider"] = 1..2, ["looter"] = 2..3,
            };
            foreach (var (enemy, steps) in stepsOf)
            {
                string loot = content.Enemies.Single(definition => definition.Key == enemy).LootTable;
                var roll = content.LootTables.Single(table => table.Key == loot).Rolls[0];
                Assert.That(roll.ChancePerMillion, Is.EqualTo(1000), enemy);
                Assert.That(roll.Items, Is.Unique, enemy);
                Assert.That(roll.Items.Intersect(armor), Is.EquivalentTo(_armorSteps[steps].SelectMany(step => step)), enemy);
            }

            var tables = stepsOf.Keys.Select(enemy => content.Enemies.Single(definition => definition.Key == enemy).LootTable).Distinct();
            Assert.That(armor.SelectMany(key => TablesWith(content, key)).Distinct(), Is.SubsetOf(tables), "and nobody else's");
        }

        /// <summary>
        /// A weapon's type gives its speed. In one step a two-handed weapon hits harder and slower than a one-handed one, and a bow
        /// hardest and slowest (Yura, 2026-12-26). Staves, whose blow is weak, are compared only among themselves. Weapons
        /// of one rank and one price are one step.
        /// </summary>
        [Test]
        public void ShippedWeapons_SpeedOfTheirType_HarderIsSlower()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var speeds = new Dictionary<WeaponType, int>
            {
                [WeaponType.OneHandedSword] = 100,
                [WeaponType.OneHandedAxe] = 100,
                [WeaponType.OneHandedStaff] = 100,
                [WeaponType.TwoHandedSword] = 80,
                [WeaponType.TwoHandedAxe] = 80,
                [WeaponType.TwoHandedStaff] = 80,
                [WeaponType.Spear] = 80,
                [WeaponType.PhysicalBow] = 50,
                [WeaponType.MagicBow] = 50,
            };
            var weapons = new List<((int Rank, int Price) Step, bool IsForSpells, int Weight, int Attack, int Speed, string Key)>();
            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var item = ref content.Items[i];
                if (item.AttackSpeed == 0)
                {
                    continue;
                }

                string key = item.Key.ToString();
                Assert.That(speeds.ContainsKey(item.Weapon), Is.True, $"{key}: a speed for its type");
                Assert.That(item.AttackSpeed, Is.EqualTo(speeds[item.Weapon]), key);
                bool isBow = (item.Weapon & (WeaponType.PhysicalBow | WeaponType.MagicBow)) != 0;
                int weight = isBow ? 2 : item.Equipment == EquipmentType.TwoHandedWeapon ? 1 : 0;
                bool isForSpells = (item.Weapon & (WeaponType.OneHandedStaff | WeaponType.TwoHandedStaff)) != 0;
                weapons.Add(((item.Rank, item.Price), isForSpells, weight, FlatOf(ref item, StatType.Attack), item.AttackSpeed, key));
            }

            var pairs = weapons.SelectMany(_ => weapons, (lighter, heavier) => (Lighter: lighter, Heavier: heavier))
                .Where(pair => pair.Lighter.Step == pair.Heavier.Step && pair.Lighter.IsForSpells == pair.Heavier.IsForSpells && pair.Lighter.Weight < pair.Heavier.Weight)
                .ToArray();
            Assert.That(pairs.Where(pair => !pair.Lighter.IsForSpells).Select(pair => (pair.Lighter.Weight, pair.Heavier.Weight)).Distinct(), Is.EquivalentTo(new[] { (0, 1), (0, 2), (1, 2) }), "precondition: all three meet in some step");
            Assert.That(pairs.Any(pair => pair.Lighter.IsForSpells), Is.True, "precondition: a staff in one hand meets one in two");
            foreach (var (lighter, heavier) in pairs)
            {
                Assert.That(heavier.Attack, Is.GreaterThan(lighter.Attack), $"{heavier.Key} hits harder than {lighter.Key}");
                Assert.That(heavier.Speed, Is.LessThan(lighter.Speed), $"{heavier.Key} is slower than {lighter.Key}");
            }
        }

        /// <summary>The six base stats (placeholders): every class has 180 points and leads in what its design says.</summary>
        [Test]
        public void ShippedClasses_BaseStats()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var expected = new (string Key, BaseStatBlock Stats)[]
            {
                ("warrior", Six(36, 29, 36, 24, 25, 30)),
                ("guardian", Six(32, 26, 42, 24, 25, 31)),
                ("archer", Six(32, 37, 30, 25, 27, 29)),
                ("arcane_archer", Six(28, 35, 28, 35, 27, 27)),
                ("elemental_mage", Six(23, 28, 26, 38, 35, 30)),
                ("healer", Six(22, 26, 28, 32, 36, 36)),
            };
            Assert.That(content.Classes.Length, Is.EqualTo(expected.Length));
            foreach (var (key, stats) in expected)
            {
                Assert.That(content.Classes[content.FindClass(new ContentId(key))].CharacterStats, Is.EqualTo(stats), key);
                Assert.That(stats.Strength + stats.Dexterity + stats.Vitality + stats.Intelligence + stats.Wisdom + stats.Willpower, Is.EqualTo(180), key);
            }
        }

        private BaseStatBlock Six(int strength, int dexterity, int vitality, int intelligence, int wisdom, int willpower)
        {
            return new BaseStatBlock { Strength = strength, Dexterity = dexterity, Vitality = vitality, Intelligence = intelligence, Wisdom = wisdom, Willpower = willpower };
        }

        /// <summary>
        /// The shipped bound skills: each blow of the warrior its weapons, parry a pair of one-handed swords, toughness heavy armor. Nothing else ships bound but every shot that is no basic attack, none an effect
        /// launches and no spell of the mage's or the healer's, and the others listed here, each checked by its class's own test
        /// (ArcherSkills_ShippedValues, ArcaneArcherSkills_ShippedValues, MagePassives_ShippedValues, ClericLearned_ShippedValues, GuardianSkills_ShippedValues).
        /// </summary>
        [Test]
        public void ShippedSkills_EachBlowItsWeapons_ToughnessHeavyArmor()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var toughness = ref content.Skills[content.FindSkill(new ContentId("toughness"))];
            var blades = new[]
            {
                (Id: new ContentId("double_strike"), Weapons: Swords, NeedsPair: false),
                (Id: new ContentId("cleave"), Weapons: Axes, NeedsPair: false),
                (Id: new ContentId("rend"), Weapons: Axes, NeedsPair: false),
                (Id: new ContentId("whirlwind"), Weapons: WeaponType.TwoHandedSword | WeaponType.TwoHandedAxe, NeedsPair: false),
                (Id: new ContentId("blade_storm"), Weapons: Swords | Axes, NeedsPair: false),
                (Id: new ContentId("charge"), Weapons: Swords | Axes, NeedsPair: false),
                (Id: new ContentId("parry"), Weapons: WeaponType.OneHandedSword, NeedsPair: true),
            };
            // Every bound skill but the blades and the shots, whose needs their class's tests check.
            var others = new[]
            {
                toughness.Id,
                new ContentId("rain_of_arrows"), new ContentId("light_step"), new ContentId("arcane_string"), new ContentId("enchanted_arrows"), new ContentId("clear_mind"),
                new ContentId("robe_mastery"), new ContentId("two_handed_focus"), new ContentId("one_handed_focus"), new ContentId("mending_staff"),
                new ContentId("spear_thrust"), new ContentId("wide_sweep"), new ContentId("shield_bash"), new ContentId("shield_wall"), new ContentId("shield_mastery"), new ContentId("heavy_armor_mastery"),
            };
            var freeShots = new[] { new ContentId("fireball"), new ContentId("spark"), new ContentId("ice_spike"), new ContentId("holy_bolt") };
            var keys = new ShippedContent().Create().Skills.ToDictionary(skill => new ContentId(skill.Key), skill => skill.Key);

            foreach (var (id, weapons, needsPair) in blades)
            {
                int index = content.FindSkill(id);
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{weapons}: its blow ships");
                ref var blade = ref content.Skills[index];
                Assert.That((blade.Weapons, blade.NeedsPair, blade.Armors), Is.EqualTo((weapons, needsPair, ArmorType.None)), keys[id]);
            }

            Assert.That((toughness.IsPassive, toughness.Weapons, toughness.Armors), Is.EqualTo((true, WeaponType.None, ArmorType.Heavy)));
            for (int i = 0; i < content.Skills.Length; i++)
            {
                ref var skill = ref content.Skills[i];
                var id = skill.Id;
                bool isBound = skill.Weapons != WeaponType.None || skill.Armors != ArmorType.None;
                Assert.That(isBound, Is.EqualTo(Array.FindIndex(blades, blade => blade.Id == id) >= 0 || Array.IndexOf(others, skill.Id) >= 0 || (skill.IsShot && !skill.IsBasicAttack && Array.IndexOf(freeShots, skill.Id) < 0)), $"{keys[skill.Id]} is bound");
            }
        }

        /// <summary>
        /// Every armor type a shipped passive needs is met by a shipped body armor the general store sells, so the passive can
        /// work in play: heavy iron_armor for toughness (rank 1, a step above leather_armor; placeholder numbers).
        /// </summary>
        [Test]
        public void ShippedArmorBoundPassives_HaveABodyArmorOfTheirType()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var store = ref content.Shops[content.FindShop(new ContentId("general_store"))];
            var sold = ArmorType.None;
            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var item = ref content.Items[i];
                sold |= item.Equipment == EquipmentType.Armor && store.Sells(item.Id) ? item.Armor : ArmorType.None;
            }

            int bound = 0;
            for (int i = 0; i < content.Skills.Length; i++)
            {
                ref var skill = ref content.Skills[i];
                bound += skill.Armors != ArmorType.None ? 1 : 0;
                Assert.That(skill.Armors == ArmorType.None || (skill.Armors & sold) != ArmorType.None, Is.True, $"skill {i} needs {skill.Armors}; the store sells body armor of {sold}");
            }

            Assert.That(bound, Is.GreaterThan(0), "precondition: an armor-bound passive ships");
            ref var iron = ref content.Items[content.FindItem(new ContentId("iron_armor"))];
            ref var leather = ref content.Items[content.FindItem(new ContentId("leather_armor"))];
            ref var helmet = ref content.Items[content.FindItem(new ContentId("iron_helmet"))];
            Assert.That((iron.Equipment, iron.Armor, iron.Rank), Is.EqualTo((EquipmentType.Armor, ArmorType.Heavy, 1)));
            Assert.That(FlatOf(ref iron, StatType.Defense), Is.GreaterThan(FlatOf(ref leather, StatType.Defense)), "Defense above leather_armor's");
            Assert.That(FlatOf(ref iron, StatType.MaxHp), Is.GreaterThan(FlatOf(ref leather, StatType.MaxHp)), "MaxHp above leather_armor's");
            Assert.That(iron.Price, Is.GreaterThan(helmet.Price), "priced above iron_helmet");
            Assert.That(iron.MaxEnhancementLevel, Is.EqualTo(helmet.MaxEnhancementLevel), "enhanced like iron_helmet");
        }

        /// <summary>
        /// Magic damage in play (Plan 06 M2 Task 4, Yura's answer 7): the rat king knows spark_strike, a melee magic strike
        /// timed like its bite and cooling longer, with a magic attack equal to its attack, and the general store sells
        /// amber_necklace, whose magic defense counts against it (placeholder numbers: only their relations are pinned).
        /// </summary>
        [Test]
        public void ShippedMagic_RatKingKnowsSparkStrike_NecklaceGivesMagicDefense()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int sparkIndex = content.FindSkill(new ContentId("spark_strike"));
            Assert.That(sparkIndex, Is.GreaterThanOrEqualTo(0), "spark_strike ships");
            ref var spark = ref content.Skills[sparkIndex];
            ref var bite = ref content.Skills[content.FindSkill(new ContentId("bite"))];
            Assert.That((spark.Target, spark.Kind, spark.AtLevel(1).DamagePercent, spark.AtLevel(1).MagicDamagePercent), Is.EqualTo((SkillTarget.Enemy, SkillKind.Magic, 0, 100)));
            Assert.That((spark.AtLevel(1).Range, spark.ImpactTicks), Is.EqualTo((bite.AtLevel(1).Range, bite.ImpactTicks)), "reach and timing as bite's");
            Assert.That(spark.AtLevel(1).CooldownTicks, Is.GreaterThan(bite.AtLevel(1).CooldownTicks), "a cooldown longer than bite's");

            ref var king = ref content.Enemies[content.FindEnemy(new ContentId("rat_king"))];
            bool knows = false;
            for (int i = 0; i < king.SkillIds.Length; i++)
            {
                knows |= king.SkillIds[i] == spark.Id;
            }

            Assert.That(knows, Is.True, "the rat king knows spark_strike");
            Assert.That(king.Stats.MagicAttack, Is.EqualTo(king.Stats.Attack).And.GreaterThan(0), "magic attack equal to its attack");

            int necklaceIndex = content.FindItem(new ContentId("amber_necklace"));
            Assert.That(necklaceIndex, Is.GreaterThanOrEqualTo(0), "amber_necklace ships");
            ref var necklace = ref content.Items[necklaceIndex];
            ref var ring = ref content.Items[content.FindItem(new ContentId("copper_ring"))];
            Assert.That((necklace.Kind, necklace.Equipment, necklace.Weapon, necklace.Armor), Is.EqualTo((ItemKind.Equipment, EquipmentType.Necklace, WeaponType.None, ArmorType.None)));
            Assert.That(FlatOf(ref necklace, StatType.MagicDefense), Is.GreaterThan(0), "a magic defense bonus");
            Assert.That(necklace.Price, Is.EqualTo(ring.Price), "priced as copper_ring");
            Assert.That(content.Shops[content.FindShop(new ContentId("general_store"))].Sells(necklace.Id), Is.True, "the general store sells it");
        }

        /// <summary>
        /// The first two bows (Plan 06 M5, placeholders): both shoot bow_shot, one arrow that hits harder than a slash and
        /// leaves more seldom, from the 6 tiles of the design; the physical one is of the starting rank, the magic one a rank
        /// above it, dearer, stronger, with the first magic attack of any item, and enhanced as the other rank 1 weapons.
        /// </summary>
        [Test]
        public void ShippedBows()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int shotIndex = content.FindSkill(new ContentId("bow_shot"));
            Assert.That(shotIndex, Is.GreaterThanOrEqualTo(0), "bow_shot ships");
            ref var shot = ref content.Skills[shotIndex];
            ref var slash = ref content.Skills[content.FindSkill(new ContentId("slash"))];
            Assert.That((shot.IsBasicAttack, shot.IsShot, shot.Target, shot.Kind, shot.AtLevel(1).Range), Is.EqualTo((true, true, SkillTarget.Enemy, SkillKind.Physical, 6f)));
            Assert.That((shot.EffectId.IsNone, shot.AtLevel(1).MagicDamagePercent), Is.EqualTo((true, 0)), "a plain physical arrow");
            ref var banditShot = ref content.Skills[content.FindSkill(new ContentId("bandit_shot"))];
            Assert.That((shot.ProjectileSpeed, banditShot.ProjectileSpeed), Is.EqualTo((18f, 18f)), "an enemy's arrow is as fast");
            Assert.That((shot.AtLevel(1).DamagePercent, shot.AtLevel(1).CooldownTicks), Is.EqualTo((100, slash.AtLevel(1).CooldownTicks)), "rare and strong through the bow's own numbers");
            Assert.That(shot.ImpactTicks, Is.EqualTo(2), "the bow is drawn first, twice as long at half the speed");

            ref var physical = ref content.Items[ItemIndex(ref content, "short_bow")];
            ref var magic = ref content.Items[ItemIndex(ref content, "rune_bow")];
            ref var sword = ref content.Items[ItemIndex(ref content, "iron_sword")];
            Assert.That((physical.Weapon, physical.Equipment, physical.Rank), Is.EqualTo((WeaponType.PhysicalBow, EquipmentType.TwoHandedWeapon, 0)));
            Assert.That((magic.Weapon, magic.Equipment, magic.Rank), Is.EqualTo((WeaponType.MagicBow, EquipmentType.TwoHandedWeapon, 1)));
            Assert.That((physical.BasicAttackSkillId, magic.BasicAttackSkillId), Is.EqualTo((shot.Id, shot.Id)));
            Assert.That(FlatOf(ref physical, StatType.Attack), Is.GreaterThan(0).And.LessThan(FlatOf(ref magic, StatType.Attack)));
            Assert.That(FlatOf(ref magic, StatType.MagicAttack), Is.GreaterThan(FlatOf(ref physical, StatType.MagicAttack) * 3 / 2), "its strength is its skills'");
            Assert.That(magic.Price, Is.GreaterThan(physical.Price));
            Assert.That((physical.MaxEnhancementLevel, magic.MaxEnhancementLevel), Is.EqualTo((0, sword.MaxEnhancementLevel)));
            Assert.That(magic.EnhancementModifiers.ToArray().Select(modifier => modifier.Stat), Is.EquivalentTo(new[] { StatType.Attack, StatType.MagicAttack }));
        }

        [Test]
        public void Store_SellsBows()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var store = ref content.Shops[content.FindShop(new ContentId("general_store"))];

            Assert.That((store.Sells(new ContentId("short_bow")), store.Sells(new ContentId("rune_bow"))), Is.EqualTo((true, true)));
        }

        /// <summary>The warrior's mana: 100 and 5 more a level; every class has some.</summary>
        [Test]
        public void ShippedClasses_HaveMana_WarriorHundredAndFiveALevel()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;

            for (int i = 0; i < content.Classes.Length; i++)
            {
                Assert.That(content.Classes[i].BaseStats.MaxMana, Is.GreaterThan(0), content.Classes[i].Id.ToString());
            }

            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            Assert.That((warrior.BaseStats.MaxMana, warrior.GrowthPerLevel.MaxMana), Is.EqualTo((100, 5)));
        }

        /// <summary>
        /// The warrior's mana costs (Plan 06 M4 Task 3; the numbers are placeholders Yura tunes, and a cost may
        /// differ by level in any way): each of its active skills but the basic attack costs mana on every level, and the
        /// first level no more than a new warrior has. The bake refuses a cost on its passives.
        /// </summary>
        [Test]
        public void WarriorManaCosts()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            foreach (string key in new[] { "whirlwind", "battle_cry", "second_wind" })
            {
                ref var skill = ref content.Skills[content.FindSkill(new ContentId(key))];
                Assert.That(skill.AtLevel(1).ManaCost, Is.LessThanOrEqualTo(warrior.BaseStats.MaxMana), key);
                for (int level = 1; level <= skill.MaxLevel; level++)
                {
                    Assert.That(skill.AtLevel(level).ManaCost, Is.GreaterThan(0), $"{key} level {level}");
                }
            }
        }

        /// <summary>
        /// The mana potion (Yura, 2026-12-22): 40% of the maximum at once, a 3-second cooldown of its own, stacked and priced
        /// as the healing potion, looped by the mana threshold, sold by the general store.
        /// </summary>
        [Test]
        public void ShippedManaPotion_AsTheHealingPotion_ForMana()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindItem(new ContentId("mana_potion"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "mana_potion ships");
            ref var potion = ref content.Items[index];
            ref var healing = ref content.Items[content.FindItem(new ContentId("heal_potion"))];
            Assert.That((potion.Kind, potion.MaxStack, potion.Price, potion.IsSellable), Is.EqualTo((ItemKind.Consumable, healing.MaxStack, healing.Price, healing.IsSellable)));
            Assert.That((potion.UseSkillId, potion.UseTrigger), Is.EqualTo((new ContentId("drink_mana"), ConsumableTrigger.LowMana)));
            ref var drink = ref content.Skills[content.FindSkill(potion.UseSkillId)];
            Assert.That((drink.Target, drink.AtLevel(1).ManaPercent, drink.AtLevel(1).CooldownTicks), Is.EqualTo((SkillTarget.Self, 40, 30)));
            Assert.That((drink.Heals, drink.Damages, drink.EffectId.IsNone), Is.EqualTo((false, false, true)), "mana only");
            Assert.That(potion.UseSkillId, Is.Not.EqualTo(healing.UseSkillId), "a cooldown of its own");
            Assert.That(content.Shops[content.FindShop(new ContentId("general_store"))].Sells(potion.Id), Is.True, "the general store sells it");
        }

        /// <summary>
        /// The resurrection scroll (Yura's decisions 10 and 11 of Plan 06 M7): anybody raises a dead member within 2 tiles at once,
        /// with 30% of health and mana, every 60 seconds; 200 gold in the general store.
        /// </summary>
        [Test]
        public void ShippedResurrectionScroll()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindItem(new ContentId("resurrection_scroll"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "resurrection_scroll ships");
            ref var scroll = ref content.Items[index];
            Assert.That((scroll.Kind, scroll.MaxStack, scroll.Price, scroll.IsSellable), Is.EqualTo((ItemKind.Consumable, 20, 200, true)));
            Assert.That((scroll.UseSkillId, scroll.UseTrigger), Is.EqualTo((new ContentId("read_resurrection"), ConsumableTrigger.FallenMember)));
            ref var read = ref content.Skills[content.FindSkill(scroll.UseSkillId)];
            Assert.That((read.Target, read.AtLevel(1).Range, read.ImpactTicks), Is.EqualTo((SkillTarget.FallenAlly, 2f, 0)));
            Assert.That((read.AtLevel(1).RevivePercent, read.AtLevel(1).CooldownTicks, read.AtLevel(1).ManaCost), Is.EqualTo((30, 600, 0)));
            Assert.That((read.MaxLevel, read.Weapons, read.Armors), Is.EqualTo((1, WeaponType.None, ArmorType.None)), "one strength, for any class");
            Assert.That(content.Shops[content.FindShop(new ContentId("general_store"))].Sells(scroll.Id), Is.True, "the general store sells it");
        }

        /// <summary>The sapphire ring worn: 20 more max mana and 2 more mana a regeneration step (and the 1% share of those 20).</summary>
        [Test]
        public void Ring_RaisesMaxManaAndRegen()
        {
            var (before, worn) = WearShipped("sapphire_ring", EquipmentType.Ring, 6);

            Assert.That(worn.MaxMana - before.MaxMana, Is.EqualTo(20));
            Assert.That(worn.ManaRegen - before.ManaRegen, Is.EqualTo(200), "in hundredths of a point");
            Assert.That((worn.MaxHp, worn.HpRegen), Is.EqualTo((before.MaxHp, before.HpRegen)));
        }

        [Test]
        public void Necklace_RaisesHealthRegen()
        {
            var (before, worn) = WearShipped("jade_necklace", EquipmentType.Necklace, 10);

            Assert.That(worn.HpRegen - before.HpRegen, Is.EqualTo(300), "in hundredths of a point");
            Assert.That((worn.MaxHp, worn.MaxMana, worn.ManaRegen), Is.EqualTo((before.MaxHp, before.MaxMana, before.ManaRegen)));
        }

        /// <summary>
        /// The first armor set (Plan 06 M2 Task 5, Yura's answer 9): cloth_set of the four cloth pieces, a 2-piece and a
        /// 4-piece step, each giving something and the 4-piece one more (the numbers are placeholders Yura tunes, so only
        /// their relations are pinned).
        /// </summary>
        [Test]
        public void ShippedClothSet_FourClothPieces_TwoAndFourPieceSteps()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var id = new ContentId("cloth_set");
            int index = content.FindSet(id);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "cloth_set ships");
            ref var set = ref content.Sets[index];
            var pieces = new[] { "cloth_hood", "cloth_armor", "cloth_gloves", "cloth_boots" };
            Assert.That(set.ItemIds.Length, Is.EqualTo(pieces.Length));
            for (int i = 0; i < pieces.Length; i++)
            {
                Assert.That(set.ItemIds[i], Is.EqualTo(new ContentId(pieces[i])), pieces[i]);
            }

            Assert.That(set.Steps.Length, Is.EqualTo(2));
            Assert.That(set.Steps[0].Pieces, Is.EqualTo(2));
            Assert.That(set.Steps[1].Pieces, Is.EqualTo(4));
            Assert.That(PositiveModifiers(ref set.Steps[0]), Is.GreaterThan(0), "the 2-piece step gives something");
            Assert.That(PositiveModifiers(ref set.Steps[1]), Is.GreaterThan(0), "the 4-piece step gives something");
            Assert.That(Total(ref set.Steps[1]), Is.GreaterThan(Total(ref set.Steps[0])), "the 4-piece step gives more than the 2-piece one");
        }

        /// <summary>
        /// One set a step: cloth_set of its robe, and for each later step one of all its pieces but the cloak, whatever their type, with a bonus
        /// for two and for four of them that grows with the step (placeholders).
        /// </summary>
        [Test]
        public void ShippedArmorSets_OneAStep_GrowingBonuses()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var expected = new (string Key, string[] Pieces, int Defense, int MagicDefense, int MaxHp)[]
            {
                ("cloth_set", new[] { "cloth_hood", "cloth_armor", "cloth_gloves", "cloth_boots" }, 10, 10, 10),
                ("militia_set", _armorSteps[1].Where(key => key != "militia_cloak").ToArray(), 11, 11, 12),
                ("greywatch_set", _armorSteps[2].Where(key => key != "greywatch_cloak").ToArray(), 12, 12, 15),
            };

            Assert.That(content.Sets.Length, Is.EqualTo(expected.Length));
            foreach (var (key, pieces, defense, magicDefense, maxHp) in expected)
            {
                int index = content.FindSet(new ContentId(key));
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{key} ships");
                ref var set = ref content.Sets[index];
                Assert.That(set.ItemIds.ToArray(), Is.EquivalentTo(pieces.Select(piece => new ContentId(piece))), key);
                Assert.That(set.Steps.Length, Is.EqualTo(2), key);
                Assert.That((set.Steps[0].Pieces, set.Steps[1].Pieces), Is.EqualTo((2, 4)), key);
                Assert.That(set.Steps[0].Modifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(new[] { (StatType.Defense, defense, 0) }), key);
                Assert.That(set.Steps[1].Modifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(new[] { (StatType.MagicDefense, magicDefense, 0), (StatType.MaxHp, maxHp, 0) }), key);
            }

            var setOf = expected.SelectMany(set => set.Pieces, (set, piece) => (piece, set.Key)).ToDictionary(pair => pair.piece, pair => new ContentId(pair.Key));
            for (int i = 0; i < content.Items.Length; i++)
            {
                string key = content.Items[i].Key.ToString();
                Assert.That(content.Items[i].SetId, Is.EqualTo(setOf.GetValueOrDefault(key)), key);
            }
        }

        /// <summary>
        /// A whole step of armor, its set's bonuses too, gives more of everything than the step before, and so does a pair of gloves and boots. Gloves and
        /// boots of an earlier step beside a body armor and a helmet of a later one collect the two-piece bonus of both sets, which is more defense
        /// than the whole later step has; but they give less magic defense and health, and less of the three together.
        /// </summary>
        [TestCase(ArmorType.Robe)]
        [TestCase(ArmorType.Light)]
        [TestCase(ArmorType.Heavy)]
        public void ShippedArmorSteps_WholeStepWithItsSet_BeatsTheEarlier(ArmorType type)
        {
            using var sim = new SimTestWorld(new ShippedContent().CreateNeutral(), decisions: false);
            var tops = _armorSteps.Select(step => step.Where((_, kind) => _armorKinds[kind].Type == type).ToArray()).ToArray();
            var pairs = _armorSteps.Select(step => step.Where((_, kind) => _armorKinds[kind].Equipment is EquipmentType.Gloves or EquipmentType.Boots).ToArray()).ToArray();

            for (int step = 1; step < _armorSteps.Length; step++)
            {
                var whole = WearPieces(sim, $"whole {step}", tops[step].Concat(pairs[step]));
                AssertMore(whole, WearPieces(sim, $"before {step}", tops[step - 1].Concat(pairs[step - 1])), $"step {step}");

                // Beside the same body armor and helmet, which are in no set.
                var bare = new[] { "iron_armor", "iron_helmet" };
                int dearer = WearPieces(sim, $"dearer {step}", bare.Concat(pairs[step])).Defense;
                Assert.That(dearer, Is.GreaterThan(WearPieces(sim, $"cheaper {step}", bare.Concat(pairs[step - 1])).Defense), $"the gloves and boots of step {step}");

                for (int earlier = 0; earlier < step; earlier++)
                {
                    var mixed = WearPieces(sim, $"mixed {step} {earlier}", tops[step].Concat(pairs[earlier]));
                    Assert.That(mixed.MagicDefense, Is.LessThan(whole.MagicDefense), $"step {step} in gloves and boots of step {earlier}");
                    Assert.That(mixed.MaxHp, Is.LessThan(whole.MaxHp), $"step {step} in gloves and boots of step {earlier}");
                    Assert.That(mixed.Defense + mixed.MagicDefense + mixed.MaxHp, Is.LessThan(whole.Defense + whole.MagicDefense + whole.MaxHp), $"step {step} in gloves and boots of step {earlier}");
                }
            }
        }

        private void AssertMore(in StatBlock stats, in StatBlock than, string message)
        {
            Assert.That(stats.Defense, Is.GreaterThan(than.Defense), $"{message}: defense");
            Assert.That(stats.MagicDefense, Is.GreaterThan(than.MagicDefense), $"{message}: magic defense");
            Assert.That(stats.MaxHp, Is.GreaterThan(than.MaxHp), $"{message}: health");
        }

        /// <summary>The stats of a new warrior in the pieces, each in its slot.</summary>
        private StatBlock WearPieces(SimTestWorld sim, string name, IEnumerable<string> pieces)
        {
            var slots = new Dictionary<EquipmentType, EquipmentSlotKind>
            {
                [EquipmentType.Armor] = EquipmentSlotKind.Armor, [EquipmentType.Helmet] = EquipmentSlotKind.Helmet, [EquipmentType.Gloves] = EquipmentSlotKind.Gloves, [EquipmentType.Boots] = EquipmentSlotKind.Boots,
            };
            var hero = sim.Hire(name, "warrior");
            foreach (string piece in pieces)
            {
                int step = Array.FindIndex(_armorSteps, keys => keys.Contains(piece));
                var equipment = step >= 0 ? _armorKinds[Array.IndexOf(_armorSteps[step], piece)].Equipment : piece == "iron_armor" ? EquipmentType.Armor : EquipmentType.Helmet;
                sim.Equip(hero, piece, default(EquipmentLayout).SlotOf(slots[equipment]));
            }

            sim.Tick();
            return sim.EntityManager.StatsInPoints(hero);
        }

        /// <summary>
        /// The warrior's skill levels (Plan 06 M3 Task 4, placeholders): Crushing blow and Battle cry 5 levels, Second wind,
        /// Toughness, the two stances, Blade storm, Cleave, Rend, Double strike and Charge 3, its other skills one; each level's needs
        /// never go down from the previous level's (the character's level and the gold), its values never weaken, and the
        /// cooldown stays level 1's (Yura: the same on every level for now).
        /// </summary>
        [Test]
        public void WarriorSkillLevels()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            var expected = new (string Key, int Levels)[] { ("whirlwind", 5), ("battle_cry", 5), ("second_wind", 3), ("toughness", 3), ("berserker_stance", 3), ("guard_stance", 3), ("blade_storm", 3), ("cleave", 3), ("rend", 3), ("double_strike", 3), ("charge", 3) };
            foreach (var (key, levels) in expected)
            {
                ref var skill = ref content.Skills[content.FindSkill(new ContentId(key))];
                Assert.That(skill.MaxLevel, Is.EqualTo(levels), key);
                for (int level = 2; level <= skill.MaxLevel; level++)
                {
                    ref var previous = ref skill.AtLevel(level - 1);
                    ref var next = ref skill.AtLevel(level);
                    string at = $"{key} level {level}";
                    Assert.That(next.Needs.Level, Is.GreaterThan(1), at);
                    Assert.That(next.Needs.GoldCost, Is.GreaterThan(0), at);
                    int learnable = warrior.FindLearnable(skill.Id);
                    if (level == 2 && learnable >= 0)
                    {
                        // Not below what learning it took.
                        Assert.That(next.Needs.Level, Is.GreaterThanOrEqualTo(warrior.Learnable[learnable].Needs.Level), at);
                    }

                    if (level > 2)
                    {
                        Assert.That(next.Needs.Level, Is.GreaterThan(previous.Needs.Level), at);
                        Assert.That(next.Needs.GoldCost, Is.GreaterThan(previous.Needs.GoldCost), at);
                    }

                    Assert.That(next.CooldownTicks, Is.EqualTo(previous.CooldownTicks), at);
                    Assert.That(next.DamagePercent, Is.GreaterThanOrEqualTo(previous.DamagePercent), at);
                    Assert.That(next.HealPercent, Is.GreaterThanOrEqualTo(previous.HealPercent), at);
                    Assert.That(next.EffectPowerPercent, Is.GreaterThanOrEqualTo(previous.EffectPowerPercent), at);
                    for (int m = 0; m < next.PassiveModifiers.Length; m++)
                    {
                        Assert.That(next.PassiveModifiers[m].Percent, Is.GreaterThan(previous.PassiveModifiers[m].Percent), at);
                    }
                }
            }

            ref var whirlwind = ref content.Skills[content.FindSkill(new ContentId("whirlwind"))];
            Assert.That(whirlwind.AtLevel(5).Needs.BookItemId, Is.EqualTo(new ContentId("rare_spellbook")));
            Assert.That(whirlwind.AtLevel(4).Needs.BookItemId.IsNone, Is.True);
            Assert.That(whirlwind.AtLevel(5).DamagePercent, Is.EqualTo(400));
            Assert.That(content.Skills[content.FindSkill(new ContentId("battle_cry"))].AtLevel(3).EffectPowerPercent, Is.EqualTo(150));
            Assert.That(content.Skills[content.FindSkill(new ContentId("second_wind"))].AtLevel(3).HealPercent, Is.EqualTo(50));
            Assert.That(content.Skills[content.FindSkill(new ContentId("toughness"))].AtLevel(3).PassiveModifiers[0].Percent, Is.EqualTo(20));
            for (int i = 0; i < warrior.SkillIds.Length; i++)
            {
                var id = warrior.SkillIds[i];
                if (Array.FindIndex(expected, entry => new ContentId(entry.Key) == id) < 0)
                {
                    Assert.That(content.Skills[content.FindSkill(id)].MaxLevel, Is.EqualTo(1), $"class skill {i}");
                }
            }

            for (int i = 0; i < warrior.Learnable.Length; i++)
            {
                var id = warrior.Learnable[i].SkillId;
                if (Array.FindIndex(expected, entry => new ContentId(entry.Key) == id) < 0)
                {
                    Assert.That(content.Skills[content.FindSkill(id)].MaxLevel, Is.EqualTo(1), $"learnable {i}");
                }
            }
        }

        /// <summary>
        /// The warrior's two stances (Yura, 2026-12-22; placeholders): toggles of one group, learned for gold at levels 3 and 4,
        /// three levels each, half a point of mana a second on every one; Berserker gives 25% attack for 20% defense, Guard 30%
        /// defense for 15% attack, and a stronger stance also takes more away.
        /// </summary>
        [Test]
        public void WarriorStances()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            var expected = new (string Key, int LearnLevel, (StatType Stat, int Percent) Gives, (StatType Stat, int Percent) Takes)[]
            {
                ("berserker_stance", 3, (StatType.Attack, 25), (StatType.Defense, -20)),
                ("guard_stance", 4, (StatType.Defense, 30), (StatType.Attack, -15)),
            };
            foreach (var (key, learnLevel, gives, takes) in expected)
            {
                int index = content.FindSkill(new ContentId(key));
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{key} ships");
                ref var skill = ref content.Skills[index];
                Assert.That((skill.IsToggle, skill.ToggleGroupId, skill.MaxLevel), Is.EqualTo((true, new ContentId("stance"), 3)), key);
                Assert.That((skill.AtLevel(1).ManaDrain, skill.AtLevel(2).ManaDrain, skill.AtLevel(3).ManaDrain), Is.EqualTo((50, 50, 50)), key);
                Assert.That((skill.AtLevel(1).EffectPowerPercent, skill.AtLevel(2).EffectPowerPercent, skill.AtLevel(3).EffectPowerPercent), Is.EqualTo((100, 120, 140)), key);
                Assert.That((skill.AtLevel(2).Needs.Level, skill.AtLevel(2).Needs.GoldCost, skill.AtLevel(3).Needs.Level, skill.AtLevel(3).Needs.GoldCost), Is.EqualTo((6, 600, 9, 1500)), key);
                int learnable = warrior.FindLearnable(skill.Id);
                Assert.That(learnable, Is.GreaterThanOrEqualTo(0), $"the warrior learns {key}");
                var needs = warrior.Learnable[learnable].Needs;
                Assert.That((needs.Level, needs.GoldCost, needs.BookItemId.IsNone), Is.EqualTo((learnLevel, 500, true)), key);
                Assert.That(skill.EffectId, Is.EqualTo(new ContentId(key + "_fx")));
                ref var effect = ref content.Effects[content.FindEffect(skill.EffectId)];
                Assert.That((effect.FullTicks, effect.Modifiers.Length), Is.EqualTo((ActiveEffect.Endless, 2)), key);
                Assert.That((effect.Modifiers[0].Stat, effect.Modifiers[0].Percent), Is.EqualTo(gives), key);
                Assert.That((effect.Modifiers[1].Stat, effect.Modifiers[1].Percent), Is.EqualTo(takes), key);
            }
        }

        /// <summary>Poison hits once in 3 seconds, not every second (Yura, 2026-12-23), for half of the attack of who applied it.</summary>
        [Test]
        public void Poison_HalfOfAttack_EveryThreeSeconds()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var poison = ref content.Effects[content.FindEffect(new ContentId("poison"))];
            Assert.That((poison.HitAttackPercent, poison.HitMagicAttackPercent), Is.EqualTo((50, 0)));
            Assert.That(poison.HitIntervalTicks, Is.EqualTo(30), "at 10 ticks per second");
        }

        /// <summary>
        /// Taunt (Yura, 2026-12-23, Plan 06 M7): every enemy within 4 tiles attacks only its user for 6 s and deals half its
        /// damage; no damage and no weapon needed, and each level only shortens its cooldown: 15, 13, 11 s. The Guardian knows it
        /// from the hire (Plan 07 M4), and nobody learns it.
        /// </summary>
        [Test]
        public void Guardian_KnowsTaunt()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var guardian = ref content.Classes[content.FindClass(new ContentId("guardian"))];
            int index = content.FindSkill(new ContentId("taunt"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "taunt ships");
            ref var taunt = ref content.Skills[index];
            Assert.That((taunt.Target, taunt.AtLevel(1).Range, taunt.MaxTargets, taunt.Kind, taunt.ImpactTicks, taunt.HitCount), Is.EqualTo((SkillTarget.EnemiesAround, 4f, 0, SkillKind.Physical, 4, 1)));
            Assert.That((taunt.Weapons, taunt.EffectId, taunt.EffectChancePermille, taunt.MaxLevel), Is.EqualTo((WeaponType.None, new ContentId("taunted"), 1000, 3)));
            for (int level = 1; level <= 3; level++)
            {
                Assert.That((taunt.AtLevel(level).Damages, taunt.AtLevel(level).ManaCost, taunt.AtLevel(level).EffectPowerPercent), Is.EqualTo((false, 10, 100)), $"level {level}");
            }

            Assert.That((taunt.AtLevel(1).CooldownTicks, taunt.AtLevel(2).CooldownTicks, taunt.AtLevel(3).CooldownTicks), Is.EqualTo((150, 130, 110)));
            Assert.That((NeedsOf(taunt.AtLevel(2).Needs), NeedsOf(taunt.AtLevel(3).Needs)), Is.EqualTo(((6, 700, true), (9, 1400, true))));
            Assert.That(guardian.SkillIds.ToArray(), Has.Member(taunt.Id));
            for (int i = 0; i < content.Classes.Length; i++)
            {
                Assert.That(content.Classes[i].FindLearnable(taunt.Id), Is.LessThan(0), content.Classes[i].Key.ToString());
            }

            ref var taunted = ref content.Effects[content.FindEffect(taunt.EffectId)];
            Assert.That((taunted.IsDebuff, taunted.IsTaunt, taunted.DurationTicks, taunted.HasHits), Is.EqualTo((true, true, 60, false)));
            Assert.That(taunted.Modifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(new[] { (StatType.DamageDealt, -50, 0) }));
        }

        /// <summary>
        /// The Guardian (Plan 07 M4 Task 4; every number a placeholder but those Yura gave as trials): hired in the tavern, a little
        /// tougher than the warrior, with a spear, a shield and heavy armor.
        /// </summary>
        [Test]
        public void ShippedGuardian_ItsClass()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindClass(new ContentId("guardian"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "the guardian ships");
            ref var guardian = ref content.Classes[index];
            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            var (stats, growth) = (warrior.BaseStats, warrior.GrowthPerLevel);
            (stats.MaxHp, stats.Defense, growth.MaxHp) = (110, 70, 11);
            Assert.That(guardian.BaseStats, Is.EqualTo(stats), "the warrior's but for health and defense");
            Assert.That(guardian.GrowthPerLevel, Is.EqualTo(growth), "the warrior's but for health");
            Assert.That((guardian.IsStarter, guardian.AutoAttacks, guardian.BodyRadius), Is.EqualTo((false, true, warrior.BodyRadius)));
            Assert.That(guardian.BasicAttackSkillId, Is.EqualTo(new ContentId("slash")), "bare-handed");
            Assert.That(guardian.SkillIds.ToArray(), Is.EqualTo(new[] { new ContentId("slash"), new ContentId("taunt"), new ContentId("spear_thrust"), new ContentId("spear_and_shield") }));
            Assert.That(guardian.StartingGear.ToArray().Select(gear => gear.ItemId), Is.EqualTo(new[] { new ContentId("old_spear"), new ContentId("wooden_shield"), new ContentId("battered_cuirass") }));
            Assert.That(guardian.Learnable.ToArray().Select(learnable => (learnable.SkillId, NeedsOf(learnable.Needs))), Is.EqualTo(new[]
            {
                (new ContentId("shield_bash"), (2, 300, true)),
                (new ContentId("shield_mastery"), (2, 300, true)),
                (new ContentId("wide_sweep"), (3, 500, true)),
                (new ContentId("toughness"), (3, 300, true)),
                (new ContentId("bulwark"), (3, 500, true)),
                (new ContentId("heavy_armor_mastery"), (4, 500, true)),
                (new ContentId("shield_wall"), (5, 800, true)),
                (new ContentId("steadfast"), (5, 800, true)),
            }));
        }

        /// <summary>The Guardian's own skills (Plan 07 M4 Task 4; every number a placeholder but those Yura gave as trials).</summary>
        [Test]
        public void GuardianSkills_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var thrust = ref content.Skills[content.FindSkill(new ContentId("spear_thrust"))];
            Assert.That((thrust.Target, thrust.AtLevel(1).Range, thrust.Kind, thrust.ImpactTicks, thrust.Weapons, thrust.EffectId.IsNone), Is.EqualTo((SkillTarget.Enemy, 1.5f, SkillKind.Physical, 5, WeaponType.Spear, true)));
            AssertLevels(ref thrust, new[] { 180, 205, 230 }, new[] { 100, 100, 100 }, mana: 8, cooldown: 50);
            Assert.That((NeedsOf(thrust.AtLevel(2).Needs), NeedsOf(thrust.AtLevel(3).Needs)), Is.EqualTo(((4, 400, true), (7, 1000, true))));

            ref var bash = ref content.Skills[content.FindSkill(new ContentId("shield_bash"))];
            Assert.That((bash.Target, bash.AtLevel(1).Range, bash.Kind, bash.ImpactTicks, bash.Weapons, bash.EffectId, bash.EffectChancePermille), Is.EqualTo((SkillTarget.Enemy, 0.5f, SkillKind.Physical, 4, WeaponType.Shield, new ContentId("stunned"), 1000)));
            AssertLevels(ref bash, new[] { 80, 95, 110 }, new[] { 100, 100, 100 }, mana: 8, cooldown: 80);
            Assert.That((NeedsOf(bash.AtLevel(2).Needs), NeedsOf(bash.AtLevel(3).Needs)), Is.EqualTo(((5, 400, true), (8, 1000, true))));

            ref var sweep = ref content.Skills[content.FindSkill(new ContentId("wide_sweep"))];
            Assert.That((sweep.Target, sweep.AtLevel(1).Range, sweep.ConeAngle, sweep.Kind, sweep.ImpactTicks, sweep.MaxTargets, sweep.Weapons, sweep.EffectId.IsNone), Is.EqualTo((SkillTarget.EnemiesInCone, 2f, 120, SkillKind.Physical, 5, 0, WeaponType.Spear, true)));
            AssertLevels(ref sweep, new[] { 100, 115, 130 }, new[] { 100, 100, 100 }, mana: 10, cooldown: 70);
            Assert.That((NeedsOf(sweep.AtLevel(2).Needs), NeedsOf(sweep.AtLevel(3).Needs)), Is.EqualTo(((6, 400, true), (9, 1000, true))));

            ref var wall = ref content.Skills[content.FindSkill(new ContentId("shield_wall"))];
            Assert.That((wall.Target, wall.ImpactTicks, wall.Weapons, wall.EffectId, wall.EffectChancePermille, wall.IsToggle), Is.EqualTo((SkillTarget.Self, 2, WeaponType.Shield, new ContentId("shield_wall_fx"), 1000, false)));
            AssertLevels(ref wall, new[] { 0 }, new[] { 100 }, mana: 15, cooldown: 300);
            AssertEffect(ref content, "shield_wall_fx", isDebuff: false, 60, (StatType.BlockChance, 700, 0));

            ref var bulwark = ref content.Skills[content.FindSkill(new ContentId("bulwark"))];
            Assert.That((bulwark.Target, bulwark.IsToggle, bulwark.ToggleGroupId, bulwark.MaxLevel, bulwark.AtLevel(1).ManaDrain, bulwark.Weapons, bulwark.EffectId), Is.EqualTo((SkillTarget.Self, true, new ContentId("stance"), 1, 50, WeaponType.None, new ContentId("bulwark_fx"))));
            ref var braced = ref content.Effects[content.FindEffect(bulwark.EffectId)];
            Assert.That((braced.IsDebuff, braced.FullTicks), Is.EqualTo((false, ActiveEffect.Endless)));
            Assert.That(braced.Modifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(new[] { (StatType.Defense, 0, 30), (StatType.MagicDefense, 0, 30), (StatType.BlockChance, 200, 0), (StatType.MoveSpeed, 0, -80), (StatType.Attack, 0, -50) }));

            AssertPassive(ref content, "shield_mastery", WeaponType.Shield, ArmorType.None, (StatType.BlockChance, 150, 0));
            AssertPassive(ref content, "heavy_armor_mastery", WeaponType.None, ArmorType.Heavy, (StatType.Defense, 0, 15));
            AssertPassive(ref content, "steadfast", WeaponType.None, ArmorType.None, (StatType.Resistance, 30, 0));

            var categories = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().ToDictionary(skill => skill.name, skill => skill.Category);
            var expected = new (string Key, SkillCategory Category)[]
            {
                ("spear_thrust", SkillCategory.Physical), ("shield_bash", SkillCategory.Physical), ("wide_sweep", SkillCategory.Physical),
                ("shield_wall", SkillCategory.Buff), ("bulwark", SkillCategory.Toggle), ("heavy_armor_mastery", SkillCategory.Class),
                ("steadfast", SkillCategory.Class), ("shield_mastery", SkillCategory.Weapon), ("spear_and_shield", SkillCategory.Weapon),
            };
            Assert.That(expected.Select(skill => (skill.Key, categories[skill.Key])), Is.EqualTo(expected));
        }

        private void AssertPassive(ref ContentBlob content, string key, WeaponType weapons, ArmorType armors, (StatType Stat, int Flat, int Percent) gives)
        {
            ref var passive = ref content.Skills[content.FindSkill(new ContentId(key))];
            Assert.That((passive.IsPassive, passive.MaxLevel, passive.Weapons, passive.Armors), Is.EqualTo((true, 1, weapons, armors)), key);
            Assert.That(passive.AtLevel(1).PassiveModifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(new[] { gives }), key);
        }

        /// <summary>
        /// The archer's Serrated arrow (Plan 07 M1, the numbers placeholders): a physical shot that leaves its target bleeding for
        /// 16% of physical attack a second, six times; a level raises the damage of both, nothing else.
        /// </summary>
        [Test]
        public void SerratedArrow_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindSkill(new ContentId("serrated_arrow"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "serrated_arrow ships");
            ref var arrow = ref content.Skills[index];
            Assert.That((arrow.Target, arrow.AtLevel(1).Range, arrow.ProjectileSpeed, arrow.ImpactTicks, arrow.HitCount, arrow.AreaRadius), Is.EqualTo((SkillTarget.Enemy, 6f, 18f, 2, 1, 0f)));
            Assert.That((arrow.Kind, arrow.Weapons, arrow.EffectId, arrow.EffectChancePermille, arrow.MaxLevel), Is.EqualTo((SkillKind.Physical, WeaponType.PhysicalBow, new ContentId("bleeding"), 1000, 3)));
            for (int level = 1; level <= 3; level++)
            {
                ref var values = ref arrow.AtLevel(level);
                Assert.That((values.DamagePercent, values.MagicDamagePercent, values.EffectPowerPercent), Is.EqualTo((54 + 6 * level, 0, 90 + 10 * level)), $"level {level}");
                Assert.That((values.ManaCost, values.CooldownTicks), Is.EqualTo((12, 100)), $"level {level}");
            }

            Assert.That((NeedsOf(arrow.AtLevel(2).Needs), NeedsOf(arrow.AtLevel(3).Needs)), Is.EqualTo(((7, 400, true), (10, 1000, true))));
            ref var archer = ref content.Classes[content.FindClass(new ContentId("archer"))];
            int learnable = archer.FindLearnable(arrow.Id);
            Assert.That(learnable, Is.GreaterThanOrEqualTo(0), "the archer learns it");
            Assert.That(NeedsOf(archer.Learnable[learnable].Needs), Is.EqualTo((4, 600, true)));

            ref var bleeding = ref content.Effects[content.FindEffect(arrow.EffectId)];
            Assert.That((bleeding.IsDebuff, bleeding.HitAttackPercent, bleeding.HitMagicAttackPercent, bleeding.HitIntervalTicks, bleeding.DurationTicks), Is.EqualTo((true, 16, 0, 10, 60)));
            Assert.That((bleeding.Modifiers.Length, bleeding.IsTaunt, bleeding.IsStun), Is.EqualTo((0, false, false)));
        }

        /// <summary>The healer's second skill (HealerContent); levels 2 and 3 only raise the share.</summary>
        [Test]
        public void Resurrection_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindSkill(new ContentId("resurrection"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "resurrection ships");
            ref var skill = ref content.Skills[index];
            Assert.That((skill.Target, skill.AtLevel(1).Range, skill.Kind, skill.ImpactTicks, skill.Weapons, skill.MaxLevel), Is.EqualTo((SkillTarget.FallenAlly, 5f, SkillKind.Magic, 40, WeaponType.None, 3)));
            for (int level = 1; level <= 3; level++)
            {
                Assert.That((skill.AtLevel(level).CooldownTicks, skill.AtLevel(level).ManaCost, skill.AtLevel(level).RevivePercent), Is.EqualTo((600, 13, 15 + 15 * level)), $"level {level}");
            }

            Assert.That((NeedsOf(skill.AtLevel(2).Needs), NeedsOf(skill.AtLevel(3).Needs)), Is.EqualTo(((5, 800, true), (8, 2000, true))));
        }

        /// <summary>
        /// The rat king's tail strike (Yura, 2026-12-24, Plan 06 M8): one target, half of its physical attack, a sure stun of 1.5
        /// seconds, every 8. It comes first in its skills, and no stun lands on the king, nor on the pack leader.
        /// </summary>
        [Test]
        public void RatKing_TailStrike_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindSkill(new ContentId("tail_strike"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "tail_strike ships");
            ref var strike = ref content.Skills[index];
            Assert.That((strike.Target, strike.AtLevel(1).Range, strike.Kind, strike.ImpactTicks, strike.HitCount), Is.EqualTo((SkillTarget.Enemy, 0.5f, SkillKind.Physical, 5, 1)));
            Assert.That((strike.AtLevel(1).DamagePercent, strike.AtLevel(1).MagicDamagePercent, strike.AtLevel(1).CooldownTicks), Is.EqualTo((50, 0, 80)));
            Assert.That((strike.EffectId, strike.EffectChancePermille), Is.EqualTo((new ContentId("stunned"), 1000)));

            ref var stunned = ref content.Effects[content.FindEffect(strike.EffectId)];
            Assert.That((stunned.IsDebuff, stunned.IsStun, stunned.IsTaunt, stunned.DurationTicks, stunned.HasHits, stunned.Modifiers.Length), Is.EqualTo((true, true, false, 15, false, 0)));

            ref var king = ref content.Enemies[content.FindEnemy(new ContentId("rat_king"))];
            Assert.That(king.SkillIds[0], Is.EqualTo(strike.Id), "first of its skills");
            for (int i = 0; i < content.Enemies.Length; i++)
            {
                Assert.That(content.Enemies[i].IsControlImmune, Is.EqualTo(content.Enemies[i].Id == king.Id || content.Enemies[i].Id == new ContentId("pack_leader") || content.Enemies[i].IsDummy), content.Enemies[i].Key.ToString());
            }
        }

        /// <summary>The king the training ends with: long to kill, and weak enough for a level 5 character alone with its potions.</summary>
        [Test]
        public void RatKing_LongAndWeak()
        {
            using var blob = BuildShipped();
            ref var stats = ref blob.Value.Enemies[blob.Value.FindEnemy(new ContentId("rat_king"))].Stats;

            Assert.That((stats.MaxHp, stats.Attack, stats.MagicAttack, stats.Defense, stats.MagicDefense), Is.EqualTo((1000, 5, 5, 120, 120)));
        }

        /// <summary>
        /// The king's fang: a part of each of its weapons, never sold, given by his quest and seldom found on him again. Every one of them takes the
        /// same, and the king always has some of the rest, so no first craft needs farming elsewhere.
        /// </summary>
        [Test]
        public void KingsFang_APartOfItsWeapons()
        {
            var content = new ShippedContent().Create();
            var fang = content.Items.Single(item => item.Key == "kings_fang");
            var blade = content.Items.Single(item => item.Key == "long_sword_blade");

            Assert.That((fang.Kind, fang.MaxStack, fang.Price, fang.IsSellable), Is.EqualTo((ItemKind.Part, blade.MaxStack, blade.Price, false)));
            var recipes = content.Recipes.Where(recipe => recipe.Ingredients.Any(ingredient => ingredient.Item == "kings_fang")).ToList();
            Assert.That(recipes.Select(recipe => (recipe.Key, recipe.Result, recipe.ResultCount)), Is.EquivalentTo(_steps[2].Where(key => key != "boarhide_shield").Select(key => (key, key, 1))));
            foreach (var recipe in recipes)
            {
                Assert.That(recipe.Ingredients.Select(ingredient => (ingredient.Item, ingredient.Count)), Is.EqualTo(new[] { ("kings_fang", 1), ("iron_ore", 2), ("leather", 2) }), recipe.Key);
            }

            Assert.That(content.Quests.Where(quest => quest.RewardItems.Any(reward => reward.Item == "kings_fang")).Select(quest => quest.Key), Is.EqualTo(new[] { "the_rat_king" }));
            var dropped = content.LootTables.SelectMany(table => table.Entries.Where(entry => entry.Item == "kings_fang").Select(entry => (table.Key, entry.ChancePermille)));
            Assert.That(dropped, Is.EqualTo(new[] { ("rat_king_loot", 50) }));
            var always = content.LootTables.Single(table => table.Key == "rat_king_loot").Entries.Where(entry => entry.Item is "iron_ore" or "leather");
            Assert.That(always.Select(entry => (entry.Item, entry.ChancePermille, entry.Min, entry.Max)), Is.EquivalentTo(new[] { ("iron_ore", 1000, 1, 2), ("leather", 1000, 1, 2) }));
        }

        /// <summary>A part that can't be sold and that the pack leader alone drops. No recipe takes it yet, so its card says what it is for.</summary>
        [Test]
        public void LeadersClaw_APartWithoutARecipeYet()
        {
            var content = new ShippedContent().Create();
            var claw = content.Items.Single(item => item.Key == "leaders_claw");
            var fang = content.Items.Single(item => item.Key == "kings_fang");

            Assert.That((claw.Kind, claw.MaxStack, claw.Price, claw.IsSellable), Is.EqualTo((ItemKind.Part, fang.MaxStack, fang.Price, false)));
            Assert.That(TablesWith(content, "leaders_claw"), Is.EqualTo(new[] { "pack_leader_loot" }));
            Assert.That(content.Recipes.Where(recipe => recipe.Ingredients.Any(ingredient => ingredient.Item == "leaders_claw")), Is.Empty);
            var asset = new ShippedContent().LoadCatalog().Assets.OfType<ItemAsset>().Single(item => item.name == "leaders_claw");
            Assert.That((asset.DisplayName, asset.Description), Is.EqualTo(("Leader's claw", "A claw of the wolves' pack leader. A part for crafting better gear.")));
        }

        /// <summary>The key of the pack leader's den: two quests and, one time in 200, a wolf give it; it can't be bought, sold or made (Yura).</summary>
        [Test]
        public void WolfLure_TheKeyOfTheDen()
        {
            var content = new ShippedContent().Create();
            var lure = content.Items.Single(item => item.Key == "wolf_lure");

            Assert.That((lure.Kind, lure.IsSellable, lure.MaxStack), Is.EqualTo((ItemKind.BossKey, false, 99)));
            Assert.That(content.Locations.Where(location => location.KeyItem == "wolf_lure").Select(location => location.Key), Is.EqualTo(new[] { "pack_leader_den" }));
            Assert.That(content.Quests.Where(quest => quest.RewardItems.Any(reward => reward.Item == "wolf_lure")).Select(quest => quest.Key), Is.EqualTo(new[] { "timber", "wolves_again" }));
            Assert.That(TablesWith(content, "wolf_lure"), Is.EqualTo(new[] { "wolf_loot" }));
            Assert.That(content.Shops.SelectMany(shop => shop.Items), Has.No.Member("wolf_lure"));
            Assert.That(content.Recipes.Select(recipe => recipe.Result), Has.No.Member("wolf_lure"));
        }

        /// <summary>The boarhide shield is made of a boar's thick hide.</summary>
        [Test]
        public void BoarhideShield_MadeOfAThickHide()
        {
            var recipe = new ShippedContent().Create().Recipes.Single(candidate => candidate.Key == "boarhide_shield");

            Assert.That((recipe.Result, recipe.ResultCount, recipe.IsKnownFromStart), Is.EqualTo(("boarhide_shield", 1, true)));
            Assert.That(recipe.Ingredients.Select(ingredient => (ingredient.Item, ingredient.Count)), Is.EqualTo(new[] { ("thick_hide", 1), ("treated_leather", 3), ("iron_ore", 2) }));
        }

        /// <summary>The rare part of a beast, which the gear below the top step is made of: it can't be sold or bought, and that beast alone drops it, rarely.</summary>
        [TestCase("thick_hide", "boar_loot", 3, new[] { "boarhide_shield", "boarhide_armor", "boarhide_cap", "militia_gloves", "militia_boots" })]
        [TestCase("fine_silk", "spider_loot", 3, new[] { "militia_robe", "militia_hood", "militia_cloak" })]
        [TestCase("thick_bear_hide", "bear_loot", 10, new[] { "militia_armor", "militia_helmet" })]
        public void RarePartOfABeast_ItsSourceAndWhatItMakes(string key, string table, int chancePermille, string[] makes)
        {
            var content = new ShippedContent().Create();
            var part = content.Items.Single(item => item.Key == key);
            var fang = content.Items.Single(item => item.Key == "kings_fang");

            Assert.That((part.Kind, part.MaxStack, part.Price, part.IsSellable), Is.EqualTo((ItemKind.Part, fang.MaxStack, 50, false)));
            Assert.That(content.Recipes.Where(recipe => recipe.Ingredients.Any(ingredient => ingredient.Item == key)).Select(recipe => recipe.Key), Is.EquivalentTo(makes));
            Assert.That(TablesWith(content, key), Is.EqualTo(new[] { table }));
            var dropped = content.LootTables.Single(loot => loot.Key == table).Entries.Where(entry => entry.Item == key).Select(entry => (entry.ChancePermille, entry.Min, entry.Max));
            Assert.That(dropped, Is.EqualTo(new[] { (chancePermille, 1, 1) }));
            Assert.That(content.Shops.SelectMany(shop => shop.Items), Has.No.Member(key));
            Assert.That(content.Quests.SelectMany(quest => quest.RewardItems.Select(reward => reward.Item)), Has.No.Member(key));
        }

        /// <summary>The armor below the top step is made by recipes known from the start, of a beast's rare part, the top step's of Greywatch steel, each with what its kind is made of.</summary>
        [Test]
        public void ShippedArmorRecipes_TheirParts()
        {
            var content = new ShippedContent().Create();
            var expected = new (string Key, (string Item, int Count)[] Parts)[]
            {
                ("militia_robe", new[] { ("fine_silk", 1), ("spider_silk", 12), ("treated_leather", 2) }),
                ("militia_hood", new[] { ("fine_silk", 1), ("spider_silk", 6) }),
                ("boarhide_armor", new[] { ("thick_hide", 1), ("treated_leather", 6) }),
                ("boarhide_cap", new[] { ("thick_hide", 1), ("treated_leather", 3) }),
                ("militia_armor", new[] { ("thick_bear_hide", 1), ("iron_ingot", 4), ("treated_leather", 2) }),
                ("militia_helmet", new[] { ("thick_bear_hide", 1), ("iron_ingot", 2) }),
                ("militia_gloves", new[] { ("thick_hide", 1), ("treated_leather", 3) }),
                ("militia_boots", new[] { ("thick_hide", 1), ("treated_leather", 3) }),
                ("militia_cloak", new[] { ("fine_silk", 1), ("spider_silk", 6) }),
                ("greywatch_robe", new[] { ("greywatch_steel", 1), ("spider_silk", 15), ("iron_ingot", 3) }),
                ("greywatch_hood", new[] { ("greywatch_steel", 1), ("spider_silk", 8), ("iron_ingot", 1) }),
                ("greywatch_leathers", new[] { ("greywatch_steel", 1), ("treated_leather", 6), ("iron_ingot", 3) }),
                ("greywatch_cap", new[] { ("greywatch_steel", 1), ("treated_leather", 3), ("iron_ingot", 1) }),
                ("greywatch_armor", new[] { ("greywatch_steel", 1), ("iron_ingot", 7), ("treated_leather", 2) }),
                ("greywatch_helmet", new[] { ("greywatch_steel", 1), ("iron_ingot", 4), ("treated_leather", 1) }),
                ("greywatch_gloves", new[] { ("greywatch_steel", 1), ("treated_leather", 3), ("iron_ingot", 1) }),
                ("greywatch_boots", new[] { ("greywatch_steel", 1), ("treated_leather", 3), ("iron_ingot", 1) }),
                ("greywatch_cloak", new[] { ("greywatch_steel", 1), ("wolf_pelt", 5), ("treated_leather", 2) }),
            };

            Assert.That(expected.Select(made => made.Key), Is.EqualTo(_armorSteps[1].Concat(_armorSteps[2])), "precondition: every piece that is made");
            foreach (var (key, parts) in expected)
            {
                var recipe = content.Recipes.Single(candidate => candidate.Result == key);
                Assert.That((recipe.Key, recipe.ResultCount, recipe.IsKnownFromStart), Is.EqualTo((key, 1, _armorSteps[1].Contains(key))), key);
                Assert.That(recipe.Ingredients.Select(ingredient => (ingredient.Item, ingredient.Count)), Is.EqualTo(parts), key);
            }
        }

        /// <summary>
        /// The top step of rank 0 is made of Greywatch steel, a part that can't be sold, that only the looters drop and that Hask pays with, the weapons also of iron
        /// ingots, refined from iron ore by a recipe known from the start, and of treated leather (the armor: ShippedArmorRecipes_TheirParts).
        /// </summary>
        [Test]
        public void GreywatchSteel_APartOfTheTopSteps_TheWeaponsWithIronIngots()
        {
            var content = new ShippedContent().Create();
            var steel = content.Items.Single(item => item.Key == "greywatch_steel");
            var fang = content.Items.Single(item => item.Key == "kings_fang");
            var ingot = content.Items.Single(item => item.Key == "iron_ingot");
            var leather = content.Items.Single(item => item.Key == "treated_leather");

            Assert.That((steel.Kind, steel.MaxStack, steel.Price, steel.IsSellable), Is.EqualTo((ItemKind.Part, fang.MaxStack, 50, false)));
            Assert.That((ingot.Kind, ingot.MaxStack, ingot.Price, ingot.IsSellable), Is.EqualTo((ItemKind.Resource, leather.MaxStack, 15, true)));

            var refining = content.Recipes.Single(recipe => recipe.Key == "iron_ingot");
            Assert.That((refining.Result, refining.ResultCount, refining.IsKnownFromStart), Is.EqualTo(("iron_ingot", 1, true)));
            Assert.That(refining.Ingredients.Select(ingredient => (ingredient.Item, ingredient.Count)), Is.EqualTo(new[] { ("iron_ore", 5) }));

            var recipes = content.Recipes.Where(recipe => recipe.Ingredients.Any(ingredient => ingredient.Item == "greywatch_steel")).ToList();
            Assert.That(recipes.Select(recipe => (recipe.Key, recipe.Result, recipe.ResultCount)), Is.EquivalentTo(_steps[3].Concat(_armorSteps[2]).Select(key => (key, key, 1))));
            Assert.That(recipes.Select(recipe => (recipe.IsKnownFromStart, recipe.IsKnownToOldSaves)), Has.All.EqualTo((false, false)));
            foreach (var recipe in recipes.Where(recipe => _steps[3].Contains(recipe.Key)))
            {
                Assert.That(recipe.Ingredients.Select(ingredient => (ingredient.Item, ingredient.Count)), Is.EqualTo(new[] { ("greywatch_steel", 1), ("iron_ingot", 5), ("treated_leather", 3) }), recipe.Key);
            }

            Assert.That(TablesWith(content, "greywatch_steel"), Is.EqualTo(new[] { "looter_loot" }));
            Assert.That(content.Quests.Where(quest => quest.RewardItems.Any(reward => reward.Item == "greywatch_steel")).Select(quest => (quest.Key, quest.Giver)), Is.EqualTo(new[] { ("webs_in_the_crowns", "hask"), ("winter_coats", "hask") }));
        }

        /// <summary>Each recipe of the top steps is learned from an item of its own, named after what it makes, that the general store sells.</summary>
        [Test]
        public void GreywatchRecipeItems_NamedAfterWhatTheyMake_SoldInTheShop()
        {
            var assets = new ShippedContent().LoadCatalog().Assets.OfType<ItemAsset>().ToDictionary(item => item.name);
            var content = new ShippedContent().Create();
            var store = content.Shops.Single(shop => shop.Key == "general_store");
            var book = content.Items.Single(item => item.Key == "rare_spellbook");

            foreach (string made in _steps[3].Concat(_armorSteps[2]))
            {
                string key = "recipe_" + made;
                var item = content.Items.Single(definition => definition.Key == key);
                Assert.That((item.Kind, item.TaughtRecipe, item.MaxStack, item.Price, item.IsSellable), Is.EqualTo((ItemKind.Recipe, made, book.MaxStack, 5000, true)), key);
                Assert.That(assets[key].DisplayName, Is.EqualTo("Recipe: " + assets[made].DisplayName), key);
                Assert.That(store.Items, Does.Contain(key));
            }
        }

        /// <summary>Crystals are for gear from rank 1 on (Yura): nothing of rank 0 takes them.</summary>
        [Test]
        public void ShippedRecipesOfRankZero_TakeNoCrystals()
        {
            var content = new ShippedContent().Create();
            var rankZero = content.Recipes.Where(recipe => content.Items.Single(item => item.Key == recipe.Result).Rank == 0).ToList();

            Assert.That(rankZero, Has.Count.EqualTo(38), "precondition: treated leather, iron ingots, the two top steps of the weapons and of the armor");
            foreach (var recipe in rankZero)
            {
                Assert.That(recipe.Ingredients.Select(ingredient => ingredient.Item), Has.No.Member("crystal"), recipe.Key);
            }
        }

        /// <summary>The rat king always drops a crystal, the pack leader two (Yura), a boar rarely (Yura), a bear twice as often as a boar; nothing else hands one out.</summary>
        [Test]
        public void ShippedCrystals_FromTheBossesAndRarelyABoarOrABear()
        {
            var content = new ShippedContent().Create();

            var entries = content.LootTables.SelectMany(table => table.Entries.Where(entry => entry.Item == "crystal").Select(entry => (table.Key, entry.ChancePermille, entry.Min, entry.Max)));
            Assert.That(entries, Is.EquivalentTo(new[] { ("rat_king_loot", 1000, 1, 1), ("boar_loot", 5, 1, 1), ("bear_loot", 10, 1, 1), ("pack_leader_loot", 1000, 2, 2) }));
            Assert.That(content.LootTables.SelectMany(table => table.Rolls.SelectMany(roll => roll.Items)), Has.No.Member("crystal"));
            Assert.That(content.Shops.SelectMany(shop => shop.Items), Has.No.Member("crystal"));
            Assert.That(content.Quests.SelectMany(quest => quest.RewardItems.Select(reward => reward.Item)), Has.No.Member("crystal"));
            Assert.That(content.Recipes.Select(recipe => recipe.Result), Has.No.Member("crystal"));
        }

        /// <summary>The rat king resists a sure debuff 3 times of 10 (Yura, 2026-12-23): by the shipped config a resist of 43 lands 100 of 143.</summary>
        [Test]
        public void RatKing_ResistsAboutThreeInTen()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int resist = content.Enemies[content.FindEnemy(new ContentId("rat_king"))].Stats.DebuffResist;
            using var subscene = new SimulationSubscene();
            int chance = subscene.Find<SimConfigAuthoring>().CreateEffectRules().CalculateLandChancePermille(1000, resist);
            var random = new SimRandom { Value = new Unity.Mathematics.Random(1) };
            int landed = 0;
            for (int i = 0; i < 1000; i++)
            {
                landed += random.RollPermille(chance) ? 1 : 0;
            }

            Assert.That(resist, Is.EqualTo(43));
            Assert.That(landed, Is.InRange(670, 730));
        }

        /// <summary>
        /// Blade storm (Yura, 2026-12-23; placeholders): an area skill around the warrior, with any sword
        /// or axe, learned for gold.
        /// </summary>
        [Test]
        public void Warrior_LearnsBladeStorm()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            int index = content.FindSkill(new ContentId("blade_storm"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "blade_storm ships");
            ref var storm = ref content.Skills[index];
            Assert.That((storm.Target, storm.AtLevel(1).Range, storm.MaxTargets, storm.Kind, storm.ImpactTicks), Is.EqualTo((SkillTarget.EnemiesAround, 1f, 0, SkillKind.Physical, 4)));
            Assert.That((storm.HitCount, storm.HitIntervalTicks), Is.EqualTo((1, 3)), "one hit; the interval waits for an upgrade");
            Assert.That(storm.MaxLevel, Is.EqualTo(3));
            Assert.That((storm.AtLevel(1).DamagePercent, storm.AtLevel(2).DamagePercent, storm.AtLevel(3).DamagePercent), Is.EqualTo((80, 95, 110)));
            for (int level = 1; level <= 3; level++)
            {
                Assert.That((storm.AtLevel(level).ManaCost, storm.AtLevel(level).CooldownTicks), Is.EqualTo((12, 80)), $"level {level}");
            }

            int learnable = warrior.FindLearnable(storm.Id);
            Assert.That(learnable, Is.GreaterThanOrEqualTo(0), "the warrior learns it");
            Assert.That(NeedsOf(warrior.Learnable[learnable].Needs), Is.EqualTo((5, 800, true)));
            Assert.That(NeedsOf(storm.AtLevel(2).Needs), Is.EqualTo((8, 1000, true)));
            Assert.That(NeedsOf(storm.AtLevel(3).Needs), Is.EqualTo((11, 2000, true)));
        }

        /// <summary>
        /// Cleave (Yura, 2026-12-23: the cone, 90 degrees, 2 tiles, 100%; the rest placeholders): an area skill in front of the
        /// warrior, with an axe, learned for gold.
        /// </summary>
        [Test]
        public void Warrior_LearnsCleave()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            int index = content.FindSkill(new ContentId("cleave"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "cleave ships");
            ref var cleave = ref content.Skills[index];
            Assert.That((cleave.Target, cleave.AtLevel(1).Range, cleave.ConeAngle, cleave.MaxTargets, cleave.Kind, cleave.ImpactTicks), Is.EqualTo((SkillTarget.EnemiesInCone, 2f, 90, 0, SkillKind.Physical, 5)));
            Assert.That(cleave.MaxLevel, Is.EqualTo(3));
            Assert.That((cleave.AtLevel(1).DamagePercent, cleave.AtLevel(2).DamagePercent, cleave.AtLevel(3).DamagePercent), Is.EqualTo((100, 115, 130)));
            for (int level = 1; level <= 3; level++)
            {
                Assert.That((cleave.AtLevel(level).ManaCost, cleave.AtLevel(level).CooldownTicks), Is.EqualTo((10, 60)), $"level {level}");
            }

            int learnable = warrior.FindLearnable(cleave.Id);
            Assert.That(learnable, Is.GreaterThanOrEqualTo(0), "the warrior learns it");
            Assert.That(NeedsOf(warrior.Learnable[learnable].Needs), Is.EqualTo((3, 400, true)));
            Assert.That(NeedsOf(cleave.AtLevel(2).Needs), Is.EqualTo((6, 700, true)));
            Assert.That(NeedsOf(cleave.AtLevel(3).Needs), Is.EqualTo((9, 1400, true)));
        }

        /// <summary>
        /// Double strike (Yura, 2026-12-23: a skill that hits twice; the numbers placeholders): two full blows at one enemy, with
        /// a sword. The warrior has it from the hire and learns Battle cry for gold instead.
        /// </summary>
        [Test]
        public void Warrior_StartsWithDoubleStrike_LearnsBattleCry()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            int index = content.FindSkill(new ContentId("double_strike"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "double_strike ships");
            ref var strike = ref content.Skills[index];
            Assert.That((strike.Target, strike.AtLevel(1).Range, strike.Kind, strike.ImpactTicks), Is.EqualTo((SkillTarget.Enemy, 0.5f, SkillKind.Physical, 4)));
            Assert.That((strike.HitCount, strike.HitIntervalTicks), Is.EqualTo((2, 3)));
            Assert.That(strike.MaxLevel, Is.EqualTo(3));
            Assert.That((strike.AtLevel(1).DamagePercent, strike.AtLevel(2).DamagePercent, strike.AtLevel(3).DamagePercent), Is.EqualTo((100, 120, 140)));
            for (int level = 1; level <= 3; level++)
            {
                Assert.That((strike.AtLevel(level).ManaCost, strike.AtLevel(level).CooldownTicks), Is.EqualTo((8, 60)), $"level {level}");
            }

            Assert.That(warrior.SkillIds.ToArray(), Is.EqualTo(new[] { new ContentId("slash"), strike.Id }), "known from the hire");
            Assert.That(warrior.FindLearnable(strike.Id), Is.LessThan(0));
            int cry = warrior.FindLearnable(new ContentId("battle_cry"));
            Assert.That(cry, Is.GreaterThanOrEqualTo(0), "the warrior learns Battle cry");
            Assert.That(NeedsOf(warrior.Learnable[cry].Needs), Is.EqualTo((2, 300, true)));
            Assert.That(NeedsOf(strike.AtLevel(2).Needs), Is.EqualTo((7, 800, true)));
            Assert.That(NeedsOf(strike.AtLevel(3).Needs), Is.EqualTo((10, 1600, true)));
        }

        /// <summary>
        /// Charge (Yura, 2026-12-24, Plan 06 M8; the numbers placeholders): from 2 to 6 tiles away it runs at one enemy and stuns
        /// it with a full blow, with any sword or axe, learned for gold; each level only reaches a tile farther.
        /// </summary>
        [Test]
        public void Warrior_LearnsCharge()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            int index = content.FindSkill(new ContentId("charge"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "charge ships");
            ref var charge = ref content.Skills[index];
            Assert.That((charge.Target, charge.MinRange, charge.ChargeSpeed, charge.Kind, charge.ImpactTicks, charge.HitCount), Is.EqualTo((SkillTarget.Enemy, 2f, 10f, SkillKind.Physical, 2, 1)));
            Assert.That((charge.EffectId, charge.EffectChancePermille), Is.EqualTo((new ContentId("stunned"), 1000)));
            Assert.That(charge.MaxLevel, Is.EqualTo(3));
            Assert.That((charge.AtLevel(1).Range, charge.AtLevel(2).Range, charge.AtLevel(3).Range), Is.EqualTo((6f, 7f, 8f)));
            for (int level = 1; level <= 3; level++)
            {
                ref var values = ref charge.AtLevel(level);
                Assert.That((values.DamagePercent, values.EffectPowerPercent, values.ManaCost, values.CooldownTicks), Is.EqualTo((100, 100, 10, 120)), $"level {level}");
            }

            int learnable = warrior.FindLearnable(charge.Id);
            Assert.That(learnable, Is.GreaterThanOrEqualTo(0), "the warrior learns it");
            Assert.That(NeedsOf(warrior.Learnable[learnable].Needs), Is.EqualTo((4, 800, true)));
            Assert.That((NeedsOf(charge.AtLevel(2).Needs), NeedsOf(charge.AtLevel(3).Needs)), Is.EqualTo(((7, 1000, true), (10, 2000, true))));
            Assert.That(new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Single(skill => skill.name == "charge").Category, Is.EqualTo(SkillCategory.Physical));
        }

        /// <summary>
        /// Rend (its first damage, its bleeding and its cooldown are Yura's trial numbers, the rest placeholders): a weak blow that always leaves the
        /// archer's bleeding; a level raises the damage of both, nothing else.
        /// </summary>
        [Test]
        public void Warrior_LearnsRend()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            int index = content.FindSkill(new ContentId("rend"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "rend ships");
            ref var rend = ref content.Skills[index];
            Assert.That((rend.Target, rend.AtLevel(1).Range, rend.Kind, rend.ImpactTicks, rend.HitCount), Is.EqualTo((SkillTarget.Enemy, 0.5f, SkillKind.Physical, 5, 1)));
            Assert.That((rend.EffectId, rend.EffectChancePermille), Is.EqualTo((new ContentId("bleeding"), 1000)));
            AssertLevels(ref rend, new[] { 70, 77, 84 }, new[] { 100, 110, 120 }, 8, 80);
            int learnable = warrior.FindLearnable(rend.Id);
            Assert.That(learnable, Is.GreaterThanOrEqualTo(0), "the warrior learns it");
            Assert.That(NeedsOf(warrior.Learnable[learnable].Needs), Is.EqualTo((4, 500, true)));
            Assert.That((NeedsOf(rend.AtLevel(2).Needs), NeedsOf(rend.AtLevel(3).Needs)), Is.EqualTo(((7, 400, true), (10, 1000, true))));
        }

        /// <summary>Parry (the counter's chance is Yura's trial number, the rest placeholders): a passive of one level, learned for gold a level after Dual wield.</summary>
        [Test]
        public void Warrior_LearnsParry()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            int index = content.FindSkill(new ContentId("parry"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "parry ships");
            ref var parry = ref content.Skills[index];
            Assert.That((parry.IsPassive, parry.MaxLevel, parry.ParryChancePermille, parry.CounterChancePermille), Is.EqualTo((true, 1, 150, 500)));
            int learnable = warrior.FindLearnable(parry.Id);
            Assert.That(learnable, Is.GreaterThanOrEqualTo(0), "the warrior learns it");
            Assert.That(NeedsOf(warrior.Learnable[learnable].Needs), Is.EqualTo((6, 1000, true)));
            Assert.That(NeedsOf(warrior.Learnable[warrior.FindLearnable(new ContentId("dual_wield"))].Needs), Is.EqualTo((5, 1000, true)));
        }

        /// <summary>
        /// The archer (Yura, 2026-12-24; every number a placeholder): a starter class, it starts with the Short bow and the
        /// leather armor and strikes as the warrior without a bow. Power shot and Hobbling shot (ArcherSkills_ShippedValues) are
        /// known from the hire, the rest is learned for gold. Power shot needs a physical bow, and Arcane arrow, which the class
        /// no longer teaches (the arcane archer has it), a bow of either kind, and counts from both attacks; both fly 6 tiles,
        /// cost 10 mana, cool down for 8 seconds and hit harder on each of their three levels. Eagle eye lets every shot reach a
        /// tile farther.
        /// </summary>
        [Test]
        public void ArcherContent()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindClass(new ContentId("archer"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "archer ships");
            ref var archer = ref content.Classes[index];
            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            Assert.That(archer.IsStarter, Is.True);
            var stats = warrior.BaseStats;
            (stats.MaxHp, stats.Attack, stats.MagicAttack, stats.Defense, stats.MagicDefense, stats.MaxMana) = (80, 3, 2, 60, 55, 100);
            Assert.That(archer.BaseStats, Is.EqualTo(stats), "the rest, the crits among it, is the warrior's");
            Assert.That(archer.GrowthPerLevel, Is.EqualTo(new StatBlock { MaxHp = 8, MaxMana = 5 }));
            Assert.That(archer.BodyRadius, Is.EqualTo(warrior.BodyRadius));
            Assert.That(archer.BasicAttackSkillId, Is.EqualTo(new ContentId("slash")));
            Assert.That(archer.StartingGear.ToArray().Select(gear => gear.ItemId), Is.EquivalentTo(new[] { new ContentId("short_bow"), new ContentId("leather_armor") }));
            Assert.That(archer.SkillIds.ToArray(), Is.EqualTo(new[] { new ContentId("slash"), new ContentId("power_shot"), new ContentId("hobbling_shot") }));
            var learned = new[]
            {
                (new ContentId("hunters_zeal"), (2, 300, true)),
                (new ContentId("eagle_eye"), (3, 500, true)),
                (new ContentId("light_step"), (3, 400, true)),
                (new ContentId("serrated_arrow"), (4, 600, true)),
                (new ContentId("rain_of_arrows"), (5, 800, true)),
                (new ContentId("bursting_shot"), (6, 1000, true)),
            };
            Assert.That(archer.Learnable.ToArray().Select(learnable => (learnable.SkillId, NeedsOf(learnable.Needs))), Is.EqualTo(learned));

            var shots = new (string Key, WeaponType Weapon, SkillKind Kind, int ImpactTicks, (int Physical, int Magic)[] Percents)[]
            {
                ("power_shot", WeaponType.PhysicalBow, SkillKind.Physical, 2, new[] { (160, 0), (176, 0), (192, 0) }),
                ("arcane_arrow", WeaponType.PhysicalBow | WeaponType.MagicBow, SkillKind.Magic, 4, new[] { (80, 150), (88, 165), (96, 180) }),
            };
            foreach (var (key, weapon, kind, impactTicks, percents) in shots)
            {
                ref var shot = ref content.Skills[content.FindSkill(new ContentId(key))];
                Assert.That((shot.IsShot, shot.Target, shot.AtLevel(1).Range, shot.ProjectileSpeed, shot.ImpactTicks), Is.EqualTo((true, SkillTarget.Enemy, 6f, 18f, impactTicks)), key);
                Assert.That((shot.Kind, shot.Weapons, shot.Armors, shot.EffectId.IsNone, shot.MaxLevel), Is.EqualTo((kind, weapon, ArmorType.None, true, 3)), key);
                for (int level = 1; level <= 3; level++)
                {
                    ref var values = ref shot.AtLevel(level);
                    Assert.That((values.DamagePercent, values.MagicDamagePercent), Is.EqualTo(percents[level - 1]), $"{key} level {level}");
                    Assert.That((values.ManaCost, values.CooldownTicks), Is.EqualTo((10, 80)), $"{key} level {level}");
                }

                Assert.That(NeedsOf(shot.AtLevel(2).Needs), Is.EqualTo((4, 400, true)), key);
                Assert.That(NeedsOf(shot.AtLevel(3).Needs), Is.EqualTo((7, 1000, true)), key);
            }

            ref var eye = ref content.Skills[content.FindSkill(new ContentId("eagle_eye"))];
            Assert.That((eye.IsPassive, eye.MaxLevel, eye.Weapons, eye.Armors), Is.EqualTo((true, 1, WeaponType.None, ArmorType.None)));
            var modifiers = eye.AtLevel(1).PassiveModifiers.ToArray();
            Assert.That(modifiers.Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(new[] { (StatType.ShotRange, 10, 0) }));
        }

        /// <summary>
        /// The archer's skills of Plan 07 M1 (placeholders): Hobbling shot, a weak shot that slows the walk; Hunter's zeal, its
        /// own attack speed; Rain of arrows, a circle that is no shot; Light step, every crit chance in light armor.
        /// </summary>
        [Test]
        public void ArcherSkills_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;

            ref var hobbling = ref content.Skills[content.FindSkill(new ContentId("hobbling_shot"))];
            Assert.That((hobbling.Target, hobbling.Kind, hobbling.AtLevel(1).Range, hobbling.ProjectileSpeed, hobbling.ImpactTicks, hobbling.AreaRadius), Is.EqualTo((SkillTarget.Enemy, SkillKind.Physical, 6f, 18f, 2, 0f)));
            Assert.That((hobbling.Weapons, hobbling.EffectId, hobbling.EffectChancePermille), Is.EqualTo((WeaponType.PhysicalBow, new ContentId("hobbled"), 1000)));
            AssertLevels(ref hobbling, new[] { 40, 46, 52 }, new[] { 100, 100, 100 }, 10, 100);
            Assert.That((NeedsOf(hobbling.AtLevel(2).Needs), NeedsOf(hobbling.AtLevel(3).Needs)), Is.EqualTo(((4, 400, true), (7, 1000, true))));
            AssertEffect(ref content, "hobbled", true, 40, (StatType.MoveSpeed, 0, -40));

            ref var zeal = ref content.Skills[content.FindSkill(new ContentId("hunters_zeal"))];
            Assert.That((zeal.Target, zeal.ImpactTicks, zeal.Weapons, zeal.EffectId, zeal.EffectChancePermille), Is.EqualTo((SkillTarget.Self, 4, WeaponType.None, new ContentId("hunters_zeal_fx"), 1000)));
            AssertLevels(ref zeal, new[] { 0, 0, 0 }, new[] { 100, 120, 140 }, 12, 200);
            Assert.That((NeedsOf(zeal.AtLevel(2).Needs), NeedsOf(zeal.AtLevel(3).Needs)), Is.EqualTo(((5, 400, true), (8, 1000, true))));
            AssertEffect(ref content, "hunters_zeal_fx", false, 100, (StatType.AttackSpeed, 0, 30));

            ref var rain = ref content.Skills[content.FindSkill(new ContentId("rain_of_arrows"))];
            Assert.That((rain.Target, rain.Kind, rain.AtLevel(1).Range, rain.AreaRadius, rain.IsShot, rain.NeedsLine, rain.ImpactTicks), Is.EqualTo((SkillTarget.Enemy, SkillKind.Physical, 6f, 1.5f, false, false, 4)));
            Assert.That((rain.Weapons, rain.EffectId.IsNone, rain.MaxTargets), Is.EqualTo((WeaponType.PhysicalBow, true, 0)));
            AssertLevels(ref rain, new[] { 60, 66, 72 }, new[] { 100, 100, 100 }, 15, 120);
            Assert.That((NeedsOf(rain.AtLevel(2).Needs), NeedsOf(rain.AtLevel(3).Needs)), Is.EqualTo(((8, 400, true), (11, 1000, true))));

            ref var step = ref content.Skills[content.FindSkill(new ContentId("light_step"))];
            Assert.That((step.IsPassive, step.MaxLevel, step.Weapons, step.Armors), Is.EqualTo((true, 1, WeaponType.None, ArmorType.Light)));
            Assert.That(step.AtLevel(1).PassiveModifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(new[] { (StatType.BasicCritChance, 50, 0), (StatType.PhysicalCritChance, 50, 0), (StatType.MagicCritChance, 50, 0) }));
        }

        /// <summary>
        /// The arcane archer (Yura, 2026-12-24; every number a placeholder): no starter class, it starts with the archer's gear, so
        /// with a physical bow, and strikes as the warrior without it. Arcane arrow and Frost arrow are known from the hire, the
        /// rest is learned for gold.
        /// </summary>
        [Test]
        public void ArcaneArcher_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindClass(new ContentId("arcane_archer"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "arcane_archer ships");
            ref var arcane = ref content.Classes[index];
            ref var archer = ref content.Classes[content.FindClass(new ContentId("archer"))];
            Assert.That((arcane.IsStarter, arcane.AutoAttacks), Is.EqualTo((false, true)));
            var stats = archer.BaseStats;
            (stats.MaxHp, stats.Attack, stats.MagicAttack, stats.Defense, stats.MagicDefense, stats.MaxMana) = (75, 2, 2, 55, 60, 110);
            Assert.That(arcane.BaseStats, Is.EqualTo(stats), "the rest is the archer's");
            Assert.That(arcane.GrowthPerLevel, Is.EqualTo(new StatBlock { MaxHp = 7, MaxMana = 5 }));
            Assert.That(arcane.BodyRadius, Is.EqualTo(archer.BodyRadius));
            Assert.That(arcane.BasicAttackSkillId, Is.EqualTo(new ContentId("slash")));
            Assert.That(arcane.StartingGear.ToArray().Select(gear => gear.ItemId), Is.EquivalentTo(new[] { new ContentId("short_bow"), new ContentId("leather_armor") }));
            Assert.That(arcane.SkillIds.ToArray(), Is.EqualTo(new[] { new ContentId("slash"), new ContentId("arcane_arrow"), new ContentId("frost_arrow") }));
            var learned = new[]
            {
                (new ContentId("arcane_string"), (2, 400, true)),
                (new ContentId("eagle_eye"), (3, 500, true)),
                (new ContentId("enchanted_arrows"), (3, 500, true)),
                (new ContentId("clear_mind"), (4, 400, true)),
                (new ContentId("bursting_arrow"), (5, 800, true)),
            };
            Assert.That(arcane.Learnable.ToArray().Select(learnable => (learnable.SkillId, NeedsOf(learnable.Needs))), Is.EqualTo(learned));
        }

        /// <summary>
        /// The arcane archer's own skills (placeholders; Arcane arrow is in ArcherContent): Frost arrow and Bursting
        /// arrow, hybrid magic shots for any bow, one that slows and one that bursts; Arcane string, magic attack with any bow in
        /// hand; Enchanted arrows, a toggle for any bow that gives its own shots a magic part and drains half a point of mana a
        /// second on every level; Clear mind, mana in light armor.
        /// </summary>
        [Test]
        public void ArcaneArcherSkills_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var bows = WeaponType.PhysicalBow | WeaponType.MagicBow;

            ref var frost = ref content.Skills[content.FindSkill(new ContentId("frost_arrow"))];
            Assert.That((frost.Target, frost.Kind, frost.AtLevel(1).Range, frost.ProjectileSpeed, frost.ImpactTicks, frost.AreaRadius), Is.EqualTo((SkillTarget.Enemy, SkillKind.Magic, 6f, 18f, 4, 0f)));
            Assert.That((frost.Weapons, frost.EffectId, frost.EffectChancePermille), Is.EqualTo((bows, new ContentId("chilled"), 1000)));
            AssertLevels(ref frost, new[] { 40, 44, 48 }, new[] { 100, 100, 100 }, 10, 100, new[] { 100, 110, 120 });
            Assert.That((NeedsOf(frost.AtLevel(2).Needs), NeedsOf(frost.AtLevel(3).Needs)), Is.EqualTo(((4, 400, true), (7, 1000, true))));
            AssertEffect(ref content, "chilled", true, 40, (StatType.MoveSpeed, 0, -30), (StatType.AttackSpeed, 0, -30));

            ref var burst = ref content.Skills[content.FindSkill(new ContentId("bursting_arrow"))];
            Assert.That((burst.Target, burst.Kind, burst.AtLevel(1).Range, burst.ProjectileSpeed, burst.ImpactTicks, burst.AreaRadius), Is.EqualTo((SkillTarget.Enemy, SkillKind.Magic, 6f, 18f, 4, 1.5f)));
            Assert.That((burst.Weapons, burst.EffectId.IsNone, burst.MaxTargets), Is.EqualTo((bows, true, 0)));
            AssertLevels(ref burst, new[] { 40, 44, 48 }, new[] { 100, 100, 100 }, 15, 100, new[] { 150, 165, 180 });
            Assert.That((NeedsOf(burst.AtLevel(2).Needs), NeedsOf(burst.AtLevel(3).Needs)), Is.EqualTo(((8, 400, true), (11, 1000, true))));

            ref var enchanted = ref content.Skills[content.FindSkill(new ContentId("enchanted_arrows"))];
            Assert.That((enchanted.IsToggle, enchanted.ToggleGroupId.IsNone, enchanted.Weapons, enchanted.MaxLevel), Is.EqualTo((true, true, bows, 3)));
            Assert.That((enchanted.AtLevel(1).ManaDrain, enchanted.AtLevel(2).ManaDrain, enchanted.AtLevel(3).ManaDrain), Is.EqualTo((50, 50, 50)));
            Assert.That((enchanted.AtLevel(1).EffectPowerPercent, enchanted.AtLevel(2).EffectPowerPercent, enchanted.AtLevel(3).EffectPowerPercent), Is.EqualTo((100, 115, 130)));
            Assert.That((NeedsOf(enchanted.AtLevel(2).Needs), NeedsOf(enchanted.AtLevel(3).Needs)), Is.EqualTo(((6, 400, true), (9, 1000, true))));
            Assert.That(enchanted.EffectId, Is.EqualTo(new ContentId("enchanted_arrows_fx")));
            AssertEffect(ref content, "enchanted_arrows_fx", false, 0, (StatType.ShotMagic, 50, 0));

            foreach (var (key, weapons, armors, modifier) in new[] { ("arcane_string", bows, ArmorType.None, (StatType.MagicAttack, 0, 10)), ("clear_mind", WeaponType.None, ArmorType.Light, (StatType.MaxMana, 0, 20)) })
            {
                ref var passive = ref content.Skills[content.FindSkill(new ContentId(key))];
                Assert.That((passive.IsPassive, passive.MaxLevel, passive.Weapons, passive.Armors), Is.EqualTo((true, 1, weapons, armors)), key);
                Assert.That(passive.AtLevel(1).PassiveModifiers.ToArray().Select(given => (given.Stat, given.Flat, given.Percent)), Is.EqualTo(new[] { modifier }), key);
            }

            var skills = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().ToList();
            foreach (var (key, category, projectile) in new[] { ("arcane_arrow", SkillCategory.Magic, "arcane_arrow"), ("frost_arrow", SkillCategory.Magic, "frost_arrow"), ("bursting_arrow", SkillCategory.Magic, "arcane_arrow"), ("arcane_string", SkillCategory.Weapon, ""), ("enchanted_arrows", SkillCategory.Toggle, ""), ("clear_mind", SkillCategory.Class, "") })
            {
                var skill = skills.Single(asset => asset.name == key);
                Assert.That((skill.Category, string.Join(" ", skill.ProjectileClip.Frames.Select(frame => frame.name))), Is.EqualTo((category, projectile)), key);
            }
        }

        /// <summary>
        /// The elemental mage (the numbers are placeholders but the times of the casts, Yura's): a starter class, it starts with the
        /// Wooden staff and the Cloth armor and with its auto-attack, the warrior's slash, off. Both skills are known from the
        /// hire, need a staff of either kind, are cast for seconds and hit harder on each of their three levels: Fireball flies 6
        /// tiles and bursts, Spark flies 5 at one enemy, for little mana. The rest is learned for gold.
        /// </summary>
        [Test]
        public void MageContent()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindClass(new ContentId("elemental_mage"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "elemental_mage ships");
            ref var mage = ref content.Classes[index];
            ref var warrior = ref content.Classes[content.FindClass(new ContentId("warrior"))];
            Assert.That((mage.IsStarter, mage.AutoAttacks, warrior.AutoAttacks), Is.EqualTo((true, false, true)));
            var stats = warrior.BaseStats;
            (stats.MaxHp, stats.Attack, stats.MagicAttack, stats.Defense, stats.MagicDefense, stats.MaxMana) = (70, 2, 3, 50, 70, 120);
            Assert.That(mage.BaseStats, Is.EqualTo(stats), "the rest, the crits among it, is the warrior's");
            Assert.That(mage.GrowthPerLevel, Is.EqualTo(new StatBlock { MaxHp = 7, MaxMana = 6 }));
            Assert.That(mage.BodyRadius, Is.EqualTo(warrior.BodyRadius));
            Assert.That(mage.BasicAttackSkillId, Is.EqualTo(new ContentId("slash")));
            Assert.That(mage.StartingGear.ToArray().Select(gear => gear.ItemId), Is.EquivalentTo(new[] { new ContentId("wooden_staff"), new ContentId("cloth_armor") }));
            Assert.That(mage.SkillIds.ToArray(), Is.EqualTo(new[] { new ContentId("slash"), new ContentId("fireball"), new ContentId("spark") }));
            var learned = new[]
            {
                (new ContentId("ring_of_frost"), (2, 300, true)),
                (new ContentId("robe_mastery"), (2, 300, true)),
                (new ContentId("force_wave"), (3, 500, true)),
                (new ContentId("two_handed_focus"), (4, 600, true)),
                (new ContentId("one_handed_focus"), (4, 600, true)),
                (new ContentId("ignite"), (4, 600, true)),
                (new ContentId("ice_spikes"), (5, 0, false)),
                (new ContentId("meteor"), (6, 1000, true)),
            };
            Assert.That(mage.Learnable.ToArray().Select(learnable => (learnable.SkillId, NeedsOf(learnable.Needs))), Is.EqualTo(learned));

            var shots = new (string Key, float Range, float Speed, float Area, int Impact, int Mana, int Cooldown, int[] Percents, (int Level, int Gold)[] Needs)[]
            {
                ("fireball", 6f, 9f, 1.5f, 40, 50, 60, new[] { 800, 920, 1040 }, new[] { (4, 400), (7, 1000) }),
                ("spark", 5f, 10f, 0f, 30, 10, 5, new[] { 260, 300, 338 }, new[] { (4, 400), (7, 1000) }),
            };
            foreach (var expected in shots)
            {
                string key = expected.Key;
                ref var shot = ref content.Skills[content.FindSkill(new ContentId(key))];
                Assert.That((shot.IsShot, shot.Target, shot.AtLevel(1).Range, shot.ProjectileSpeed, shot.ImpactTicks), Is.EqualTo((true, SkillTarget.Enemy, expected.Range, expected.Speed, expected.Impact)), key);
                Assert.That((shot.AreaRadius, shot.MaxTargets, shot.HitCount), Is.EqualTo((expected.Area, 0, 1)), key);
                Assert.That((shot.Kind, shot.Weapons, shot.Armors, shot.EffectId.IsNone, shot.MaxLevel), Is.EqualTo((SkillKind.Magic, WeaponType.None, ArmorType.None, true, 3)), key);
                for (int level = 1; level <= 3; level++)
                {
                    ref var values = ref shot.AtLevel(level);
                    Assert.That((values.DamagePercent, values.MagicDamagePercent), Is.EqualTo((0, expected.Percents[level - 1])), $"{key} level {level}");
                    Assert.That((values.ManaCost, values.CooldownTicks), Is.EqualTo((expected.Mana, expected.Cooldown)), $"{key} level {level}");
                }

                for (int raise = 0; raise < expected.Needs.Length; raise++)
                {
                    var (level, gold) = expected.Needs[raise];
                    Assert.That(NeedsOf(shot.AtLevel(raise + 2).Needs), Is.EqualTo((level, gold, true)), $"{key} level {raise + 2}");
                }
            }

            ref var staff = ref content.Items[ItemIndex(ref content, "wooden_staff")];
            Assert.That((staff.Weapon, staff.Equipment, staff.Rank), Is.EqualTo((WeaponType.OneHandedStaff, EquipmentType.OneHandedWeapon, 0)));
            Assert.That(staff.BasicAttackSkillId.IsNone, Is.True, "a staff doesn't shoot");
            Assert.That(content.Shops[content.FindShop(new ContentId("general_store"))].Sells(staff.Id), Is.True, "the general store sells it");
        }

        /// <summary>
        /// The mage's passives, one level each: Robe mastery in a robe, and a focus for each kind of staff, magic attack for the
        /// two-handed one and cast speed for the one-handed one.
        /// </summary>
        [Test]
        public void MagePassives_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var passives = new (string Key, WeaponType Weapons, ArmorType Armors, (StatType, int, int)[] Bonus)[]
            {
                ("robe_mastery", WeaponType.None, ArmorType.Robe, new[] { (StatType.CastSpeed, 0, 20), (StatType.MaxMana, 0, 20) }),
                ("two_handed_focus", WeaponType.TwoHandedStaff, ArmorType.None, new[] { (StatType.MagicAttack, 0, 20) }),
                ("one_handed_focus", WeaponType.OneHandedStaff, ArmorType.None, new[] { (StatType.CastSpeed, 0, 20) }),
            };
            foreach (var (key, weapons, armors, bonus) in passives)
            {
                int index = content.FindSkill(new ContentId(key));
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{key} ships");
                ref var passive = ref content.Skills[index];
                Assert.That((passive.IsPassive, passive.MaxLevel, passive.Weapons, passive.Armors), Is.EqualTo((true, 1, weapons, armors)), key);
                Assert.That(passive.AtLevel(1).PassiveModifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(bonus), key);
            }
        }

        /// <summary>The two-handed staff of the starting rank (the numbers: ShippedWeapons_AttackMagicAttackAndSpeed); it shoots no more than the one-handed.</summary>
        [Test]
        public void TallStaff_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var staff = ref content.Items[ItemIndex(ref content, "tall_staff")];

            Assert.That((staff.Weapon, staff.Equipment, staff.Rank), Is.EqualTo((WeaponType.TwoHandedStaff, EquipmentType.TwoHandedWeapon, 0)));
            Assert.That(staff.BasicAttackSkillId.IsNone, Is.True, "a staff doesn't shoot");
            Assert.That(content.Shops[content.FindShop(new ContentId("general_store"))].Sells(staff.Id), Is.True, "the general store sells it");
        }

        /// <summary>
        /// The force wave (Yura, 2026-12-24, Plan 06 M8): every enemy within 2 tiles is thrown back by 2.5, without damage; each
        /// level only shortens its cooldown: 12, 10, 8 s.
        /// </summary>
        [Test]
        public void Mage_LearnsForceWave()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var mage = ref content.Classes[content.FindClass(new ContentId("elemental_mage"))];
            int index = content.FindSkill(new ContentId("force_wave"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "force_wave ships");
            ref var wave = ref content.Skills[index];
            Assert.That((wave.Target, wave.AtLevel(1).Range, wave.PushDistance, wave.MaxTargets, wave.Kind, wave.ImpactTicks, wave.HitCount), Is.EqualTo((SkillTarget.EnemiesAround, 2f, 2.5f, 0, SkillKind.Magic, 3, 1)));
            Assert.That((wave.Weapons, wave.EffectId.IsNone, wave.MaxLevel), Is.EqualTo((WeaponType.None, true, 3)));
            for (int level = 1; level <= 3; level++)
            {
                Assert.That((wave.AtLevel(level).Damages, wave.AtLevel(level).ManaCost, wave.AtLevel(level).CooldownTicks), Is.EqualTo((false, 15, 140 - 20 * level)), $"level {level}");
            }

            Assert.That((NeedsOf(wave.AtLevel(2).Needs), NeedsOf(wave.AtLevel(3).Needs)), Is.EqualTo(((6, 800, true), (9, 1600, true))));
            int learnable = mage.FindLearnable(wave.Id);
            Assert.That(learnable, Is.GreaterThanOrEqualTo(0), "the mage learns it");
            Assert.That(NeedsOf(mage.Learnable[learnable].Needs), Is.EqualTo((3, 500, true)));
            Assert.That(new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Single(skill => skill.name == "force_wave").Category, Is.EqualTo(SkillCategory.Magic));
        }

        /// <summary>
        /// Ring of frost (Plan 07 M2): cast for three seconds, it hurts everyone within 2 tiles and slows them with Frost arrow's
        /// effect; on autobattle it is for whoever comes near.
        /// </summary>
        [Test]
        public void RingOfFrost_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindSkill(new ContentId("ring_of_frost"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "ring_of_frost ships");
            ref var ring = ref content.Skills[index];
            Assert.That((ring.Target, ring.AtLevel(1).Range, ring.MaxTargets, ring.Kind, ring.ImpactTicks, ring.HitCount), Is.EqualTo((SkillTarget.EnemiesAround, 2f, 0, SkillKind.Magic, 30, 1)));
            Assert.That((ring.Weapons, ring.EffectId, ring.EffectChancePermille, ring.StrikesWhoComesNear), Is.EqualTo((WeaponType.None, new ContentId("chilled"), 1000, true)));
            AssertLevels(ref ring, new[] { 0, 0, 0 }, new[] { 100, 100, 100 }, 40, 120, new[] { 400, 460, 520 });
            Assert.That((NeedsOf(ring.AtLevel(2).Needs), NeedsOf(ring.AtLevel(3).Needs)), Is.EqualTo(((5, 400, true), (8, 1000, true))));
            Assert.That(Enumerable.Range(0, content.Skills.Length).Count(i => blob.Value.Skills[i].StrikesWhoComesNear), Is.EqualTo(1), "Blade storm is one to walk up for");
            Assert.That(new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Single(skill => skill.name == "ring_of_frost").Category, Is.EqualTo(SkillCategory.Magic));
        }

        /// <summary>
        /// Meteor (Plan 07 M2): cast for five seconds, it falls on a target up to 7 away (Yura, 2026-12-28) and hurts everyone
        /// within 2 tiles. It starts only on a clear line, but is no shot, so no Eagle eye lengthens it.
        /// </summary>
        [Test]
        public void Meteor_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindSkill(new ContentId("meteor"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "meteor ships");
            ref var meteor = ref content.Skills[index];
            Assert.That((meteor.Target, meteor.AtLevel(1).Range, meteor.AreaRadius, meteor.MaxTargets, meteor.Kind, meteor.ImpactTicks, meteor.HitCount), Is.EqualTo((SkillTarget.Enemy, 7f, 2f, 0, SkillKind.Magic, 50, 1)));
            Assert.That((meteor.AtLevel(2).Range, meteor.AtLevel(3).Range), Is.EqualTo((7f, 7f)), "a raise reaches no farther");
            Assert.That((meteor.Weapons, meteor.EffectId.IsNone, meteor.IsShot, meteor.NeedsLine, meteor.IsAimed), Is.EqualTo((WeaponType.None, true, false, true, true)));
            AssertLevels(ref meteor, new[] { 0, 0, 0 }, new[] { 100, 100, 100 }, 100, 200, new[] { 1600, 1840, 2080 });
            Assert.That((NeedsOf(meteor.AtLevel(2).Needs), NeedsOf(meteor.AtLevel(3).Needs)), Is.EqualTo(((9, 400, true), (12, 1000, true))));
            Assert.That(new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Single(skill => skill.name == "meteor").Category, Is.EqualTo(SkillCategory.Magic));
        }

        /// <summary>
        /// Ice spikes (Plan 07 M2): learned with the Rare spellbook and cast for three seconds, a buff of 30 s that launches three spikes of half the magic
        /// attack, 0.3 s apart, each back after 3 s; a level makes them stronger.
        /// </summary>
        [Test]
        public void IceSpikes_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindSkill(new ContentId("ice_spikes"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "ice_spikes ships");
            ref var spikes = ref content.Skills[index];
            Assert.That((spikes.Target, spikes.Kind, spikes.ImpactTicks, spikes.Weapons, spikes.EffectId, spikes.EffectChancePermille), Is.EqualTo((SkillTarget.Self, SkillKind.Magic, 30, WeaponType.None, new ContentId("ice_spikes_fx"), 1000)));
            AssertLevels(ref spikes, new[] { 0, 0, 0 }, new[] { 100, 115, 130 }, 20, 600);
            Assert.That((NeedsOf(spikes.AtLevel(2).Needs), NeedsOf(spikes.AtLevel(3).Needs)), Is.EqualTo(((8, 400, true), (11, 1000, true))));
            AssertEffect(ref content, "ice_spikes_fx", false, 300);
            ref var spike = ref content.Skills[content.FindSkill(content.Effects[content.FindEffect(new ContentId("ice_spikes_fx"))].LaunchedSkillId)];
            Assert.That((spike.IsShot, spike.Kind, spike.HitCount, spike.HitIntervalTicks, spike.AreaRadius, spike.EffectId.IsNone), Is.EqualTo((true, SkillKind.Magic, 3, 3, 0f, true)));
            Assert.That((spike.AtLevel(1).Range, spike.AtLevel(1).MagicDamagePercent, spike.AtLevel(1).DamagePercent, spike.AtLevel(1).CooldownTicks), Is.EqualTo((5f, 50, 0, 30)));
            foreach (string classKey in new[] { "elemental_mage", "warrior" })
            {
                var learned = content.Classes[content.FindClass(new ContentId(classKey))].Learnable.ToArray();
                Assert.That(learned.Count(learnable => learnable.Needs.BookItemId == new ContentId("rare_spellbook")), Is.EqualTo(1), $"one book teaches skills of two classes, {classKey}'s too");
            }

            Assert.That(new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Single(skill => skill.name == "ice_spikes").Category, Is.EqualTo(SkillCategory.Buff));
        }

        /// <summary>
        /// The healer's first version (Yura, 2026-12-23; every number a placeholder): no starter class, the mage's stats with more
        /// health, it starts with the Wooden staff and the Cloth armor and with its auto-attack, the warrior's slash, off. It
        /// knows the Heal, the Resurrection (Resurrection_ShippedValues) and the Holy bolt from the hire, in this order, and
        /// uses them with any weapon or none (Yura, 2026-12-28); the heal grows with its magic attack and the bolt, much like the mage's Spark, costs no mana.
        /// </summary>
        [Test]
        public void HealerContent()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            int index = content.FindClass(new ContentId("healer"));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "healer ships");
            ref var healer = ref content.Classes[index];
            ref var mage = ref content.Classes[content.FindClass(new ContentId("elemental_mage"))];
            Assert.That((healer.IsStarter, healer.AutoAttacks), Is.EqualTo((false, false)));
            var (stats, growth) = (mage.BaseStats, mage.GrowthPerLevel);
            (stats.MaxHp, stats.Defense, stats.MagicDefense, growth.MaxHp) = (80, 55, 65, 8);
            Assert.That((healer.BaseStats, healer.GrowthPerLevel), Is.EqualTo((stats, growth)), "the rest is the mage's");
            Assert.That(healer.BodyRadius, Is.EqualTo(mage.BodyRadius));
            Assert.That(healer.BasicAttackSkillId, Is.EqualTo(new ContentId("slash")));
            Assert.That(healer.StartingGear.ToArray().Select(gear => gear.ItemId), Is.EquivalentTo(new[] { new ContentId("wooden_staff"), new ContentId("cloth_armor") }));
            Assert.That(healer.SkillIds.ToArray(), Is.EqualTo(new[] { new ContentId("slash"), new ContentId("heal"), new ContentId("resurrection"), new ContentId("holy_bolt") }));
            for (int i = 1; i < healer.SkillIds.Length; i++)
            {
                Assert.That(content.Skills[content.FindSkill(healer.SkillIds[i])].Weapons, Is.EqualTo(WeaponType.None), $"skill {i}");
            }

            ref var heal = ref content.Skills[content.FindSkill(new ContentId("heal"))];
            Assert.That((heal.Target, heal.AtLevel(1).Range, heal.Kind, heal.ImpactTicks, heal.MaxLevel, heal.EffectId.IsNone), Is.EqualTo((SkillTarget.Ally, 5f, SkillKind.Magic, 15, 3, true)));
            ref var bolt = ref content.Skills[content.FindSkill(new ContentId("holy_bolt"))];
            Assert.That((bolt.Target, bolt.AtLevel(1).Range, bolt.Kind, bolt.ImpactTicks, bolt.MaxLevel, bolt.EffectId.IsNone), Is.EqualTo((SkillTarget.Enemy, 5f, SkillKind.Magic, 10, 3, true)));
            Assert.That((bolt.ProjectileSpeed, bolt.AreaRadius, bolt.HitCount), Is.EqualTo((10f, 0f, 1)));
            var healPercents = new[] { 165, 200, 230 };
            for (int level = 1; level <= 3; level++)
            {
                ref var healing = ref heal.AtLevel(level);
                Assert.That((healing.HealMagicPercent, healing.HealPercent, healing.HealAmount), Is.EqualTo((healPercents[level - 1], 0, 0)), $"heal level {level}");
                Assert.That((healing.ManaCost, healing.CooldownTicks), Is.EqualTo((5, 30)), $"heal level {level}");
                ref var shot = ref bolt.AtLevel(level);
                Assert.That((shot.MagicDamagePercent, shot.DamagePercent, shot.ManaCost, shot.CooldownTicks), Is.EqualTo((60 + 10 * level, 0, 0, 15)), $"holy_bolt level {level}");
            }

            Assert.That((NeedsOf(heal.AtLevel(2).Needs), NeedsOf(heal.AtLevel(3).Needs)), Is.EqualTo(((4, 400, true), (7, 1000, true))));
            Assert.That((NeedsOf(bolt.AtLevel(2).Needs), NeedsOf(bolt.AtLevel(3).Needs)), Is.EqualTo(((3, 200, true), (6, 600, true))));
        }

        /// <summary>
        /// What the Cleric learns (Plan 07 M3; every number a placeholder): Renewal, which heals one ally by 35% of the magic attack
        /// every two seconds for twelve, any weapon in hand; Mending staff, which raises its heals with a one-handed staff; Mana transfer
        /// and Group heal, any weapon in hand too; Inner peace, which doubles what mana comes back by itself; the two blessings
        /// (GroupSkillContentTests); and the mage's Robe mastery.
        /// </summary>
        [Test]
        public void ClericLearned_ShippedValues()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            ref var cleric = ref content.Classes[content.FindClass(new ContentId("healer"))];
            Assert.That(cleric.Learnable.ToArray().Select(learnable => (learnable.SkillId, NeedsOf(learnable.Needs))), Is.EqualTo(new[]
            {
                (new ContentId("renewal"), (2, 300, true)),
                (new ContentId("mending_staff"), (2, 300, true)),
                (new ContentId("mana_transfer"), (2, 300, true)),
                (new ContentId("war_blessing"), (3, 500, true)),
                (new ContentId("robe_mastery"), (3, 500, true)),
                (new ContentId("guard_blessing"), (4, 500, true)),
                (new ContentId("inner_peace"), (4, 600, true)),
                (new ContentId("group_heal"), (5, 800, true)),
            }));

            ref var renewal = ref content.Skills[content.FindSkill(new ContentId("renewal"))];
            Assert.That((renewal.Target, renewal.Kind, renewal.ImpactTicks, renewal.MaxLevel, renewal.Weapons, renewal.EffectId, renewal.EffectChancePermille), Is.EqualTo((SkillTarget.Ally, SkillKind.Magic, 10, 3, WeaponType.None, new ContentId("renewal_fx"), 1000)));
            AssertLevels(ref renewal, new[] { 0, 0, 0 }, new[] { 100, 120, 140 }, mana: 5, cooldown: 30);
            for (int level = 1; level <= 3; level++)
            {
                Assert.That((renewal.AtLevel(level).Range, renewal.AtLevel(level).Heals), Is.EqualTo((5f, false)), $"level {level}");
            }

            Assert.That((NeedsOf(renewal.AtLevel(2).Needs), NeedsOf(renewal.AtLevel(3).Needs)), Is.EqualTo(((5, 400, true), (8, 1000, true))));
            ref var effect = ref content.Effects[content.FindEffect(renewal.EffectId)];
            Assert.That((effect.HitsHeal, effect.IsDebuff, effect.HitAttackPercent, effect.HitMagicAttackPercent, effect.HitIntervalTicks, effect.DurationTicks), Is.EqualTo((true, false, 0, 35, 20, 120)));

            ref var mending = ref content.Skills[content.FindSkill(new ContentId("mending_staff"))];
            Assert.That((mending.IsPassive, mending.MaxLevel, mending.Weapons, mending.Armors), Is.EqualTo((true, 1, WeaponType.OneHandedStaff, ArmorType.None)));
            Assert.That(mending.AtLevel(1).PassiveModifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(new[] { (StatType.HealDealt, 20, 0) }));

            ref var transfer = ref content.Skills[content.FindSkill(new ContentId("mana_transfer"))];
            Assert.That((transfer.Target, transfer.Kind, transfer.ImpactTicks, transfer.MaxLevel, transfer.Weapons, transfer.EffectId.IsNone, transfer.SkipsItsKnowers), Is.EqualTo((SkillTarget.Ally, SkillKind.Magic, 20, 3, WeaponType.None, true, true)));
            ref var groupHeal = ref content.Skills[content.FindSkill(new ContentId("group_heal"))];
            Assert.That((groupHeal.Target, groupHeal.Kind, groupHeal.ImpactTicks, groupHeal.MaxLevel, groupHeal.Weapons, groupHeal.EffectId.IsNone, groupHeal.LeastInNeed), Is.EqualTo((SkillTarget.Group, SkillKind.Magic, 30, 3, WeaponType.None, true, 2)));
            for (int level = 1; level <= 3; level++)
            {
                ref var gift = ref transfer.AtLevel(level);
                Assert.That((gift.ManaAmount, gift.ManaPercent, gift.ManaCost, gift.CooldownTicks, gift.Range), Is.EqualTo((10 + 10 * level, 0, 5 + 5 * level, 100, 5f)), $"mana_transfer level {level}");
                ref var healing = ref groupHeal.AtLevel(level);
                Assert.That((healing.HealMagicPercent, healing.HealPercent, healing.HealAmount, healing.ManaCost, healing.CooldownTicks, healing.Range), Is.EqualTo((120 + 30 * level, 0, 0, 12, 150, 6f)), $"group_heal level {level}");
            }

            Assert.That((NeedsOf(transfer.AtLevel(2).Needs), NeedsOf(transfer.AtLevel(3).Needs)), Is.EqualTo(((5, 400, true), (8, 1000, true))));
            Assert.That((NeedsOf(groupHeal.AtLevel(2).Needs), NeedsOf(groupHeal.AtLevel(3).Needs)), Is.EqualTo(((8, 400, true), (11, 1000, true))));

            ref var peace = ref content.Skills[content.FindSkill(new ContentId("inner_peace"))];
            Assert.That((peace.IsPassive, peace.MaxLevel, peace.Weapons, peace.Armors), Is.EqualTo((true, 1, WeaponType.None, ArmorType.None)));
            Assert.That(peace.AtLevel(1).PassiveModifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(new[] { (StatType.ManaRegen, 0, 100) }));
        }

        /// <summary>There are only staves (Yura, 2026-12-28): nothing shipped is a wand, needs one or speaks of one, and a saved one is a Wooden staff.</summary>
        [Test]
        public void ShippedContent_NoWand()
        {
            const int wand = 1024;
            var assets = new ShippedContent().LoadCatalog().Assets;
            var texts = assets.Select(asset => (asset.name, Text: asset switch
            {
                ItemAsset item => $"{item.DisplayName} {item.Description}",
                SkillAsset skill => $"{skill.DisplayName} {skill.Description}",
                EffectAsset effect => $"{effect.DisplayName} {effect.Description}",
                _ => string.Empty,
            }));
            Assert.That(texts.Where(asset => Regex.IsMatch($"{asset.name.Replace('_', ' ')} {asset.Text}", @"\bwands?\b", RegexOptions.IgnoreCase)).Select(asset => asset.name), Is.Empty);
            Assert.That(assets.OfType<ItemAsset>().Where(item => ((int)item.Weapon & wand) != 0).Select(item => item.name), Is.Empty);
            Assert.That(assets.OfType<SkillAsset>().Where(skill => ((int)skill.Weapons & wand) != 0).Select(skill => skill.name), Is.Empty);

            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            Assert.That(content.CurrentItem(new ContentId("wooden_wand")), Is.EqualTo(new ContentId("wooden_staff")));
        }

        /// <summary>
        /// The upgrade passives (Yura, 2026-12-23; placeholder needs): the warrior's Second spin gives Blade storm one more
        /// hit, the archer's Bursting shot gives Power shot, which has no area of its own, a tile of it, and the mage's Ignite sets
        /// everyone Fireball hits on fire. Each also gives a small bonus of its own, has one level, needs no gear and is learned
        /// for gold.
        /// </summary>
        [Test]
        public void ShippedUpgrades()
        {
            using var blob = BuildShipped();
            ref var content = ref blob.Value;
            var expected = new (string Key, string Class, string Upgraded, int Hits, float Area, ContentId Effect, (StatType, int, int)[] Bonus, int Level, int Gold)[]
            {
                ("second_spin", "warrior", "blade_storm", 1, 0f, default, new[] { (StatType.Attack, 1, 0) }, 8, 1500),
                ("bursting_shot", "archer", "power_shot", 0, 1f, default, new[] { (StatType.BasicCritChance, 20, 0), (StatType.PhysicalCritChance, 20, 0), (StatType.MagicCritChance, 20, 0) }, 6, 1000),
                ("ignite", "elemental_mage", "fireball", 0, 0f, new ContentId("burning"), new[] { (StatType.MagicCritChance, 20, 0) }, 4, 600),
            };
            foreach (var (key, classKey, upgraded, hits, area, effect, bonus, level, gold) in expected)
            {
                int index = content.FindSkill(new ContentId(key));
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{key} ships");
                ref var skill = ref content.Skills[index];
                Assert.That((skill.IsPassive, skill.MaxLevel, skill.Weapons, skill.Armors, skill.ChangesStats), Is.EqualTo((true, 1, WeaponType.None, ArmorType.None, true)), key);
                Assert.That(skill.AtLevel(1).PassiveModifiers.ToArray().Select(modifier => (modifier.Stat, modifier.Flat, modifier.Percent)), Is.EqualTo(bonus), key);
                Assert.That((skill.UpgradedSkillId, skill.ExtraHits, skill.ExtraAreaRadius, skill.ExtraEffectId, skill.EffectChancePermille), Is.EqualTo((new ContentId(upgraded), hits, area, effect, 1000)), key);
                ref var characterClass = ref content.Classes[content.FindClass(new ContentId(classKey))];
                int learnable = characterClass.FindLearnable(skill.Id);
                Assert.That(learnable, Is.GreaterThanOrEqualTo(0), $"the {classKey} learns {key}");
                Assert.That(NeedsOf(characterClass.Learnable[learnable].Needs), Is.EqualTo((level, gold, true)), key);
            }

            Assert.That(content.Skills[content.FindSkill(new ContentId("power_shot"))].AreaRadius, Is.Zero, "no area of its own");
            ref var burning = ref content.Effects[content.FindEffect(new ContentId("burning"))];
            Assert.That((burning.IsDebuff, burning.HitAttackPercent, burning.HitMagicAttackPercent, burning.HitIntervalTicks, burning.DurationTicks), Is.EqualTo((true, 0, 20, 10, 50)));
            Assert.That((burning.Modifiers.Length, burning.IsTaunt, burning.IsStun), Is.EqualTo((0, false, false)));
            Assert.That(Enumerable.Range(0, content.Skills.Length).Count(i => !blob.Value.Skills[i].UpgradedSkillId.IsNone), Is.EqualTo(expected.Length), "no other upgrade ships");
        }

        [Test]
        public void EquipmentFit_IsMain()
        {
            var fit = default(EquipmentFit);
            Assert.That(fit.IsMain(EquipmentType.OneHandedWeapon), Is.True);
            Assert.That(fit.IsMain(EquipmentType.TwoHandedWeapon), Is.True);
            Assert.That(fit.IsMain(EquipmentType.Shield), Is.True);
            Assert.That(fit.IsMain(EquipmentType.Helmet), Is.True);
            Assert.That(fit.IsMain(EquipmentType.Armor), Is.True);
            Assert.That(fit.IsMain(EquipmentType.Gloves), Is.True);
            Assert.That(fit.IsMain(EquipmentType.Boots), Is.True);
            Assert.That(fit.IsMain(EquipmentType.Cloak), Is.True);
            Assert.That(fit.IsMain(EquipmentType.Ring), Is.False);
            Assert.That(fit.IsMain(EquipmentType.Earring), Is.False);
            Assert.That(fit.IsMain(EquipmentType.Necklace), Is.False);
            Assert.That(fit.IsMain(EquipmentType.None), Is.False);
        }

        /// <summary>Each level's physical percent and effect power; the mana and the cooldown are the same on every level.</summary>
        private void AssertLevels(ref SkillBlob skill, int[] damagePercents, int[] effectPowers, int mana, int cooldown, int[]? magicPercents = null)
        {
            Assert.That(skill.MaxLevel, Is.EqualTo(damagePercents.Length));
            for (int level = 1; level <= skill.MaxLevel; level++)
            {
                ref var values = ref skill.AtLevel(level);
                Assert.That((values.DamagePercent, values.MagicDamagePercent, values.EffectPowerPercent), Is.EqualTo((damagePercents[level - 1], magicPercents?[level - 1] ?? 0, effectPowers[level - 1])), $"level {level}");
                Assert.That((values.ManaCost, values.CooldownTicks), Is.EqualTo((mana, cooldown)), $"level {level}");
            }
        }

        private void AssertEffect(ref ContentBlob content, string key, bool isDebuff, int ticks, params (StatType Stat, int Flat, int Percent)[] modifiers)
        {
            ref var effect = ref content.Effects[content.FindEffect(new ContentId(key))];
            Assert.That((effect.IsDebuff, effect.DurationTicks, effect.GroupId.IsNone, effect.HasHits), Is.EqualTo((isDebuff, ticks, true, false)), key);
            Assert.That(effect.Modifiers.ToArray().Select(given => (given.Stat, given.Flat, given.Percent)), Is.EqualTo(modifiers), key);
        }

        private (int Level, int GoldCost, bool HasNoBook) NeedsOf(SkillNeedsBlob needs)
        {
            return (needs.Level, needs.GoldCost, needs.BookItemId.IsNone);
        }

        private int ItemIndex(ref ContentBlob content, string key)
        {
            int index = content.FindItem(new ContentId(key));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{key} ships");
            return index;
        }

        private int SkillIndex(ref ContentBlob content, string key)
        {
            int index = content.FindSkill(new ContentId(key));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{key} ships");
            return index;
        }

        private int FlatOf(ref ItemBlob item, StatType stat)
        {
            int flat = 0;
            for (int i = 0; i < item.Modifiers.Length; i++)
            {
                flat += item.Modifiers[i].Stat == stat ? item.Modifiers[i].Flat : 0;
            }

            return flat;
        }

        /// <summary>How many of a step's modifiers raise their stat (a positive flat or percent part).</summary>
        private int PositiveModifiers(ref SetStepBlob step)
        {
            int count = 0;
            for (int i = 0; i < step.Modifiers.Length; i++)
            {
                count += step.Modifiers[i].Flat > 0 || step.Modifiers[i].Percent > 0 ? 1 : 0;
            }

            return count;
        }

        /// <summary>A step's flat and percent parts summed over its modifiers: a rough size to compare steps by.</summary>
        private int Total(ref SetStepBlob step)
        {
            int total = 0;
            for (int i = 0; i < step.Modifiers.Length; i++)
            {
                total += step.Modifiers[i].Flat + step.Modifiers[i].Percent;
            }

            return total;
        }

        /// <summary>
        /// A shipped ring or necklace, priced as copper_ring and sold by the general store: a warrior's stats (its base stats neutral) without it
        /// and with it on, under the tests' stat rules (no regeneration of its own).
        /// </summary>
        private (StatBlock Before, StatBlock Worn) WearShipped(string key, EquipmentType type, int slot)
        {
            var definitions = new ShippedContent().CreateNeutral();
            var item = definitions.Items.Find(definition => definition.Key == key);
            Assert.That(item, Is.Not.Null, $"{key} ships");
            Assert.That((item.Kind, item.Equipment, item.Price, item.Rank), Is.EqualTo((ItemKind.Equipment, type, 800, 0)));
            Assert.That(definitions.Shops.Find(shop => shop.Key == "general_store").Items, Does.Contain(key), "the general store sells it");
            using var sim = new SimTestWorld(definitions, decisions: false);
            var hero = sim.Hire("a", "warrior");
            sim.Tick();
            var before = sim.EntityManager.StatsInPoints(hero);

            sim.Equip(hero, key, slot);
            sim.Tick();

            return (before, sim.EntityManager.StatsInPoints(hero));
        }

        private BlobAssetReference<ContentBlob> BuildShipped()
        {
            var catalog = new ShippedContent().LoadCatalog().Assets;
            return new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(catalog));
        }

        private ClassDefinition Class(ContentDefinitions definitions, string key)
        {
            return definitions.Classes.Find(characterClass => characterClass.Key == key);
        }

        private IEnumerable<(string Item, int ChancePermille, int Min, int Max)> LootEntriesOf(ContentDefinitions content, string enemy)
        {
            var table = content.LootTables.Find(loot => loot.Key == content.Enemies.Find(definition => definition.Key == enemy).LootTable);
            return table.Entries.Select(entry => (entry.Item, entry.ChancePermille, entry.Min, entry.Max));
        }

        /// <summary>The loot tables that drop an item, by an entry or in a roll.</summary>
        private IEnumerable<string> TablesWith(ContentDefinitions content, string item)
        {
            return content.LootTables.Where(table => table.Entries.Exists(entry => entry.Item == item) || table.Rolls.Exists(roll => roll.Items.Contains(item))).Select(table => table.Key);
        }

        private ItemDefinition Item(ContentDefinitions definitions, string key)
        {
            return definitions.Items.Find(item => item.Key == key);
        }

        /// <summary>The slots a class's starting gear takes, in the list's order.</summary>
        private int[] StartingSlots(ContentDefinitions definitions, string classKey)
        {
            using var blob = new ContentBlobBuilder().Build(definitions);
            return blob.Value.Classes[blob.Value.FindClass(new ContentId(classKey))].StartingGear.ToArray().Select(gear => gear.Slot).ToArray();
        }

        private void AssertBuildThrows(ContentDefinitions definitions, string key)
        {
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(key));
        }
    }
}
