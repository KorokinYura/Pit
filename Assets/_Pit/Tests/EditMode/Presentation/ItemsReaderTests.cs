using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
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
            _stage.Refresh();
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
            Assert.That(sets.IsCounted(clothSet, new ContentId("cloth_boots")), Is.False, "precondition");
            Assert.That(sets.CountOf(clothSet), Is.EqualTo(CountWorn(clothSet)), "the rule's count");
            uint version = reader.Snapshot.Version;

            sim.Put(_stage.Worn, boots, "cloth_boots", 1);
            _stage.Refresh();
            reader.Read();
            Assert.That(reader.Snapshot.Version, Is.GreaterThan(version));
            Assert.That(reader.Snapshot.Value.Sets.IsCounted(clothSet, new ContentId("cloth_boots")), Is.True);
            Assert.That(reader.Snapshot.Value.Sets.CountOf(clothSet), Is.EqualTo(CountWorn(clothSet)));
        }

        /// <summary>The world changes only in ticks, so a frame without one walks nothing.</summary>
        [Test]
        public void NoNewTick_SkipsWalk()
        {
            var reader = ReadOnce();
            uint version = reader.Snapshot.Version;

            _stage.Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            ReadOnRealTicks(reader);

            Assert.That(reader.Snapshot.Value.Bag[0].Id.IsNone, Is.True, "not shown until the next tick");
            Assert.That(reader.Snapshot.Version, Is.EqualTo(version));
        }

        [Test]
        public void NewTick_Reads()
        {
            var reader = ReadOnce();

            _stage.Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            _stage.Sim.Tick();
            ReadOnRealTicks(reader);

            Assert.That(reader.Snapshot.Value.Bag[0].Id, Is.EqualTo(new ContentId("iron_sword")));
        }

        /// <summary>A save made at the tick number shown last: the load must not wait for the next tick.</summary>
        [Test]
        public void AfterLoad_SameTickNumber_Reads()
        {
            var reader = ReadOnce();

            _stage.Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            _stage.Panel.Load.Finish(true);
            ReadOnRealTicks(reader);

            Assert.That(reader.Snapshot.Value.Bag[0].Id, Is.EqualTo(new ContentId("iron_sword")), "the loaded state on the next frame");
        }

        /// <summary>Review Focus 2: in a paused game too, a window shows its character the moment it opens.</summary>
        [Test]
        public void OpenedBetweenTicks_ReadsAtOnce()
        {
            _stage.Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            _stage.Refresh();
            _stage.Panel.RefreshOnRealTicks();
            Assert.That(_stage.Panel.Roster.HasWalked, Is.False, "precondition: between ticks");

            var window = (InventoryController)_stage.Panel.Windows.Open(WindowId.Inventory, _stage.Hero);

            Assert.That(window.Items.Value.Name.ToString(), Is.EqualTo("Bran"));
            Assert.That(window.Items.Value.Bag[0].Id, Is.EqualTo(new ContentId("iron_sword")));
        }

        /// <summary>The hands and the sets, unread while the baked content was missing, are read when it is back; the slots don't wait.</summary>
        [Test]
        public void ContentBack_NoNewTick_ReadsTheRest()
        {
            var reader = ReadOnce();
            using var contents = CreateContentQuery();
            var content = contents.GetSingletonEntity();
            _stage.Sim.EntityManager.SetEnabled(content, false);
            _stage.Sim.Put(_stage.Worn, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand), "great_axe", 1);
            _stage.Panel.ReadRosterOnNewTick();
            reader.Read();
            var items = reader.Snapshot.Value;
            Assert.That(items.Equipment[default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand)].Id, Is.EqualTo(new ContentId("great_axe")));
            Assert.That(items.IsOffHandBlocked, Is.False, "precondition: its hands unread");

            _stage.Sim.EntityManager.SetEnabled(content, true);
            ReadOnRealTicks(reader);

            Assert.That(reader.Snapshot.Value.IsOffHandBlocked, Is.True);
        }

        /// <summary>
        /// The off hand is blocked by a weapon that leaves no room for a shield: a great axe for anyone, a spear only for who
        /// has no right to a shield beside it. The rights are read with the hands.
        /// </summary>
        [Test]
        public void OffHandBlocked_UnlessAShieldMayStandThere([Values] bool mayHoldBoth, [Values(TestContent.Spear, "great_axe")] string weapon)
        {
            using var stage = new InventoryStage(content: new TestContent().CreateWithGuardian());
            var sim = stage.Sim;
            if (mayHoldBoth)
            {
                sim.EntityManager.GetBuffer<KnownSkill>(stage.Hero).Add(new KnownSkill { SkillId = new ContentId(TestContent.SpearAndShield), Level = 1 });
            }

            sim.Equip(stage.Hero, weapon, 0);
            using var contents = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            var reader = new ItemsReader(sim.World, stage.Panel.Roster, contents, stage.Hero);
            stage.Refresh();
            reader.Read();
            var items = reader.Snapshot.Value;
            Assert.That(items.IsOffHandBlocked, Is.EqualTo(!mayHoldBoth || weapon != TestContent.Spear));
            Assert.That(items.HandRights, Is.EqualTo(new HandRights { ShieldBeside = mayHoldBoth ? WeaponType.Spear : WeaponType.None }));
        }

        /// <summary>A walk that lacked one of the character's buffers stays owed: it is done once the buffer is back, without a tick.</summary>
        [Test]
        public void BufferBack_NoNewTick_Reads()
        {
            var reader = ReadOnce();
            Assert.That(reader.Snapshot.Value.IsOffHandBlocked, Is.False, "precondition");
            _stage.Sim.EntityManager.RemoveComponent<KnownSkill>(_stage.Hero);
            _stage.Sim.Put(_stage.Worn, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand), "great_axe", 1);
            _stage.Panel.ReadRosterOnNewTick();
            reader.Read();

            _stage.Sim.EntityManager.AddBuffer<KnownSkill>(_stage.Hero);
            ReadOnRealTicks(reader);

            Assert.That(_stage.Panel.Roster.HasWalked, Is.False, "precondition: no new tick");
            Assert.That(reader.Snapshot.Value.IsOffHandBlocked, Is.True);
        }

        private ItemsReader ReadOnce()
        {
            _stage.Refresh();
            var reader = new ItemsReader(_stage.Sim.World, _stage.Panel.Roster, CreateContentQuery(), _stage.Hero);
            reader.Read();
            return reader;
        }

        /// <summary>A frame as in the game: a new tick only if the simulation ticked since the last one.</summary>
        private void ReadOnRealTicks(ItemsReader reader)
        {
            _stage.Panel.RefreshOnRealTicks();
            reader.Read();
        }

        private EntityQuery CreateContentQuery()
        {
            return _stage.Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        private int CountWorn(ContentId set)
        {
            var content = _stage.Sim.GetSingleton<ContentDatabase>();
            ref var blob = ref content.Blob.Value;
            return default(SetPieces).Deal(_stage.Sim.EntityManager.GetBuffer<EquipmentSlot>(_stage.Hero, true).AsNativeArray(), ref blob).CountOf(set);
        }
    }
}
