using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.Presentation
{
    /// <summary>Aiming skills with the mouse, over the bottom bar and the field (<see cref="AimingStage"/>).</summary>
    public sealed class AimingTests
    {
        private const int EmptySlot = 8;
        // A stage of its own fills these (RaisingStage).
        private const int RaiseSlot = AimingStage.RaiseSlot;
        private const int ScrollSlot = AimingStage.ScrollSlot;

        // In the scroll's reach from the stage's middle, and only in the resurrection's.
        private readonly float2 _near = new float2(4.3f, 5.5f);
        private readonly float2 _far = new float2(2.5f, 5.5f);

        private AimingStage _stage = null!;

        /// <summary>What a click names nobody on.</summary>
        public enum NotRaised
        {
            Ground = 0,
            Member = 10,
            Enemy = 20,
        }

        private float2 Place => _stage.Center + new float2(1.5f, 0.5f);

        [SetUp]
        public void CreateStage()
        {
            // A cone for whoever holds a one-handed sword, which every hero does.
            _stage = new AimingStage(content => new StunContent().Add(content).Skills.Find(skill => skill.Key == AreaContent.Sweep).Weapons = WeaponType.OneHandedSword);
            foreach (var hero in _stage.Bar.Heroes)
            {
                Hold(hero, "iron_sword");
            }

            _stage.Draw();
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        [Test]
        public void Key_BeginsAiming_SendsNothing([Values(AimingStage.Cone, AimingStage.Circle, AimingStage.Shot)] int slot)
        {
            _stage.Press(slot);
            _stage.Draw();

            Assert.That(_stage.Aiming.IsAt(_stage.Hero, slot), Is.True);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        [Test]
        public void SlotClick_BeginsAiming_SendsNothing()
        {
            _stage.Bar.OverUi.IsOver = true;

            _stage.Bar.Click(_stage.Bar.View.Slots[AimingStage.Cone]);

            Assert.That(_stage.Aiming.IsAt(_stage.Hero, AimingStage.Cone), Is.True);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        [Test]
        public void Click_Strikes_OneRequest_NoMove()
        {
            _stage.Aim(AimingStage.Circle, Place);

            _stage.Orders.Click(_stage.OnScreen(Place));

            AssertStruck(AimingStage.Circle, AreaContent.Blast, Place);
        }

        /// <summary>A click on a unit strikes where it stands under the cursor: it neither attacks nor selects.</summary>
        [Test]
        public void Click_OnUnit_StrikesOnly()
        {
            _stage.Aim(AimingStage.Circle, Place);

            _stage.Orders.Click(_stage.BodyOnScreen(_stage.Bar.Heroes[1]));

            Assert.That(_stage.Bar.Orders.Sent.Single().Kind, Is.EqualTo(SentCommandKind.UseSlot));
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(_stage.Hero));
        }

        /// <summary>The simulation walks the hero up to it.</summary>
        [Test]
        public void Click_PastRange_SendsThePlaceAsClicked()
        {
            var far = _stage.Center + new float2(0f, 4.4f);
            _stage.Aim(AimingStage.Circle, far);

            _stage.Orders.Click(_stage.OnScreen(far));

            AssertStruck(AimingStage.Circle, AreaContent.Blast, far);
        }

        /// <summary>By its key, wherever the cursor is, or by a click on it: nothing is used or said, and a click then strikes.</summary>
        [Test]
        public void PressedAgain_DoesNothing_ClickStrikes([Values(AimingStage.Cone, AimingStage.Circle, AimingStage.Shot)] int slot, [Values] AimingStage.Again again, [Values] bool isOneFrame)
        {
            _stage.PressAgainAndAgain(slot, again, _stage.OnScreen(Place), isOneFrame);

            Assert.That(_stage.Aiming.IsAt(_stage.Hero, slot), Is.True);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(_stage.Reason, Is.Null);
            Assert.That(Framed(), Is.EqualTo(new[] { slot }));

            _stage.Orders.Click(_stage.OnScreen(Place));
            string skill = slot == AimingStage.Cone ? AreaContent.Sweep : slot == AimingStage.Circle ? AreaContent.Blast : ShootContent.Shoot;
            AssertStruck(slot, skill, Place);
        }

        [Test]
        public void OtherSlot_Switches()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Press(AimingStage.Circle);
            _stage.Draw();

            Assert.That(_stage.Aiming.IsAt(_stage.Hero, AimingStage.Circle), Is.True);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(Framed(), Is.EqualTo(new[] { AimingStage.Circle }));
        }

        /// <summary>From the frame of the key to the strike.</summary>
        [Test]
        public void AimedSlot_FramedWhileAiming()
        {
            Assert.That(Framed(), Is.Empty, "nothing is aimed");

            _stage.Aim(AimingStage.Circle, Place);
            Assert.That(Framed(), Is.EqualTo(new[] { AimingStage.Circle }));
            _stage.Draw();
            Assert.That(Framed(), Is.EqualTo(new[] { AimingStage.Circle }), "it stays");

            _stage.Orders.Click(_stage.OnScreen(Place));
            _stage.Draw();
            Assert.That(_stage.Bar.Orders.Sent, Has.Count.EqualTo(1), "precondition: struck");
            Assert.That(Framed(), Is.Empty);
        }

        /// <summary>The frame is the slot's, not the place's: another page hides it, and a slot of that page is framed at its own place.</summary>
        [Test]
        public void AimedSlot_FramedOnItsPageOnly()
        {
            const int OnSecondPage = 2;
            _stage.Bar.SetSlot(_stage.Hero, _stage.Bar.Ui.Config.SlotsPerPage + OnSecondPage, skillKey: AreaContent.Sweep);
            _stage.Aim(AimingStage.Circle, Place);

            _stage.Bar.Click(_stage.Bar.View.PageUp);
            _stage.Draw();
            Assert.That(Framed(), Is.Empty, "another page");
            Assert.That(_stage.Aiming.IsOn, Is.True, "still aimed");
            _stage.Bar.Click(_stage.Bar.View.PageDown);
            _stage.Draw();
            Assert.That(Framed(), Is.EqualTo(new[] { AimingStage.Circle }), "back");

            _stage.Bar.Click(_stage.Bar.View.PageUp);
            _stage.Draw();
            _stage.Press(OnSecondPage);
            _stage.Draw();
            Assert.That(Framed(), Is.EqualTo(new[] { OnSecondPage }));
        }

        [Test]
        public void AimedSlot_Looped_LightRunsOnUnderTheFrame()
        {
            _stage.Bar.SetSlot(_stage.Hero, AimingStage.Cone, skillKey: AreaContent.Sweep, isLooped: true);
            _stage.Draw();
            var light = _stage.Bar.View.Slots[AimingStage.Cone].Light;
            Assert.That(light.enabled, Is.True, "precondition");

            _stage.Aim(AimingStage.Cone, Place);
            Assert.That((light.enabled, Framed().Single()), Is.EqualTo((true, AimingStage.Cone)));

            _stage.Orders.Order(_stage.OnScreen(Place));
            _stage.Draw();
            Assert.That(light.enabled, Is.True);
            Assert.That(Framed(), Is.Empty);
        }

        /// <summary>A drag lights every slot that would take it, and takes only its own light back.</summary>
        [Test]
        public void AimedSlot_FramedAfterADrag()
        {
            _stage.Bar.Unlock();
            _stage.Aim(AimingStage.Cone, Place);
            var dragged = _stage.Bar.View.Slots[AimingStage.Cry];

            _stage.Bar.BeginDrag(dragged);
            _stage.Draw();
            Assert.That(Framed(), Has.Member(AimingStage.Cone).And.Member(EmptySlot).And.No.Member(AimingStage.Cry), "the targets");
            _stage.Bar.EndDrag(dragged, _stage.Bar.View.gameObject);
            _stage.Draw();

            Assert.That(Framed(), Is.EqualTo(new[] { AimingStage.Cone }));
        }

        [Test]
        public void AimedSlot_SteadyBar_NoAllocation()
        {
            const float Now = 1000f;
            _stage.Aim(AimingStage.Cone, Place);
            _stage.Bar.Controller.Refresh(Now);
            _stage.Bar.Controller.Refresh(Now);
            Assert.That(Framed(), Is.EqualTo(new[] { AimingStage.Cone }), "precondition");

            Assert.That(() => _stage.Bar.Controller.Refresh(Now), Is.Not.AllocatingGCMemory());
        }

        /// <summary>A skill that isn't aimed goes at once and the aimed one waits on.</summary>
        [Test]
        public void SkillWithoutAim_WhileAiming_GoesAtOnce_AimingStays()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Press(AimingStage.Cry);
            _stage.Draw();

            Assert.That(_stage.Bar.Orders.Sent.Single().Slot, Is.EqualTo(AimingStage.Cry));
            Assert.That(_stage.Aiming.IsAt(_stage.Hero, AimingStage.Cone), Is.True);
        }

        /// <summary>One click calls the aiming off and is the order it would be without one.</summary>
        [Test]
        public void RightClick_OnGround_EndsAndWalks()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Orders.Order(_stage.OnScreen(Place));
            _stage.Draw();

            Assert.That((_stage.Aiming.IsOn, _stage.Shape.IsShown), Is.EqualTo((false, false)));
            Assert.That(Framed(), Is.Empty);
            var sent = _stage.Bar.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Character), Is.EqualTo((SentCommandKind.Move, _stage.Hero)));
            Assert.That(math.distance(sent.Position, _stage.Bar.Watched.Origin + Place), Is.LessThan(1e-3f));
        }

        [Test]
        public void RightClick_OnEnemy_EndsAndAttacks()
        {
            var rat = _stage.AddRat(Place);
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Orders.Order(_stage.BodyOnScreen(rat));

            Assert.That(_stage.Aiming.IsOn, Is.False);
            var sent = _stage.Bar.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Character, sent.Target), Is.EqualTo((SentCommandKind.Attack, _stage.Hero, rat)));
        }

        [Test]
        public void Stop_EndsAndStops()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Orders.Stop();

            Assert.That(_stage.Aiming.IsOn, Is.False);
            var sent = _stage.Bar.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Character), Is.EqualTo((SentCommandKind.Stop, _stage.Hero)));
        }

        [Test]
        public void RightClick_OffTheMap_OnlyEnds()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Orders.Order(_stage.OnScreen(new float2(-2.5f, 3.5f)));
            _stage.Draw();

            AssertEnded();
        }

        [Test]
        public void RightClick_OnOtherGroupsCharacter_EndsAndWalks()
        {
            var stranger = _stage.Sim.Hire("stranger", "warrior");
            _stage.Sim.SendGroup(_stage.Sim.CreateGroup(stranger), "arena");
            _stage.Move(stranger, Place);
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Orders.Order(_stage.BodyOnScreen(stranger));

            Assert.That(_stage.Aiming.IsOn, Is.False);
            var sent = _stage.Bar.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Character), Is.EqualTo((SentCommandKind.Move, _stage.Hero)));
        }

        [Test]
        public void RightClick_OnAlly_EndsAndFollows()
        {
            var ally = _stage.Bar.Heroes[1];
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Orders.Order(_stage.BodyOnScreen(ally));

            Assert.That(_stage.Aiming.IsOn, Is.False);
            var sent = _stage.Bar.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Character, sent.Target), Is.EqualTo((SentCommandKind.Follow, _stage.Hero, ally)));
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(_stage.Hero));
        }

        [Test]
        public void RightClick_OnItself_OnlyEnds()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Orders.Order(_stage.BodyOnScreen(_stage.Hero));
            _stage.Draw();

            AssertEnded();
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(_stage.Hero));
        }

        /// <summary>The aimed slot, another one or an empty one: the click ends the aiming and loops nothing; the next one loops as ever.</summary>
        [Test]
        public void RightClick_OnSlot_EndsAiming_LoopStays([Values(AimingStage.Cone, AimingStage.Cry, EmptySlot)] int slot)
        {
            _stage.Aim(AimingStage.Cone, Place);
            _stage.Bar.OverUi.IsOver = true;
            _stage.PointAt(Place);

            _stage.Orders.Order(_stage.OnScreen(Place));
            _stage.Bar.Click(_stage.Bar.View.Slots[slot], PointerEventData.InputButton.Right);
            _stage.Draw();

            AssertEnded();
            Assert.That(_stage.Bar.Bar.Sent, Is.Empty);

            _stage.Bar.Click(_stage.Bar.View.Slots[AimingStage.Cone], PointerEventData.InputButton.Right);
            Assert.That(_stage.Bar.Bar.Sent.Single().IsLooped, Is.True);
        }

        /// <summary>Over a window: the right button is the window's.</summary>
        [Test]
        public void RightClick_OverUi_KeepsAiming()
        {
            _stage.Aim(AimingStage.Cone, Place);
            _stage.Bar.OverUi.IsOver = true;

            _stage.Orders.Order(_stage.OnScreen(Place));

            Assert.That(_stage.Aiming.IsOn, Is.True);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        [Test]
        public void Esc_Ends_WindowsStay()
        {
            using var input = new EditModeInput();
            using var windows = new GroupsWindowStage();
            var loop = windows.CreateLoop(_stage.Bar);
            windows.Panel.Controls.Start();
            windows.Open();
            _stage.Aim(AimingStage.Cone, Place);
            (bool, bool) State() => (_stage.Aiming.IsOn, windows.Panel.Windows.IsOpen(WindowId.Groups));

            foreach (var expected in new[] { (false, true), (false, false) })
            {
                input.Press(Key.Escape);
                loop.LateTick();
                input.Release();
                Assert.That(State(), Is.EqualTo(expected));
                Assert.That(Framed(), Is.Empty, "gone in the frame of the key");
                windows.Panel.Controls.Tick();
            }

            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        [Test]
        public void Esc_EndsAiming_AfterDragAndQuestion_BeforeCard()
        {
            using var input = new EditModeInput();
            using var windows = new GroupsWindowStage();
            var loop = windows.CreateLoop(_stage.Bar);
            var parts = windows.Panel.Parts;
            windows.Panel.Controls.Start();
            windows.Open();
            parts.Card.Open(new TestCardSlot(windows.View) { Item = new ShownItem(new ContentId("iron_sword")) });
            parts.Confirm.Ask(windows.View, "Title", "Question?", () => Assert.Fail("not asked"));
            parts.Drag.Start(new TestDragSource(), windows.View.gameObject, default, "name");
            _stage.Aim(AimingStage.Cone, Place);
            (bool, bool, bool, bool) State() => (parts.Drag.IsOn, parts.Confirm.IsOpen, _stage.Aiming.IsOn, parts.Card.IsOpen);

            foreach (var expected in new[] { (false, true, true, true), (false, false, true, true), (false, false, false, true), (false, false, false, false) })
            {
                input.Press(Key.Escape);
                loop.LateTick();
                input.Release();
                Assert.That(State(), Is.EqualTo(expected));
                windows.Panel.Controls.Tick();
            }
        }

        /// <summary>The field loses the keyboard to Esc by itself, so that press is its own and the aiming goes on.</summary>
        [Test]
        public void Esc_WhileTyping_LeavesTheField_AimingStays()
        {
            using var input = new EditModeInput();
            using var windows = new GroupsWindowStage();
            var loop = windows.CreateLoop(_stage.Bar);
            windows.Panel.Controls.Start();
            windows.OpenCreate();
            var field = windows.View.Create.Name.Field;
            _stage.Aim(AimingStage.Cone, Place);
            input.Focus(field);
            (bool, bool, bool) State() => (field.isFocused, _stage.Aiming.IsOn, windows.Panel.Windows.IsOpen(WindowId.Groups));
            Assert.That(State(), Is.EqualTo((true, true, true)), "precondition");

            foreach (var expected in new[] { (false, true, true), (false, false, true), (false, false, false) })
            {
                input.Press(Key.Escape);
                loop.LateTick();
                input.Release();
                Assert.That(State(), Is.EqualTo(expected));
                windows.Panel.Controls.Tick();
            }
        }

        [Test]
        public void Click_OverUi_KeepsAiming()
        {
            _stage.Aim(AimingStage.Circle, Place);
            _stage.Bar.OverUi.IsOver = true;

            _stage.Orders.Click(_stage.OnScreen(Place));
            _stage.Draw();

            Assert.That(_stage.Aiming.IsOn, Is.True);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        /// <summary>On cooldown the bar says so itself; without mana the use is sent without a place, for the simulation to say why.</summary>
        [Test]
        public void NotReady_SaysSo_NotBegun()
        {
            _stage.Cool(AimingStage.Cone, 25);
            _stage.Sim.SetMana(_stage.Hero, 0);
            _stage.Draw();

            _stage.Press(AimingStage.Cone);
            Assert.That(_stage.Aiming.IsOn, Is.False, "cooling down");
            Assert.That(_stage.Bar.View.CooldownLine.activeSelf, Is.True);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);

            _stage.Press(AimingStage.Circle);
            Assert.That(_stage.Aiming.IsOn, Is.False, "no mana");
            var sent = _stage.Bar.Orders.Sent.Single();
            Assert.That((sent.Slot, sent.Aim.Kind), Is.EqualTo((AimingStage.Circle, AimKind.None)));
        }

        [Test]
        public void Autobattle_NotBegun()
        {
            _stage.Sim.SetControlMode(_stage.Hero, ControlMode.Auto);
            _stage.Draw();

            _stage.Press(AimingStage.Cone);

            AssertEnded();
        }

        [Test]
        public void BladeStorm_GoesAtOnce()
        {
            _stage.PointAt(Place);

            _stage.Press(AimingStage.Around);

            Assert.That(_stage.Aiming.IsOn, Is.False);
            var sent = _stage.Bar.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Slot, sent.Aim.Kind), Is.EqualTo((SentCommandKind.UseSlot, AimingStage.Around, AimKind.None)));
        }

        [Test]
        public void Raise_FirstPress_BeginsAiming_SendsNothing([Values(RaiseSlot, ScrollSlot)] int slot)
        {
            using var stage = RaisingStage();
            stage.Fall((stage.Bar.Heroes[1], _near));
            stage.Orders.Hover(stage.FallenOnScreen(stage.Bar.Heroes[1]));

            stage.Press(slot);
            stage.Draw();

            Assert.That(stage.Bar.Orders.Sent, Is.Empty, "though the cursor is on a body");
            Assert.That(stage.Aiming.IsAt(stage.Hero, slot), Is.True);
            Assert.That(stage.Bar.View.Slots[slot].Lit.enabled, Is.True, "its slot is framed");
        }

        /// <summary>The front one of two whose drawn bodies hold the cursor, and nothing else is ordered.</summary>
        [Test]
        public void Raise_Click_NamesTheBody_AndEnds([Values(RaiseSlot, ScrollSlot)] int slot)
        {
            using var stage = RaisingStage();
            var (back, front) = (stage.Bar.Heroes[1], stage.Bar.Heroes[2]);
            var shared = FallOneOverTheOther(stage, back, front);

            stage.Press(slot);
            stage.Orders.Click(shared);
            stage.Draw();

            AssertNamed(stage, (slot, AimKind.Unit, front));
            Assert.That(stage.Aiming.IsOn, Is.False);
            Assert.That(stage.Bar.Selection.Selected, Is.EqualTo(stage.Hero));
        }

        /// <summary>Out of the scroll's reach, with another in it: the clicked one is named all the same, and the character walks there.</summary>
        [Test]
        public void Raise_ClickOnFarBody_NamesIt_AndEnds()
        {
            using var stage = RaisingStage();
            var (near, far) = (stage.Bar.Heroes[1], stage.Bar.Heroes[2]);
            stage.Fall((near, _near), (far, _far));

            stage.Press(ScrollSlot);
            stage.Orders.Click(stage.FallenOnScreen(far));
            stage.Draw();

            AssertNamed(stage, (ScrollSlot, AimKind.Unit, far));
            Assert.That(stage.Aiming.IsOn, Is.False);
            Assert.That(stage.Reason, Is.Null);
        }

        /// <summary>
        /// The ground and a unit that stands there: nothing is sent, so nobody walks, attacks or is selected, the reason is said, and
        /// the next click may still raise one.
        /// </summary>
        [Test]
        public void Raise_ClickNamesNobody_SaysWhy_AimingGoesOn([Values] NotRaised clicked)
        {
            using var stage = RaisingStage();
            var (near, standing) = (stage.Bar.Heroes[1], stage.Bar.Heroes[2]);
            var rat = stage.Sim.SpawnEnemy("rat", "arena", stage.Center + new float2(2f, 0f));
            stage.Fall((near, _near));
            var point = clicked switch
            {
                NotRaised.Member => stage.BodyOnScreen(standing),
                NotRaised.Enemy => stage.BodyOnScreen(rat),
                _ => stage.OnScreen(stage.Center + new float2(3f, -3f)),
            };
            stage.Press(ScrollSlot);

            stage.Orders.Click(point);
            stage.Draw();

            Assert.That(stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(stage.Bar.Selection.Selected, Is.EqualTo(stage.Hero));
            Assert.That(stage.Aiming.IsAt(stage.Hero, ScrollSlot), Is.True);
            Assert.That(stage.Reason, Is.EqualTo("Nobody to raise there."));

            stage.Orders.Click(stage.FallenOnScreen(near));
            AssertNamed(stage, (ScrollSlot, AimKind.Unit, near));
        }

        /// <summary>By its key, wherever the cursor is, or by a click on it: nothing is used or said, and a click then raises.</summary>
        [Test]
        public void Raise_PressedAgain_DoesNothing_ClickRaises([Values(RaiseSlot, ScrollSlot)] int slot, [Values] AimingStage.Again again, [Values] bool isOneFrame)
        {
            using var stage = RaisingStage();
            var member = stage.Bar.Heroes[1];
            stage.Fall((member, _near));

            stage.PressAgainAndAgain(slot, again, stage.FallenOnScreen(member), isOneFrame);

            Assert.That(stage.Aiming.IsAt(stage.Hero, slot), Is.True);
            Assert.That(stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(stage.Reason, Is.Null);

            stage.Orders.Click(stage.FallenOnScreen(member));
            AssertNamed(stage, (slot, AimKind.Unit, member));
            Assert.That(stage.Aiming.IsOn, Is.False);
        }

        /// <summary>Another use raised it: a click doesn't take the other body for it.</summary>
        [Test]
        public void Raise_OnOneGettingUp_SaysWhy_AimingGoesOn()
        {
            using var stage = RaisingStage();
            var (lying, rising) = (stage.Bar.Heroes[1], stage.Bar.Heroes[2]);
            stage.Fall((lying, _near), (rising, _far));
            stage.Press(RaiseSlot);
            Raise(stage, rising, 1);

            stage.Orders.Click(stage.FallenOnScreen(rising));
            stage.Draw();

            Assert.That(stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(stage.Aiming.IsAt(stage.Hero, RaiseSlot), Is.True);
            Assert.That(stage.Reason, Is.EqualTo("This one can't be raised any more."));
        }

        /// <summary>The last body gets up, or is gone already: nobody is left to point at, which is said once.</summary>
        [Test]
        public void Raise_LastBodyGone_Ends([Values] bool standsAlready)
        {
            using var stage = RaisingStage();
            var member = stage.Bar.Heroes[1];
            stage.Fall((member, _near));
            stage.Press(RaiseSlot);
            stage.Draw();
            Assert.That(stage.Aiming.IsOn, Is.True, "precondition");

            // A rise takes 10 ticks.
            Raise(stage, member, standsAlready ? 12 : 1);

            Assert.That(stage.Bar.Bodies.Count, Is.EqualTo(standsAlready ? 0 : 1), "precondition: whether its body is gone");
            Assert.That(stage.Aiming.IsOn, Is.False);
            Assert.That(stage.Reason, Is.EqualTo("Nobody to raise here."));
            Assert.That(stage.Bar.Orders.Sent, Is.Empty);
            stage.Draw(stage.Bar.Ui.Config.RejectionSeconds + 1f);
            Assert.That(stage.Reason, Is.Null, "said once");
        }

        /// <summary>The slot is pressed again before the frame sees that the last body is gone: the press does nothing, the aiming ends.</summary>
        [Test]
        public void Raise_LastBodyGone_PressedAgainInThatFrame_Ends([Values(RaiseSlot, ScrollSlot)] int slot)
        {
            using var stage = RaisingStage();
            var member = stage.Bar.Heroes[1];
            stage.Fall((member, _near));
            stage.Press(slot);
            stage.Sim.Queue(new ReviveRequest { Character = member, Percent = 30 });
            stage.Sim.Tick();
            Assert.That(stage.Aiming.IsOn, Is.True, "precondition: no frame saw it yet");

            stage.Press(slot);
            stage.Draw();

            Assert.That(stage.Aiming.IsOn, Is.False);
            Assert.That(stage.Reason, Is.EqualTo("Nobody to raise here."));
            Assert.That(stage.Bar.Orders.Sent, Is.Empty);
            stage.Draw(stage.Bar.Ui.Config.RejectionSeconds + 1f);
            Assert.That(stage.Reason, Is.Null, "said once");
        }

        [Test]
        public void Raise_LastBodyGone_AnotherPageShown_Ends()
        {
            using var stage = RaisingStage();
            var member = stage.Bar.Heroes[1];
            stage.Bar.SetSlot(stage.Hero, stage.Bar.Ui.Config.SlotsPerPage, skillKey: AreaContent.Sweep);
            stage.Fall((member, _near));
            stage.Press(RaiseSlot);
            stage.Bar.Click(stage.Bar.View.PageUp);
            stage.Draw();
            Assert.That((stage.Bar.Controller.Page, stage.Aiming.IsOn), Is.EqualTo((1, true)), "precondition");

            Raise(stage, member, 1);

            Assert.That(stage.Aiming.IsOn, Is.False);
            Assert.That(stage.Reason, Is.EqualTo("Nobody to raise here."));
        }

        [Test]
        public void Raise_OneOfTwoBodiesGone_AimingGoesOn([Values] bool standsAlready)
        {
            using var stage = RaisingStage();
            var (lying, raised) = (stage.Bar.Heroes[1], stage.Bar.Heroes[2]);
            stage.Fall((lying, _near), (raised, _far));
            stage.Press(RaiseSlot);

            Raise(stage, raised, standsAlready ? 12 : 1);

            Assert.That(stage.Aiming.IsAt(stage.Hero, RaiseSlot), Is.True);
            Assert.That(stage.Reason, Is.Null);
            stage.Orders.Click(stage.FallenOnScreen(lying));
            AssertNamed(stage, (RaiseSlot, AimKind.Unit, lying));
        }

        /// <summary>Only what raises finds a body: for an order it is the ground it lies on.</summary>
        [Test]
        public void Raise_RightClickOnBody_EndsAndWalks()
        {
            using var stage = RaisingStage();
            var member = stage.Bar.Heroes[1];
            stage.Fall((member, _near));
            stage.Press(RaiseSlot);

            stage.Orders.Order(stage.FallenOnScreen(member));

            Assert.That(stage.Aiming.IsOn, Is.False);
            Assert.That(stage.Bar.Orders.Sent.Single().Kind, Is.EqualTo(SentCommandKind.Move));
        }

        [Test]
        public void Raise_Esc_Ends()
        {
            using var input = new EditModeInput();
            using var stage = RaisingStage();
            using var windows = new GroupsWindowStage();
            var loop = windows.CreateLoop(stage.Bar);
            windows.Panel.Controls.Start();
            stage.Fall((stage.Bar.Heroes[1], _near));
            stage.Press(RaiseSlot);

            input.Press(Key.Escape);
            loop.LateTick();
            input.Release();

            Assert.That(stage.Aiming.IsOn, Is.False);
            Assert.That(stage.Bar.Orders.Sent, Is.Empty);
        }

        /// <summary>There is nobody to point at, so the simulation says that nobody can be raised; nor at one that already gets up.</summary>
        [Test]
        public void Raise_NoBodyHere_SentAtOnce([Values] bool oneGetsUp)
        {
            using var stage = RaisingStage();
            if (oneGetsUp)
            {
                stage.Fall((stage.Bar.Heroes[1], _near));
                Raise(stage, stage.Bar.Heroes[1], 1);
                Assert.That(stage.Bar.Bodies.RisingCount, Is.EqualTo(1), "precondition");
            }

            stage.Press(RaiseSlot);

            Assert.That(stage.Aiming.IsOn, Is.False);
            AssertNamed(stage, (RaiseSlot, AimKind.None, Entity.Null));
        }

        [Test]
        public void Raise_LastScrollGone_Ends()
        {
            using var stage = RaisingStage();
            stage.Fall((stage.Bar.Heroes[1], _near));
            stage.Press(ScrollSlot);
            stage.Draw();
            Assert.That(stage.Aiming.IsOn, Is.True, "precondition");

            stage.TakeScrolls();
            stage.Draw();

            Assert.That(stage.Aiming.IsOn, Is.False);
            Assert.That(stage.Reason, Is.EqualTo("None left."));
            Assert.That(stage.Bar.Orders.Sent, Is.Empty);
        }

        [Test]
        public void Raise_CoolsDown_Ends([Values(RaiseSlot, ScrollSlot)] int slot)
        {
            using var stage = RaisingStage();
            stage.Fall((stage.Bar.Heroes[1], _near));
            stage.Press(slot);
            stage.Draw();
            Assert.That(stage.Aiming.IsOn, Is.True, "precondition");

            stage.Cool(slot, 25);
            stage.Draw();

            Assert.That(stage.Aiming.IsOn, Is.False);
            Assert.That(stage.Reason, Is.Null);
            Assert.That(stage.Bar.Orders.Sent, Is.Empty);
        }

        /// <summary>Without mana it ends, and the next press is sent with nobody named, for the simulation to say why.</summary>
        [Test]
        public void Raise_ManaGone_Ends_NotBegunAgain()
        {
            using var stage = RaisingStage();
            stage.Fall((stage.Bar.Heroes[1], _near));
            stage.Press(RaiseSlot);

            stage.Sim.SetMana(stage.Hero, 0);
            stage.Draw();
            Assert.That(stage.Aiming.IsOn, Is.False);
            Assert.That(stage.Reason, Is.EqualTo("Not enough mana."));

            stage.Orders.Hover(stage.FallenOnScreen(stage.Bar.Heroes[1]));
            stage.Press(RaiseSlot);
            Assert.That(stage.Aiming.IsOn, Is.False);
            AssertNamed(stage, (RaiseSlot, AimKind.None, Entity.Null));
        }

        /// <summary>One aiming at a time, whichever kind.</summary>
        [Test]
        public void Raise_PlaceSkillTakesOver_AndBack()
        {
            using var stage = RaisingStage();
            var member = stage.Bar.Heroes[1];
            stage.Fall((member, _near));

            stage.Press(RaiseSlot);
            stage.Press(AimingStage.Circle);
            Assert.That((stage.Aiming.IsAt(stage.Hero, AimingStage.Circle), stage.Aiming.Kind), Is.EqualTo((true, AimKind.Place)));
            stage.Press(RaiseSlot);
            Assert.That((stage.Aiming.IsAt(stage.Hero, RaiseSlot), stage.Aiming.Kind), Is.EqualTo((true, AimKind.Unit)));
            Assert.That(stage.Bar.Orders.Sent, Is.Empty);

            stage.Press(AimingStage.Circle);
            stage.Orders.Click(stage.FallenOnScreen(member));
            Assert.That(stage.Bar.Orders.Sent.Single().Aim.Kind, Is.EqualTo(AimKind.Place), "the ground under the body");
        }

        /// <summary>
        /// A tick took the character away after the frame was drawn: nothing of it is read, and the aiming ends silently, for a press
        /// of the slot with the next frame.
        /// </summary>
        [Test]
        public void Raise_CharacterJustRecalled_EndsSilently([Values] bool isClick)
        {
            using var stage = RaisingStage();
            var member = stage.Bar.Heroes[1];
            stage.Fall((member, _near));
            var point = stage.FallenOnScreen(member);
            stage.Orders.Hover(point);
            stage.Press(RaiseSlot);
            stage.Sim.Recall(stage.Sim.EntityManager.GetComponentData<GroupMember>(stage.Hero).Group);

            if (isClick)
            {
                stage.Orders.Click(point);
            }
            else
            {
                stage.Press(RaiseSlot);
                stage.Draw();
            }

            Assert.That(stage.Aiming.IsOn, Is.False);
            Assert.That(stage.Reason, Is.Null);
            Assert.That(stage.Bar.Orders.Sent, Is.Empty);
        }

        /// <summary>A body that fell facing left is drawn mirrored, and the cursor finds it there, not where it would lie facing right.</summary>
        [Test]
        public void CursorOnMirroredBody_NamesMember()
        {
            using var stage = RaisingStage();
            var member = stage.Bar.Heroes[1];
            stage.Sim.Teleport(member, new float2(4.8f, 5.5f));
            stage.Sim.Tick();
            stage.Draw();
            // Local -x goes left on the screen: a step turns it.
            stage.Sim.Teleport(member, new float2(4.3f, 5.5f));
            stage.Sim.Tick();
            stage.Draw();
            stage.Fall((member, new float2(4.3f, 5.5f)));
            var body = stage.Sim.EntityManager.GetComponentData<Fallen>(member).Body;
            Assert.That(stage.Bar.Bodies.TryGetView(body, out var view), Is.True, "precondition: drawn");
            Assert.That(view!.Facing, Is.EqualTo(Facing.Left), "precondition: it fell facing left");
            // The shipped frames reach as far to both sides of the feet; this one lies wholly to one side of them. A lying body
            // is not animated, so it keeps it.
            var shipped = view.Body.sprite;
            var lopsided = Sprite.Create(shipped.texture, new Rect(0f, 0f, 64f, 64f), Vector2.zero, shipped.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            try
            {
                view.Body.sprite = lopsided;
                var drawn = stage.FallenBounds(member);
                float feet = view.Position.x;
                Assert.That(drawn.center.x, Is.LessThan(feet), "precondition: drawn to the left of its feet");

                stage.Press(RaiseSlot);
                stage.Orders.Click(stage.Rig.ToScreen(new Vector2((2f * feet) - drawn.center.x, drawn.center.y)));
                Assert.That(stage.Bar.Orders.Sent, Is.Empty, "where it would lie facing right");
                stage.Orders.Click(stage.Rig.ToScreen(drawn.center));
            }
            finally
            {
                view.Body.sprite = shipped;
                Object.DestroyImmediate(lopsided);
            }

            AssertNamed(stage, (RaiseSlot, AimKind.Unit, member));
        }

        /// <summary>Whoever stands on a body is in front of it, but a skill that raises looks for bodies only.</summary>
        [Test]
        public void CursorOnUnitOverBody_NamesTheBody()
        {
            using var stage = RaisingStage();
            var (member, standing) = (stage.Bar.Heroes[1], stage.Bar.Heroes[2]);
            var place = new float2(4.3f, 5.5f);
            stage.Fall((member, place));
            stage.Sim.Teleport(standing, place);
            stage.Sim.Tick();
            stage.Draw();
            var cursor = stage.FallenOnScreen(member);
            Assert.That(stage.Bar.Pointer.Pick(cursor).Unit, Is.EqualTo(standing), "precondition: the cursor is on the one who stands");

            stage.Press(RaiseSlot);
            stage.Orders.Click(cursor);

            AssertNamed(stage, (RaiseSlot, AimKind.Unit, member));
        }

        /// <summary>A skill on an enemy takes no body, and with nothing aimed a click on one selects nobody.</summary>
        [Test]
        public void CursorOnBody_AttackAndClick_NameNobody()
        {
            using var stage = RaisingStage();
            var member = stage.Bar.Heroes[1];
            stage.Fall((member, _near));

            stage.Press(AimingStage.Plain);
            stage.Orders.Click(stage.FallenOnScreen(member));

            Assert.That(stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(stage.Aiming.TryCancel(), Is.True, "still aimed");
            stage.Orders.Click(stage.FallenOnScreen(member));
            Assert.That(stage.Bar.Selection.Selected, Is.EqualTo(stage.Hero));
        }

        /// <summary>One already getting up can't be raised, so it never hides the other one there, whichever lies in front.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void CursorOnRisingBody_NamesTheOtherOne(bool isFrontRising)
        {
            using var stage = RaisingStage();
            var (back, front) = (stage.Bar.Heroes[1], stage.Bar.Heroes[2]);
            var shared = FallOneOverTheOther(stage, back, front);
            stage.Sim.Queue(new ReviveRequest { Character = isFrontRising ? front : back, Percent = 30 });
            stage.Sim.Tick();
            stage.Draw();

            stage.Press(RaiseSlot);
            stage.Orders.Click(shared);

            AssertNamed(stage, (RaiseSlot, AimKind.Unit, isFrontRising ? back : front));
        }

        /// <summary>Nor does it count as a body to point at: the press goes at once.</summary>
        [Test]
        public void CursorOnOtherGroupsBody_None()
        {
            using var stage = RaisingStage();
            var stranger = stage.Sim.Hire("stranger", "warrior");
            stage.Sim.SendGroup(stage.Sim.CreateGroup(stranger), "arena");
            stage.Fall((stranger, new float2(4.3f, 5.5f)));

            stage.Orders.Hover(stage.FallenOnScreen(stranger));
            stage.Press(RaiseSlot);

            AssertNamed(stage, (RaiseSlot, AimKind.None, Entity.Null));
        }

        [Test]
        public void CharacterDies_Ends()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Sim.EntityManager.AddComponentData(_stage.Sim.EntityManager.CreateEntity(), new DamageRequest { Target = _stage.Hero, Amount = PointReads.Hundredths(100000) });
            _stage.Sim.Tick(2);
            _stage.Draw();

            AssertEnded();
        }

        [Test]
        public void Recalled_Ends()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Sim.Recall(_stage.Sim.EntityManager.GetComponentData<GroupMember>(_stage.Hero).Group);
            _stage.Draw();

            AssertEnded();
        }

        [Test]
        public void Autobattle_Ends()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Sim.SetControlMode(_stage.Hero, ControlMode.Auto);
            _stage.Draw();

            AssertEnded();
        }

        [Test]
        public void OtherSelected_Ends()
        {
            _stage.Aim(AimingStage.Cone, Place);

            Assert.That(_stage.Bar.Selection.TrySelect(_stage.Bar.Heroes[1]), Is.True, "precondition");
            _stage.Draw();

            AssertEnded();
        }

        [Test]
        public void SlotChanged_Ends()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Bar.SetSlot(_stage.Hero, AimingStage.Cone, skillKey: AreaContent.Sweep, isLooped: true);
            _stage.Draw();
            Assert.That(_stage.Aiming.IsOn, Is.True, "looped: the same skill");
            _stage.Bar.SetSlot(_stage.Hero, AimingStage.Cone, skillKey: AreaContent.Blast);
            _stage.Draw();

            AssertEnded();
        }

        [Test]
        public void GearOff_Ends()
        {
            _stage.Aim(AimingStage.Cone, Place);

            Hold(_stage.Hero, "great_axe");
            // The bar ends it after the shape is drawn.
            _stage.Draw();
            Assert.That(Framed(), Is.Empty, "gone in the frame it ends");
            _stage.Draw();

            AssertEnded("Requirements not met.");
        }

        [Test]
        public void ManaGone_Ends()
        {
            _stage.Aim(AimingStage.Circle, Place);

            _stage.Sim.SetMana(_stage.Hero, 0);
            // The bar ends it after the shape is drawn.
            _stage.Draw();
            Assert.That(Framed(), Is.Empty, "gone in the frame it ends");
            _stage.Draw();

            AssertEnded("Not enough mana.");
        }

        [Test]
        public void StunWhileAiming_EndsWithStunned()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Sim.LandEffect(_stage.Hero, StunContent.Stunned);
            // The bar ends it after the shape is drawn.
            _stage.Draw();
            Assert.That(Framed(), Is.Empty, "gone in the frame it ends");
            _stage.Draw();

            AssertEnded("Stunned.");
        }

        /// <summary>A use that waited has gone off: its slot shows the cooldown, nothing is said.</summary>
        [Test]
        public void CoolsDown_Ends()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Cool(AimingStage.Cone, 25);
            _stage.Draw();
            Assert.That(Framed(), Is.Empty, "gone in the frame it ends");
            _stage.Draw();

            AssertEnded();
        }

        /// <summary>Said once: it goes after its time though the mana is still gone.</summary>
        [Test]
        public void ManaGone_ReasonGoesAfterItsTime()
        {
            _stage.Aim(AimingStage.Circle, Place);
            _stage.Sim.SetMana(_stage.Hero, 0);
            _stage.Draw();
            Assert.That(_stage.Bar.View.Rejection.activeSelf, Is.True, "precondition");

            // A frame is a second.
            for (float shown = 0f; shown <= _stage.Bar.Ui.Config.RejectionSeconds; shown++)
            {
                _stage.Draw();
            }

            Assert.That(_stage.Bar.View.Rejection.activeSelf, Is.False);
        }

        [Test]
        public void ModalOpens_Ends()
        {
            _stage.Aim(AimingStage.Cone, Place);

            _stage.Bar.Controls.OpenModal();
            _stage.Draw();

            AssertEnded();
        }

        /// <summary>The stage with a third warrior, and the resurrection and its scroll on the selected one's bar.</summary>
        private AimingStage RaisingStage()
        {
            var stage = new AimingStage(content => new ReviveContent().Add(content), heroes: 3);
            try
            {
                Assert.That(stage.Bar.Ui.Config.SlotsPerPage, Is.GreaterThan(ScrollSlot), "precondition: both are on the page");
                stage.ArmToRaise();
                return stage;
            }
            catch
            {
                stage.Dispose();
                throw;
            }
        }

        /// <summary>The two lie so that both drawn figures hold the point returned.</summary>
        private Vector2 FallOneOverTheOther(AimingStage stage, Entity back, Entity front)
        {
            // Local -x and -y both go down the screen.
            stage.Fall((back, new float2(4.3f, 5.5f)), (front, new float2(4.2f, 5.4f)));
            var shared = stage.FallenOnScreen(front);
            Assert.That(stage.IsOnFigure(back, shared) && stage.IsOnFigure(front, shared), Is.True, "precondition: the cursor is on both");
            return shared;
        }

        /// <summary>Somebody else's cast raised the character; this many ticks later a frame is drawn.</summary>
        private void Raise(AimingStage stage, Entity character, int ticks)
        {
            stage.Sim.Queue(new ReviveRequest { Character = character, Percent = 30 });
            stage.Sim.Tick(ticks);
            stage.Draw();
        }

        private void AssertNamed(AimingStage stage, params (int, AimKind, Entity)[] uses)
        {
            Assert.That(stage.Bar.Orders.Sent.Select(sent => (sent.Slot, sent.Aim.Kind, sent.Aim.Unit)), Is.EqualTo(uses));
        }

        /// <summary>The places of the visible page whose slots have the frame.</summary>
        private int[] Framed()
        {
            var slots = _stage.Bar.View.Slots;
            return Enumerable.Range(0, slots.Count).Where(place => slots[place].Lit.enabled).ToArray();
        }

        private void Hold(Entity hero, string item)
        {
            _stage.Sim.Equip(hero, item, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
        }

        /// <summary>One use of the slot at the place, nothing else, and the aiming over.</summary>
        private void AssertStruck(int slot, string skill, float2 localPlace)
        {
            var sent = _stage.Bar.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Character, sent.Slot, sent.SkillId, sent.Aim.Kind), Is.EqualTo((SentCommandKind.UseSlot, _stage.Hero, slot, new ContentId(skill), AimKind.Place)));
            Assert.That(math.distance(sent.Aim.Place, _stage.Bar.Watched.Origin + localPlace), Is.LessThan(1e-2f));
            Assert.That(_stage.Aiming.IsOn, Is.False);
        }

        /// <param name="reason">What the line over the bar says; nothing by default.</param>
        private void AssertEnded(string? reason = null)
        {
            var view = _stage.Bar.View;
            Assert.That(view.Rejection.activeSelf ? view.RejectionText.text : null, Is.EqualTo(reason));
            Assert.That(_stage.Aiming.IsOn, Is.False);
            Assert.That(_stage.Shape.IsShown, Is.False);
            Assert.That(Framed(), Is.Empty);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }
    }
}
