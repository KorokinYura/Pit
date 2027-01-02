using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Enhancing;
using Pit.UI.Groups;
using Pit.UI.Inventory;
using Pit.UI.Windowing;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine.InputSystem;

namespace Pit.Tests.UI
{
    /// <summary>What the player does in the shipped inventory window, and what it sends for it.</summary>
    public sealed class InventoryControllerTests
    {
        private const int MainHand = 0;
        private const int OffHand = 1;
        private const int Helmet = 2;
        private const int SecondRing = 7;

        private readonly ContentId _sword = new ContentId("iron_sword");
        private InventoryStage _stage = null!;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(hasEnhancement: true);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void DragInventoryToEmptySlot_SendsMoveWithSeenItem()
        {
            Sim.Put(_stage.Bag, 1, "iron_sword", 1);
            var window = _stage.Open();

            _stage.BeginDrag(window.Bag[1]);
            Assert.That(_stage.Parts.IsDragIconShown, Is.True);
            Assert.That(window.Bag[4].Slot.Lit.enabled, Is.True, "it would take it");
            Assert.That(window.Bag[1].Slot.Lit.enabled, Is.False, "it is there already");
            Assert.That(window.Equipment[MainHand].Slot.Lit.enabled, Is.True);
            Assert.That(window.Equipment[Helmet].Slot.Lit.enabled, Is.False, "it doesn't fit");
            _stage.DropOn(window.Bag[1], window.Bag[4].Slot);

            AssertMoved(_stage.Move(_stage.Bag, 1, "iron_sword", _stage.Bag, 4));
            Assert.That(window.Bag[4].Slot.Lit.enabled, Is.False);

            // An empty slot is no drag, and a drag let go elsewhere changes nothing.
            _stage.Sent.Moves.Clear();
            _stage.Tick();
            _stage.Drag(window.Bag[0], window.Bag[1].Slot);
            _stage.Drag(window.Bag[1], _stage.BarView.Lock);
            Assert.That(_stage.Sent.Moves, Is.Empty);
        }

        [Test]
        public void DragOntoOwnBag_SendsAutoSlot()
        {
            Sim.Equip(_stage.Hero, "iron_helmet", Helmet);
            var window = _stage.Open();

            _stage.Drag(window.Equipment[Helmet], window.BagArea);

            AssertMoved(_stage.Move(_stage.Worn, Helmet, "iron_helmet", _stage.Bag, -1));
        }

        [Test]
        public void DragToOtherCharactersWindow_SendsMoveBetweenInventories()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.Put(_stage.Bag, 0, "rage_potion", 5);
            var own = _stage.Open();
            var others = _stage.Open(other);

            _stage.BeginDrag(own.Bag[0]);
            _stage.Refresh();
            Assert.That(others.Bag[3].Slot.Lit.enabled, Is.True);
            _stage.DropOn(own.Bag[0], others.Bag[3].Slot);
            AssertMoved(_stage.Move(_stage.Bag, 0, "rage_potion", Sim.InventoryOf(other), 3));

            _stage.Tick();
            _stage.Sent.Moves.Clear();
            _stage.Drag(own.Bag[0], others.BagArea);
            AssertMoved(_stage.Move(_stage.Bag, 0, "rage_potion", Sim.InventoryOf(other), -1));
        }

        /// <summary>Not lit, but sent: the refusal says why.</summary>
        [Test]
        public void DragOtherCharactersGearOverWornSlot_NotLit_StillSent()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            var own = _stage.Open();
            var others = _stage.Open(other);

            _stage.BeginDrag(own.Bag[0]);
            Assert.That(others.Equipment[MainHand].Slot.Lit.enabled, Is.False);
            Assert.That(own.Equipment[MainHand].Slot.Lit.enabled, Is.True);
            Assert.That(others.Bag[0].Slot.Lit.enabled, Is.True, "its bag would take it");
            _stage.DropOn(own.Bag[0], others.Equipment[MainHand].Slot);

