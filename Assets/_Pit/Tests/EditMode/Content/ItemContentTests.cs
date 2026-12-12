using System;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Pit.Tests.Support;

namespace Pit.Tests.Content
{
    public sealed class ItemContentTests
    {
        [Test]
        public void Build_EquipmentKeepsTypeRankAndTaggedModifiers()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var sword = ref blob.Value.Items[blob.Value.FindItem(new ContentId("iron_sword"))];
            Assert.That(sword.Equipment, Is.EqualTo(EquipmentType.OneHandedWeapon));
            Assert.That(sword.Rank, Is.EqualTo(1));
            Assert.That(sword.Modifiers.Length, Is.EqualTo(1));
            Assert.That(sword.Modifiers[0].Stat, Is.EqualTo(StatType.Attack));
            Assert.That(sword.Modifiers[0].Flat, Is.EqualTo(6));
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

        /// <summary>No class starts with Dual wield, so no starting gear puts a weapon into the off hand.</summary>
        [Test]
        public void Content_StartingGearTwoWeapons_Refused()
        {
            var definitions = new TestContent().Create();
            Class(definitions, "warrior").StartingGear.AddRange(new[] { "rusty_sword", "rusty_sword" });

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>()
                .With.Message.StartsWith("Class 'warrior' starts with a weapon in the off hand, but no class starts with Dual wield."));
        }

        [Test]
        public void Content_AllowsDualWieldOnActiveSkill_Refused()
        {
            var definitions = new TestContent().Create();
            definitions.Skills.Add(new SkillDefinition { Key = "twin_strike", Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 10, DamagePercent = 100, AllowsDualWield = true });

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
                definitions.Items.Add(new ItemDefinition { Key = "club", Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.TwoHandedWeapon, Price = 100 });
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

        /// <summary>The wolf drops its pelt: a stackable, sellable resource, the wolf's own trophy.</summary>
        [Test]
        public void ShippedWolfPelt_SellableResourceInTheWolfLoot()
        {
            var catalog = new ShippedContent().LoadCatalog().Assets;
            using var blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(catalog));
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

        private ClassDefinition Class(ContentDefinitions definitions, string key)
        {
            return definitions.Classes.Find(characterClass => characterClass.Key == key);
        }

        private ItemDefinition Item(ContentDefinitions definitions, string key)
        {
            return definitions.Items.Find(item => item.Key == key);
        }

        private void AssertBuildThrows(ContentDefinitions definitions, string key)
        {
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(key));
        }
    }
}
