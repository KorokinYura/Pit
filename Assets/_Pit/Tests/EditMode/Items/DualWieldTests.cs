using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Items
{
    /// <summary>
    /// A one-handed weapon goes into the off hand only for a character that knows a skill that names its type (PairedWeapons), and
    /// stays there only beside another of them: the test content's "dual_wield" names the one-handed sword.
    /// </summary>
    public sealed class DualWieldTests
    {
        private const int MainHand = 0;
        private const int OffHand = 1;
        private const int AnySlot = -1;
        private const string Sword = "rusty_sword";
        private const string Axe = TestContent.Hatchet;
        private const string Staff = TestContent.Staff;
        private const string Shield = "wooden_shield";

        [Test]
        public void OneHandedIntoOffHand_WithoutDualWield_Refused_NothingChanges()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);
            sim.Tick();

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "rusty_sword");
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "iron_sword");
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
        }

        /// <summary>Refused before the first write, also when the shield worn there would swap into the bag's slot.</summary>
        [Test]
        public void OneHandedIntoOffHand_WithoutDualWield_VersionsUnchanged([Values] bool isShieldWorn)
        {
            using var sim = new SimTestWorld(ticks: 1);
            var hero = sim.Hire("a", "warrior");
            if (isShieldWorn)
            {
                sim.Equip(hero, "wooden_shield", OffHand);
            }

            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(hero), FromSlot = 0, ItemId = new ContentId("iron_sword"), To = sim.EquipmentOf(hero), ToSlot = OffHand });
            uint bag = sim.ChangeVersionOf<InventorySlot>(hero);
            uint worn = sim.ChangeVersionOf<EquipmentSlot>(hero);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(hero), Is.EqualTo(bag), "the bag");
            Assert.That(sim.ChangeVersionOf<EquipmentSlot>(hero), Is.EqualTo(worn), "the equipment");
        }

        /// <summary>The missing skill is said first, though the shield has no slot to go to among the worn items either.</summary>
        [Test]
        public void MainHandWeaponOntoShield_WithoutDualWield_Refused()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Equip(hero, "wooden_shield", OffHand);

            sim.MoveItem(sim.EquipmentOf(hero), MainHand, sim.EquipmentOf(hero), OffHand);

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "rusty_sword");
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "wooden_shield");
        }

        [Test]
        public void OneHandedIntoOffHand_WithDualWield_Equipped()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Know(sim, hero, "dual_wield");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "rusty_sword");
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "iron_sword");
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty, Is.True);
        }

        /// <summary>A right click (no slot named) never picks the off hand for it: the main hand's weapon is swapped out.</summary>
        [Test]
        public void RightClickOneHanded_MainHandFull_WithoutDualWield_SwapsMainHand()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Put(sim.InventoryOf(hero), 3, "iron_sword", 1);

            sim.MoveItem(sim.InventoryOf(hero), 3, sim.EquipmentOf(hero), -1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "iron_sword");
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 3, "rusty_sword");
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(18));
        }

        [Test]
        public void RightClickOneHanded_MainHandFull_WithDualWield_GoesToOffHand()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Know(sim, hero, "dual_wield");
            sim.Put(sim.InventoryOf(hero), 0, "rusty_sword", 1);
            sim.Put(sim.InventoryOf(hero), 1, "rusty_sword", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), -1);
            sim.MoveItem(sim.InventoryOf(hero), 1, sim.EquipmentOf(hero), -1);

            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "rusty_sword");
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "rusty_sword");
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(2250), "(15 + 20% of 15) × 125%, in hundredths");
        }

        [Test]
        public void ShieldIntoOffHand_WithoutDualWield_StillEquipped()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Put(sim.InventoryOf(hero), 0, "wooden_shield", 1);
            sim.Put(sim.InventoryOf(hero), 1, "wooden_shield", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);
            Assert.That(Rejections(sim), Is.EqualTo(0), "into the off hand");
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "wooden_shield");

            sim.MoveItem(sim.InventoryOf(hero), 1, sim.EquipmentOf(hero), -1);
            Assert.That(Rejections(sim), Is.EqualTo(0), "by a right click");
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "wooden_shield");
            AssertSlot(sim, sim.InventoryOf(hero), 1, "wooden_shield");
        }

        [Test]
        public void MainHandWeaponOntoEmptyOffHand_WithoutDualWield_Refused()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Tick();

            sim.MoveItem(sim.EquipmentOf(hero), MainHand, sim.EquipmentOf(hero), OffHand);

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "rusty_sword");
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
        }

        [Test]
        public void OneHandedIntoOffHand_MainHandEmpty_WithoutDualWield_Refused()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rusty_sword", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "rusty_sword");
        }

        [Test]
        public void LearnDualWield_ThenOffHandWeapon_Equipped()
        {
            var content = new TestContent().Create();
            content.Classes.Find(c => c.Key == "warrior").Learnable.Add(new LearnableSkillDefinition { Skill = "dual_wield", Level = 1 });
            using var sim = new SimTestWorld(content);
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);
            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);
            Assert.That(Rejections(sim), Is.EqualTo(1), "not learned yet");

            sim.Learn(hero, "dual_wield");
            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "iron_sword");
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(2625), "(18 + 20% of 15) × 125%, in hundredths");
        }

        /// <summary>Two right clicks of one-handed weapons in one tick, in the requests' content order (the bag's slot 0 first): without the passive the second swaps the main hand.</summary>
        [Test]
        public void TwoRightClicksSameTick_WithoutDualWield_SecondSwapsMainHand()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rusty_sword", 1);
            sim.Put(sim.InventoryOf(hero), 1, "iron_sword", 1);

            QueueRightClick(sim, hero, 1, "iron_sword");
            QueueRightClick(sim, hero, 0, "rusty_sword");
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "iron_sword");
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 1, "rusty_sword");
        }

        [Test]
        public void TwoRightClicksSameTick_WithDualWield_MainHandThenOffHand()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Know(sim, hero, "dual_wield");
            sim.Put(sim.InventoryOf(hero), 0, "rusty_sword", 1);
            sim.Put(sim.InventoryOf(hero), 1, "iron_sword", 1);

            QueueRightClick(sim, hero, 1, "iron_sword");
            QueueRightClick(sim, hero, 0, "rusty_sword");
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "rusty_sword");
            AssertSlot(sim, sim.EquipmentOf(hero), OffHand, "iron_sword");
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty && Get(sim, sim.InventoryOf(hero), 1).IsEmpty, Is.True);
        }

        /// <summary>Learning runs after the item commands in a tick, so a weapon dropped on the off hand in the learning's tick is refused.</summary>
        [Test]
        public void LearnDualWieldAndOffHandWeapon_SameTick_MoveRefused_SkillLearned()
        {
            var content = new TestContent().Create();
            content.Classes.Find(c => c.Key == "warrior").Learnable.Add(new LearnableSkillDefinition { Skill = "dual_wield", Level = 1 });
            using var sim = new SimTestWorld(content);
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", MainHand);
            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);
            sim.Tick();

            sim.Queue(new LearnSkillRequest { Character = hero, SkillId = new ContentId("dual_wield") });
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(hero), FromSlot = 0, ItemId = new ContentId("iron_sword"), To = sim.EquipmentOf(hero), ToSlot = OffHand });
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "iron_sword");
            Assert.That(Knows(sim, hero, "dual_wield"), Is.True, "learned in the same tick");
        }

        /// <summary>
        /// A one-handed weapon dropped on the off hand beside a two-handed one displaces the two-handed one, so only the
        /// Dual wield rule is broken.
        /// </summary>
        [Test]
        public void OffHandWeaponBesideTwoHanded_WithoutDualWield_DualWieldReason()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "great_axe", MainHand);
            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);
            sim.Tick();

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.OffHandWeapon));
            AssertSlot(sim, sim.EquipmentOf(hero), MainHand, "great_axe");
            Assert.That(Get(sim, sim.EquipmentOf(hero), OffHand).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "iron_sword");
        }

        /// <summary>
        /// A move that leaves hands breaking both rules gets the two-handed reason. No move makes such hands (a weapon put
        /// into the off hand displaces a two-handed one), so they are set up directly, and a helmet's move checks them.
        /// </summary>
        [Test]
        public void MoveLeavingHandsBreakingBothRules_TwoHandedReasonWins()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "great_axe", MainHand);
            sim.Equip(hero, "iron_sword", OffHand);
            sim.Put(sim.InventoryOf(hero), 0, "iron_helmet", 1);
            sim.Tick();

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), -1);

            Assert.That(RejectionReason(sim), Is.EqualTo("A two-handed weapon needs a free off hand."));
            AssertSlot(sim, sim.InventoryOf(hero), 0, "iron_helmet");
        }

        /// <summary>The same with two one-handed weapons that make no pair, which no move makes either.</summary>
        [TestCase(Sword, Axe)]
        [TestCase(Axe, Sword)]
        public void MoveLeavingAForbiddenPair_NoPairReason(string main, string off)
        {
            using var sim = CreateWithHands(main, off, out var hero);
            sim.Put(sim.InventoryOf(hero), 0, "iron_helmet", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), AnySlot);

            Assert.That(RejectionReason(sim), Is.EqualTo(ItemRefusals.NoPair));
            AssertHolds(sim, hero, main, off, "iron_helmet");
        }

        /// <summary>Dragged from the bag into the off hand. What can't stand beside it goes to the bag; what makes no pair is refused.</summary>
        [TestCase(Sword, Sword, Sword, Sword, null, null)]
        [TestCase(Axe, Sword, null, Sword, Axe, null)]
        [TestCase(Staff, Sword, null, Sword, Staff, null)]
        [TestCase("great_axe", Sword, null, Sword, "great_axe", null)]
        [TestCase(Axe, Shield, Axe, Shield, null, null)]
        [TestCase(Staff, Shield, Staff, Shield, null, null)]
        [TestCase(Sword, Axe, Sword, null, Axe, ItemRefusals.NoPair)]
        [TestCase(Axe, Axe, Axe, null, Axe, ItemRefusals.NoPair)]
        [TestCase(Staff, Staff, Staff, null, Staff, ItemRefusals.NoPair)]
        [TestCase(null, Axe, null, null, Axe, ItemRefusals.NoPair)]
        public void DragIntoOffHand_BesideTheMainHand(string? worn, string dragged, string? main, string? off, string? bag, string? refusal)
        {
            using var sim = CreateWithHands(worn, null, out var hero);
            sim.Put(sim.InventoryOf(hero), 0, dragged, 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), OffHand);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(refusal == null ? new string[0] : new[] { refusal }));
            AssertHolds(sim, hero, main, off, bag);
        }

        /// <summary>Into the main hand, by a drag: what the off hand holds leaves when the two make no pair.</summary>
        [TestCase(Sword, Axe, Axe, null)]
        [TestCase(Sword, Staff, Staff, null)]
        [TestCase(Sword, Sword, Sword, Sword)]
        [TestCase(Shield, Axe, Axe, Shield)]
        public void DragIntoMainHand_BesideTheOffHand(string worn, string dragged, string main, string? off)
        {
            using var sim = CreateWithHands(null, worn, out var hero);
            sim.Put(sim.InventoryOf(hero), 0, dragged, 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), MainHand);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHolds(sim, hero, main, off, off == null ? worn : null);
        }

        /// <summary>An axe over a pair sends both swords to the bag; with one free slot too few it is refused and nothing moves.</summary>
        [Test]
        public void AxeOverAPair_BothSwordsToBag_FullBagRefused([Values] bool isFull, [Values(MainHand, AnySlot)] int toSlot)
        {
            using var sim = CreateWithHands(Sword, "iron_sword", out var hero);
            var bag = sim.InventoryOf(hero);
            sim.Put(bag, 0, Axe, 1);
            for (int slot = 1; isFull && slot < sim.GetSingleton<SimConfig>().InventorySlotCount; slot++)
            {
                sim.Put(bag, slot, "leather_cap", 1);
            }

            sim.MoveItem(bag, 0, sim.EquipmentOf(hero), toSlot);

            var worn = sim.EquipmentOf(hero);
            if (isFull)
            {
                Assert.That(RejectionReason(sim), Is.EqualTo("No room for the replaced items."));
                Assert.That((sim.SeenItem(worn, MainHand), sim.SeenItem(worn, OffHand), sim.SeenItem(bag, 0)), Is.EqualTo((new ContentId(Sword), new ContentId("iron_sword"), new ContentId(Axe))));
                return;
            }

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHolds(sim, hero, Axe, null, Sword, "iron_sword");
        }

        /// <summary>The axe takes the sword's own slot, so no free one is needed.</summary>
        [Test]
        public void SwordIntoOffHandBesideAxe_FullBag_Swapped()
        {
            using var sim = CreateWithHands(Axe, null, out var hero);
            var bag = sim.InventoryOf(hero);
            sim.Put(bag, 0, Sword, 1);
            for (int slot = 1; slot < sim.GetSingleton<SimConfig>().InventorySlotCount; slot++)
            {
                sim.Put(bag, slot, "leather_cap", 1);
            }

            sim.MoveItem(bag, 0, sim.EquipmentOf(hero), OffHand);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            var worn = sim.EquipmentOf(hero);
            Assert.That((sim.SeenItem(worn, MainHand), sim.SeenItem(worn, OffHand), sim.SeenItem(bag, 0)), Is.EqualTo((default(ContentId), new ContentId(Sword), new ContentId(Axe))));
        }

        /// <summary>By a right click it goes beside the main hand's weapon only when the two make a pair; else it takes that one's place.</summary>
        [TestCase(Sword, null, Sword, Sword, Sword, null)]
        [TestCase(Axe, null, Sword, Sword, null, Axe)]
        [TestCase(Sword, null, Axe, Axe, null, Sword)]
        [TestCase(Axe, null, Axe, Axe, null, Axe)]
        [TestCase(Staff, null, Staff, Staff, null, Staff)]
        [TestCase("great_axe", null, Sword, Sword, null, "great_axe")]
        [TestCase(Axe, Shield, Sword, Sword, Shield, Axe)]
        [TestCase(null, Sword, Axe, Axe, null, Sword)]
        [TestCase(Axe, null, Shield, Axe, Shield, null)]
        public void RightClick_BesideTheMainHandOrInItsPlace(string? wornMain, string? wornOff, string clicked, string main, string? off, string? bag)
        {
            using var sim = CreateWithHands(wornMain, wornOff, out var hero);
            sim.Put(sim.InventoryOf(hero), 0, clicked, 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), AnySlot);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHolds(sim, hero, main, off, bag);
        }

        /// <summary>From one hand to the other: a sword goes, also alone, but not onto a shield, which fits no other slot; an axe never does.</summary>
        [TestCase(Sword, null, MainHand, null, Sword, null)]
        [TestCase(null, Sword, OffHand, Sword, null, null)]
        [TestCase(Sword, "iron_sword", MainHand, "iron_sword", Sword, null)]
        [TestCase(Sword, Shield, MainHand, Sword, Shield, "No room for the replaced items.")]
        [TestCase(Axe, null, MainHand, Axe, null, ItemRefusals.NoPair)]
        [TestCase(Axe, Shield, MainHand, Axe, Shield, ItemRefusals.NoPair)]
        public void DragFromHandToHand(string? wornMain, string? wornOff, int fromHand, string? main, string? off, string? refusal)
        {
            using var sim = CreateWithHands(wornMain, wornOff, out var hero);
            var worn = sim.EquipmentOf(hero);

            sim.MoveItem(worn, fromHand, worn, fromHand == MainHand ? OffHand : MainHand);

            Assert.That(sim.RejectionReasons(), Is.EqualTo(refusal == null ? new string[0] : new[] { refusal }));
            AssertHolds(sim, hero, main, off);
        }

        /// <summary>The bag's slot 0 goes first: whichever comes second sends the other away.</summary>
        [TestCase(Sword, OffHand, Axe, MainHand, Axe, null, Sword)]
        [TestCase(Axe, MainHand, Sword, OffHand, null, Sword, Axe)]
        [TestCase(Sword, AnySlot, Axe, AnySlot, Axe, null, Sword)]
        [TestCase(Axe, AnySlot, Sword, AnySlot, Sword, null, Axe)]
        public void SwordAndAxe_SameTick_NeverAPair(string first, int firstTo, string second, int secondTo, string? main, string? off, string bag)
        {
            using var sim = CreateWithHands(null, null, out var hero);
            sim.Put(sim.InventoryOf(hero), 0, first, 1);
            sim.Put(sim.InventoryOf(hero), 1, second, 1);

            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(hero), FromSlot = 1, ItemId = new ContentId(second), To = sim.EquipmentOf(hero), ToSlot = secondTo });
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(hero), FromSlot = 0, ItemId = new ContentId(first), To = sim.EquipmentOf(hero), ToSlot = firstTo });
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHolds(sim, hero, main, off, bag);
        }

        /// <summary>The second sword stays in the off hand of whoever gives the main hand's away.</summary>
        [Test]
        public void MainHandsSwordHandedOver_SecondStaysWorn()
        {
            using var sim = CreateWithHands(Sword, "iron_sword", out var hero);
            var other = sim.Hire("b", "warrior");

            sim.MoveItem(sim.EquipmentOf(hero), MainHand, sim.InventoryOf(other), AnySlot);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            AssertHolds(sim, hero, null, "iron_sword");
            AssertHolds(sim, other, null, null, Sword);
        }

        /// <summary>Nobody puts an item into another's hands, so no such order can leave either with a forbidden pair.</summary>
        [Test]
        public void MainHandsSwordOntoAnothersAxe_Refused_NothingMoves()
        {
            using var sim = CreateWithHands(Sword, "iron_sword", out var hero);
            var other = sim.Hire("b", "warrior");
            sim.Equip(other, Axe, MainHand);

            sim.MoveItem(sim.EquipmentOf(hero), MainHand, sim.EquipmentOf(other), MainHand);

            Assert.That(RejectionReason(sim), Is.EqualTo("Only the character's own items can be equipped."));
            AssertHolds(sim, hero, Sword, "iron_sword");
            AssertHolds(sim, other, Axe, null);
        }

        /// <summary>Only a known skill that names weapons allows a pair, wherever it stands among them; one missing from content gives nothing.</summary>
        [Test]
        public void RightsOf_OnlyASkillWithPairedWeaponsGivesThem()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Assert.That(RightsOf(sim, hero).Paired, Is.EqualTo(WeaponType.None), "battle_cry");

            Know(sim, hero, "no_such_skill");
            Know(sim, hero, "toughness");
            Assert.That(RightsOf(sim, hero).Paired, Is.EqualTo(WeaponType.None));

            Know(sim, hero, "dual_wield");
            Know(sim, hero, "pack_mule");
            Assert.That((RightsOf(sim, hero).Paired, RightsOf(sim, hero).ShieldBeside), Is.EqualTo((WeaponType.OneHandedSword, WeaponType.None)));
        }

        /// <summary>A warrior that knows Dual wield, with these in its hands (null for an empty one) whether or not it may hold them.</summary>
        private SimTestWorld CreateWithHands(string? main, string? off, out Entity hero)
        {
            var sim = new SimTestWorld(new TestContent().CreateWithAxeAndStaff());
            try
            {
                hero = sim.Hire("a", "warrior");
                Know(sim, hero, "dual_wield");
                if (main != null)
                {
                    sim.Equip(hero, main, MainHand);
                }

                if (off != null)
                {
                    sim.Equip(hero, off, OffHand);
                }
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        /// <summary>The hands hold these (null for an empty one) and the bag the rest, in any slots, and nothing else.</summary>
        private void AssertHolds(SimTestWorld sim, Entity character, string? main, string? off, params string?[] bag)
        {
            var worn = sim.EquipmentOf(character);
            Assert.That((sim.SeenItem(worn, MainHand), sim.SeenItem(worn, OffHand)), Is.EqualTo((IdOf(main), IdOf(off))), "the hands");
            var held = sim.EntityManager.GetBuffer<InventorySlot>(character, true).AsNativeArray().ToArray().Where(slot => !slot.IsEmpty);
            Assert.That(held.Select(slot => (slot.ItemId, slot.Count)), Is.EquivalentTo(bag.Where(key => key != null).Select(key => (IdOf(key), 1))), "the bag");
        }

        private ContentId IdOf(string? key)
        {
            return key == null ? default : new ContentId(key);
        }

        private void QueueRightClick(SimTestWorld sim, Entity character, int bagSlot, string itemKey)
        {
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(character), FromSlot = bagSlot, ItemId = new ContentId(itemKey), To = sim.EquipmentOf(character), ToSlot = -1 });
        }

        private HandRights RightsOf(SimTestWorld sim, Entity character)
        {
            return default(EquipmentFit).RightsOf(ref sim.GetSingleton<ContentDatabase>().Blob.Value, sim.EntityManager.GetBuffer<KnownSkill>(character, true));
        }

        private bool Knows(SimTestWorld sim, Entity character, string skillKey)
        {
            foreach (var known in sim.EntityManager.GetBuffer<KnownSkill>(character))
            {
                if (known.SkillId == new ContentId(skillKey))
                {
                    return true;
                }
            }

            return false;
        }

        private void Know(SimTestWorld sim, Entity character, string skillKey)
        {
            sim.EntityManager.GetBuffer<KnownSkill>(character).Add(new KnownSkill { SkillId = new ContentId(skillKey) });
        }

        private ItemStack Get(SimTestWorld sim, ItemContainerRef container, int slot)
        {
            return sim.CreateItemContainers().Get(container, slot);
        }

        private void AssertSlot(SimTestWorld sim, ItemContainerRef container, int slot, string itemKey)
        {
            var stack = Get(sim, container, slot);
            Assert.That(stack.ItemId, Is.EqualTo(new ContentId(itemKey)), $"item in slot {slot}");
            Assert.That(stack.Count, Is.EqualTo(1), $"count in slot {slot}");
        }

        private int Rejections(SimTestWorld sim)
        {
            return sim.CountEntitiesWith<CommandRejectedEvent>();
        }

        /// <summary>The reason of this tick's only rejection.</summary>
        private string RejectionReason(SimTestWorld sim)
        {
            Assert.That(Rejections(sim), Is.EqualTo(1));
            return sim.GetSingleton<CommandRejectedEvent>().Reason.ToString();
        }

        private StatBlock Stats(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.StatsInPoints(unit);
        }
    }
}
