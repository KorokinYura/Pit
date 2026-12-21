using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.Inventory;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.Tests.Presentation
{
    public sealed class ItemsReaderTests
    {
        private InventoryStage _stage = null!;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage();
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void ReadsBagEquipmentLocksLevels()
        {
            var sim = _stage.Sim;
            var upgraded = _stage.CreateInstance(3);
            sim.Put(_stage.Bag, 1, "iron_sword", 1, isLocked: true, instance: upgraded);
            sim.Put(_stage.Bag, 2, "rage_potion", 7);
            sim.Put(_stage.Worn, 2, "iron_helmet", 1, isLocked: true, instance: _stage.CreateInstance(5));
            sim.Put(_stage.Worn, 0, "iron_sword", 1);
            _stage.Refresh();
            var reader = new ItemsReader(sim.World, _stage.Panel.Roster, sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>()), _stage.Hero);

            reader.Read();
            var items = reader.Snapshot.Value;
            Assert.That(items.Bag, Has.Count.EqualTo(sim.GetSingleton<SimConfig>().InventorySlotCount));
            Assert.That(items.Bag[0].Id.IsNone, Is.True);
            Assert.That(items.Bag[1], Is.EqualTo(new SlotItem(new ContentId("iron_sword"), 1, upgraded, 3, true)));
            Assert.That((items.Bag[2].Id, items.Bag[2].Count, items.Bag[2].IsLocked), Is.EqualTo((new ContentId("rage_potion"), 7, false)));
            Assert.That(items.Equipment, Has.Count.EqualTo(12));
            Assert.That((items.Equipment[2].Id, items.Equipment[2].Level, items.Equipment[2].IsLocked), Is.EqualTo((new ContentId("iron_helmet"), 5, true)), "a worn item's lock");
            Assert.That((items.Equipment[0].Id, items.Equipment[0].IsLocked), Is.EqualTo((new ContentId("iron_sword"), false)));
            Assert.That(items.Worn.ToArray().Select(slot => slot.ItemId), Is.EqualTo(items.Equipment.Select(slot => slot.Id)));
            Assert.That(items.Worn.ToArray()[2].Kind, Is.EqualTo(EquipmentSlotKind.Helmet));
            Assert.That(items.Name.ToString(), Is.EqualTo("Bran"));
            Assert.That(items.ClassId, Is.EqualTo(new ContentId("warrior")));
            Assert.That(items.Appearance, Is.EqualTo(sim.EntityManager.GetComponentData<Appearance>(_stage.Hero)));

            uint version = reader.Snapshot.Version;
            reader.Read();
            Assert.That(reader.Snapshot.Version, Is.EqualTo(version), "nothing changed");
            sim.EntityManager.SetComponentData(upgraded, new Enhancement { Level = 4 });
            reader.Read();
            Assert.That(reader.Snapshot.Version, Is.GreaterThan(version));
            Assert.That(reader.Snapshot.Value.Bag[1].Level, Is.EqualTo(4));
        }

        [Test]
        public void ClosedWindow_DoesNotRead()
        {
            _stage.Open();
            var windows = _stage.Panel.Windows;
            var window = (InventoryController)windows.Open(WindowId.Inventory, _stage.Hero);
            _stage.Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            _stage.Refresh();
            uint version = window.Items.Version;
            Assert.That(window.Items.Value.Bag[0].Id, Is.EqualTo(new ContentId("iron_sword")));

            windows.Close(window);
            _stage.Sim.Put(_stage.Bag, 0, "great_axe", 1);
            _stage.Refresh();

            Assert.That(window.Items.Version, Is.EqualTo(version));
        }

        /// <summary>The card's set block (Plan 06 M2 Task 6): the owner's set pieces are read with its items, and a change is a new version.</summary>
        [Test]
        public void ReadsWornSets_NewVersionWhenTheyChange()
        {
            _stage.Dispose();
            _stage = new InventoryStage(content: new ClothSetContent().Create());
            var sim = _stage.Sim;
            var layout = default(EquipmentLayout);
            sim.Put(_stage.Worn, layout.SlotOf(EquipmentSlotKind.Helmet), "cloth_hood", 1);
            sim.Put(_stage.Worn, layout.SlotOf(EquipmentSlotKind.Armor), "cloth_armor", 1);
            int boots = layout.SlotOf(EquipmentSlotKind.Boots);
            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(_stage.Hero);
            equipment[boots] = new EquipmentSlot { Kind = EquipmentSlotKind.Boots };
            _stage.Refresh();
            var reader = new ItemsReader(sim.World, _stage.Panel.Roster, sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>()), _stage.Hero);

            reader.Read();
            var sets = reader.Snapshot.Value.Sets;
            var clothSet = new ContentId(ClothSetContent.Set);
            Assert.That(sets.IsRead, Is.True);
            Assert.That(sets.IsWorn(new ContentId("cloth_boots")), Is.False, "precondition");
            Assert.That(sets.CountOf(clothSet), Is.EqualTo(CountWorn(clothSet)), "the rule's count");
            uint version = reader.Snapshot.Version;

            sim.Put(_stage.Worn, boots, "cloth_boots", 1);
            reader.Read();
            Assert.That(reader.Snapshot.Version, Is.GreaterThan(version));
            Assert.That(reader.Snapshot.Value.Sets.IsWorn(new ContentId("cloth_boots")), Is.True);
            Assert.That(reader.Snapshot.Value.Sets.CountOf(clothSet), Is.EqualTo(CountWorn(clothSet)));
        }

        private int CountWorn(ContentId set)
        {
            var content = _stage.Sim.GetSingleton<ContentDatabase>();
            ref var blob = ref content.Blob.Value;
            return default(SetPieces).CountWorn(ref blob.Sets[blob.FindSet(set)], _stage.Sim.EntityManager.GetBuffer<EquipmentSlot>(_stage.Hero, true));
        }
    }
}
