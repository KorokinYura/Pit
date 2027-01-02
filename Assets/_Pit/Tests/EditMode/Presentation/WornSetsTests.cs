using NUnit.Framework;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The set pieces a character wears, as the item card shows them (Plan 06 M2 Task 6): what each counts for, the counts, the
    /// reached steps and the set an item shows are the simulation's rule's (SetPieces), read from the equipment.
    /// </summary>
    public sealed class WornSetsTests
    {
        private readonly ContentId _clothSet = new ContentId(ClothSetContent.Set);
        private SimTestWorld _sim = null!;
        private Entity _hero;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimTestWorld(new ClothSetContent().Create(), decisions: false);
            _hero = _sim.Hire("Bran", "warrior");
            TakeOffAll(_sim, _hero);
        }

        [TearDown]
        public void TearDown()
        {
            _sim.Dispose();
        }

        [Test]
        public void TwoPieces_WornCountedSecondStepNotReached()
        {
            Wear("cloth_hood", EquipmentSlotKind.Helmet);
            Wear("cloth_armor", EquipmentSlotKind.Armor);

            var sets = Read();

            Assert.That(sets.IsRead, Is.True);
            Assert.That((sets.IsCounted(_clothSet, new ContentId("cloth_hood")), sets.IsCounted(_clothSet, new ContentId("cloth_armor"))), Is.EqualTo((true, true)));
            Assert.That((sets.IsCounted(_clothSet, new ContentId("cloth_gloves")), sets.IsCounted(_clothSet, new ContentId("cloth_boots"))), Is.EqualTo((false, false)));
            Assert.That(sets.CountOf(_clothSet), Is.EqualTo(2));
            Assert.That((sets.IsReached(_clothSet, 0), sets.IsReached(_clothSet, 1)), Is.EqualTo((true, false)), "2 pieces, not 4");
        }

        [Test]
        public void FullSet_EveryStepReached_EqualToAnotherRead()
        {
            Wear("cloth_hood", EquipmentSlotKind.Helmet);
            Wear("cloth_armor", EquipmentSlotKind.Armor);
            Wear("cloth_gloves", EquipmentSlotKind.Gloves);
            Wear("cloth_boots", EquipmentSlotKind.Boots);

            var sets = Read();

            Assert.That(sets.CountOf(_clothSet), Is.EqualTo(4));
            Assert.That((sets.IsReached(_clothSet, 0), sets.IsReached(_clothSet, 1)), Is.EqualTo((true, true)));
            Assert.That(sets, Is.EqualTo(Read()), "the same gear reads the same");
            Wear("leather_cap", EquipmentSlotKind.Helmet);
            Assert.That(Read(), Is.Not.EqualTo(sets), "a piece taken off");
        }

        [Test]
        public void NothingWorn_NoneCounted_DefaultIsNotRead()
        {
            var sets = Read();

            Assert.That(sets.IsRead, Is.True);
            Assert.That(sets.CountOf(_clothSet), Is.Zero);
            Assert.That(sets.IsReached(_clothSet, 0), Is.False);
            Assert.That(sets, Is.Not.EqualTo(default(WornSets)), "read, though empty");
            Assert.That(default(WornSets).IsRead, Is.False, "no one's");
        }

        /// <summary>Another body armor can change the set that shared gloves show, also when no set's piece is worn: never the same read.</summary>
        [TestCase("")]
        [TestCase("greywatch_gloves")]
        public void AnotherBodyArmorType_NotEqual_GlovesShowItsSet(string gloves)
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false);
            var hero = sim.Hire("Bran", "warrior");
            TakeOffAll(sim, hero);
            if (gloves.Length > 0)
            {
                sim.Equip(hero, gloves, default(EquipmentLayout).SlotOf(EquipmentSlotKind.Gloves));
            }

            int armor = default(EquipmentLayout).SlotOf(EquipmentSlotKind.Armor);
            sim.Equip(hero, "battered_cuirass", armor);
            var heavy = Read(sim, hero);
            sim.Equip(hero, "leather_armor", armor);
            var light = Read(sim, hero);

            Assert.That(light, Is.Not.EqualTo(heavy));
            Assert.That((SetOf(sim, heavy, "greywatch_gloves"), SetOf(sim, light, "greywatch_gloves")), Is.EqualTo((new ContentId("greywatch_armor_set"), new ContentId("greywatch_leathers_set"))));
        }

        private ContentId SetOf(SimTestWorld sim, in WornSets sets, string item)
        {
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            return sets.SetOf(ref content.Items[content.FindItem(new ContentId(item))], ref content);
        }

        private void TakeOffAll(SimTestWorld sim, Entity hero)
        {
            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(hero);
            for (int slot = 0; slot < equipment.Length; slot++)
            {
                equipment[slot] = new EquipmentSlot { Kind = equipment[slot].Kind };
            }
        }

        private void Wear(string item, EquipmentSlotKind kind)
        {
            _sim.Equip(_hero, item, default(EquipmentLayout).SlotOf(kind));
        }

        private WornSets Read() => Read(_sim, _hero);

        private WornSets Read(SimTestWorld sim, Entity hero)
        {
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            return new WornSets(sim.EntityManager.GetBuffer<EquipmentSlot>(hero, true), ref content);
        }
    }
}
