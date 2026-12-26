using System;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Input;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// A skill on one enemy (a blow, a shot) or on one ally (a heal), aimed with the mouse over the bottom bar and the field
    /// (<see cref="AimingStage"/>): the hero in the arena's middle, three of its group, nobody deciding anything.
    /// </summary>
    public sealed class TargetAimingTests
    {
        private const int Plain = AimingStage.Plain;
        private const int Arrow = AimingStage.Arrow;
        private const int Mend = AimingStage.Mend;
        private const string NoEnemy = "No enemy there.";
        private const string OnlyMembers = "Only a living member of the group.";
        private const string NoBody = "Nobody to raise here.";
        private const string NotReady = "Not ready yet.";

        private AimingStage _stage = null!;

        /// <summary>What the cursor is on where a slot can't be used.</summary>
        public enum Missed
        {
            Ground = 0,
            /// <summary>A living member for an attack, an enemy for the heal.</summary>
            TheOtherKind = 10,
            Body = 40,
            Stranger = 50,
        }

        /// <summary>Why one of the kind the skill is for has to be walked up to.</summary>
        public enum Far
        {
            OutOfReach = 0,
            /// <summary>In a shot's reach, with no clear line; out of a blow's.</summary>
            BehindTheWall = 10,
        }

        private Entity Member => _stage.Bar.Heroes[1];

        [SetUp]
        public void CreateStage()
        {
            _stage = new AimingStage(content => new ReviveContent().Add(content), hasWall: true, heroes: 3);
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage?.Dispose();
            _stage = null!;
        }

        /// <summary>Also with nobody near to point at: the aiming goes on frame after frame.</summary>
        [Test]
        public void FirstPress_Aims_SendsNothing([Values(Plain, Arrow, Mend)] int slot, [Values] bool isOnTarget)
        {
            if (isOnTarget)
            {
                Hover(AddTarget(slot));
            }

            _stage.Press(slot);
            for (int frame = 0; frame < 3; frame++)
            {
                _stage.Draw();
            }

            Assert.That(_stage.Aiming.IsAt(_stage.Hero, slot), Is.True);
            Assert.That(_stage.Aiming.Kind, Is.EqualTo(AimKind.Unit));
            Assert.That(_stage.Bar.View.Slots[slot].Lit.enabled, Is.True, "its slot is framed");
            Assert.That(_stage.Reason, Is.Null);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        /// <summary>One use on that unit and nothing else: no attack order, no walk, nobody selected.</summary>
        [Test]
        public void Click_OnTarget_UsesItOnThatOne_AndEnds([Values(Plain, Arrow, Mend)] int slot)
        {
            var target = AddTarget(slot);
            _stage.Press(slot);

            Click(target);

            AssertSent((slot, AimKind.Unit, target));
            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(_stage.Hero));
        }

        /// <summary>
        /// The same for one the skill doesn't reach from here: the character walks up to it (ManualOrders), so the click says nothing.
        /// </summary>
        [TestCase(Plain, Far.OutOfReach)]
        [TestCase(Plain, Far.BehindTheWall)]
        [TestCase(Arrow, Far.OutOfReach)]
        [TestCase(Arrow, Far.BehindTheWall)]
        [TestCase(Mend, Far.OutOfReach)]
        public void Click_OnFarTarget_UsesItOnThatOne_AndEnds(int slot, Far far)
        {
            var target = AddFarTarget(slot, far);
            _stage.Press(slot);

            Click(target);
            _stage.Draw();

            AssertSent((slot, AimKind.Unit, target));
            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Reason, Is.Null);
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(_stage.Hero));
        }

        [Test]
        public void Heal_ClickOnOneselfAtFullHealth_Sent()
        {
            _stage.Press(Mend);

            Click(_stage.Hero);

            AssertSent((Mend, AimKind.Unit, _stage.Hero));
        }

        /// <summary>Nothing is used, nobody walks, attacks or is selected, the reason is said, and the next click may still hit.</summary>
        [TestCase(Plain, Missed.Ground, NoEnemy)]
        [TestCase(Plain, Missed.TheOtherKind, NoEnemy)]
        [TestCase(Arrow, Missed.Ground, NoEnemy)]
        [TestCase(Arrow, Missed.TheOtherKind, NoEnemy)]
        [TestCase(Mend, Missed.Ground, OnlyMembers)]
        [TestCase(Mend, Missed.TheOtherKind, OnlyMembers)]
        [TestCase(Mend, Missed.Stranger, OnlyMembers)]
        [TestCase(Mend, Missed.Body, OnlyMembers)]
        public void Click_WhereItCantBeUsed_SaysWhy_AimingGoesOn(int slot, Missed missed, string reason)
        {
            var target = AddTarget(slot);
            var point = PointOn(slot, missed);
            _stage.Press(slot);

            _stage.Orders.Click(point);
            _stage.Draw();

            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(_stage.Hero));
            Assert.That(_stage.Aiming.IsAt(_stage.Hero, slot), Is.True);
            Assert.That(_stage.Reason, Is.EqualTo(reason));

            Click(target);
            AssertSent((slot, AimKind.Unit, target));
        }

        /// <summary>By its key, wherever the cursor is, or by a click on it: nothing is used or said, and a click then uses it.</summary>
        [Test]
        public void PressedAgain_DoesNothing_ClickUsesIt([Values(Plain, Arrow, Mend)] int slot, [Values] AimingStage.Again again, [Values] bool isOneFrame)
        {
            var target = AddTarget(slot);

            _stage.PressAgainAndAgain(slot, again, _stage.BodyOnScreen(target), isOneFrame);

            AssertGoesOn(slot, null);
            Click(target);
            AssertSent((slot, AimKind.Unit, target));
            Assert.That(_stage.Aiming.IsOn, Is.False);
        }

        /// <summary>Nor does it say what a click there would.</summary>
        [Test]
        public void PressedAgain_WhereItCantBeUsed_SaysNothing([Values(Plain, Arrow, Mend)] int slot)
        {
            _stage.PressAgainAndAgain(slot, AimingStage.Again.KeyOnTarget, PointOn(slot, Missed.TheOtherKind), isOneFrame: false);

            AssertGoesOn(slot, null);
        }

        /// <summary>
        /// What the click sends, played in the simulation: the use waits for a swing, the target leaves the reach, and the
        /// character walks up to it and uses the skill on it, though somebody else could be taken.
        /// </summary>
        [Test]
        public void Click_TargetLeavesWhileItWaits_StillTaken([Values(Plain, Arrow, Mend)] int slot)
        {
            RecreateStage(content => content.Skills.Find(skill => skill.Key == "battle_cry").ImpactTicks = 20);
            var target = AddTarget(slot);
            _stage.AddRat(_stage.Center + new float2(0.9f, 0f));
            _stage.Sim.EnableSystem<CharacterDecisionSystem>();
            _stage.Press(AimingStage.Cry);
            PlaySent();
            _stage.Press(slot);
            Click(target);
            PlaySent();
            Assert.That(OrderOfHero().UseAim.Unit, Is.EqualTo(target), "precondition: it waits");

            // Away from the other hero, which strikes whatever comes near it.
            _stage.Sim.Teleport(target, _stage.Center + new float2(-3.5f, -3.5f));
            for (int i = 0; i < 40 && OrderOfHero().HasUse; i++)
            {
                _stage.Sim.Tick();
            }

            Assert.That(_stage.Sim.RejectionReasons(), Is.Empty);
            Assert.That(OrderOfHero().HasUse, Is.False);
            Assert.That(_stage.Sim.EntityManager.GetComponentData<Swing>(_stage.Hero).Target, Is.EqualTo(target));
        }

        /// <summary>The click ended the aiming before the simulation knew: the line over the bar still says why nothing came of it.</summary>
        [Test]
        public void Click_NoWayToTheTarget_TheBarSaysSo([Values(Plain, Arrow)] int slot)
        {
            // The arena's corner cell, walled off.
            RecreateStage(content => content.Locations.Find(location => location.Key == "arena").BlockedCells.AddRange(new[] { new int2(8, 8), new int2(8, 9), new int2(9, 8) }));
            var target = _stage.AddRat(new float2(9.5f, 9.5f));
            _stage.Sim.EnableSystem<CharacterDecisionSystem>();
            _stage.Press(slot);
            Click(target);
            Assert.That(_stage.Aiming.IsOn, Is.False, "precondition: the click was taken");

            PlaySent();
            _stage.Draw();

            Assert.That(_stage.Reason, Is.EqualTo("No way there."));
            Assert.That(OrderOfHero().HasUse, Is.False);
        }

        [Test]
        public void Click_TargetDiesOnTheWay_TheBarSaysSo([Values(Plain, Arrow)] int slot)
        {
            // Far from the other heroes, which strike whatever comes near them, and more than a few steps out of the shot's reach.
            var target = _stage.AddRat(new float2(9.5f, 1.5f));
            _stage.Sim.EnableSystem<CharacterDecisionSystem>();
            _stage.Press(slot);
            Click(target);
            PlaySent();
            _stage.Draw();
            Assert.That((OrderOfHero().IsWalkingToUse, _stage.Aiming.IsOn, _stage.Reason), Is.EqualTo((true, false, (string?)null)), "precondition: on its way");

            _stage.Sim.RequestDamage(target, 100000);
            for (int i = 0; i < 3 && OrderOfHero().HasUse; i++)
            {
                _stage.Sim.Tick();
                _stage.Draw();
            }

            Assert.That(_stage.Reason, Is.EqualTo(NoEnemy));
            Assert.That(OrderOfHero().HasUse, Is.False);
        }

        /// <summary>A skill on all around, one for the group and a potion point at nobody, whoever is under the cursor.</summary>
        [Test]
        public void OtherSlots_AtOnce_NobodyNamed()
        {
            const int Potion = 9;
            _stage.Sim.Give(_stage.Hero, "rage_potion", 1);
            _stage.Bar.SetSlot(_stage.Hero, Potion, itemKey: "rage_potion");
            _stage.Draw();
            Hover(AddTarget(Plain));
            int[] slots = { AimingStage.Around, AimingStage.Cry, Potion };

            foreach (int slot in slots)
            {
                _stage.Press(slot);
                Assert.That(_stage.Aiming.IsOn, Is.False);
            }

            AssertSent(slots.Select(slot => (slot, AimKind.None, Entity.Null)).ToArray());
        }

        /// <summary>The skill isn't used on the one under the cursor: an enemy is attacked, a member gets no order.</summary>
        [Test]
        public void RightClick_OnTarget_EndsAndOrders([Values(Plain, Arrow, Mend)] int slot)
        {
            var target = AddTarget(slot);
            Hover(target);
            _stage.Press(slot);

            _stage.Orders.Order(_stage.BodyOnScreen(target));
            _stage.Draw();

            Assert.That(_stage.Aiming.IsOn, Is.False);
            var expected = slot == Mend ? Array.Empty<(SentCommandKind, Entity)>() : new[] { (SentCommandKind.Attack, target) };
            Assert.That(_stage.Bar.Orders.Sent.Select(sent => (sent.Kind, sent.Target)), Is.EqualTo(expected));
        }

        [Test]
        public void Esc_Ends([Values(Plain, Mend)] int slot)
        {
            using var input = new EditModeInput();
            using var windows = new GroupsWindowStage();
            var loop = windows.CreateLoop(_stage.Bar);
            windows.Panel.Controls.Start();
            _stage.Press(slot);

            input.Press(Key.Escape);
            loop.LateTick();
            input.Release();

            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        /// <summary>One aiming at a time, whichever kind, and a click goes by the one there is.</summary>
        [Test]
        public void OtherAimedSlotTakesOver_AndBack([Values(Plain, Arrow, Mend)] int slot, [Values(AimingStage.Circle, AimingStage.RaiseSlot)] int other)
        {
            _stage.ArmToRaise();
            var target = AddTarget(slot);
            _stage.Fall((_stage.Bar.Heroes[2], new float2(4.3f, 4.3f)));

            _stage.Press(slot);
            _stage.Press(other);
            _stage.Draw();
            Assert.That((_stage.Aiming.IsAt(_stage.Hero, other), _stage.Aiming.Kind), Is.EqualTo((true, other == AimingStage.Circle ? AimKind.Place : AimKind.Unit)));
            _stage.Press(slot);
            _stage.Draw();
            Assert.That(_stage.Aiming.IsAt(_stage.Hero, slot), Is.True);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);

            Click(target);

            AssertSent((slot, AimKind.Unit, target));
        }

        /// <summary>With no body left a raising ends; the aiming of another skill doesn't ask for one.</summary>
        [Test]
        public void LastBodyGone_AimingGoesOn()
        {
            _stage.ArmToRaise();
            _stage.Fall((_stage.Bar.Heroes[2], new float2(4.3f, 4.3f)));
            _stage.Press(Arrow);

            _stage.Sim.Queue(new ReviveRequest { Character = _stage.Bar.Heroes[2], Percent = 30 });
            _stage.Sim.Tick(12);
            _stage.Draw();

            Assert.That(_stage.Bar.Bodies.Count, Is.Zero, "precondition");
            Assert.That(_stage.Aiming.IsAt(_stage.Hero, Arrow), Is.True);
        }

        [Test]
        public void CoolsDown_Ends([Values(Plain, Mend)] int slot)
        {
            _stage.Press(slot);

            _stage.Cool(slot, 25);
            _stage.Draw();

            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Reason, Is.Null);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        [Test]
        public void ManaGone_Ends([Values(Plain, Arrow, Mend)] int slot)
        {
            RecreateStage(content => SkillIn(content, slot).ManaCost = 10);
            _stage.Press(slot);
            Assert.That(_stage.Aiming.IsOn, Is.True, "precondition");

            _stage.Sim.SetMana(_stage.Hero, 0);
            _stage.Draw();

            AssertEndedFor("Not enough mana.");
        }

        /// <summary>The aimed slot is pressed again before the frame sees that the mana is gone: the press does nothing, the aiming ends.</summary>
        [Test]
        public void ManaGone_PressedAgainInThatFrame_Ends([Values(Plain, Arrow, Mend)] int slot)
        {
            RecreateStage(content => SkillIn(content, slot).ManaCost = 10);
            _stage.Press(slot);
            _stage.Sim.SetMana(_stage.Hero, 0);

            _stage.Press(slot);
            _stage.Draw();

            AssertEndedFor("Not enough mana.");
            _stage.Draw(_stage.Bar.Ui.Config.RejectionSeconds + 1f);
            Assert.That(_stage.Reason, Is.Null, "said once");
        }

        /// <summary>
        /// A press without the mana doesn't aim: it is sent for the simulation to say why. With the mana back by the tick that
        /// handles it the use is refused all the same: the game picks nobody and no place, whoever is in reach.
        /// </summary>
        [TestCase(Plain, NotReady)]
        [TestCase(Arrow, NotReady)]
        [TestCase(Mend, NotReady)]
        [TestCase(AimingStage.RaiseSlot, NoBody)]
        [TestCase(AimingStage.Cone, NotReady)]
        [TestCase(AimingStage.Circle, NotReady)]
        [TestCase(AimingStage.Shot, NotReady)]
        public void NoManaAtThePress_BackByTheTick_NobodyPicked(int slot, string reason)
        {
            SurroundTheHero();
            _stage.Sim.SetMana(_stage.Hero, 0);
            _stage.Draw();

            _stage.Press(slot);
            Assert.That(_stage.Aiming.IsOn, Is.False);
            _stage.Sim.SetMana(_stage.Hero, 100);
            PlaySent();

            AssertRefusedBySimulation(slot, reason);
        }

        [TestCase(Plain)]
        [TestCase(Arrow)]
        [TestCase(Mend)]
        [TestCase(AimingStage.RaiseSlot)]
        [TestCase(AimingStage.Cone)]
        [TestCase(AimingStage.Circle)]
        public void NoMana_Press_SaysSo(int slot)
        {
            SurroundTheHero();
            _stage.Sim.SetMana(_stage.Hero, 0);
            _stage.Draw();

            _stage.Press(slot);
            PlaySent();

            AssertRefusedBySimulation(slot, "Not enough mana.");
        }

        [Test]
        public void Raise_WrongWeapon_Press_SaysSo()
        {
            SurroundTheHero();
            _stage.Sim.Equip(_stage.Hero, "great_axe", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            _stage.Draw();

            _stage.Press(AimingStage.RaiseSlot);
            PlaySent();

            AssertRefusedBySimulation(AimingStage.RaiseSlot, "Requirements not met.");
        }

        [Test]
        public void Raise_NoScrollLeft_Press_SaysSo()
        {
            SurroundTheHero();
            _stage.TakeScrolls();
            _stage.Draw();

            _stage.Press(AimingStage.ScrollSlot);
            PlaySent();

            AssertRefusedBySimulation(AimingStage.ScrollSlot, "None left.");
        }

        [Test]
        public void Raise_NoBodyHere_Press_SaysSo([Values(AimingStage.RaiseSlot, AimingStage.ScrollSlot)] int slot)
        {
            _stage.ArmToRaise();
            _stage.Sim.EnableSystem<CharacterDecisionSystem>();

            _stage.Press(slot);
            PlaySent();

            AssertRefusedBySimulation(slot, NoBody);
        }

        [Test]
        public void GearOff_Ends([Values(Plain, Arrow, Mend)] int slot)
        {
            RecreateStage(content => SkillIn(content, slot).Weapons = WeaponType.Wand);
            int hand = default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand);
            _stage.Sim.Equip(_stage.Hero, ReviveContent.Wand, hand);
            _stage.Draw();
            _stage.Press(slot);
            Assert.That(_stage.Aiming.IsOn, Is.True, "precondition");

            _stage.Sim.Equip(_stage.Hero, "great_axe", hand);
            _stage.Draw();

            AssertEndedFor("Requirements not met.");
        }

        /// <summary>The front one of the skill's kind under the cursor, though one of the other stands before both.</summary>
        [Test]
        public void Crowd_TheFrontOneOfTheKind([Values(Arrow, Mend)] int slot)
        {
            // Each a little further down the screen, so more to the front, the middle one to the side: their
            // figures share a spot, though a rat's is low.
            var places = new[] { new float2(4.2f, 5.9f), new float2(4.3f, 5.36f), new float2(3.76f, 5.46f) };
            var units = new Entity[places.Length];
            for (int i = 0; i < places.Length; i++)
            {
                bool isOther = i == places.Length - 1;
                units[i] = isOther == (slot == Mend) ? _stage.AddRat(places[i]) : _stage.Bar.Heroes[1 + (i % 2)];
                _stage.Move(units[i], places[i]);
            }

            var front = units[1];
            var point = _stage.SharedOnScreen(units);
            Assert.That(_stage.Bar.Pointer.Pick(point).Unit, Is.EqualTo(units[2]), "precondition: the other kind is in front");
            _stage.Press(slot);

            _stage.Orders.Click(point);

            AssertSent((slot, AimKind.Unit, front));
        }

        /// <summary>It died after the frame was drawn: it is still on the screen, but no living enemy any more.</summary>
        [Test]
        public void TargetJustDied_ClickSaysSo([Values(Plain, Arrow)] int slot)
        {
            var target = AddTarget(slot);
            _stage.Press(slot);
            var point = _stage.BodyOnScreen(target);
            _stage.Sim.RequestDamage(target, 100000);
            _stage.Sim.Tick();

            _stage.Orders.Click(point);
            _stage.Draw();

            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(_stage.Reason, Is.EqualTo(NoEnemy));
            Assert.That(_stage.Aiming.IsOn, Is.True);
        }

        /// <summary>
        /// A tick took the character away after the frame was drawn: nothing of it is read, and the aiming ends silently, for a press
        /// of the slot with the next frame.
        /// </summary>
        [Test]
        public void CharacterJustRecalled_EndsSilently([Values(Plain, Arrow, Mend)] int slot, [Values] bool isClick)
        {
            var target = AddTarget(slot);
            Hover(target);
            var point = _stage.BodyOnScreen(target);
            _stage.Press(slot);
            _stage.Sim.Recall(_stage.Sim.EntityManager.GetComponentData<GroupMember>(_stage.Hero).Group);

            if (isClick)
            {
                _stage.Orders.Click(point);
            }
            else
            {
                _stage.Press(slot);
                _stage.Draw();
            }

            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Reason, Is.Null);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        private void RecreateStage(Action<ContentDefinitions> change)
        {
            DisposeStage();
            _stage = new AimingStage(content => change(new ReviveContent().Add(content)), heroes: 3);
        }

        /// <summary>
        /// A rat, a living member and a body near the hero, who holds what raises one and decides; every aimed skill costs mana.
        /// </summary>
        private void SurroundTheHero()
        {
            string[] aimed = { "spark", "arrow", "mend", AreaContent.Sweep, AreaContent.Blast, ShootContent.Shoot, ReviveContent.Resurrection };
            RecreateStage(content => content.Skills.FindAll(skill => aimed.Contains(skill.Key)).ForEach(skill => skill.ManaCost = 10));
            _stage.ArmToRaise();
            _stage.AddRat(_stage.Center + new float2(-0.9f, 0f));
            _stage.Move(Member, _stage.Center + new float2(0f, 0.9f));
            _stage.Fall((_stage.Bar.Heroes[2], _stage.Center + new float2(-0.6f, -0.9f)));
            _stage.Sim.EnableSystem<CharacterDecisionSystem>();
        }

        /// <summary>In the last tick, for this reason only; nothing waits and the slot's skill isn't used.</summary>
        private void AssertRefusedBySimulation(int slot, string reason)
        {
            var sent = _stage.Bar.Orders.Sent.Single();
            Assert.That(sent.Slot, Is.EqualTo(slot));
            Assert.That(_stage.Sim.RejectionReasons(), Is.EqualTo(new[] { reason }));
            Assert.That(OrderOfHero().HasUse, Is.False);
            var used = sent.ItemId.IsNone ? sent.SkillId : new ContentId(ReviveContent.ReadScroll);
            Assert.That(_stage.Sim.EntityManager.GetComponentData<Swing>(_stage.Hero).SkillId, Is.Not.EqualTo(used));
        }

        private SkillDefinition SkillIn(ContentDefinitions content, int slot)
        {
            string key = slot == Plain ? "spark" : slot == Arrow ? "arrow" : "mend";
            return content.Skills.Find(skill => skill.Key == key);
        }

        private void AssertEndedFor(string reason)
        {
            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Reason, Is.EqualTo(reason));
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        /// <summary>One the slot's skill is for, in the blow's reach to the left of the hero: a rat, or a member for the heal.</summary>
        private Entity AddTarget(int slot)
        {
            var place = _stage.Center + new float2(-0.9f, 0f);
            if (slot != Mend)
            {
                return _stage.AddRat(place);
            }

            _stage.Move(Member, place);
            return Member;
        }

        /// <summary>One the slot's skill is for, that it doesn't reach from where the hero stands.</summary>
        private Entity AddFarTarget(int slot, Far far)
        {
            if (slot != Mend)
            {
                return _stage.AddRat(_stage.Center + (far == Far.BehindTheWall ? new float2(2.8f, 0f) : new float2(-3.5f, 3.5f)));
            }

            _stage.Move(Member, _stage.Center + new float2(0f, 4.2f));
            return Member;
        }

        /// <summary>Somebody or something is put where the slot can't be used; the screen point on it.</summary>
        private Vector2 PointOn(int slot, Missed missed)
        {
            var third = _stage.Bar.Heroes[2];
            var center = _stage.Center;
            switch (missed)
            {
                case Missed.TheOtherKind when slot == Mend:
                    return _stage.BodyOnScreen(_stage.AddRat(center + new float2(0f, 2f)));

                case Missed.TheOtherKind:
                    _stage.Move(third, center + new float2(0f, 0.9f));
                    return _stage.BodyOnScreen(third);

                case Missed.Body:
                    _stage.Fall((third, center + new float2(0f, 2f)));
                    return _stage.FallenOnScreen(third);

                case Missed.Stranger:
                    var stranger = _stage.Sim.Hire("stranger", "warrior");
                    _stage.Sim.SendGroup(_stage.Sim.CreateGroup(stranger), "arena");
                    _stage.Move(stranger, center + new float2(0f, 2f));
                    return _stage.BodyOnScreen(stranger);

                case Missed.Ground:
                    return _stage.OnScreen(center + new float2(3f, -3f));

                default:
                    throw new ArgumentOutOfRangeException(nameof(missed), missed, null);
            }
        }

        private void Hover(Entity unit)
        {
            _stage.Orders.Hover(_stage.BodyOnScreen(unit));
        }

        private void Click(Entity unit)
        {
            _stage.Orders.Click(_stage.BodyOnScreen(unit));
        }

        /// <summary>The last use sent reaches the simulation, in one tick.</summary>
        private void PlaySent()
        {
            var use = _stage.Bar.Orders.Sent.Last();
            _stage.Sim.Queue(new UseSkillBarSlotRequest { Character = use.Character, Slot = use.Slot, SkillId = use.SkillId, ItemId = use.ItemId, Aim = use.Aim });
            _stage.Sim.Tick();
        }

        private ManualOrder OrderOfHero()
        {
            return _stage.Sim.EntityManager.GetComponentData<ManualOrder>(_stage.Hero);
        }

        /// <summary>Nothing was used and this is said, or nothing; the slot is still aimed.</summary>
        private void AssertGoesOn(int slot, string? reason)
        {
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(_stage.Aiming.IsAt(_stage.Hero, slot), Is.True);
            Assert.That(_stage.Reason, Is.EqualTo(reason));
        }

        /// <summary>These uses and no other order.</summary>
        private void AssertSent(params (int Slot, AimKind Kind, Entity Unit)[] uses)
        {
            var sent = _stage.Bar.Orders.Sent;
            Assert.That(sent.Select(command => command.Kind), Is.All.EqualTo(SentCommandKind.UseSlot));
            Assert.That(sent.Select(command => (command.Slot, command.Aim.Kind, command.Aim.Unit)), Is.EqualTo(uses));
        }
    }
}
