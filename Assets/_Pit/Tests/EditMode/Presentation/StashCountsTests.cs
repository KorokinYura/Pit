using NUnit.Framework;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    public sealed class StashCountsTests
    {
        private readonly ContentId _potion = new ContentId("heal_potion");
        private SimTestWorld _sim = null!;
        private StashCounts _counts = null!;
        private ItemContainerRef _stash;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimTestWorld();
            _sim.Tick();
            _counts = new StashCounts(_sim.World);
            _stash = _sim.InventoryOf(_sim.Stash);
        }

        [TearDown]
        public void TearDown()
        {
            _sim.Dispose();
        }

        [Test]
        public void Of_FollowsTheStash_WritesWithAndWithoutATick()
        {
            Assert.That(_counts.Of(_potion), Is.EqualTo(0));
            _sim.Put(_stash, 0, "heal_potion", 2);
            Assert.That(_counts.Of(_potion), Is.EqualTo(2));
            _sim.Put(_stash, 0, "heal_potion", 5);
            Assert.That(_counts.Of(_potion), Is.EqualTo(5), "a second write with no tick between");

            _sim.Tick();
            Assert.That(_counts.Of(_potion), Is.EqualTo(5));
            _sim.Put(_stash, 1, "heal_potion", 3);
            Assert.That(_counts.Of(_potion), Is.EqualTo(8), "a write after a tick");

            var hero = _sim.Hire("Bran", "warrior");
            _sim.Tick();
            Assert.That(_counts.Of(_potion), Is.EqualTo(8));
            _sim.MoveItem(_stash, 0, _sim.InventoryOf(hero), 0);
            Assert.That(_counts.Of(_potion), Is.EqualTo(3), "a system's write");
        }

        /// <summary>A count read in the world's current version, then a write outside the systems in it, then a tick.</summary>
        [Test]
        public void Of_WriteAfterAReadInTheSameVersion_SeenAfterTheTick()
        {
            _sim.Put(_stash, 0, "heal_potion", 2);
            Assert.That(_counts.Of(_potion), Is.EqualTo(2));
            _sim.Put(_stash, 1, "heal_potion", 3);

            _sim.Tick();

            Assert.That(_counts.Of(_potion), Is.EqualTo(5));
            uint version = _counts.Version;
            Assert.That(_counts.Version, Is.EqualTo(version), "kept once the version is no longer the world's current one");
        }

        [Test]
        public void Of_Unchanged_AllocatesNothing()
        {
            _sim.Put(_stash, 0, "heal_potion", 2);
            _sim.Tick();
            _counts.Of(_potion);

            Assert.That(() => { _counts.Of(_potion); }, Is.Not.AllocatingGCMemory());
            Assert.That(_counts.Of(_potion), Is.EqualTo(2));
        }

        /// <summary>The forge makes its rows again only when the counts were made again (decision 44).</summary>
        [Test]
        public void Version_MovesOnlyWhenTheStashChanged()
        {
            _sim.Put(_stash, 0, "heal_potion", 2);
            _sim.Tick();
            uint version = _counts.Version;
            _counts.Of(_potion);

            _sim.Tick();
            Assert.That(_counts.Version, Is.EqualTo(version), "a tick that wrote nothing");
            Assert.That(() => { _ = _counts.Version; }, Is.Not.AllocatingGCMemory());

            _sim.Put(_stash, 1, "heal_potion", 3);
            _sim.Tick();
            Assert.That(_counts.Version, Is.Not.EqualTo(version), "the stash changed");
            Assert.That(_counts.Of(_potion), Is.EqualTo(5));
        }
    }
}
