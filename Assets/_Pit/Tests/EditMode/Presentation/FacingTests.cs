using NUnit.Framework;
using Pit.Presentation.Units;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    public sealed class FacingTests
    {
        private const float Threshold = 0.05f;
        private const float DeadZone = 0.1f;

        private readonly FacingRules _rules = default;

        [TestCase(1f, -1f, Facing.FrontRight)]
        [TestCase(-1f, -1f, Facing.FrontLeft)]
        [TestCase(1f, 1f, Facing.BackRight)]
        [TestCase(-1f, 1f, Facing.BackLeft)]
        [TestCase(2f, 1f, Facing.BackRight)]
        [TestCase(-2f, -1f, Facing.FrontLeft)]
        public void Facing_FromScreenDelta(float x, float y, Facing expected)
        {
            // The previous facing differs on both sides, so the result comes from the move.
            var previous = Opposite(expected);

            Assert.That(_rules.From(new Vector2(x, y), previous, Threshold, DeadZone), Is.EqualTo(expected));
        }

        [Test]
        public void Facing_NearlyVertical_KeepsSide()
        {
            Assert.That(_rules.From(new Vector2(-1e-5f, 1f), Facing.BackRight, Threshold, DeadZone), Is.EqualTo(Facing.BackRight));
            Assert.That(_rules.From(new Vector2(1e-5f, -1f), Facing.FrontLeft, Threshold, DeadZone), Is.EqualTo(Facing.FrontLeft));
            Assert.That(_rules.From(new Vector2(0f, 1f), Facing.FrontLeft, Threshold, DeadZone), Is.EqualTo(Facing.BackLeft), "up the screen turns to the back, on the same side");
            Assert.That(_rules.From(new Vector2(0.05f, -1f), Facing.BackLeft, Threshold, DeadZone), Is.EqualTo(Facing.FrontLeft), "inside the dead zone");
        }

        [Test]
        public void Facing_NearlyHorizontal_KeepsFrontOrBack()
        {
            Assert.That(_rules.From(new Vector2(1f, 1e-5f), Facing.FrontLeft, Threshold, DeadZone), Is.EqualTo(Facing.FrontRight));
            Assert.That(_rules.From(new Vector2(-1f, -1e-5f), Facing.BackRight, Threshold, DeadZone), Is.EqualTo(Facing.BackLeft));
        }

        [Test]
        public void Facing_BelowThreshold_KeepsPrevious()
        {
            Assert.That(_rules.From(new Vector2(0.03f, -0.03f), Facing.BackLeft, Threshold, DeadZone), Is.EqualTo(Facing.BackLeft));
            Assert.That(_rules.From(Vector2.zero, Facing.FrontLeft, Threshold, DeadZone), Is.EqualTo(Facing.FrontLeft));
            Assert.That(_rules.From(new Vector2(Threshold, -Threshold), Facing.BackLeft, Threshold, DeadZone), Is.EqualTo(Facing.FrontRight), "past the threshold it turns");
        }

        [Test]
        public void LeftFacings_Mirrored_BackFacings_Back()
        {
            Assert.That(_rules.IsMirrored(Facing.FrontRight), Is.False);
            Assert.That(_rules.IsMirrored(Facing.BackRight), Is.False);
            Assert.That(_rules.IsMirrored(Facing.FrontLeft), Is.True);
            Assert.That(_rules.IsMirrored(Facing.BackLeft), Is.True);
            Assert.That(_rules.IsBack(Facing.FrontRight), Is.False);
            Assert.That(_rules.IsBack(Facing.FrontLeft), Is.False);
            Assert.That(_rules.IsBack(Facing.BackRight), Is.True);
            Assert.That(_rules.IsBack(Facing.BackLeft), Is.True);
        }

        private Facing Opposite(Facing facing)
        {
            switch (facing)
            {
                case Facing.FrontRight:
                    return Facing.BackLeft;
                case Facing.FrontLeft:
                    return Facing.BackRight;
                case Facing.BackRight:
                    return Facing.FrontLeft;
                default:
                    return Facing.FrontRight;
            }
        }
    }
}
