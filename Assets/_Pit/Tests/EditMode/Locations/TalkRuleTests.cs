using NUnit.Framework;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Tests.Support;
using Unity.Mathematics;

namespace Pit.Tests.Locations
{
    /// <summary>Who is near enough to an NPC to talk to it: 1.5 from the body's edge to where it stands.</summary>
    public sealed class TalkRuleTests
    {
        private readonly TalkRule _rule = new TalkRule(new TestConfig().CreateSimConfig());

        [TestCase(1.79f, true)]
        [TestCase(1.81f, false)]
        public void Range_IsFromTheBodysEdge(float distance, bool isNear)
        {
            Assert.That(_rule.CanTalk(true, new UnitBody(new float2(distance, 0f), 0.3f), float2.zero), Is.EqualTo(isNear));
        }

        /// <summary>The farthest cell beside an NPC, so whoever walks up to it always arrives.</summary>
        [Test]
        public void DiagonalCell_IsNear()
        {
            Assert.That(_rule.CanTalk(true, new UnitBody(new float2(1f, 1f), 0.3f), float2.zero), Is.True);
        }

        [Test]
        public void DeadOrElsewhere_IsNot()
        {
            Assert.That(_rule.CanTalk(false, new UnitBody(float2.zero, 0.3f), float2.zero), Is.False);
        }
    }
}
