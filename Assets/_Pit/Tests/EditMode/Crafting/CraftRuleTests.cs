using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Crafting
{
    /// <summary>
    /// The one rule of how many runs of a recipe the items allow and which ingredient is short, asked by CraftItemSystem
    /// and by the forge window's read; there is always room here (CraftRoomTests has the room). long_sword takes 1 long
    /// sword blade, 3 iron ore, 2 coal and 10 crystals.
    /// </summary>
    public sealed class CraftRuleTests
    {
        private BlobAssetReference<ContentBlob> _content;

        [SetUp]
        public void SetUp()
        {
            _content = new ContentBlobBuilder().Build(new TestContent().Create());
        }

        [TearDown]
        public void TearDown()
        {
            _content.Dispose();
        }

        [Test]
        public void RunsOf_IsTheLeastOverTheIngredients()
        {
            var rule = new CraftRule<Counts>(Of(("long_sword_blade", 5), ("iron_ore", 7), ("coal", 9), ("crystal", 50)));

            Assert.That(rule.RunsOf(ref Sword()), Is.EqualTo(2), "the iron ore's");
        }

        [Test]
        public void FirstShort_InTheRecipesOrder_NoneWhenEnough()
        {
            var rule = new CraftRule<Counts>(Of(("long_sword_blade", 2), ("iron_ore", 5), ("coal", 3), ("crystal", 20)));

            Assert.That(rule.FirstShort(ref Sword(), 1), Is.EqualTo(default(ContentId)), "one run");
            Assert.That(rule.FirstShort(ref Sword(), 2), Is.EqualTo(new ContentId("iron_ore")), "iron ore before coal");
            Assert.That(rule.FirstShort(ref Sword(), 3), Is.EqualTo(new ContentId("long_sword_blade")));
        }

        [Test]
        public void Nothing_ZeroRuns_FirstIngredientShort()
        {
            var rule = new CraftRule<Counts>(Of());

            Assert.That(rule.RunsOf(ref Sword()), Is.Zero);
            Assert.That(rule.FirstShort(ref Sword(), 1), Is.EqualTo(new ContentId("long_sword_blade")));
        }

        [Test]
        public void HugeTimes_NoOverflow_Short()
        {
            var rule = new CraftRule<Counts>(Of(("long_sword_blade", int.MaxValue), ("iron_ore", int.MaxValue), ("coal", int.MaxValue), ("crystal", int.MaxValue)));

            Assert.That(rule.FirstShort(ref Sword(), int.MaxValue), Is.EqualTo(new ContentId("iron_ore")));
        }

        private ref RecipeBlob Sword()
        {
            return ref _content.Value.Recipes[_content.Value.FindRecipe(new ContentId("long_sword"))];
        }

        private Counts Of(params (string Item, int Count)[] items)
        {
            var counts = new Counts();
            foreach (var (item, count) in items)
            {
                counts.Items[new ContentId(item)] = count;
            }

            return counts;
        }

        private sealed class Counts : IItemCounts
        {
            public Dictionary<ContentId, int> Items { get; } = new Dictionary<ContentId, int>();

            public int CountOf(ContentId item)
            {
                return Items.TryGetValue(item, out int count) ? count : 0;
            }

            public int CountEmptied(ContentId item, int count)
            {
                return 0;
            }

            public int CalculateCapacity(ContentId item, int freedSlots, int takenCount)
            {
                return int.MaxValue;
            }
        }
    }
}
