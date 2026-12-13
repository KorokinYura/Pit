using System.Reflection;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Tests.Support;
using Pit.UI.Shop;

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
