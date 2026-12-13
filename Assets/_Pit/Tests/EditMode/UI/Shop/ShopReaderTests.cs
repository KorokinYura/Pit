using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Tests.Support;
using Pit.UI.Shop;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI.Shop
{
    /// <summary>When the shop's reader reads the goods and the rules again: whenever what the window prices with changed.</summary>
    public sealed class ShopReaderTests
    {
        private InventoryStage _stage = null!;
        private ShopReader _reader = null!;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage();
            try
            {
                _stage.Tick();
                _reader = new ShopReader(Sim.World, _stage.Panel.Assets);
                _reader.ReadGoods();
            }
            catch
            {
                _stage.Dispose();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void ReadGoods_NothingChanged_SnapshotKept()
        {
            uint version = _reader.Snapshot.Version;

            _reader.ReadGoods();

            Assert.That(_reader.Snapshot.Version, Is.EqualTo(version));
        }

        /// <summary>Decision 18: the goods as slots without headers, main-slot gear by rank from the lowest, then the rest; each keeps its rank for the tooltip.</summary>
        [Test]
        public void ReadGoods_ByRankThenOther_NoHeaders_RankKept()
        {
            var goods = _reader.Snapshot.Value.Goods;

            Assert.That(goods.Select(good => good.Item), Is.EqualTo(new[] { "rusty_sword", "wooden_shield", "leather_cap", "iron_sword", "iron_helmet", "rage_potion", "weapon_scroll", "stable_weapon_scroll", "armor_scroll", "rare_spellbook" }.Select(key => new ContentId(key))));
            Assert.That(goods.Select(good => (good.HasRank, good.Rank)).Take(6), Is.EqualTo(new[] { (true, 0), (true, 0), (true, 0), (true, 1), (true, 1), (false, 0) }));
            var potion = goods.Single(good => good.Item == new ContentId("rage_potion"));
            Assert.That((potion.Price, potion.StackSize), Is.EqualTo((50, 20)));
            Assert.That(_reader.Snapshot.Value.Sells(new ContentId("iron_sword")), Is.True);
            Assert.That(_reader.Snapshot.Value.Sells(new ContentId("rat_tail")), Is.False, "the shop doesn't sell it");
        }

        /// <summary>Decision 17: the deals' kept answers, read every frame into the snapshot, with no allocation and no new version.</summary>
        [Test]
        public void ReadAnswers_KeptAnswers_EveryFrame_NoAllocation()
        {
            Sim.Put(Sim.InventoryOf(Sim.Stash), 0, "rat_tail", 3);
            ulong deal = Sim.SellDeal((0, "rat_tail", 5));
            Sim.Tick();
            uint version = _reader.Snapshot.Version;

            _reader.ReadAnswers();

            var answer = _reader.Snapshot.Value.Answers.Sell;
            Assert.That((answer.DealId, answer.IsDone), Is.EqualTo((deal, false)));
            Assert.That(answer.Reason.ToString(), Is.EqualTo("Invalid item count."));
            Assert.That(_reader.Snapshot.Version, Is.EqualTo(version));
            Assert.That(() => _reader.ReadAnswers(), Is.Not.AllocatingGCMemory());
        }

        /// <summary>Every field of the rules, so a price formula that comes to read one is never drawn with its old value.</summary>
        [Test]
        public void ReadGoods_AnyRulesFieldChanged_ReadsAgain()
        {
            foreach (var field in typeof(EconomyRules).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                uint version = _reader.Snapshot.Version;
                object rules = Sim.GetSingleton<EconomyRules>();
                field.SetValue(rules, Changed(field.GetValue(rules)));
                Sim.SetSingleton((EconomyRules)rules);

                _reader.ReadGoods();

                Assert.That(_reader.Snapshot.Version, Is.Not.EqualTo(version), field.Name);
                Assert.That(field.GetValue(_reader.Snapshot.Value.Rules), Is.EqualTo(field.GetValue(rules)), field.Name);
            }
        }

        /// <summary>A content whose blob is replaced on the same entity (no structural change) is read again, as StashCounts does.</summary>
        [Test]
        public void ReadGoods_ContentBlobReplacedInPlace_ReadsAgain()
        {
            var sword = new ContentId("rusty_sword");
            var definitions = new TestContent().Create();
            definitions.Items.Find(item => item.Key == "rusty_sword").Price = 777;
            var old = Sim.GetSingleton<ContentDatabase>();
            using var blob = new ContentBlobBuilder().Build(definitions);
            Sim.SetSingleton(new ContentDatabase { Blob = blob });
            try
            {
                _reader.ReadGoods();

                Assert.That(_reader.Snapshot.Value.TryGetPrice(sword, out var price), Is.True);
                Assert.That(price.Price, Is.EqualTo(777));
            }
            finally
            {
                // The test blob is disposed before the world; nothing may read it after this test.
                Sim.SetSingleton(old);
            }
        }

        private object Changed(object value)
        {
            switch (value)
            {
                case int number:
                    return number + 1;
                case long number:
                    return number + 1;
                case ContentId id:
                    return new ContentId(id.Value + 1);
                default:
                    Assert.Fail($"A rules field of type {value.GetType().Name}: teach this test to change it.");
                    return value;
            }
        }
    }
}
