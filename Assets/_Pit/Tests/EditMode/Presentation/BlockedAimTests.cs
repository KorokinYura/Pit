using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Mathematics;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// A shot aimed with a blocked cell in its way (<see cref="AimingStage"/>): the shape is red, and a strike there is refused by
    /// the aiming itself, which goes on.
    /// </summary>
    public sealed class BlockedAimTests
    {
        private const string NoClearShot = "No clear shot.";

        private AimingStage _stage = null!;

        /// <summary>Behind the blocked cell, from the middle of the arena.</summary>
        private float2 Red => _stage.Center + new float2(3f, 0f);

        private float2 Open => _stage.Center + new float2(0f, 3f);

        /// <summary>What the line over the bar says; null when it is hidden.</summary>
        private string? Reason => _stage.Bar.View.Rejection.activeSelf ? _stage.Bar.View.RejectionText.text : null;

        [SetUp]
        public void CreateStage()
        {
            _stage = new AimingStage(hasWall: true);
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        /// <summary>A shot, and a circle that doesn't fly but asks for a clear line.</summary>
        [TestCase(AimingStage.Shot)]
        [TestCase(AimingStage.Circle)]
        public void Click_SaysWhy_AimingGoesOn(int slot)
        {
            _stage.Dispose();
            _stage = new AimingStage(content => content.Skills.Find(skill => skill.Key == AreaContent.Blast).NeedsClearLine = true, hasWall: true);
            // Within the ring of both.
            var place = _stage.Center + new float2(2.9f, 0f);
            _stage.Aim(slot, place);

            _stage.Orders.Click(_stage.OnScreen(place));
            _stage.Draw();

            AssertRefused(slot);
        }

        [Test]
        public void SlotPressedAgain_SaysNothing_AimingGoesOn()
        {
            _stage.PressAgainAndAgain(AimingStage.Shot, AimingStage.Again.KeyOnTarget, _stage.OnScreen(Red), isOneFrame: false);

            Assert.That(Reason, Is.Null);
            Assert.That(_stage.Aiming.IsAt(_stage.Hero, AimingStage.Shot), Is.True);
            Assert.That(_stage.Shape.IsShown, Is.True);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        [Test]
        public void Click_ThenOnAnOpenPlace_Strikes()
        {
            _stage.Aim(AimingStage.Shot, Red);
            _stage.Orders.Click(_stage.OnScreen(Red));
            _stage.Draw();

            _stage.PointAt(Open);
            _stage.Orders.Click(_stage.OnScreen(Open));

            AssertStruckAt(Open);
        }

        /// <summary>
        /// Behind the wall a click is refused as far as the ring; past it the hero walks up anyway, to where the line is clear
        /// (AimedUseTests.Fireball_BehindWall_WalksToClearLine), so the click is sent.
        /// </summary>
        [TestCase(AimingStage.ShotRange - 0.05f, true)]
        [TestCase(AimingStage.ShotRange + 0.05f, false)]
        [TestCase(AimingStage.ShotRange + 0.4f, false)]
        public void Click_BehindTheWall_RefusedOnlyWithinTheRing(float distance, bool isRefused)
        {
            var place = _stage.Center + new float2(distance, 0f);
            _stage.Aim(AimingStage.Shot, place);

            _stage.Orders.Click(_stage.OnScreen(place));
            _stage.Draw();

            if (isRefused)
            {
                AssertRefused();
                return;
            }

            AssertStruckAt(place);
            Assert.That(Reason, Is.Null);
        }

        /// <summary>The character is somewhere else a moment later and the line is clear: the refused click is no use, only the next one is.</summary>
        [Test]
        public void Click_LineOpensLater_NothingUsedByItself()
        {
            _stage.Aim(AimingStage.Shot, Red);
            _stage.Orders.Click(_stage.OnScreen(Red));
            _stage.Draw();

            _stage.Sim.Teleport(_stage.Hero, Red + new float2(0f, 3f));
            for (int i = 0; i < 3; i++)
            {
                _stage.Sim.Tick();
                _stage.Draw();
            }

            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
            Assert.That(_stage.Aiming.IsAt(_stage.Hero, AimingStage.Shot), Is.True);

            _stage.Orders.Click(_stage.OnScreen(Red));
            AssertStruckAt(Red);
        }

        /// <summary>A strike that was sent, and may still wait for a swing, stays the only use, at its own place: the refused click replaces nothing.</summary>
        [Test]
        public void Click_AfterAStrike_ReplacesNothing()
        {
            _stage.Aim(AimingStage.Shot, Open);
            _stage.Orders.Click(_stage.OnScreen(Open));
            AssertStruckAt(Open);

            _stage.Aim(AimingStage.Shot, Red);
            _stage.Orders.Click(_stage.OnScreen(Red));
            _stage.Draw();

            Assert.That(Reason, Is.EqualTo(NoClearShot));
            Assert.That(_stage.Aiming.IsAt(_stage.Hero, AimingStage.Shot), Is.True);
            var sent = _stage.Bar.Orders.Sent.Single();
            Assert.That(math.distance(sent.Aim.Place, _stage.Bar.Watched.Origin + Open), Is.LessThan(1e-2f));
        }

        /// <summary>A frame is a second: the second click's line outlasts the first one's time.</summary>
        [Test]
        public void ClickAgain_SaysWhyAnew()
        {
            float seconds = _stage.Bar.Ui.Config.RejectionSeconds;
            Assert.That(seconds, Is.GreaterThan(1f), "precondition");
            _stage.Aim(AimingStage.Shot, Red);
            _stage.Orders.Click(_stage.OnScreen(Red));
            for (int shown = 0; shown < (int)seconds; shown++)
            {
                _stage.Draw();
            }

            _stage.Orders.Click(_stage.OnScreen(Red));
            _stage.Draw();
            _stage.Draw();

            AssertRefused();
        }

        /// <summary>
        /// The mouse moves and clicks between two drawn frames: what counts is the place under the click, which this frame's shape
        /// is drawn at, and not where the last one was.
        /// </summary>
        [Test]
        public void Click_AfterAMove_JudgedWhereItIsClicked()
        {
            _stage.Aim(AimingStage.Shot, Open);
            _stage.PointAt(Red);
            _stage.Orders.Click(_stage.OnScreen(Red));
            _stage.Draw();
            AssertRefused();

            _stage.PointAt(Open);
            _stage.Orders.Click(_stage.OnScreen(Open));
            AssertStruckAt(Open);
        }

        /// <summary>The key began it after the frame's shape was drawn, so nothing of it was on the screen yet.</summary>
        [Test]
        public void Click_BeforeTheFirstShape_SaysWhy()
        {
            _stage.PointAt(Red);
            _stage.Press(AimingStage.Shot);

            _stage.Orders.Click(_stage.OnScreen(Red));
            _stage.Draw();

            AssertRefused();
        }

        /// <summary>A circle that neither flies nor asks for a clear line is never red.</summary>
        [Test]
        public void NoShot_BehindTheWall_Strikes()
        {
            _stage.Aim(AimingStage.Circle, Red);

            _stage.Orders.Click(_stage.OnScreen(Red));

            AssertStruckAt(Red, AimingStage.Circle);
        }

        /// <summary>The tick before the click took the character away; the aiming is only synced after it.</summary>
        [Test]
        public void Click_CharacterJustRecalled_EndsSilently()
        {
            _stage.Aim(AimingStage.Shot, Red);
            _stage.Sim.Recall(_stage.Sim.EntityManager.GetComponentData<GroupMember>(_stage.Hero).Group);

            _stage.Orders.Click(_stage.OnScreen(Red));
            _stage.Draw();

            Assert.That((_stage.Aiming.IsOn, Reason), Is.EqualTo((false, (string?)null)));
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        /// <summary>The reason over the bar, the red shape still there, and no order of any kind.</summary>
        private void AssertRefused(int slot = AimingStage.Shot)
        {
            Assert.That(Reason, Is.EqualTo(NoClearShot));
            Assert.That(_stage.Aiming.IsAt(_stage.Hero, slot), Is.True);
            Assert.That(_stage.Shape.IsShown, Is.True);
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);
        }

        /// <summary>One use of the slot at the place, nothing else, and the aiming over.</summary>
        private void AssertStruckAt(float2 localPlace, int slot = AimingStage.Shot)
        {
            var sent = _stage.Bar.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Character, sent.Slot, sent.Aim.Kind), Is.EqualTo((SentCommandKind.UseSlot, _stage.Hero, slot, AimKind.Place)));
            Assert.That(math.distance(sent.Aim.Place, _stage.Bar.Watched.Origin + localPlace), Is.LessThan(1e-2f));
            Assert.That(_stage.Aiming.IsOn, Is.False);
        }
    }
}
