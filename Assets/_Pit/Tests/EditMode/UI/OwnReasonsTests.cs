using NUnit.Framework;
using Pit.Sim.Crafting;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.UI.Common;

namespace Pit.Tests.UI
{
    /// <summary>A window says only its own system's words among the tick's rejections: the newest of them.</summary>
    public sealed class OwnReasonsTests
    {
        [Test]
        public void NewestIn_NewestOwnWord_OthersSkipped()
        {
            var own = new OwnReasons(QuestRefusals.LogFull, QuestRefusals.NotFinished);

            string? newest = own.NewestIn(new[] { QuestRefusals.NotFinished, QuestRefusals.LogFull, ItemRefusals.DeadCharacter });

            Assert.That(newest, Is.EqualTo(QuestRefusals.LogFull));
        }

        [Test]
        public void NewestIn_NoOwnWord_Null()
        {
            var own = new OwnReasons(CraftRefusals.NotEnough);

            Assert.That(own.NewestIn(new[] { ItemRefusals.DeadCharacter, ShopRefusals.NoGold }), Is.Null);
            Assert.That(own.NewestIn(new string[0]), Is.Null);
        }

        [Test]
        public void Has_OnlyItsWords()
        {
            var own = new OwnReasons(ItemRefusals.Locked, ShopRefusals.Empty);

            Assert.That(own.Has(ItemRefusals.Locked), Is.True);
            Assert.That(own.Has(ShopRefusals.Empty), Is.True);
            Assert.That(own.Has(ShopRefusals.NoGold), Is.False);
            Assert.That(own.Has(""), Is.False);
        }
    }
}
