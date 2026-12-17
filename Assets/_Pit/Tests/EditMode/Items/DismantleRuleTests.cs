using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Items
{
    /// <summary>The one rule of dismantling, asked by the dismantle deal system and the forge's Dismantle page.</summary>
    public sealed class DismantleRuleTests
    {
        [Test]
        public void CrystalsOf_NotEnhanceableOrZeroYieldOrNoCrystalItem_Zero_EnhancementAddsNothing()
        {
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "great_axe").Price = 499;
            using var sim = new SimTestWorld(content, ticks: 1);
            var economy = sim.GetSingleton<EconomyRules>();
            var rule = Rule(sim, economy);

            Assert.That(rule.CrystalsOf(new ContentId("iron_sword")), Is.EqualTo(3), "an enhanceable item: its price / CrystalValue");
            Assert.That(rule.CrystalsOf(new ContentId("rusty_sword")), Is.Zero, "the starting rank can't be enhanced");
            Assert.That(rule.CrystalsOf(new ContentId("copper_ring")), Is.Zero, "not enhanceable");
            Assert.That(rule.CrystalsOf(new ContentId("rat_tail")), Is.Zero, "a trophy");
            Assert.That(rule.CrystalsOf(new ContentId("great_axe")), Is.Zero, "a yield of 0");
            Assert.That(rule.CrystalsOf(new ContentId("missing_item")), Is.Zero, "not in the content");
            Assert.That(rule.CrystalsOf(default), Is.Zero, "no item");

            economy.CrystalItemId = default;
            Assert.That(Rule(sim, economy).CrystalsOf(new ContentId("iron_sword")), Is.Zero, "no crystal item");
            economy.CrystalItemId = new ContentId("missing_crystal");
            Assert.That(Rule(sim, economy).CrystalsOf(new ContentId("iron_sword")), Is.Zero, "a crystal item the content lacks");

            // An enhanced copy asks by its kind: its level adds nothing.
            var enhanced = new ItemStack { ItemId = new ContentId("iron_sword"), Count = 1, Instance = EnhancedInstance(sim, "iron_sword", 4) };
            Assert.That(rule.Check(enhanced), Is.EqualTo(DismantleCheck.Allowed));
            Assert.That(rule.CrystalsOf(enhanced.ItemId), Is.EqualTo(3));
        }

        [Test]
        public void Check_ItemFirst_ThenLock()
        {
            using var sim = new SimTestWorld(ticks: 1);
            var rule = Rule(sim, sim.GetSingleton<EconomyRules>());

            Assert.That(rule.Check(Stack("iron_sword", false)), Is.EqualTo(DismantleCheck.Allowed));
            Assert.That(rule.Check(Stack("iron_sword", true)), Is.EqualTo(DismantleCheck.Locked));
            Assert.That(rule.Check(Stack("rusty_sword", true)), Is.EqualTo(DismantleCheck.NotDismantlable), "the item before the lock");
            Assert.That(rule.Check(Stack("rat_tail", false)), Is.EqualTo(DismantleCheck.NotDismantlable));
            Assert.That(rule.Check(default), Is.EqualTo(DismantleCheck.NotDismantlable), "an empty slot");
            Assert.That((ItemRefusals.Locked, ItemRefusals.NotDismantlable), Is.EqualTo(("Locked items can't be dismantled.", "This item can't be dismantled.")));
        }

        private DismantleRule Rule(SimTestWorld sim, EconomyRules economy)
        {
            return new DismantleRule(sim.GetSingleton<ContentDatabase>().Blob, economy);
        }

        private ItemStack Stack(string itemKey, bool isLocked)
        {
            return new ItemStack { ItemId = new ContentId(itemKey), Count = 1, IsLocked = isLocked };
        }

        private Entity EnhancedInstance(SimTestWorld sim, string itemKey, int level)
        {
            var instance = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(instance, new ItemInstance { ItemId = new ContentId(itemKey) });
            sim.EntityManager.AddComponentData(instance, new Enhancement { Level = level });
            return instance;
        }
    }
}
