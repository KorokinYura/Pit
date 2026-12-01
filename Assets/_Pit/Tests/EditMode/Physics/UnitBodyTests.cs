using NUnit.Framework;
using Pit.Sim.Physics;
using Unity.Mathematics;

namespace Pit.Tests.Physics
{
    public sealed class UnitBodyTests
    {
        [Test]
        public void EdgeDistance_SubtractsRadii()
        {
            var a = new UnitBody(new float2(0, 0), 0.3f);
            var b = new UnitBody(new float2(2, 0), 0.3f);
            Assert.That(a.EdgeDistanceTo(b), Is.EqualTo(1.4f).Within(1e-5f));
        }

        [Test]
        public void EdgeDistance_OverlapIsZero()
        {
            var a = new UnitBody(new float2(0, 0), 0.3f);
            var b = new UnitBody(new float2(0.2f, 0), 0.3f);
            Assert.That(a.EdgeDistanceTo(b), Is.EqualTo(0f));
        }

        [Test]
        public void EdgeDistanceToPoint_SubtractsOwnRadius()
        {
            var body = new UnitBody(new float2(0, 0), 0.3f);
            Assert.That(body.EdgeDistanceTo(new float2(0, 1)), Is.EqualTo(0.7f).Within(1e-5f));
        }
    }
}
