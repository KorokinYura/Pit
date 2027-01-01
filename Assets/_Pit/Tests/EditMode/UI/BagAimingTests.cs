using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>
    /// A consumable used from the bag over the bottom bar and the field (<see cref="AimingStage"/>): the resurrection scroll is
    /// aimed first, as from its slot, which the hero's bar has too. Three heroes, the first one selected.
    /// </summary>
    public sealed class BagAimingTests
    {
        private const int ScrollSlot = AimingStage.ScrollSlot;
        private const string Potion = "rage_potion";

        private readonly ContentId _scroll = new ContentId(ReviveContent.Scroll);
        private AimingStage _stage = null!;

        /// <summary>Why the scroll can't be used at the click.</summary>
        public enum Unusable
        {
            NoBody = 0,
            NoneLeft = 20,
            OnAutobattle = 30,
            Dead = 40,
        }

        /// <summary>How the player calls the aiming off.</summary>
        public enum CalledOff
        {
            RightClickInTheWorld = 0,
            RightClickOnASlot = 10,
            OtherSelected = 20,
        }

        private SimTestWorld Sim => _stage.Sim;

        private Entity Hero => _stage.Hero;

        private Entity Member => _stage.Bar.Heroes[1];

        private Entity Other => _stage.Bar.Heroes[2];

        [SetUp]
        public void CreateStage()
        {
            _stage = new AimingStage(content => new ReviveContent().Add(content), heroes: 3);
            _stage.ArmToRaise();
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage?.Dispose();
            _stage = null!;
        }

        /// <summary>On the bar or not; no slot is framed, since none is aimed.</summary>
        [Test]
        public void Scroll_BodyHere_Aims_SendsNothing([Values] bool isOnBar)
        {
            LetMemberFall();
            if (!isOnBar)
            {
                _stage.Bar.SetSlot(Hero, ScrollSlot);
            }

            Use(Hero);
            DrawThree();

            AssertAimedBy(Hero);
            Assert.That(_stage.Aiming.Target, Is.EqualTo(SkillTarget.FallenAlly));
            Assert.That(_stage.Bar.View.Slots.Any(slot => slot.Lit.enabled), Is.False);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(_stage.Reason, Is.Null);
        }

        [Test]
        public void Scroll_ClickOnBodyOrEntry_UsedOnThatOne_AndEnds([Values] bool isEntry)
        {
            LetMemberFall();
            StartAiming();

            if (isEntry)
            {
                Assert.That(_stage.Bar.Strike.TryStrikeMember(Member), Is.True);
            }
            else
            {
                _stage.Orders.Click(_stage.FallenOnScreen(Member));
            }

            AssertSent(Hero, _scroll, AimKind.Unit, Member);
            Assert.That(_stage.Aiming.IsOn, Is.False);
        }

        [Test]
        public void Scroll_ClickedAgain_DoesNothing([Values] bool isOneFrame)
        {
            LetMemberFall();
            for (int i = 0; i < 3; i++)
            {
                Use(Hero);
                if (!isOneFrame)
                {
                    _stage.Draw(0.004f);
                }
            }

            _stage.Draw();

            AssertAimedBy(Hero);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        /// <summary>In the bar's words, and nothing is sent, as from a slot; also out of another character's bag.</summary>
        [Test]
        public void CoolsDown_SaysHowLong_SendsNothing([Values] bool isSelected)
        {
            var user = isSelected ? Hero : Other;
            Sim.Give(user, Potion, 1);
            Cool(user, 25);
            _stage.Draw();

            UsePotion(user);
            _stage.Draw();

            Assert.That(_stage.Reason, Is.EqualTo($"{_stage.Bar.Assets.ItemName(new ContentId(Potion))}: 3 s"));
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(Hero));
        }

        /// <summary>Waiting doesn't help, or nobody takes the order: the simulation says why, as for a slot.</summary>
        [Test]
        public void CoolsDown_ButBlocked_Sent([Values(Unusable.NoneLeft, Unusable.OnAutobattle)] Unusable why)
        {
            if (why == Unusable.OnAutobattle)
            {
                Sim.Give(Hero, Potion, 1);
            }

            Hinder(why);
            Cool(Hero, 25);
            _stage.Draw();

            UsePotion(Hero);
            _stage.Draw();

            Assert.That(_stage.Reason, Is.Null);
            AssertSent(Hero, new ContentId(Potion), AimKind.None, Entity.Null);
        }

        /// <summary>It is sent with nobody named, for the simulation to say why; the selection stays.</summary>
        [Test]
        public void Scroll_CantBeUsedNow_Sent([Values] Unusable why)
        {
            if (why != Unusable.NoBody)
            {
                LetMemberFall();
            }

            var user = why == Unusable.Dead ? Member : Hero;
            Hinder(why);
            _stage.Draw();

            Use(user);

            Assert.That(_stage.Aiming.IsOn, Is.False);
            AssertSent(user, _scroll, AimKind.None, Entity.Null);
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(Hero));
        }

        /// <summary>The bag's owner is selected in the same step, so the aiming isn't called off as another character's.</summary>
        [Test]
        public void Scroll_OtherCharactersBag_SelectsItAndAims()
        {
            LetMemberFall();
            Sim.Give(Other, ReviveContent.Scroll, 1);
            _stage.Draw();

            Use(Other);
            DrawThree();

            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(Other));
            AssertAimedBy(Other);
            _stage.Orders.Click(_stage.FallenOnScreen(Member));
            AssertSent(Other, _scroll, AimKind.Unit, Member);
        }

        [Test]
        public void Scroll_LastOneGone_Ends_SaysNoneLeft([Values] bool isOnBar)
        {
            LetMemberFall();
            if (!isOnBar)
            {
                _stage.Bar.SetSlot(Hero, ScrollSlot);
            }

            StartAiming();

            _stage.TakeScrolls();
            _stage.Draw();

            AssertEnded("None left.");
        }

        /// <summary>Another stack of it will do: the aiming is the item's, not the bag slot's.</summary>
        [Test]
        public void Scroll_MovedInTheBag_AimingGoesOn()
        {
            LetMemberFall();
            StartAiming();

            _stage.TakeScrolls();
            Sim.Put(Sim.InventoryOf(Hero), 5, ReviveContent.Scroll, 1);
            _stage.Draw();

            AssertAimedBy(Hero);
        }

        /// <summary>Said, unlike for a slot, whose cooldown shows on it: the scroll need not be on the bar.</summary>
        [Test]
        public void Scroll_CoolsDown_Ends_SaysHowLong([Values] bool isOnBar)
        {
            LetMemberFall();
            StartAiming();

            _stage.Cool(ScrollSlot, 100);
            if (!isOnBar)
            {
                _stage.Bar.SetSlot(Hero, ScrollSlot);
            }

            _stage.Draw();

            AssertEnded($"{_stage.Bar.Assets.ItemName(_scroll)}: 10 s");
        }

        /// <summary>The bag changes only in ticks, so a frame without a new one doesn't read it.</summary>
        [Test]
        public void Scroll_NoNewTick_NotReadAgain()
        {
            LetMemberFall();
            StartAiming();
            _stage.TakeScrolls();

            DrawOnRealTicks();
            AssertAimedBy(Hero);

            Sim.Tick();
            DrawOnRealTicks();
            AssertEnded("None left.");
        }

        [Test]
        public void Scroll_GoneInTheFrameItsAimingBegan_Ends()
        {
            LetMemberFall();
            Use(Hero);
            AssertAimedBy(Hero);

            _stage.TakeScrolls();
            Sim.Tick();
            DrawOnRealTicks();

            AssertEnded("None left.");
        }

        /// <summary>A whole frame of the bar with a new tick, in which the aimed item is read.</summary>
        [Test]
        public void Scroll_Aimed_BarRefresh_NoAllocation()
        {
            LetMemberFall();
            StartAiming();
            DrawThree();

            Assert.That(() => _stage.Bar.Controller.Refresh(_stage.Now), Is.Not.AllocatingGCMemory());

            AssertAimedBy(Hero);
        }

        /// <summary>A free camera follows again, as after any other change of the selected character.</summary>
        [Test]
        public void Scroll_OtherCharactersBag_CameraFollowsIt()
        {
            LetMemberFall();
            Sim.Give(Other, ReviveContent.Scroll, 1);
            _stage.Camera.Sync();
            _stage.Camera.Pan(new Vector2(40f, -20f));
            _stage.Camera.Sync();
            Assert.That(_stage.Camera.IsFollowing, Is.False, "precondition");

            Use(Other);
            _stage.Camera.Sync();

            AssertAimedBy(Other);
            Assert.That(_stage.Camera.IsFollowing, Is.True);
        }

        [Test]
        public void Scroll_OwnerDiesOrGoesOnAutobattle_EndsSilently([Values] bool isDead)
        {
            LetMemberFall();
            StartAiming();

            if (isDead)
            {
                _stage.Fall((Hero, _stage.Center));
            }
            else
            {
                Sim.SetControlMode(Hero, ControlMode.Auto);
                _stage.Draw();
            }

            AssertEnded(null);
        }

        [Test]
        public void Scroll_LastBodyGone_Ends_SaysSo()
        {
            LetMemberFall();
            StartAiming();

            Sim.Rejoin(Sim.EntityManager.GetComponentData<GroupMember>(Hero).Group);
            _stage.Draw();

            AssertEnded("Nobody to raise here.");
        }

        [Test]
        public void Scroll_CalledOff([Values] CalledOff how)
        {
            LetMemberFall();
            StartAiming();

            switch (how)
            {
                case CalledOff.RightClickInTheWorld:
                    // At the hero itself, which orders nothing.
                    _stage.Orders.Order(_stage.BodyOnScreen(Hero));
                    break;
                case CalledOff.RightClickOnASlot:
                    _stage.Bar.Click(_stage.Bar.View.Slots[AimingStage.Cry], PointerEventData.InputButton.Right);
                    break;
                case CalledOff.OtherSelected:
                    Assert.That(_stage.Bar.Selection.TrySelect(Other), Is.True);
                    break;
            }

            _stage.Draw();

            AssertEnded(null);
            Assert.That(_stage.Bar.Bar.Sent, Is.Empty, "no slot is looped");
        }

        /// <summary>The world's input hears of the same right click: it is over the UI, so it isn't the one that calls the aiming off.</summary>
        [Test]
        public void Scroll_TheRightClickItself_DoesNotCallItOff([Values] bool isWorldFirst)
        {
            LetMemberFall();
            _stage.Bar.OverUi.IsOver = true;
            var cursor = _stage.OnScreen(_stage.Center);
            if (isWorldFirst)
            {
                _stage.Orders.Order(cursor);
            }

            Use(Hero);
            if (!isWorldFirst)
            {
                _stage.Orders.Order(cursor);
            }

            _stage.Draw();

            AssertAimedBy(Hero);
        }

        /// <summary>The scroll's own slot takes the aiming over and gets its frame, and the bag takes it back.</summary>
        [Test]
        public void Scroll_ItsSlotPressed_TakesOver_AndBack()
        {
            LetMemberFall();
            StartAiming();

            _stage.Press(ScrollSlot);
            _stage.Draw();
            Assert.That((_stage.Aiming.IsAt(Hero, ScrollSlot), _stage.Aiming.IsFromBag(Hero, _scroll)), Is.EqualTo((true, false)));
            Assert.That(_stage.Bar.View.Slots[ScrollSlot].Lit.enabled, Is.True);

            StartAiming();
            Assert.That(_stage.Bar.View.Slots[ScrollSlot].Lit.enabled, Is.False);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        [Test]
        public void Potion_WhileAiming_UsedAtOnce_AimingGoesOn()
        {
            LetMemberFall();
            Sim.Give(Hero, Potion, 1);
            StartAiming();

            _stage.Bar.BagUse.Use(Hero, new ContentId(Potion));
            _stage.Draw();

            AssertSent(Hero, new ContentId(Potion), AimKind.None, Entity.Null);
            AssertAimedBy(Hero);
        }

        /// <summary>The scroll aimed from the bag reaches the simulation and raises the member, one scroll spent.</summary>
        [Test]
        public void Scroll_Played_RaisesTheMember()
        {
            LetMemberFall();
            Sim.EnableSystem<CharacterDecisionSystem>();
            StartAiming();
            _stage.Orders.Click(_stage.FallenOnScreen(Member));

            var sent = _stage.Bar.Orders.Sent.Single();
            Sim.Queue(new UseBagItemRequest { Character = sent.Character, ItemId = sent.ItemId, Aim = sent.Aim });
            // Used and landed, then the time it takes to get up.
            Sim.Tick(3 + Sim.GetSingleton<SimConfig>().RiseTicks);

            Assert.That(Sim.EntityManager.IsComponentEnabled<Fallen>(Member), Is.False);
            Assert.That(Sim.CountOf(Hero, ReviveContent.Scroll), Is.Zero);
        }

        private void LetMemberFall()
        {
            _stage.Fall((Member, _stage.Center + new float2(-0.9f, 0f)));
        }

        private void Hinder(Unusable why)
        {
            switch (why)
            {
                case Unusable.NoneLeft:
                    _stage.TakeScrolls();
                    break;
                case Unusable.OnAutobattle:
                    Sim.SetControlMode(Hero, ControlMode.Auto);
                    break;
                case Unusable.Dead:
                    Sim.Put(Sim.InventoryOf(Member), 0, ReviveContent.Scroll, 1);
                    break;
            }
        }

        /// <summary>The right click on the scroll in this character's bag.</summary>
        private void Use(Entity character)
        {
            _stage.Bar.BagUse.Use(character, _scroll);
        }

        private void UsePotion(Entity character)
        {
            _stage.Bar.BagUse.Use(character, new ContentId(Potion));
        }

        /// <summary>The potion's skill cools down for so many ticks more.</summary>
        private void Cool(Entity character, uint ticks)
        {
            var skill = Sim.GetSingleton<ContentDatabase>().Blob.Value.UsedSkill(default, new ContentId(Potion));
            new SkillCooldownEditor(Sim.EntityManager.GetBuffer<SkillCooldown>(character)).SetReadyTick(skill, Sim.CurrentTick + ticks);
        }

        private void StartAiming()
        {
            Use(Hero);
            _stage.Draw();
            AssertAimedBy(Hero);
        }

        /// <summary>The bar's frame as in the game: it has a new tick only if the simulation ticked since the last.</summary>
        private void DrawOnRealTicks()
        {
            _stage.Bar.SelectOnRealTicks();
            _stage.Bar.DrawBar(_stage.Now);
        }

        private void DrawThree()
        {
            for (int frame = 0; frame < 3; frame++)
            {
                _stage.Draw();
            }
        }

        private void AssertAimedBy(Entity character)
        {
            Assert.That(_stage.Aiming.IsFromBag(character, _scroll), Is.True);
        }

        private void AssertEnded(string? reason)
        {
            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Reason, Is.EqualTo(reason));
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        private void AssertSent(Entity character, ContentId item, AimKind kind, Entity unit)
        {
            var sent = _stage.Bar.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Character, sent.ItemId, sent.Aim.Kind, sent.Aim.Unit), Is.EqualTo((SentCommandKind.UseBagItem, character, item, kind, unit)));
        }
    }
}
