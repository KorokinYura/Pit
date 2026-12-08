using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Items
{
    public sealed class EquipmentTests
    {
        [Test]
        public void Hire_HasElevenEmptySlotsInLayoutOrder()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            var kinds = sim.EntityManager.GetBuffer<EquipmentSlot>(hero).AsNativeArray().ToArray();
            Assert.That(kinds.Select(slot => slot.Kind), Is.EqualTo(new[]
            {
                EquipmentSlotKind.MainHand, EquipmentSlotKind.OffHand, EquipmentSlotKind.Helmet, EquipmentSlotKind.Armor,
                EquipmentSlotKind.Gloves, EquipmentSlotKind.Boots, EquipmentSlotKind.Ring, EquipmentSlotKind.Ring,
                EquipmentSlotKind.Earring, EquipmentSlotKind.Earring, EquipmentSlotKind.Necklace,
            }));
            Assert.That(kinds.All(slot => slot.IsEmpty && slot.Instance == Entity.Null), Is.True);
            Assert.That(sim.EntityManager.IsComponentEnabled<PermanentStatsChanged>(hero), Is.False);
        }

        [Test]
        public void Layout_SlotOf_FirstSlotOfTheKind()
        {
            var layout = default(EquipmentLayout);

            Assert.That(layout.SlotOf(EquipmentSlotKind.MainHand), Is.EqualTo(0));
            Assert.That(layout.SlotOf(EquipmentSlotKind.Boots), Is.EqualTo(5));
            Assert.That(layout.SlotOf(EquipmentSlotKind.Ring), Is.EqualTo(6), "the first of the two rings");
            Assert.That(layout.SlotOf(EquipmentSlotKind.None), Is.EqualTo(-1), "no slot of that kind");
            for (int slot = 0; slot < layout.Count; slot++)
            {
                Assert.That(layout.KindAt(layout.SlotOf(layout.KindAt(slot))), Is.EqualTo(layout.KindAt(slot)));
            }
        }

        [Test]
        public void EquipSword_AddsAttack()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            sim.Tick();
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
            Assert.That(sim.EntityManager.IsComponentEnabled<PermanentStatsChanged>(hero), Is.False);
            Assert.That(sim.EntityManager.IsComponentEnabled<StatsDirty>(hero), Is.False);
        }

        [Test]
        public void PercentRing_Applies()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "copper_ring", 6);
            sim.Tick();
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(13));
        }

        [Test]
        public void TwoRings_StackPercent()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "copper_ring", 6);
            sim.Equip(hero, "copper_ring", 7);
            sim.Tick();
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(14));
        }

        [Test]
        public void SwordAndCap_StackModifiers()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            sim.Equip(hero, "leather_cap", 2);
            sim.Tick();
            var stats = Stats(sim, hero);
            Assert.That(stats.Attack, Is.EqualTo(15));
            Assert.That(stats.Defense, Is.EqualTo(5));
            Assert.That(stats.MaxHp, Is.EqualTo(105));
        }

        [Test]
        public void Reapply_DoesNotDuplicateModifiers()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            sim.Tick();
            sim.EntityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            sim.Tick();
            Assert.That(sim.EntityManager.GetBuffer<StatModifier>(hero).Length, Is.EqualTo(1));
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
        }

        [Test]
        public void Unequip_RestoresBaseStats()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            sim.Tick();

            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(hero);
            equipment[0] = new EquipmentSlot { Kind = equipment[0].Kind };
            sim.EntityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            sim.Tick();

            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12));
        }

        [Test]
        public void UnknownItem_AddsNothing()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "removed_item", 0);
            sim.Tick();
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12));
            Assert.That(sim.EntityManager.IsComponentEnabled<PermanentStatsChanged>(hero), Is.False);
        }

        [Test]
        public void Recall_KeepsEquipmentBonus()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "arena");
            sim.Recall(group);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
        }

        [Test]
        public void EquipmentChange_KeepsActiveEffect()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            sim.Tick(2);
            Assert.That(HasEffect(sim, hero, "battle_cry_fx"), Is.True);

            sim.Equip(hero, "rusty_sword", 0);
            sim.Tick();

            Assert.That(HasEffect(sim, hero, "battle_cry_fx"), Is.True);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(18));
        }

        private StatBlock Stats(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value;
        }

        private bool HasEffect(SimTestWorld sim, Entity unit, string effectKey)
        {
            var id = new ContentId(effectKey);
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Any(effect => effect.EffectId == id);
        }
    }
}
