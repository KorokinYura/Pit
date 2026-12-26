using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Input;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The clicks right after an aiming ended (<see cref="Aiming.HoldsClicks"/>), over the bottom bar and the field
    /// (<see cref="AimingStage"/>): one that belongs to it does nothing to the world.
    /// </summary>
    public sealed class AimClickGuardTests
    {
        private const int Plain = AimingStage.Plain;
        private const int Circle = AimingStage.Circle;
        private const int Mend = AimingStage.Mend;
        private const int RaiseSlot = AimingStage.RaiseSlot;
        // A double click's second one.
        private const float Soon = 0.1f;

        private readonly float2 _ground = new float2(7.5f, 3.5f);
        private AimingStage _stage = null!;

        /// <summary>How an aiming ends with no click of the player's on its way.</summary>
        public enum Ending
        {
            Esc = 0,
            RightClick = 10,
            OtherCharacter = 20,
            OtherGroup = 30,
        }

        private Entity Member => _stage.Bar.Heroes[1];

        /// <summary>A member no slot is used on: a click on this one selects it, unless it is held back.</summary>
        private Entity Other => _stage.Bar.Heroes[2];

        private float Guard => _stage.Rig.Config.AimClickGuard;

        [SetUp]
        public void CreateStage()
        {
            _stage = new AimingStage(content => new ReviveContent().Add(content), heroes: 3);
            _stage.ArmToRaise();
            _stage.Move(Other, _stage.Center + new float2(-2f, 2f));
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage?.Dispose();
            _stage = null!;
        }

        /// <summary>The second click would select whom it lands on. Once the guard is over the same click does it.</summary>
        [Test]
        public void DoubleClick_SecondDoesNothing_LaterOneDoes([Values(Plain, Circle, Mend, RaiseSlot)] int slot)
        {
            var point = PointFor(slot);
            _stage.Press(slot);
            _stage.Orders.Click(point);
            AssertOnlyUses(1);
            Assert.That(_stage.Aiming.IsOn, Is.False, "precondition: used");

            _stage.Orders.Click(_stage.BodyOnScreen(Other));
            _stage.Draw(Soon);
            _stage.Orders.Click(_stage.BodyOnScreen(Other));
            AssertOnlyUses(1);

            _stage.Draw(Guard);
            AssertClickSelects(Other);
        }

        /// <summary>The click was on its way when the skill began to cool down.</summary>
        [Test]
        public void EndedByItself_ClickDoesNothing_LaterOneDoes([Values(Plain, Circle, Mend, RaiseSlot)] int slot)
        {
            PointFor(slot);
            _stage.Press(slot);
            _stage.Cool(slot, 100);
            _stage.Draw(Soon);
            Assert.That(_stage.Aiming.IsOn, Is.False, "precondition: ended");

            _stage.Draw(Soon);
            _stage.Orders.Click(_stage.BodyOnScreen(Other));
            AssertOnlyUses(0);

            _stage.Draw(Guard);
            AssertClickSelects(Other);
        }

        /// <summary>The user goes to autobattle before the frame sees it: the click ends the aiming, and the next one is still its own.</summary>
        [Test]
        public void EndedUnderTheClick_NextOneDoesNothing()
        {
            _stage.Move(Member, _stage.Center + new float2(-0.9f, 0f));
            var point = _stage.BodyOnScreen(Member);
            _stage.Press(Plain);
            _stage.Sim.SetControlMode(_stage.Hero, ControlMode.Auto);

            _stage.Orders.Click(point);
            _stage.Orders.Click(point);

            AssertOnlyUses(0);
        }

        /// <summary>The same when the frame saw it first and ended the aiming (<see cref="Aiming.Sync"/>).</summary>
        [Test]
        public void EndedByAutobattle_ClickSelectsNobody()
        {
            _stage.Move(Member, _stage.Center + new float2(-0.9f, 0f));
            var point = _stage.BodyOnScreen(Member);
            _stage.Press(Plain);
            _stage.Sim.SetControlMode(_stage.Hero, ControlMode.Auto);
            _stage.Draw(Soon);
            Assert.That(_stage.Aiming.IsOn, Is.False, "precondition: ended");

            _stage.Orders.Click(point);
            AssertOnlyUses(0);

            _stage.Draw(Guard);
            AssertClickSelects(Member);
        }

        [Test]
        public void EndedOtherwise_ClickSelectsAtOnce([Values] Ending ending, [Values(Plain, Mend)] int slot)
        {
            _stage.Sim.ActiveCharacterLimit = 5;
            var (stranger, second) = (_stage.Sim.Hire("stranger", "warrior"), _stage.Sim.Hire("second", "warrior"));
            var others = _stage.Sim.CreateGroup(stranger, second);
            _stage.Sim.SendGroup(others, "arena");
            _stage.Move(stranger, new float2(8.5f, 8.5f));
            _stage.Move(second, _ground);
            _stage.Press(slot);
            Assert.That(_stage.Aiming.IsOn, Is.True, "precondition");

            End(ending, others);
            Assert.That(_stage.Aiming.IsOn, Is.False, "precondition: ended");

            AssertClickSelects(ending == Ending.OtherGroup ? second : Other);
        }

        /// <summary>Only left clicks are: an order right after the strike is given.</summary>
        [Test]
        public void RightClick_NeverHeldBack()
        {
            _stage.Press(Circle);
            _stage.Orders.Click(PointFor(Circle));
            Assert.That(_stage.Aiming.HoldsClicks, Is.True, "precondition: just struck");

            _stage.Orders.Order(_stage.OnScreen(_ground));

            Assert.That(_stage.Bar.Orders.Sent.Select(command => command.Kind), Is.EqualTo(new[] { SentCommandKind.UseSlot, SentCommandKind.Move }));
        }

        /// <summary>A slot pressed within the guard aims, its click is its own, and one it gives up leaves nothing held.</summary>
        [Test]
        public void NewPress_ClickBelongsToIt()
        {
            var point = PointFor(Plain);
            _stage.Press(Plain);
            _stage.Orders.Click(point);

            _stage.Press(Plain);
            _stage.Orders.Click(point);
            AssertOnlyUses(2);

            _stage.Press(Plain);
            _stage.Orders.Order(_stage.OnScreen(_ground));
            Assert.That(_stage.Aiming.IsOn, Is.False, "a right click is never held back");
            AssertClickSelects(Other);
        }

        /// <summary>A refused click ends nothing, so the next one strikes at once.</summary>
        [Test]
        public void RefusedClick_NextOneStrikes()
        {
            var point = PointFor(Plain);
            _stage.Press(Plain);

            _stage.Orders.Click(_stage.OnScreen(_ground));
            _stage.Orders.Click(point);

            AssertOnlyUses(1);
        }

        private void End(Ending ending, Entity others)
        {
            switch (ending)
            {
                case Ending.Esc:
                    // UiLoop's Esc.
                    _stage.Aiming.TryCancel();
                    break;
                case Ending.RightClick:
                    _stage.Orders.Order(_stage.OnScreen(_ground));
                    break;
                case Ending.OtherCharacter:
                    Assert.That(_stage.Bar.Selection.TrySelect(Member), Is.True);
                    _stage.Draw(Soon);
                    break;
                default:
                    _stage.Sim.Observe(others);
                    _stage.Draw(Soon);
                    break;
            }
        }

        /// <summary>Somebody or something the slot can be used on, near the hero.</summary>
        private Vector2 PointFor(int slot)
        {
            var near = _stage.Center + new float2(-0.9f, 0f);
            switch (slot)
            {
                case Plain:
                    return _stage.BodyOnScreen(_stage.AddRat(near));
                case Mend:
                    _stage.Move(Member, near);
                    return _stage.BodyOnScreen(Member);
                case RaiseSlot:
                    _stage.Fall((Member, near));
                    return _stage.FallenOnScreen(Member);
                default:
                    return _stage.OnScreen(near);
            }
        }

        /// <summary>So many uses of slots and no other order, and nobody else selected.</summary>
        private void AssertOnlyUses(int count)
        {
            Assert.That(_stage.Bar.Orders.Sent.Select(command => command.Kind), Is.EqualTo(Enumerable.Repeat(SentCommandKind.UseSlot, count)));
            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(_stage.Hero));
        }

        private void AssertClickSelects(Entity character)
        {
            Assert.That(_stage.Bar.Selection.Selected, Is.Not.EqualTo(character), "precondition");

            _stage.Orders.Click(_stage.BodyOnScreen(character));

            Assert.That(_stage.Bar.Selection.Selected, Is.EqualTo(character));
        }
    }
}
