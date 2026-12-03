using System;
using NUnit.Framework;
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
            Assert.That(fit.IsMain(EquipmentType.Ring), Is.False);
            Assert.That(fit.IsMain(EquipmentType.Earring), Is.False);
            Assert.That(fit.IsMain(EquipmentType.Necklace), Is.False);
            Assert.That(fit.IsMain(EquipmentType.None), Is.False);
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