            AssertMoved(_stage.Move(_stage.Bag, 0, "iron_sword", Sim.EquipmentOf(other), MainHand));
            _stage.Handle(_stage.Sent.Moves[0]);
            Assert.That(_stage.Rejections.Reasons, Is.EqualTo(new[] { "Only the character's own items can be equipped." }));
        }

        /// <summary>Two living characters close to each other in a location: the other's bag takes the item.</summary>
        [Test]
        public void Drag_OtherCharactersItem_NearInLocation_BagLights_DropSendsMove()
        {
            var (giver, taker) = PairInArena(apart: 1f);
            Sim.Put(Sim.InventoryOf(giver), 0, "iron_sword", 1);
            var givers = _stage.Open(giver);
            var takers = _stage.Open(taker);

            _stage.BeginDrag(givers.Bag[0]);
            _stage.Refresh();
            Assert.That(takers.Bag[3].Slot.Lit.enabled, Is.True);
            _stage.DropOn(givers.Bag[0], takers.BagArea);

            AssertMoved(_stage.Move(Sim.InventoryOf(giver), 0, "iron_sword", Sim.InventoryOf(taker), -1));
            _stage.Handle(_stage.Sent.Moves[0]);
            Assert.That(_stage.Rejections.Reasons, Is.Empty);
            Assert.That(takers.Bag[0].Item.Id, Is.EqualTo(_sword));
        }

        /// <summary>Not lit, but sent: the simulation's refusal says why (decision 8).</summary>
        [Test]
        public void Drag_OtherCharactersItem_Far_BagNotLit_DropSendsMove_SimRefusalShown()
        {
            var (giver, taker) = PairInArena(apart: 6f);
            Sim.Put(Sim.InventoryOf(giver), 0, "iron_sword", 1);
            var givers = _stage.Open(giver);
            var takers = _stage.Open(taker);
            var hubs = _stage.Open();

            _stage.BeginDrag(givers.Bag[0]);
            _stage.Refresh();
            Assert.That(takers.Bag[0].Slot.Lit.enabled, Is.False);
            Assert.That(givers.Bag[1].Slot.Lit.enabled, Is.True, "inside one character it moves anywhere");
            Assert.That(hubs.Bag[0].Slot.Lit.enabled, Is.True, "the hub takes it");
            _stage.DropOn(givers.Bag[0], takers.Bag[0].Slot);

            AssertMoved(_stage.Move(Sim.InventoryOf(giver), 0, "iron_sword", Sim.InventoryOf(taker), 0));
            _stage.Handle(_stage.Sent.Moves[0]);
            Assert.That(_stage.Rejections.Reasons, Is.EqualTo(new[] { "The characters are too far apart." }));
        }

        /// <summary>The answer is asked again on a new tick: a taker that walked away goes dark during the drag.</summary>
        [Test]
        public void Drag_OtherCharactersItem_TakerMovesAway_BagGoesDarkNextTick()
        {
            var (giver, taker) = PairInArena(apart: 1f);
            Sim.Put(Sim.InventoryOf(giver), 0, "iron_sword", 1);
            var givers = _stage.Open(giver);
            var takers = _stage.Open(taker);
            _stage.BeginDrag(givers.Bag[0]);
            _stage.Refresh();
            Assert.That(takers.Bag[3].Slot.Lit.enabled, Is.True, "precondition: near");

            Sim.Teleport(taker, new float2(2f + 6f, 5f));
            _stage.Tick();

            Assert.That(takers.Bag[3].Slot.Lit.enabled, Is.False);
        }

        [Test]
        public void Drag_OtherCharactersItem_OnEquipmentInLocation_NotLit()
        {
            var (giver, taker) = PairInArena(apart: 1f);
            Sim.Put(Sim.InventoryOf(giver), 0, "iron_sword", 1);
            var givers = _stage.Open(giver);
            var takers = _stage.Open(taker);

            _stage.BeginDrag(givers.Bag[0]);
            _stage.Refresh();
            Assert.That(takers.Equipment[MainHand].Slot.Lit.enabled, Is.False);
            Assert.That(takers.Bag[0].Slot.Lit.enabled, Is.True, "its bag would take it");
            Assert.That(givers.Equipment[MainHand].Slot.Lit.enabled, Is.True, "its own hand would");
        }

        /// <summary>A worn item dropped on the near character's bag is taken off into it.</summary>
        [Test]
        public void Drag_OtherCharactersWornItem_Near_BagLights()
        {
            var (giver, taker) = PairInArena(apart: 1f);
            Sim.Equip(giver, "iron_sword", MainHand);
            var givers = _stage.Open(giver);
            var takers = _stage.Open(taker);

            _stage.BeginDrag(givers.Equipment[MainHand]);
            _stage.Refresh();
            Assert.That(takers.Bag[0].Slot.Lit.enabled, Is.True);
            _stage.DropOn(givers.Equipment[MainHand], takers.BagArea);

            AssertMoved(_stage.Move(Sim.EquipmentOf(giver), MainHand, "iron_sword", Sim.InventoryOf(taker), -1));
        }

        [Test]
        public void DragFromOrToDead_NotLit_StillSent()
        {
            var dead = Sim.CreateDeadMember();
            Sim.Put(Sim.InventoryOf(dead), 0, "iron_sword", 1);
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            var deads = _stage.Open(dead);
            var own = _stage.Open();

            _stage.BeginDrag(deads.Bag[0]);
            Assert.That(deads.Bag[1].Slot.Lit.enabled, Is.False, "its own bag");
            Assert.That(deads.Equipment[MainHand].Slot.Lit.enabled, Is.False);
            Assert.That(own.Bag[1].Slot.Lit.enabled, Is.False, "from a dead one");
            _stage.DropOn(deads.Bag[0], own.Bag[1].Slot);
            AssertMoved(_stage.Move(Sim.InventoryOf(dead), 0, "iron_sword", _stage.Bag, 1));

            _stage.Tick();
            _stage.BeginDrag(own.Bag[0]);
            Assert.That(deads.Bag[1].Slot.Lit.enabled, Is.False, "to a dead one");
            Assert.That(own.Bag[1].Slot.Lit.enabled, Is.True);
        }

        [Test]
        public void DragConsumableToBar_SetsItsSlot()
        {
            Sim.Put(_stage.Bag, 3, "rage_potion", 2);
            var window = _stage.Open();
            Select(_stage.Hero);
            _stage.Click(_stage.BarView.Lock.Padlock.Control);

            _stage.Drag(window.Bag[3], _stage.BarView.Slots[4]);

            Assert.That(_stage.BarOrders.Sent, Is.EqualTo(new[] { new SentSlot(_stage.Hero, 4, default, new ContentId("rage_potion"), false) }));
            Assert.That(_stage.Sent.Moves, Is.Empty);
        }

        [Test]
        public void DragToEquipmentSlot_SendsEquipIntoIt()
        {
            Sim.Put(_stage.Bag, 0, "copper_ring", 1);
            var window = _stage.Open();

            _stage.Drag(window.Bag[0], window.Equipment[SecondRing].Slot);
            AssertMoved(_stage.Move(_stage.Bag, 0, "copper_ring", _stage.Worn, SecondRing));

            _stage.Tick();
            _stage.Drag(window.Bag[0], window.Equipment[Helmet].Slot);
            Assert.That(_stage.Sent.Moves, Has.Count.EqualTo(1), "no helmet");
        }

        /// <summary>A scroll dropped on an item enhances nothing.</summary>
        /// <summary>The off hand lights for a one-handed weapon only where the simulation would take it; a drop there is still sent, so the refusal says why.</summary>
        [Test]
        public void Drag_OneHanded_OffHandNotLit_WithoutDualWield_LitWithIt()
        {
            Sim.Put(_stage.Bag, 1, "iron_sword", 1);
            Sim.Put(_stage.Bag, 2, "wooden_shield", 1);
            var window = _stage.Open();

            _stage.BeginDrag(window.Bag[1]);
            Assert.That(window.Equipment[MainHand].Slot.Lit.enabled, Is.True);
            Assert.That(window.Equipment[OffHand].Slot.Lit.enabled, Is.False, "without Dual wield");
            _stage.DropOn(window.Bag[1], window.Equipment[OffHand].Slot);
            AssertMoved(_stage.Move(_stage.Bag, 1, "iron_sword", _stage.Worn, OffHand));
            _stage.Handle(_stage.Sent.Moves[0]);
            Assert.That(_stage.BarView.RejectionText.text, Is.EqualTo(ItemRefusals.OffHandWeapon));
            Assert.That(window.Bag[1].Item.Id, Is.EqualTo(_sword), "refused");

            _stage.BeginDrag(window.Bag[2]);
            Assert.That(window.Equipment[OffHand].Slot.Lit.enabled, Is.True, "a shield");
            _stage.DropOn(window.Bag[2], window.Bag[2].Slot);

            Sim.EntityManager.GetBuffer<KnownSkill>(_stage.Hero).Add(new KnownSkill { SkillId = new ContentId("dual_wield") });
            _stage.Tick();
            _stage.BeginDrag(window.Bag[1]);
            Assert.That(window.Equipment[OffHand].Slot.Lit.enabled, Is.True, "with Dual wield");
            Assert.That(window.Equipment[MainHand].Slot.Lit.enabled, Is.True);
        }

        /// <summary>With Dual wield: the off hand lights for a sword, also beside an axe, and not for an axe, whose drop there says why.</summary>
        [Test]
        public void Drag_PairsWeapon_LightsTheOffHand_AnAxeDoesNot()
        {
            _stage.Dispose();
            _stage = new InventoryStage(hasEnhancement: true, content: new TestContent().CreateWithAxeAndStaff());
            Sim.EntityManager.GetBuffer<KnownSkill>(_stage.Hero).Add(new KnownSkill { SkillId = new ContentId("dual_wield") });
            Sim.Equip(_stage.Hero, TestContent.Hatchet, MainHand);
            Sim.Put(_stage.Bag, 1, "iron_sword", 1);
            Sim.Put(_stage.Bag, 2, TestContent.Hatchet, 1);
            var window = _stage.Open();

            _stage.BeginDrag(window.Bag[1]);
            Assert.That(window.Equipment[OffHand].Slot.Lit.enabled, Is.True, "a sword");
            _stage.DropOn(window.Bag[1], window.Bag[1].Slot);

            _stage.BeginDrag(window.Bag[2]);
            Assert.That(window.Equipment[OffHand].Slot.Lit.enabled, Is.False, "an axe");
            Assert.That(window.Equipment[MainHand].Slot.Lit.enabled, Is.True);
            _stage.DropOn(window.Bag[2], window.Equipment[OffHand].Slot);
            AssertMoved(_stage.Move(_stage.Bag, 2, TestContent.Hatchet, _stage.Worn, OffHand));
            _stage.Handle(_stage.Sent.Moves[0]);
            Assert.That(_stage.BarView.RejectionText.text, Is.EqualTo(ItemRefusals.NoPair));
        }

        /// <summary>
        /// The off hand beside a two-handed weapon lights for a shield, with the right to hold both or without it, and the drop
        /// is one move: with the right both stay, else the weapon goes to the bag. A sword stays unlit: that right is a shield's.
        /// </summary>
        [Test]
        public void DragShield_TwoHandedHeld_OffHandLit_OneMove([Values] bool mayHoldBoth)
        {
            _stage.Dispose();
            _stage = new InventoryStage(hasEnhancement: true, content: new TestContent().CreateWithGuardian());
            if (mayHoldBoth)
            {
                Sim.EntityManager.GetBuffer<KnownSkill>(_stage.Hero).Add(new KnownSkill { SkillId = new ContentId(TestContent.SpearAndShield), Level = 1 });
            }

            Sim.Equip(_stage.Hero, TestContent.Spear, MainHand);
            Sim.Put(_stage.Bag, 1, "iron_sword", 1);
            Sim.Put(_stage.Bag, 2, "wooden_shield", 1);
            var window = _stage.Open();
            var offHand = window.Equipment[OffHand];
            Assert.That(offHand.Slot.Dim.enabled, Is.EqualTo(!mayHoldBoth), "the spear's darker copy");

            _stage.BeginDrag(window.Bag[1]);
            Assert.That(offHand.Slot.Lit.enabled, Is.False, "a sword");
            _stage.DropOn(window.Bag[1], window.Bag[1].Slot);
            _stage.BeginDrag(window.Bag[2]);
            Assert.That(offHand.Slot.Lit.enabled, Is.True, "a shield");
            _stage.DropOn(window.Bag[2], offHand.Slot);
            AssertMoved(_stage.Move(_stage.Bag, 2, "wooden_shield", _stage.Worn, OffHand));
            _stage.Handle(_stage.Sent.Moves[0]);

            var spear = new ContentId(TestContent.Spear);
            Assert.That(offHand.Item.Id, Is.EqualTo(new ContentId("wooden_shield")));
            Assert.That(offHand.Slot.Dim.enabled, Is.False);
            Assert.That(window.Equipment[MainHand].Item.Id, Is.EqualTo(mayHoldBoth ? spear : default));
            Assert.That(window.Bag[2].Item.Id, Is.EqualTo(mayHoldBoth ? default : spear));
        }

        [Test]
        public void DropScrollOnItem_MovesAsItem_MergesOrSwaps()
        {
            Sim.Put(_stage.Bag, 0, "weapon_scroll", 2);
            Sim.Put(_stage.Bag, 1, "iron_sword", 1);
            Sim.Put(_stage.Bag, 2, "weapon_scroll", 3);
            var window = _stage.Open();

            _stage.Drag(window.Bag[0], window.Bag[1].Slot);
            AssertMoved(_stage.Move(_stage.Bag, 0, "weapon_scroll", _stage.Bag, 1));
            _stage.Handle(_stage.Sent.Moves[0]);
            Assert.That(window.Bag[0].Item.Id, Is.EqualTo(_sword), "swapped");
            Assert.That(window.Bag[1].Slot.Count.text, Is.EqualTo("2"));

            _stage.Sent.Moves.Clear();
            _stage.Drag(window.Bag[1], window.Bag[2].Slot);
            _stage.Handle(_stage.Sent.Moves.Single());
            Assert.That(window.Bag[1].Item.IsNone, Is.True, "merged");
            Assert.That(window.Bag[2].Slot.Count.text, Is.EqualTo("5"));
        }

        [Test]
        public void RightClickBagGear_SendsEquipAuto()
        {
            Sim.Put(_stage.Bag, 2, "iron_sword", 1);
            var window = _stage.Open();

            _stage.RightClick(window.Bag[2]);

            AssertMoved(_stage.Move(_stage.Bag, 2, "iron_sword", _stage.Worn, -1));
        }

        [Test]
        public void RightClickEquipped_SendsUnequipAuto()
        {
            Sim.Equip(_stage.Hero, "iron_sword", MainHand);
            var window = _stage.Open();

            _stage.RightClick(window.Equipment[MainHand]);
            _stage.RightClick(window.Equipment[Helmet]);

            AssertMoved(_stage.Move(_stage.Worn, MainHand, "iron_sword", _stage.Bag, -1));
        }

        [Test]
        public void RightClickResource_SendsNothing()
        {
            Sim.Put(_stage.Bag, 0, "iron_ore", 9);
            var window = _stage.Open();

            _stage.RightClick(window.Bag[0]);
            _stage.RightClick(window.Bag[1]);

            Assert.That(_stage.Sent.Moves, Is.Empty);
            Assert.That(_stage.Panel.Orders.Sent, Is.Empty);
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Enhancement, _stage.Hero), Is.False);
        }

        /// <summary>By the window's character, whoever is selected, locked or not; no stack moves and the card goes.</summary>
        [Test]
        public void RightClickConsumable_UsedByTheWindowsCharacter_CardCloses([Values] bool isLocked, [Values] bool isOtherSelected)
        {
            Sim.Put(_stage.Bag, 1, "rage_potion", 2);
            if (isLocked)
            {
                Sim.SetItemLock(_stage.Bag, 1, true);
            }

            var selected = isOtherSelected ? Sim.Hire("Mira", "warrior") : _stage.Hero;
            Select(selected);
            var window = _stage.Open();
            Click(window.Bag[1]);
            Assert.That(_stage.Parts.Card.IsOpen, Is.True, "precondition");

            _stage.RightClick(window.Bag[1]);

            var sent = _stage.Panel.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Character, sent.ItemId, sent.Aim.Kind), Is.EqualTo((SentCommandKind.UseBagItem, _stage.Hero, new ContentId("rage_potion"), AimKind.None)));
            Assert.That(_stage.Sent.Moves, Is.Empty);
            Assert.That(_stage.Parts.Card.IsOpen, Is.False);
            Assert.That(_stage.Panel.Selection.Selected, Is.EqualTo(selected), "nothing to aim, so nobody else is selected");
        }

        [Test]
        public void DeadCharacter_RightClickConsumable_Sent([Values] bool isSelected)
        {
            var dead = Sim.CreateDeadMember();
            Sim.Put(Sim.InventoryOf(dead), 0, "rage_potion", 1);
            Sim.Observe(Sim.EntityManager.GetComponentData<GroupMember>(dead).Group);
            if (isSelected)
            {
                Select(dead);
            }

            var window = _stage.Open(dead);

            _stage.RightClick(window.Bag[0]);

            var sent = _stage.Panel.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Character, sent.ItemId), Is.EqualTo((SentCommandKind.UseBagItem, dead, new ContentId("rage_potion"))));
        }

        [Test]
        public void DeadCharacter_RightClickEquip_SentAndRefused()
        {
            var dead = Sim.CreateDeadMember();
            Sim.Put(Sim.InventoryOf(dead), 0, "iron_sword", 1);
            var window = _stage.Open(dead);

            _stage.RightClick(window.Bag[0]);

            AssertMoved(_stage.Move(Sim.InventoryOf(dead), 0, "iron_sword", Sim.EquipmentOf(dead), -1));
            _stage.Handle(_stage.Sent.Moves[0]);
            Assert.That(_stage.Rejections.Reasons, Is.EqualTo(new[] { "A dead character takes no item orders." }));
            Assert.That(window.Bag[0].Item.Id, Is.EqualTo(_sword));
        }

        [Test]
        public void LeftClick_ShowsCard_DragDoesNot()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            var window = _stage.Open();

            _stage.Click(window.Bag[1]);
            Assert.That(_stage.Parts.Card.IsOpen, Is.False, "nothing there");
            _stage.Drag(window.Bag[0], window.Bag[1].Slot);
            Assert.That(_stage.Parts.Card.IsOpen, Is.False);

            Click(window.Bag[0]);
            Assert.That(_stage.Parts.Card.IsOpen, Is.True);
            Assert.That(_stage.Parts.Card.Box.Name.text, Is.EqualTo("Iron sword"));
            _stage.BeginDrag(window.Bag[0]);
            Assert.That(_stage.Parts.Card.IsOpen, Is.False, "dragged away");
        }

        /// <summary>The press keeps the card and its slot's tooltip as they are; the click closes the card.</summary>
        [Test]
        public void ClickAgain_ClosesCardCalmly()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            var window = _stage.Open();
            _stage.Hover(window.Bag[0]);
            Click(window.Bag[0]);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False);

            _stage.Press(window.Bag[0]);
            Assert.That(_stage.Parts.Card.IsOpen, Is.True);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False, "no flash while held");
            _stage.Click(window.Bag[0]);
            Assert.That(_stage.Parts.Card.IsOpen, Is.False);

            Click(window.Bag[0]);
            Assert.That(_stage.Parts.Card.IsOpen, Is.True);
        }

        [Test]
        public void CardPadlock_TogglesLock_InBagAndOnWornItem()
        {
            Sim.Put(_stage.Bag, 3, "iron_sword", 1);
            Sim.Equip(_stage.Hero, "iron_helmet", Helmet);
            var window = _stage.Open();
            var card = _stage.Parts.Card;

            Click(window.Bag[3]);
            Assert.That(card.Lock.gameObject.activeSelf, Is.True);
            card.Lock.Control.onClick.Invoke();
            card.Lock.Control.onClick.Invoke();
            Assert.That(_stage.Sent.Locks, Is.EqualTo(new[] { (_stage.Bag, 3, _sword, true) }));
            Sim.SetItemLock(_stage.Bag, 3, true);
            _stage.Refresh();
            Assert.That(card.IsOpen, Is.True);
            card.Lock.Control.onClick.Invoke();
            Assert.That(_stage.Sent.Locks.Last(), Is.EqualTo((_stage.Bag, 3, _sword, false)));

            // A worn item locks too (Yura, 2026-12-12): the request names the equipment slot.
            Click(window.Equipment[Helmet]);
            Assert.That(card.IsOpen, Is.True);
            Assert.That(card.Lock.gameObject.activeSelf, Is.True);
            card.Lock.Control.onClick.Invoke();
            Assert.That(_stage.Sent.Locks.Last(), Is.EqualTo((_stage.Worn, Helmet, new ContentId("iron_helmet"), true)));
        }

        [Test]
        public void RightClickTwiceInOneTick_SendsOnce()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            var window = _stage.Open();

            _stage.RightClick(window.Bag[0]);
            _stage.Refresh();
            _stage.RightClick(window.Bag[0]);
            Assert.That(_stage.Sent.Moves, Has.Count.EqualTo(1), "held until a tick has run");

            _stage.Tick();
            _stage.RightClick(window.Bag[0]);
            Assert.That(_stage.Sent.Moves, Has.Count.EqualTo(2));
        }

        [Test]
        public void CardOpen_RightClickOtherItem_EquipsAndClosesCard()
        {
            Sim.Put(_stage.Bag, 0, "rage_potion", 1);
            Sim.Put(_stage.Bag, 1, "iron_sword", 1);
            var window = _stage.Open();
            Click(window.Bag[0]);

            _stage.Press(window.Bag[1]);
            _stage.RightClick(window.Bag[1]);

            Assert.That(_stage.Parts.Card.IsOpen, Is.False);
            AssertMoved(_stage.Move(_stage.Bag, 1, "iron_sword", _stage.Worn, -1));
        }

        [Test]
        public void CardOpen_RightClickItsItem_EquipsAndClosesCard()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            var window = _stage.Open();
            Click(window.Bag[0]);

            _stage.Press(window.Bag[0]);
            _stage.RightClick(window.Bag[0]);

            Assert.That(_stage.Parts.Card.IsOpen, Is.False);
            AssertMoved(_stage.Move(_stage.Bag, 0, "iron_sword", _stage.Worn, -1));
        }

        /// <summary>A slot that an item was sent to takes part in no other move until a tick has run.</summary>
        [Test]
        public void MoveToNamedSlot_HoldsThatSlotToo()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            Sim.Put(_stage.Bag, 1, "rage_potion", 1);
            var window = _stage.Open();
            _stage.Drag(window.Bag[0], window.Bag[1].Slot);

            _stage.Drag(window.Bag[1], window.Bag[4].Slot);
            Assert.That(_stage.Sent.Moves, Has.Count.EqualTo(1));

            _stage.Tick();
            _stage.Drag(window.Bag[1], window.Bag[4].Slot);
            Assert.That(_stage.Sent.Moves, Has.Count.EqualTo(2));
        }

        /// <summary>The card isn't modal.</summary>
        [Test]
        public void Card_SlotHoverTooltipHidden_WindowKeysStillWork()
        {
            using var input = new EditModeInput();
            StartKeys();
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            Sim.Put(_stage.Bag, 1, "rage_potion", 1);
            var window = _stage.Open();
            Select(_stage.Hero);
            _stage.Hover(window.Bag[0]);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(default(DrawnText).Of(_stage.Parts.Tooltip.Description), Is.EqualTo("Physical attack 22\nMagic attack 8\nAttack speed 100%"), "the short tooltip");

            Click(window.Bag[0]);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False);
            _stage.Hover(window.Bag[1]);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.True, "another's shows");

            PressKey(input, Key.I);
            Assert.That(IsOpen(_stage.Hero), Is.False);
        }

        [Test]
        public void RightClickScroll_AsksOpenerForEnhancement()
        {
            Sim.Put(_stage.Bag, 5, "weapon_scroll", 4);
            var window = _stage.Open();

            _stage.RightClick(window.Bag[5]);

            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Enhancement, _stage.Hero), Is.True);
            var enhancement = _stage.Panel.Ui.Canvas.GetComponentInChildren<EnhancementView>();
            Assert.That(enhancement.ScrollSlot.Item.Id, Is.EqualTo(new ContentId("weapon_scroll")), "with the scroll");
            Assert.That(_stage.Sent.Moves, Is.Empty);
        }

        /// <summary>A game without that window.</summary>
        [Test]
        public void RightClickScroll_NoEnhancementWindow_DoesNothing()
        {
            using var stage = new InventoryStage();
            stage.Sim.Put(stage.Bag, 0, "weapon_scroll", 1);
            var window = stage.Open();

            Assert.That(() => stage.RightClick(window.Bag[0]), Throws.Nothing);
            Assert.That(stage.Sent.Moves, Is.Empty);
        }

        /// <summary>The pooled view of the hero's window shows another's items, title and portrait, though both readers are at their first version.</summary>
        [Test]
        public void Reopen_ForAnotherCharacter_ShowsOnlyItsData()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.Put(_stage.Bag, 1, "iron_sword", 1);
            Sim.Equip(_stage.Hero, "iron_helmet", Helmet);
            var hers = _stage.Open();
            Assert.That(hers.Portrait.Layers[(int)UnitLayer.Helmet].enabled, Is.True, "precondition: the helmet is drawn");
            _stage.Panel.Windows.TryCloseFocused();

            var others = _stage.Open(other);

            Assert.That(others, Is.SameAs(hers), "the pooled view");
            Assert.That(others.Frame.Title.text, Is.EqualTo("Inventory: Mira"));
            Assert.That(others.Bag[1].Item.IsNone, Is.True);
            Assert.That(others.Bag[1].Slot.Icon.enabled, Is.False);
            Assert.That(others.Equipment[Helmet].Item.IsNone, Is.True);
            Assert.That(others.Portrait.Layers[(int)UnitLayer.Helmet].enabled, Is.False);
        }

        [Test]
        public void HelmetsOff_DrawingBareheaded_SlotKeepsTheHelmet()
        {
            Sim.Equip(_stage.Hero, "iron_helmet", Helmet);
            var window = _stage.Open();
            Assert.That(window.Portrait.Layers[(int)UnitLayer.Helmet].enabled, Is.True, "precondition: the helmet is drawn");

            _stage.Panel.Settings.ShowHelmets = false;
            _stage.Panel.Refresh();

            Assert.That(window.Portrait.Layers[(int)UnitLayer.Helmet].enabled, Is.False);
            Assert.That(window.Equipment[Helmet].Item.Id, Is.EqualTo(new ContentId("iron_helmet")), "still worn");
            Assert.That(window.Equipment[Helmet].Slot.Icon.enabled, Is.True, "its icon in the slot");
        }

        [Test]
        public void Reopen_StatsRowsAndPortraitLayersNotDoubled()
        {
            var hers = _stage.Open();
            int parts = hers.Portrait.Template.transform.parent.childCount;
            _stage.Panel.Windows.TryCloseFocused();

            var again = _stage.Open();

            Assert.That(again, Is.SameAs(hers));
            Assert.That(again.Portrait.Template.transform.parent.childCount, Is.EqualTo(parts));
        }

        /// <summary>Closed during a drag, with the card open on its slot and its bag scrolled: opened again at once, none of it is left.</summary>
        [Test]
        public void Reopen_CardClosed_BagScrolledToTop_NothingLit()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            Sim.Put(_stage.Bag, 1, "iron_helmet", 1);
            var hers = _stage.Open();
            _stage.BeginDrag(hers.Bag[0]);
            Assert.That(hers.Bag[4].Slot.Lit.enabled, Is.True, "precondition: lit");
            Click(hers.Bag[1]);
            Assert.That(_stage.Parts.Card.IsOpen, Is.True, "precondition: the card");
            hers.Scroll.content.anchoredPosition = new UnityEngine.Vector2(0f, 24f);

            _stage.Panel.Windows.TryCloseFocused();
            _stage.Panel.Windows.Open(WindowId.Inventory, other);

            Assert.That(_stage.Parts.Card.IsOpen, Is.False);
            Assert.That(hers.Scroll.content.anchoredPosition, Is.EqualTo(UnityEngine.Vector2.zero));
            Assert.That(hers.Bag.Concat(hers.Equipment).Select(slot => slot.Slot.Lit.enabled), Has.All.False);
            _stage.Parts.Drag.TryCancel();
        }

        /// <summary>Only the newest opening's controller hears the button: one order, for its character.</summary>
        [Test]
        public void Reopen_ButtonClickSendsOnce()
        {
            var other = Sim.Hire("Mira", "warrior");
            _stage.Open();
            _stage.Panel.Windows.TryCloseFocused();
            var window = _stage.Open(other);

            _stage.Click(window.UnloadButton);

            Assert.That(_stage.Sent.Unloads, Is.EqualTo(new[] { other }));
        }

        [Test]
        public void Unload_SendsUnload()
        {
            var window = _stage.Open();

            _stage.Click(window.UnloadButton);
            _stage.Click(window.UnloadButton);
            Assert.That(_stage.Sent.Unloads, Is.EqualTo(new[] { _stage.Hero }), "held until a tick has run");

            _stage.Tick();
            _stage.Click(window.UnloadButton);
            Assert.That(_stage.Sent.Unloads, Is.EqualTo(new[] { _stage.Hero, _stage.Hero }));
        }

        [Test]
        public void DropAfterSlotChanged_SendsNothing()
        {
            var seen = _stage.CreateInstance(2);
            Sim.Put(_stage.Bag, 0, "iron_sword", 1, instance: seen);
            Sim.Put(_stage.Bag, 1, "rage_potion", 1);
            var window = _stage.Open();

            // In the frame it was let go.
            _stage.BeginDrag(window.Bag[0]);
            Clear(0);
            _stage.DropOn(window.Bag[0], window.Bag[4].Slot);
            Assert.That(_stage.Sent.Moves, Is.Empty, "moved");

            Sim.Put(_stage.Bag, 0, "iron_sword", 1, instance: seen);
            _stage.Refresh();
            _stage.BeginDrag(window.Bag[0]);
            Sim.Put(_stage.Bag, 0, "iron_sword", 1, instance: _stage.CreateInstance(2));
            _stage.DropOn(window.Bag[0], window.Bag[4].Slot);
            Assert.That(_stage.Sent.Moves, Is.Empty, "another instance");

            _stage.Refresh();
            _stage.BeginDrag(window.Bag[0]);
            Sim.Put(_stage.Bag, 1, "iron_ore", 1);
            _stage.DropOn(window.Bag[0], window.Bag[1].Slot);
            Assert.That(_stage.Sent.Moves, Is.Empty, "the target holds another item");

            _stage.Refresh();
            _stage.BeginDrag(window.Bag[0]);
            Clear(0);
            _stage.Refresh();
            Assert.That(_stage.Parts.IsDragIconShown, Is.False, "called off under way");

            var other = Sim.Hire("Mira", "warrior");
            Sim.Put(Sim.InventoryOf(other), 0, "iron_sword", 1);
            var others = _stage.Open(other);
            _stage.BeginDrag(others.Bag[0]);
            Sim.EntityManager.DestroyEntity(other);
            Assert.That(() => _stage.DropOn(others.Bag[0], window.Bag[4].Slot), Throws.Nothing);
            Assert.That(_stage.Sent.Moves, Is.Empty, "gone");
        }

        [Test]
        public void DropAfterStackGrew_StillMoves()
        {
            Sim.Put(_stage.Bag, 0, "rage_potion", 3);
            Sim.Put(_stage.Bag, 1, "rage_potion", 1);
            var window = _stage.Open();

            _stage.BeginDrag(window.Bag[0]);
            Sim.Put(_stage.Bag, 0, "rage_potion", 4);
            Sim.Put(_stage.Bag, 1, "rage_potion", 2);
            _stage.Refresh();
            _stage.DropOn(window.Bag[0], window.Bag[1].Slot);

            AssertMoved(_stage.Move(_stage.Bag, 0, "rage_potion", _stage.Bag, 1));
        }

        [Test]
        public void RefusedMove_ReasonShownOverInventory()
        {
            var dead = Sim.CreateDeadMember();
            Sim.Put(Sim.InventoryOf(dead), 0, "iron_sword", 1);
            var window = _stage.Open(dead);

            _stage.RightClick(window.Bag[0]);
            _stage.Handle(_stage.Sent.Moves[0]);

            var line = _stage.BarView.Rejection;
            Assert.That(line.activeSelf, Is.True);
            Assert.That(line.transform.GetSiblingIndex(), Is.GreaterThan(_stage.Panel.Windows.Layer.GetSiblingIndex()));
            Assert.That(window.transform.IsChildOf(_stage.Panel.Windows.Layer), Is.True);
        }

        [Test]
        public void DeadCharacter_WindowOpens_UnloadSent()
        {
            var dead = Sim.CreateDeadMember();

            var window = _stage.Open(dead);
            Assert.That(window.Portrait.DeadMark.enabled, Is.True);
            _stage.Click(window.UnloadButton);

            Assert.That(_stage.Sent.Unloads, Is.EqualTo(new[] { dead }));
        }

        /// <summary>The bar's button and the keys open the windows of the selected one, dead too.</summary>
        [Test]
        public void DeadCharacter_Selected_ButtonAndKeysOpenItsWindows()
        {
            using var input = new EditModeInput();
            StartKeys();
            var dead = Sim.CreateDeadMember();
            Sim.Observe(Sim.EntityManager.GetComponentData<GroupMember>(dead).Group);
            Select(dead);

            Assert.That(_stage.BarView.InventoryButton.interactable, Is.True);
            _stage.Click(_stage.BarView.InventoryButton);
            Assert.That(IsOpen(dead), Is.True);
            PressKey(input, Key.I);
            Assert.That(IsOpen(dead), Is.False);
            PressKey(input, Key.K);
            PressKey(input, Key.T);

            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Skills, dead), Is.True);
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Stats, dead), Is.True);
        }

        /// <summary>Before the training comes to it the window has no button and its key does nothing; the others stay.</summary>
        [Test]
        public void NotShownYet_NoButton_NoKey_ThenBoth()
        {
            using var input = new EditModeInput();
            StartKeys();
            _stage.Panel.Ui.Training.Hidden.Add(WindowId.Inventory);
            Select(_stage.Hero);
            Assert.That((_stage.BarView.InventoryButton.gameObject.activeSelf, _stage.BarView.SkillsButton.gameObject.activeSelf), Is.EqualTo((false, true)));
            PressKey(input, Key.I);
            Assert.That(IsOpen(_stage.Hero), Is.False);

            _stage.Panel.Ui.Training.Hidden.Clear();
            _stage.Refresh();
            Assert.That((_stage.BarView.InventoryButton.gameObject.activeSelf, _stage.BarView.InventoryButton.interactable), Is.EqualTo((true, true)));
            PressKey(input, Key.I);
            Assert.That(IsOpen(_stage.Hero), Is.True);
        }

        [Test]
        public void OpenFromBar_Key_PanelRightClick_GroupsRowRightClick()
        {
            using var input = new EditModeInput();
            StartKeys();
            var group = Sim.CreateGroup(Sim.Hire("Mira", "warrior"));
            var mate = _stage.Panel.Member(group, 0);
            Select(_stage.Hero);
            Assert.That(_stage.BarView.InventoryButton.interactable, Is.True);

            // The bar's button and the key open it, bring it to the front and close it.
            _stage.Click(_stage.BarView.InventoryButton);
            Assert.That(IsOpen(_stage.Hero), Is.True);
            _stage.Click(_stage.BarView.InventoryButton);
            Assert.That(IsOpen(_stage.Hero), Is.False);
            PressKey(input, Key.I);
            Assert.That(IsOpen(_stage.Hero), Is.True);

            // A right click only opens it or brings it to the front.
            var entry = _stage.Panel.MembersOf(_stage.Panel.Shown[0])[0];
            _stage.RightClick(entry);
            _stage.RightClick(entry);
            Assert.That(IsOpen(mate), Is.True);
            Assert.That(Front(), Is.EqualTo("Inventory: Mira"));
            PressKey(input, Key.I);
            Assert.That(Front(), Is.EqualTo("Inventory: Bran"), "the selected one's comes to the front");
            PressKey(input, Key.Tab);
            Assert.That(IsOpen(_stage.Hero), Is.False, "Tab as I");
            PressKey(input, Key.Tab);
            Assert.That(IsOpen(_stage.Hero), Is.True);
            PressKey(input, Key.I);
            Assert.That(IsOpen(_stage.Hero), Is.False);

            PressKey(input, Key.G);
            var groups = _stage.Panel.Ui.Canvas.GetComponentInChildren<GroupsWindowView>();
            var row = groups.Pool.Rows.Single(shown => shown.Drawn.Character == _stage.Hero);
            _stage.RightClick(row);
            _stage.RightClick(row);
            Assert.That(Front(), Is.EqualTo("Inventory: Bran"));
        }

        [Test]
        public void Keys_NothingSelected_OrTyping_DoNothing()
        {
            using var input = new EditModeInput();
            StartKeys();
            _stage.Refresh();
            PressKey(input, Key.I);
            Assert.That(_stage.Panel.Ui.Canvas.GetComponentInChildren<InventoryView>() == null, Is.True, "nobody is selected");
            Assert.That(_stage.BarView.InventoryButton.interactable, Is.False);

            Select(_stage.Hero);
            PressKey(input, Key.G);
            var groups = _stage.Panel.Ui.Canvas.GetComponentInChildren<GroupsWindowView>();
            _stage.Click(groups.AddTile.Control);
            _stage.Refresh();
            input.Focus(groups.Create.Name.Field);
            PressKey(input, Key.I);
            Assert.That(IsOpen(_stage.Hero), Is.False, "I is typed");
            PressKey(input, Key.Tab);
            Assert.That(IsOpen(_stage.Hero), Is.False, "Tab is typed");
        }

        [Test]
        public void CharacterGone_WindowCloses()
        {
            var lone = Sim.Hire("Mira", "warrior");
            _stage.Open(lone);

            Sim.EntityManager.DestroyEntity(lone);
            _stage.Refresh();

            Assert.That(IsOpen(lone), Is.False);
        }

        /// <summary>Two members of a group in the arena, standing on one row, their centers this far apart.</summary>
        private (Entity Giver, Entity Taker) PairInArena(float apart)
        {
            var group = _stage.Panel.CreateGroup(2, "arena");
            var giver = _stage.Panel.Member(group, 0);
            var taker = _stage.Panel.Member(group, 1);
            Sim.Teleport(giver, new float2(2f, 5f));
            Sim.Teleport(taker, new float2(2f + apart, 5f));
            return (giver, taker);
        }

        /// <summary>A press and a click of the left button.</summary>
        private void Click(ItemSlotView slot)
        {
            _stage.Press(slot);
            _stage.Click(slot);
        }

        private void Clear(int slot)
        {
            Sim.CreateItemContainers().Set(_stage.Bag, slot, default);
        }

        private void StartKeys()
        {
            _stage.Panel.Controls.Start();
        }

        private void PressKey(EditModeInput input, Key key)
        {
            input.Press(key);
            _stage.Loop.LateTick();
            input.Release();
            _stage.Refresh();
        }

        private void Select(Entity character)
        {
            _stage.Refresh();
            Assert.That(_stage.Panel.Selection.TrySelect(character), Is.True);
            _stage.Refresh();
        }

        private bool IsOpen(Entity character)
        {
            return _stage.Panel.Windows.IsOpen(WindowId.Inventory, character);
        }

        /// <summary>The title of the window in front.</summary>
        private string Front()
        {
            return _stage.Panel.Windows.Layer.GetComponentsInChildren<WindowView>().Last().Title.text;
        }

        [Test]
        public void ShiftClick_BagItem_InHub_ToStash_WholeStack_StashWindowClosedToo()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            Sim.Put(_stage.Bag, 2, "rat_tail", 6);
            var window = _stage.Open();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Stash), Is.False, "precondition");

            input.Press(Key.LeftShift);
            _stage.Click(window.Bag[2]);
            input.Release();

            var move = _stage.Move(_stage.Bag, 2, "rat_tail", _stage.Stash, -1);
            AssertMoved(move);
            Assert.That(_stage.Parts.Card.IsOpen, Is.False, "its own gesture: no card");
            _stage.Handle(move);
            Assert.That(Sim.EntityManager.GetBuffer<InventorySlot>(Sim.Stash)[0].Count, Is.EqualTo(6), "the whole stack");
            _stage.Click(window.Bag[2]);
            Assert.That(_stage.Parts.Card.IsOpen, Is.False, "the slot is empty now");
        }

        [Test]
        public void ShiftClick_WornItem_InHub_TakenOffIntoStash()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            Sim.Equip(_stage.Hero, "iron_helmet", Helmet);
            var window = _stage.Open();

            input.Press(Key.RightShift);
            _stage.Click(window.Equipment[Helmet]);
            input.Release();

            var move = _stage.Move(_stage.Worn, Helmet, "iron_helmet", _stage.Stash, -1);
            AssertMoved(move);
            _stage.Handle(move);
            Assert.That(window.Equipment[Helmet].Item.IsNone, Is.True);
            Assert.That(Sim.EntityManager.GetBuffer<InventorySlot>(Sim.Stash)[0].ItemId, Is.EqualTo(new ContentId("iron_helmet")));
        }

        /// <summary>Out of the hub a Shift+click sends nothing and the line over the bar says why; the card has no hint.</summary>
        [Test]
        public void ShiftClick_OutOfHub_SendsNothing_LineSaysWhy()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            Sim.Put(_stage.Bag, 0, "rat_tail", 3);
            Sim.SendGroup(Sim.CreateGroup(_stage.Hero), "arena");
            var window = _stage.Open();
            _stage.Click(window.Bag[0]);
            Assert.That(default(DrawnText).Of(_stage.Parts.Card.Box.Description), Does.Not.Contain("Shift+click"), "out of the hub");
            _stage.Click(window.Bag[0]);

            input.Press(Key.LeftShift);
            _stage.Click(window.Bag[0]);
            input.Release();
            _stage.Refresh();

            AssertMoved();
            Assert.That(_stage.BarView.Rejection.activeSelf, Is.True);
            Assert.That(_stage.BarView.RejectionText.text, Is.EqualTo("Items go to the stash this way only in the village."));
        }

        /// <summary>The stash's enhancement window says where a broken stash item's crystals go.</summary>
        [Test]
        public void Stash_FailureLineSaysStash()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1, instance: _stage.CreateInstance(4));
            Sim.Put(_stage.Stash, 1, "weapon_scroll", 1);
            var stash = _stage.OpenStash();
            _stage.RightClick(_stage.StashSlot(stash, 1));
            _stage.Refresh();
            var view = _stage.Panel.Ui.Canvas.GetComponentsInChildren<EnhancementView>().Single();

            _stage.Drag(_stage.StashSlot(stash, 0), view.ItemSlot.Slot);
            _stage.Refresh();

            Assert.That(view.Failure.text, Is.EqualTo("If it fails, the item breaks; its crystals go to the stash."));
        }

        [Test]
        public void ShiftClick_CardLine_InHubOnly()
        {
            Sim.Put(_stage.Bag, 0, "rat_tail", 3);
            var window = _stage.Open();

            _stage.Click(window.Bag[0]);

            Assert.That(default(DrawnText).Of(_stage.Parts.Card.Box.Description), Does.Contain("Shift+click: to the stash"));
        }

        /// <summary>An open card's Shift+click line goes when the character leaves the hub (review M5/M6).</summary>
        [Test]
        public void ShiftClick_CardLine_FollowsLeavingHub()
        {
            Sim.Put(_stage.Bag, 0, "rat_tail", 3);
            var window = _stage.Open();
            _stage.Click(window.Bag[0]);
            Assert.That(default(DrawnText).Of(_stage.Parts.Card.Box.Description), Does.Contain("Shift+click: to the stash"), "precondition");

            Sim.SendGroup(Sim.CreateGroup(_stage.Hero), "arena");
            _stage.Refresh();

            Assert.That(_stage.Parts.Card.IsOpen, Is.True);
            Assert.That(default(DrawnText).Of(_stage.Parts.Card.Box.Description), Does.Not.Contain("Shift+click"));
        }

        private void AssertMoved(params SentItemMove[] moves)
        {
            Assert.That(_stage.Sent.Moves, Is.EqualTo(moves));
        }
    }
}
