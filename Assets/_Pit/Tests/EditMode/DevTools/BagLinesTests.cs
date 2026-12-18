using NUnit.Framework;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.DevTools
{
    /// <summary>The Debug window's lines of a bag (decision 78): a line for each filled slot, read again only when the bag may have changed.</summary>
    public sealed class BagLinesTests
    {
        private World _world = null!;
        private ContentAssetIndex _assets = null!;
        private BagLines _bag = null!;
        private Entity _owner;

        [SetUp]
        public void SetUp()
        {
            _world = new World("Bag");
            _assets = new ContentAssetIndex(new ShippedContent().LoadCatalog());
            _bag = new BagLines(_world, _assets);
            _owner = CreateBag(6);
        }

        [TearDown]
        public void TearDown()
        {
            _world.Dispose();
        }

        [Test]
        public void Read_LineForEachFilledSlot_InSlotOrder_LockedSaysSo()
        {
            Put(_owner, 4, "iron_ore", 120);
            Put(_owner, 1, "iron_sword", 1, isLocked: true);
            _bag.Read(_owner);

            Assert.That(_bag.Lines, Is.EqualTo(new[] { $"{Name("iron_sword")} \u00d71 (locked)", $"{Name("iron_ore")} \u00d7120" }));
        }

        /// <summary>
        /// A bag whose change version stands is not read: the test writes past the version, through a buffer it got before,
        /// and the write stays unseen until one that moves the version.
        /// </summary>
        [Test]
        public void Read_VersionUnmoved_BagNotRead()
        {
            var slots = _world.EntityManager.GetBuffer<InventorySlot>(_owner);
            slots[0] = new InventorySlot { ItemId = new ContentId("iron_ore"), Count = 1 };
            NextVersion();
            _bag.Read(_owner);
            uint version = _bag.Version;

            slots[0] = new InventorySlot { ItemId = new ContentId("iron_ore"), Count = 2 };
            Assert.That(() => _bag.Read(_owner), Is.Not.AllocatingGCMemory());
            Assert.That((_bag.Lines[0], _bag.Version), Is.EqualTo(($"{Name("iron_ore")} \u00d71", version)), "not read");

            Put(_owner, 1, "iron_sword", 1);
            _bag.Read(_owner);
            Assert.That(_bag.Lines, Is.EqualTo(new[] { $"{Name("iron_ore")} \u00d72", $"{Name("iron_sword")} \u00d71" }));
            Assert.That(_bag.Version, Is.Not.EqualTo(version));
        }

        /// <summary>A later write outside the systems keeps the world's current version, so a read made at it isn't the last word.</summary>
        [Test]
        public void Read_SecondWriteInOneVersion_NotMissed()
        {
            Put(_owner, 0, "iron_ore", 1);
            _bag.Read(_owner);
            Put(_owner, 0, "iron_ore", 2);
            _bag.Read(_owner);

            Assert.That(_bag.Lines, Is.EqualTo(new[] { $"{Name("iron_ore")} \u00d72" }));
        }

        /// <summary>Only a changed slot's line is written anew; a read that finds nothing new keeps the version.</summary>
        [Test]
        public void Read_OnlyChangedLinesWritten_VersionFollowsTheLines()
        {
            Put(_owner, 0, "iron_ore", 1);
            Put(_owner, 1, "iron_sword", 1);
            _bag.Read(_owner);
            string first = _bag.Lines[0];
            string second = _bag.Lines[1];
            uint version = _bag.Version;

            NextVersion();
            Put(_owner, 1, "iron_sword", 1);
            _bag.Read(_owner);
            Assert.That(_bag.Version, Is.EqualTo(version), "written, the same");
            Put(_owner, 1, "iron_sword", 1, isLocked: true);
            _bag.Read(_owner);
            Assert.That(_bag.Lines[0], Is.SameAs(first));
            Assert.That(_bag.Lines[1], Is.EqualTo(second + " (locked)"));
            Assert.That(_bag.Version, Is.Not.EqualTo(version));
        }

        [Test]
        public void Read_AnotherOwner_ThenNobody()
        {
            var other = CreateBag(3);
            Put(_owner, 0, "iron_ore", 1);
            Put(other, 2, "rat_tail", 3);
            NextVersion();
            _bag.Read(_owner);
            _bag.Read(other);
            Assert.That(_bag.Lines, Is.EqualTo(new[] { $"{Name("rat_tail")} \u00d73" }));

            uint version = _bag.Version;
            _bag.Read(Entity.Null);
            Assert.That(_bag.Lines, Is.Empty);
            Assert.That(_bag.Version, Is.Not.EqualTo(version));
            _bag.Read(other);
            Assert.That(_bag.Lines, Has.Count.EqualTo(1), "read anew");
        }

        private Entity CreateBag(int slots)
        {
            var owner = _world.EntityManager.CreateEntity();
            var bag = _world.EntityManager.AddBuffer<InventorySlot>(owner);
            for (int i = 0; i < slots; i++)
            {
                bag.Add(default);
            }

            return owner;
        }

        private void Put(Entity owner, int slot, string key, int count, bool isLocked = false)
        {
            var slots = _world.EntityManager.GetBuffer<InventorySlot>(owner);
            slots[slot] = new InventorySlot { ItemId = new ContentId(key), Count = count, IsLocked = isLocked };
        }

        /// <summary>Moves the world's version on, as a frame's systems do.</summary>
        private void NextVersion()
        {
            _world.GetOrCreateSystemManaged<SimulationSystemGroup>().Update();
        }

        private string Name(string key)
        {
            return _assets.ItemName(new ContentId(key));
        }
    }
}
