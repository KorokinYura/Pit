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

        private AimingStage _stage = null!;

        /// <summary>What the cursor is on where a slot can't be used.</summary>
        public enum Missed
        {
            Ground = 0,
            /// <summary>A living member for an attack, an enemy for the heal.</summary>
            TheOtherKind = 10,
            /// <summary>One of the kind the skill is for, too far off.</summary>
            OutOfReach = 20,
            BehindTheWall = 30,
            Body = 40,
            Stranger = 50,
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
        [TestCase(Plain, Missed.OutOfReach, "Out of range.")]
        [TestCase(Arrow, Missed.Ground, NoEnemy)]
        [TestCase(Arrow, Missed.OutOfReach, "Out of range.")]
        [TestCase(Arrow, Missed.BehindTheWall, "No clear shot.")]
        [TestCase(Mend, Missed.Ground, OnlyMembers)]
        [TestCase(Mend, Missed.TheOtherKind, OnlyMembers)]
        [TestCase(Mend, Missed.Stranger, OnlyMembers)]
        [TestCase(Mend, Missed.Body, OnlyMembers)]
        [TestCase(Mend, Missed.OutOfReach, "Out of range.")]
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

        /// <summary>
        /// The same slot again where a click on an enemy would be refused, or on a member out of reach: nothing is used, the words
        /// are the click's, and the next press may still hit.
        /// </summary>
        [TestCase(Plain, Missed.Ground, NoEnemy)]
        [TestCase(Plain, Missed.TheOtherKind, NoEnemy)]
        [TestCase(Plain, Missed.OutOfReach, "Out of range.")]
        [TestCase(Arrow, Missed.Ground, NoEnemy)]
        [TestCase(Arrow, Missed.TheOtherKind, NoEnemy)]
        [TestCase(Arrow, Missed.OutOfReach, "Out of range.")]
        [TestCase(Arrow, Missed.BehindTheWall, "No clear shot.")]
        [TestCase(Mend, Missed.OutOfReach, "Out of range.")]
        public void SecondPress_WhereItCantBeUsed_SaysWhy_AimingGoesOn(int slot, Missed missed, string reason)
        {
            var target = AddTarget(slot);
            _stage.Orders.Hover(PointOn(slot, missed));

            _stage.Press(slot);
            _stage.Press(slot);
            _stage.Draw();

            AssertGoesOn(slot, reason);

            Hover(target);
            _stage.Press(slot);
            AssertSent((slot, AimKind.Unit, target));
            Assert.That(_stage.Aiming.IsOn, Is.False);
        }

        /// <summary>By the key or by a second click on the slot, over the bar nobody is under the cursor, whoever stands behind it.</summary>
        [Test]
        public void SecondPress_OverUi_NoEnemyThere([Values(Plain, Arrow)] int slot, [Values] bool isClick)
        {
            var target = AddTarget(slot);
            _stage.Bar.OverUi.IsOver = true;
            Hover(target);

            PressTwice(slot, isClick);
            _stage.Draw();

            AssertGoesOn(slot, NoEnemy);
        }

        /// <summary>The member under the cursor, though the user itself is more wounded.</summary>
        [Test]
        public void SecondPress_Heal_OnMember([Values] bool isWounded)
        {
            var target = AddTarget(Mend);
            SetHealth(_stage.Hero, 1);
            if (isWounded)
            {
                SetHealth(target, 5);
            }

            _stage.Draw();
            Hover(target);

            PressTwice(Mend, isClick: false);

            AssertSent((Mend, AimKind.Unit, target));
            Assert.That(_stage.Aiming.IsOn, Is.False);
        }

        /// <summary>With no living member under the cursor the heal goes to the user itself, though a member is more wounded.</summary>
        [TestCase(Missed.Ground)]
        [TestCase(Missed.TheOtherKind)]
        [TestCase(Missed.Stranger)]
        [TestCase(Missed.Body)]
        public void SecondPress_Heal_OnNobody_TheUserItself(Missed missed)
        {
            SetHealth(AddTarget(Mend), 1);
            _stage.Orders.Hover(PointOn(Mend, missed));

            PressTwice(Mend, isClick: false);
            _stage.Draw();

            AssertSent((Mend, AimKind.Unit, _stage.Hero));
            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Reason, Is.Null);
        }

        /// <summary>Also with a member behind the bar.</summary>
        [Test]
        public void SecondPress_Heal_OverUi_TheUserItself([Values] bool isClick)
        {
            var target = AddTarget(Mend);
            _stage.Bar.OverUi.IsOver = true;
            Hover(target);

            PressTwice(Mend, isClick);

            AssertSent((Mend, AimKind.Unit, _stage.Hero));
            Assert.That(_stage.Aiming.IsOn, Is.False);
        }

        /// <summary>
        /// What the second press sends, played in the simulation: the use waits for a swing, the target leaves the reach, and the
        /// use is refused, though somebody else could be taken.
        /// </summary>
        [Test]
        public void SecondPress_TargetLostWhileItWaits_Refused([Values(Plain, Arrow, Mend)] int slot)
        {
            RecreateStage(content => content.Skills.Find(skill => skill.Key == "battle_cry").ImpactTicks = 20);
            var target = AddTarget(slot);
            _stage.AddRat(_stage.Center + new float2(0.9f, 0f));
            _stage.Sim.EnableSystem<CharacterDecisionSystem>();
            Hover(target);
            _stage.Press(AimingStage.Cry);
            PlaySent();
            PressTwice(slot, isClick: false);
            PlaySent();
            Assert.That(OrderOfHero().UseAim.Unit, Is.EqualTo(target), "precondition: it waits");

            _stage.Sim.Teleport(target, _stage.Center + new float2(-3.5f, 3.5f));
            for (int i = 0; i < 40 && OrderOfHero().HasUse; i++)
            {
                _stage.Sim.Tick();
            }

            Assert.That(_stage.Sim.RejectionReasons(), Is.EqualTo(new[] { "Out of range." }));
            Assert.That(OrderOfHero().HasUse, Is.False);
        }

        /// <summary>In one frame, or with one of a few milliseconds between: the use is sent in the second press, on the one under the cursor.</summary>
        [Test]
        public void TwoQuickPresses_SentAtOnce([Values(Plain, Arrow, Mend)] int slot, [Values] bool isNextFrame)
        {
            var target = AddTarget(slot);
            Hover(target);

            _stage.Press(slot);
            if (isNextFrame)
            {
                _stage.Draw(0.004f);
            }

            _stage.Press(slot);

            AssertSent((slot, AimKind.Unit, target));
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

        [Test]
        public void RightClick_Ends([Values(Plain, Arrow, Mend)] int slot)
        {
            Hover(AddTarget(slot));
            _stage.Press(slot);

            _stage.Orders.CancelAim();
            _stage.Draw();

            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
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

        /// <summary>
        /// A press without the mana doesn't aim: it is sent for the simulation to say why, naming nobody to be taken, so that mana
        /// that comes back by then doesn't let the game pick somebody.
        /// </summary>
        [Test]
        public void NoMana_Press_NeverPicksSomebody([Values(Plain, Arrow, Mend)] int slot)
        {
            RecreateStage(content => SkillIn(content, slot).ManaCost = 10);
            AddTarget(slot);
            _stage.Sim.SetMana(_stage.Hero, 0);
            _stage.Draw();

            _stage.Press(slot);

            Assert.That(_stage.Aiming.IsOn, Is.False);
            AssertSent((slot, AimKind.Unit, Entity.Null));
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

        /// <summary>A tick took the character away after the frame was drawn: nothing of it is read, and the aiming ends silently.</summary>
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
            }

            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        private void RecreateStage(Action<ContentDefinitions> change)
        {
            DisposeStage();
            _stage = new AimingStage(content => change(new ReviveContent().Add(content)), heroes: 3);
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

                case Missed.OutOfReach when slot == Mend:
                    _stage.Move(third, center + new float2(0f, 4.2f));
                    return _stage.BodyOnScreen(third);

                case Missed.OutOfReach:
                    return _stage.BodyOnScreen(_stage.AddRat(center + new float2(-3.5f, 3.5f)));

                case Missed.BehindTheWall:
                    return _stage.BodyOnScreen(_stage.AddRat(center + new float2(2.8f, 0f)));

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

        private void SetHealth(Entity unit, int current)
        {
            _stage.Sim.EntityManager.SetComponentData(unit, new Health { Current = current });
        }

        private void PressTwice(int slot, bool isClick)
        {
            for (int i = 0; i < 2; i++)
            {
                if (isClick)
                {
                    _stage.Bar.Click(_stage.Bar.View.Slots[slot]);
                }
                else
                {
                    _stage.Press(slot);
                }
            }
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

        /// <summary>Nothing was used and the reason is said; the slot is still aimed.</summary>
        private void AssertGoesOn(int slot, string reason)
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
