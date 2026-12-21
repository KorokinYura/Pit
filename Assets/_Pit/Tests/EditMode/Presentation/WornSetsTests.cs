using NUnit.Framework;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The set pieces a character wears, as the item card shows them (Plan 06 M2 Task 6): what is worn, the count and the
    /// reached steps are the simulation's rule's (SetPieces), read from the equipment.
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
            var equipment = _sim.EntityManager.GetBuffer<EquipmentSlot>(_hero);
            for (int slot = 0; slot < equipment.Length; slot++)
            {
                equipment[slot] = new EquipmentSlot { Kind = equipment[slot].Kind };
            }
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
            Assert.That((sets.IsWorn(new ContentId("cloth_hood")), sets.IsWorn(new ContentId("cloth_armor"))), Is.EqualTo((true, true)));
            Assert.That((sets.IsWorn(new ContentId("cloth_gloves")), sets.IsWorn(new ContentId("cloth_boots"))), Is.EqualTo((false, false)));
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

        private void Wear(string item, EquipmentSlotKind kind)
        {
            _sim.Equip(_hero, item, default(EquipmentLayout).SlotOf(kind));
        }

        private WornSets Read()
        {
            var content = _sim.GetSingleton<ContentDatabase>();
            return new WornSets(_sim.EntityManager.GetBuffer<EquipmentSlot>(_hero, true), ref content.Blob.Value);
        }
    }
}
