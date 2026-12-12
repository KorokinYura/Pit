using NUnit.Framework;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Units
{
    /// <summary>Which members a Group skill reaches: alive, its edge within the range of the user's, in the user's location.</summary>
    public sealed class GroupReachTests
    {
        private const string Arena = "arena";
        private const float Range = 2f;

        private SimTestWorld _sim = null!;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimTestWorld(decisions: false, ticks: 1);
        }

        [TearDown]
        public void TearDown()
        {
            _sim.Dispose();
        }

        [Test]
        public void LivingMember_EdgeWithinRange_Reached()
        {
            var user = UserAt(new float2(2f, 5f));
            var member = _sim.SpawnEnemy("rat", Arena, new float2(4f, 5f));

            float edge = user.Body.EdgeDistanceTo(BodyOf(member));
            Assert.That(edge, Is.GreaterThan(0f), "precondition: apart");
            Assert.That(Reach().Reaches(user.Body, ArenaIndex, member, edge), Is.True, "at exactly the range");
        }

        [Test]
        public void LivingMember_EdgeBeyondRange_NotReached()
        {
            var user = UserAt(new float2(2f, 5f));
            var member = _sim.SpawnEnemy("rat", Arena, new float2(9f, 5f));

            float edge = user.Body.EdgeDistanceTo(BodyOf(member));
            Assert.That(Reach().Reaches(user.Body, ArenaIndex, member, edge - 0.01f), Is.False);
        }

        [Test]
        public void DeadMember_NotReached()
        {
            var user = UserAt(new float2(2f, 5f));
            var member = _sim.SpawnEnemy("rat", Arena, new float2(3f, 5f));
            _sim.EntityManager.SetComponentEnabled<Dead>(member, true);

            Assert.That(Reach().Reaches(user.Body, ArenaIndex, member, Range), Is.False);
        }

        /// <summary>A character in the hub is no unit: it has no body to read, and is not reached.</summary>
        [Test]
        public void CharacterInHub_NotReached()
        {
            var user = UserAt(new float2(2f, 5f));
            var hero = _sim.Hire("hero", "warrior");

            Assert.That(Reach().Reaches(user.Body, ArenaIndex, hero, Range), Is.False);
        }

        /// <summary>Another location's unit standing at the same world place is not reached.</summary>
        [Test]
        public void MemberInAnotherLocation_SamePlace_NotReached()
        {
            var user = UserAt(new float2(2f, 5f));
            var stranger = _sim.SpawnEnemy("rat", "field", new float2(2f, 5f));
            _sim.EntityManager.SetComponentData(stranger, _sim.EntityManager.GetComponentData<LocalTransform>(user.Entity));

            Assert.That(user.Body.EdgeDistanceTo(BodyOf(stranger)), Is.LessThanOrEqualTo(Range), "precondition");
            Assert.That(Reach().Reaches(user.Body, ArenaIndex, stranger, Range), Is.False);
        }

        private int ArenaIndex => _sim.EntityManager.GetComponentData<Location>(_sim.GetLocation(Arena)).Index;

        private (Entity Entity, UnitBody Body) UserAt(float2 localPosition)
        {
            var user = _sim.SpawnEnemy("rat", Arena, localPosition);
            return (user, BodyOf(user));
        }

        private float RadiusOf(Entity unit)
        {
            return _sim.EntityManager.GetComponentData<BodyRadius>(unit).Value;
        }

        private UnitBody BodyOf(Entity unit)
        {
            return new UnitBody(_sim.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy, RadiusOf(unit));
        }

        private GroupReach Reach()
        {
            var living = new LivingUnits(_sim.GetLookup<Team>(), _sim.GetLookup<Dead>(), _sim.EntityManager);
            return new GroupReach(living, _sim.GetLookup<LocalTransform>(), _sim.GetLookup<BodyRadius>(), _sim.EntityManager);
        }
    }
}
