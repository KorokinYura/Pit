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

        [TestCase(1f, -1f, Facing.Right)]
        [TestCase(1f, 1f, Facing.Right)]
        [TestCase(2f, 1f, Facing.Right)]
        [TestCase(-1f, -1f, Facing.Left)]
        [TestCase(-1f, 1f, Facing.Left)]
        [TestCase(-2f, -1f, Facing.Left)]
        public void Facing_FromScreenX(float x, float y, Facing expected)
        {
            // The previous facing is the other side, so the result comes from the move.
            var previous = expected == Facing.Right ? Facing.Left : Facing.Right;

            Assert.That(_rules.From(new Vector2(x, y), previous, Threshold, DeadZone), Is.EqualTo(expected));
        }

        [Test]
        public void From_UpScreen_KeepsSide()
        {
            Assert.That(_rules.From(new Vector2(0f, 1f), Facing.Left, Threshold, DeadZone), Is.EqualTo(Facing.Left), "straight up keeps left");
            Assert.That(_rules.From(new Vector2(0f, 1f), Facing.Right, Threshold, DeadZone), Is.EqualTo(Facing.Right), "straight up keeps right");
            Assert.That(_rules.From(new Vector2(-1e-5f, 1f), Facing.Right, Threshold, DeadZone), Is.EqualTo(Facing.Right), "rounding noise");
            Assert.That(_rules.From(new Vector2(0f, 1f), Facing.Left, Threshold, 0f), Is.EqualTo(Facing.Left), "straight up keeps left without a dead zone");
            Assert.That(_rules.From(new Vector2(0.05f, -1f), Facing.Left, Threshold, DeadZone), Is.EqualTo(Facing.Left), "down, inside the dead zone");
            Assert.That(_rules.From(new Vector2(0.2f, 1f), Facing.Left, Threshold, DeadZone), Is.EqualTo(Facing.Right), "past the dead zone it turns");
        }

        [Test]
        public void From_LeftMove_Left_Mirrored()
        {
            var facing = _rules.From(new Vector2(-1f, 0.5f), Facing.Right, Threshold, DeadZone);

            Assert.That(facing, Is.EqualTo(Facing.Left));
            Assert.That(_rules.IsMirrored(facing), Is.True, "left is the mirror of the drawn right");
            Assert.That(_rules.IsMirrored(Facing.Right), Is.False, "right is drawn");
        }

        [Test]
        public void Facing_BelowThreshold_KeepsPrevious()
        {
            Assert.That(_rules.From(new Vector2(0.03f, -0.03f), Facing.Left, Threshold, DeadZone), Is.EqualTo(Facing.Left));
            Assert.That(_rules.From(Vector2.zero, Facing.Left, Threshold, DeadZone), Is.EqualTo(Facing.Left));
            Assert.That(_rules.From(new Vector2(Threshold, -Threshold), Facing.Left, Threshold, DeadZone), Is.EqualTo(Facing.Right), "past the threshold it turns");
        }
    }
}
