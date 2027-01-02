using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Items
{
    /// <summary>
    /// items-and-enhancement.md, Hands: a shield stays in the off hand beside a spear only for a character that knows a skill
    /// with ShieldBeside. The guardian of <see cref="TestContent.CreateWithGuardian"/> knows one from the hire and wears both.
    /// </summary>
    public sealed class SpearAndShieldTests
    {
        private const int AnySlot = -1;
        private const int MainHand = 0;
        private const int OffHand = 1;
        private const string NoRoom = "No room for the replaced items.";
        private const string Spear = TestContent.Spear;
        private const string Shield = "wooden_shield";

        [Test]
        public void NewHire_WearsSpearAndShield_BothCount()
        {
            using var sim = Create();
            var guardian = sim.HireAfterStarter("g", "guardian");
            sim.Tick();

            AssertHands(sim, guardian, Spear, Shield);
            var stats = sim.EntityManager.StatsInPoints(guardian);
            Assert.That((stats.Attack, stats.BlockDefense), Is.EqualTo((16, 2)), "the spear's attack and the shield's block");
        }

        /// <summary>A starting passive is known like any class skill, and the bar, which holds nothing passive, skips it without a gap.</summary>
        [Test]
        public void NewHire_KnowsItsPassive_BarSkipsIt()
        {
            using var sim = Create();
            var guardian = sim.HireAfterStarter("g", "guardian");

            var known = sim.EntityManager.GetBuffer<KnownSkill>(guardian, true).AsNativeArray().ToArray();
            Assert.That(known.Select(skill => (skill.SkillId, skill.Level)), Is.EqualTo(new[] { (new ContentId(TestContent.SpearAndShield), 1), (new ContentId("battle_cry"), 1) }));
            var bar = sim.BarOf(guardian);
            Assert.That(bar[0], Is.EqualTo((new ContentId("battle_cry"), true)));
            Assert.That(bar.Skip(1).All(slot => slot.Skill.IsNone), Is.True);
        }

        /// <summary>By a drag and by a right click.</summary>
        [Test]
        public void ShieldBesideSpear_WithTheRight_BothStay([Values(OffHand, AnySlot)] int toSlot)
        {
            using var sim = Create();
            var guardian = Bare(sim);
            sim.Equip(guardian, Spear, MainHand);
            sim.Put(sim.InventoryOf(guardian), 0, Shield, 1);

            sim.MoveItem(sim.InventoryOf(guardian), 0, sim.EquipmentOf(guardian), toSlot);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHands(sim, guardian, Spear, Shield);
            AssertBag(sim, guardian);
        }

        [Test]
        public void SpearBesideShield_WithTheRight_BothStay([Values(MainHand, AnySlot)] int toSlot)
        {
            using var sim = Create();
            var guardian = Bare(sim);
            sim.Equip(guardian, Shield, OffHand);
            sim.Put(sim.InventoryOf(guardian), 0, Spear, 1);

            sim.MoveItem(sim.InventoryOf(guardian), 0, sim.EquipmentOf(guardian), toSlot);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHands(sim, guardian, Spear, Shield);
            AssertBag(sim, guardian);
        }

        /// <summary>A spear for a spear, a shield for a shield: the other hand keeps what it holds.</summary>
        [Test]
        public void SameKindSwapped_OtherHandStays([Values(Spear, Shield)] string itemKey)
        {
            using var sim = Create();
            var guardian = sim.HireAfterStarter("g", "guardian");
            sim.Put(sim.InventoryOf(guardian), 3, itemKey, 1, isLocked: true);

            sim.MoveItem(sim.InventoryOf(guardian), 3, sim.EquipmentOf(guardian), AnySlot);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHands(sim, guardian, Spear, Shield);
            Assert.That(sim.SeenStack(sim.EquipmentOf(guardian), itemKey == Spear ? MainHand : OffHand).IsLocked, Is.True, "the one from the bag");
            Assert.That(sim.SeenItem(sim.InventoryOf(guardian), 3), Is.EqualTo(new ContentId(itemKey)));
            AssertBag(sim, guardian, itemKey);
        }

        /// <summary>Any other character: the spear goes back to the bag, as any two-handed weapon.</summary>
        [Test]
        public void ShieldBesideSpear_Warrior_SpearToBag([Values(OffHand, AnySlot)] int toSlot)
        {
            using var sim = Create();
            var warrior = sim.Hire("a", "warrior");
            sim.Equip(warrior, Spear, MainHand);
            sim.Put(sim.InventoryOf(warrior), 0, Shield, 1);

            sim.MoveItem(sim.InventoryOf(warrior), 0, sim.EquipmentOf(warrior), toSlot);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHands(sim, warrior, null, Shield);
            AssertBag(sim, warrior, Spear);
        }

        [Test]
        public void SpearBesideShield_Warrior_ShieldToBag([Values(MainHand, AnySlot)] int toSlot)
        {
            using var sim = Create();
            var warrior = sim.Hire("a", "warrior");
            sim.Equip(warrior, Shield, OffHand);
            sim.Put(sim.InventoryOf(warrior), 0, Spear, 1);

            sim.MoveItem(sim.InventoryOf(warrior), 0, sim.EquipmentOf(warrior), toSlot);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHands(sim, warrior, Spear, null);
            AssertBag(sim, warrior, Shield);
        }

        /// <summary>The right comes with the skill, not with the class.</summary>
        [Test]
        public void ShieldBesideSpear_WarriorThatKnowsThePassive_BothStay()
        {
            using var sim = Create();
            var warrior = sim.Hire("a", "warrior");
            Know(sim, warrior, TestContent.SpearAndShield);
            sim.Equip(warrior, Spear, MainHand);
            sim.Put(sim.InventoryOf(warrior), 0, Shield, 1);

            sim.MoveItem(sim.InventoryOf(warrior), 0, sim.EquipmentOf(warrior), AnySlot);

            AssertHands(sim, warrior, Spear, Shield);
        }

        /// <summary>The skill names spears alone: a greatsword or a great axe still takes both hands.</summary>
        [Test]
        public void ShieldBesideAnotherTwoHanded_WithTheRight_WeaponToBag()
        {
            using var sim = Create();
            var guardian = Bare(sim);
            sim.Equip(guardian, "great_axe", MainHand);
            sim.Put(sim.InventoryOf(guardian), 0, Shield, 1);

            sim.MoveItem(sim.InventoryOf(guardian), 0, sim.EquipmentOf(guardian), OffHand);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHands(sim, guardian, null, Shield);
            AssertBag(sim, guardian, "great_axe");
        }

        [Test]
        public void GreatAxeOverSpearAndShield_BothToBag([Values(MainHand, AnySlot)] int toSlot)
        {
            using var sim = Create();
            var guardian = sim.HireAfterStarter("g", "guardian");
            sim.Put(sim.InventoryOf(guardian), 0, "great_axe", 1);

            sim.MoveItem(sim.InventoryOf(guardian), 0, sim.EquipmentOf(guardian), toSlot);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHands(sim, guardian, "great_axe", null);
            AssertBag(sim, guardian, Spear, Shield);
        }

        /// <summary>The axe's own slot and the bag's one free slot take the two, each with its enhancement and lock.</summary>
        [Test]
        public void GreatAxeOverSpearAndShield_OneFreeSlot_BothWholeInBag()
        {
            using var sim = Create();
            var guardian = sim.HireAfterStarter("g", "guardian");
            var (bag, worn) = (sim.InventoryOf(guardian), sim.EquipmentOf(guardian));
            sim.Put(worn, MainHand, Spear, 1, isLocked: true, instance: CreateInstance(sim, 3));
            sim.Put(worn, OffHand, Shield, 1, instance: CreateInstance(sim, 5));
            var (spear, shield) = (sim.SeenStack(worn, MainHand), sim.SeenStack(worn, OffHand));
            int freeSlot = sim.GetSingleton<SimConfig>().InventorySlotCount - 1;
            FillBag(sim, guardian);
            sim.CreateItemContainers().Set(bag, freeSlot, default);
            sim.Put(bag, 0, "great_axe", 1);

            sim.MoveItem(bag, 0, worn, MainHand);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHands(sim, guardian, "great_axe", null);
            Assert.That(new[] { sim.SeenStack(bag, 0), sim.SeenStack(bag, freeSlot) }, Is.EqualTo(new[] { spear, shield }));
        }

        /// <summary>The axe's slot takes only one of the two: refused before the first write, nothing lost.</summary>
        [Test]
        public void GreatAxeOverSpearAndShield_FullBag_RefusedUntouched()
        {
            using var sim = Create();
            var guardian = sim.HireAfterStarter("g", "guardian");
            FillBag(sim, guardian);

            AssertRefusedUntouched(sim, guardian, "great_axe", MainHand, NoRoom);
        }

        /// <summary>Only a shield stands beside a spear: a weapon there needs Dual wield, and with it sends both away.</summary>
        [Test]
        public void WeaponIntoOffHandBesideSpear_WithoutDualWield_RefusedUntouched([Values] bool isShieldWorn)
        {
            using var sim = Create();
            var guardian = Bare(sim);
            sim.Equip(guardian, Spear, MainHand);
            if (isShieldWorn)
            {
                sim.Equip(guardian, Shield, OffHand);
            }

            AssertRefusedUntouched(sim, guardian, "iron_sword", OffHand, ItemRefusals.OffHandWeapon);
        }

        /// <summary>The missing skill is said before the full bag.</summary>
        [Test]
        public void WeaponIntoOffHandOverSpearAndShield_FullBag_RefusedUntouched()
        {
            using var sim = Create();
            var guardian = sim.HireAfterStarter("g", "guardian");
            FillBag(sim, guardian);

            AssertRefusedUntouched(sim, guardian, "iron_sword", OffHand, ItemRefusals.OffHandWeapon);
        }

        [Test]
        public void WeaponIntoOffHandOverSpearAndShield_WithDualWield_BothToBag()
        {
            using var sim = Create();
            var guardian = sim.HireAfterStarter("g", "guardian");
            Know(sim, guardian, "dual_wield");
            sim.Put(sim.InventoryOf(guardian), 0, "iron_sword", 1);

            sim.MoveItem(sim.InventoryOf(guardian), 0, sim.EquipmentOf(guardian), OffHand);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHands(sim, guardian, null, "iron_sword");
            AssertBag(sim, guardian, Spear, Shield);
        }

        /// <summary>A right click on a one-handed weapon takes the spear's hand; the shield fits beside it anyway.</summary>
        [Test]
        public void RightClickOneHanded_OverSpearAndShield_SwapsSpearOnly()
        {
            using var sim = Create();
            var guardian = sim.HireAfterStarter("g", "guardian");
            sim.Put(sim.InventoryOf(guardian), 0, "iron_sword", 1);

            sim.MoveItem(sim.InventoryOf(guardian), 0, sim.EquipmentOf(guardian), AnySlot);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHands(sim, guardian, "iron_sword", Shield);
            AssertBag(sim, guardian, Spear);
        }

        /// <summary>Out in a location the guardian hands its worn pair to a warrior, who may hold only one of the two.</summary>
        [Test]
        public void WornPairHandedOver_WarriorWearsOneOfThem_NothingLost()
        {
            using var sim = Create();
            var warrior = sim.Hire("a", "warrior");
            var guardian = sim.Hire("g", "guardian");
            sim.SendGroup(sim.CreateGroup(guardian, warrior), "arena");
            sim.Teleport(guardian, new float2(3f, 3f));
            sim.Teleport(warrior, new float2(4f, 3f));

            sim.MoveItem(sim.EquipmentOf(guardian), MainHand, sim.InventoryOf(warrior), AnySlot);
            Assert.That(sim.RejectionReasons(), Is.Empty, "the spear");
            AssertHands(sim, guardian, null, Shield);
            sim.MoveItem(sim.EquipmentOf(guardian), OffHand, sim.InventoryOf(warrior), AnySlot);
            Assert.That(sim.RejectionReasons(), Is.Empty, "the shield");
            AssertHands(sim, guardian, null, null);
            AssertBag(sim, warrior, Spear, Shield);

            sim.MoveItem(sim.InventoryOf(warrior), 0, sim.EquipmentOf(warrior), AnySlot);
            sim.MoveItem(sim.InventoryOf(warrior), 1, sim.EquipmentOf(warrior), AnySlot);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHands(sim, warrior, null, Shield);
            AssertBag(sim, warrior, Spear);
        }

        private SimTestWorld Create()
        {
            return new SimTestWorld(new TestContent().CreateWithGuardian(), decisions: false);
        }

        /// <summary>A guardian with empty hands.</summary>
        private Entity Bare(SimTestWorld sim)
        {
            var guardian = sim.HireAfterStarter("g", "guardian");
            var worn = sim.EntityManager.GetBuffer<EquipmentSlot>(guardian);
            (worn.ElementAt(MainHand).ItemId, worn.ElementAt(OffHand).ItemId) = (default, default);
            return guardian;
        }

        private void Know(SimTestWorld sim, Entity character, string skillKey)
        {
            sim.EntityManager.GetBuffer<KnownSkill>(character).Add(new KnownSkill { SkillId = new ContentId(skillKey), Level = 1 });
        }

        private Entity CreateInstance(SimTestWorld sim, int level)
        {
            var instance = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(instance, new Enhancement { Level = level });
            return instance;
        }

        /// <summary>Every slot but the first, which the moved item stands in.</summary>
        private void FillBag(SimTestWorld sim, Entity character)
        {
            for (int slot = 1; slot < sim.GetSingleton<SimConfig>().InventorySlotCount; slot++)
            {
                sim.Put(sim.InventoryOf(character), slot, "leather_cap", 1);
            }
        }

        /// <summary>Puts the item into the bag's first slot and drags it to a hand: refused, with no write to either container.</summary>
        private void AssertRefusedUntouched(SimTestWorld sim, Entity character, string itemKey, int toSlot, string reason)
        {
            var (bag, worn) = (sim.InventoryOf(character), sim.EquipmentOf(character));
            sim.Put(bag, 0, itemKey, 1);
            sim.Tick();
            var (bagBefore, wornBefore) = (Items<InventorySlot>(sim, character), Items<EquipmentSlot>(sim, character));
            sim.Queue(new MoveItemRequest { From = bag, FromSlot = 0, ItemId = new ContentId(itemKey), To = worn, ToSlot = toSlot });
            var versions = (sim.ChangeVersionOf<InventorySlot>(character), sim.ChangeVersionOf<EquipmentSlot>(character));

            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { reason }));
            Assert.That((sim.ChangeVersionOf<InventorySlot>(character), sim.ChangeVersionOf<EquipmentSlot>(character)), Is.EqualTo(versions), "no write");
            Assert.That(Items<InventorySlot>(sim, character), Is.EqualTo(bagBefore));
            Assert.That(Items<EquipmentSlot>(sim, character), Is.EqualTo(wornBefore));
        }

        private T[] Items<T>(SimTestWorld sim, Entity character) where T : unmanaged, IBufferElementData
        {
            return sim.EntityManager.GetBuffer<T>(character, true).AsNativeArray().ToArray();
        }

        /// <param name="main">Null for an empty hand.</param>
        /// <param name="off">Null for an empty hand.</param>
        private void AssertHands(SimTestWorld sim, Entity character, string? main, string? off)
        {
            var worn = sim.EquipmentOf(character);
            Assert.That((sim.SeenItem(worn, MainHand), sim.SeenItem(worn, OffHand)), Is.EqualTo((IdOf(main), IdOf(off))), "the hands");
        }

        /// <summary>The bag holds these and nothing else, in any slots.</summary>
        private void AssertBag(SimTestWorld sim, Entity character, params string[] itemKeys)
        {
            var held = Items<InventorySlot>(sim, character).Where(slot => !slot.IsEmpty);
            Assert.That(held.Select(slot => (slot.ItemId, slot.Count)), Is.EquivalentTo(itemKeys.Select(key => (new ContentId(key), 1))), "the bag");
        }

        private ContentId IdOf(string? key)
        {
            return key == null ? default : new ContentId(key);
        }
    }
}
