using System.Linq;
using NUnit.Framework;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Locations
{
    /// <summary>
    /// The passages of a location, and finding one by walking: a living character within 1 of its body's edge, 1.3 of its middle,
    /// opens where it leads to.
    /// </summary>
    public sealed class PassageTests
    {
        private const string Arena = PassageContent.Arena;
        private const string Cellar = PassageContent.Cellar;
        private static readonly float2 Near = PassageContent.Door + new float2(0f, 1.2f);
        private static readonly float2 TooFar = PassageContent.Door + new float2(0f, 1.4f);

        private readonly PassageContent _passages = new PassageContent();
        private readonly NpcContent _crews = new NpcContent();

        [Test]
        public void EveryPassage_AtItsPlace()
        {
            using var sim = new SimTestWorld(_passages.Create(), ticks: 1);
            var arena = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(Arena));

            var door = _passages.Find(sim, Cellar);

            var passage = sim.EntityManager.GetComponentData<Passage>(door);
            Assert.That((passage.IsFoundByWalking, passage.Index), Is.EqualTo((true, 1)));
            Assert.That(sim.EntityManager.GetSharedComponent<LocationId>(door).Index, Is.EqualTo(arena.Index));
            Assert.That(sim.EntityManager.GetComponentData<LocalTransform>(door).Position.xy, Is.EqualTo(arena.Origin + PassageContent.Door));
            Assert.That(sim.CountEntitiesWith<Passage>(), Is.EqualTo(3));
        }

        [TestCase(1.29f, true)]
        [TestCase(1.31f, false)]
        public void Rule_IsFromTheBodysEdge(float distance, bool isAt)
        {
            var rule = new PassageRule(new TestConfig().CreateSimConfig());

            Assert.That(rule.IsAt(true, new UnitBody(new float2(distance, 0f), 0.3f), float2.zero), Is.EqualTo(isAt));
            Assert.That(rule.IsAt(false, new UnitBody(float2.zero, 0.3f), float2.zero), Is.False, "dead or elsewhere");
        }

        [Test]
        public void ComingNear_OpensItForGood()
        {
            using var sim = Begun();
            var hero = _crews.Crew(sim).Single();
            sim.Teleport(hero, TooFar);
            sim.Tick();
            Assert.That(IsOpen(sim, Cellar), Is.False, "too far");

            sim.Teleport(hero, Near);
            sim.Tick();
            Assert.That(IsOpen(sim, Cellar), Is.True);

            sim.Teleport(hero, TooFar);
            sim.Tick(2);
            Assert.That(sim.OpenOf(Arena, Cellar, PassageContent.Hub), Is.EqualTo(new[] { Arena, Cellar }), "it stays open, and nothing else opened");
        }

        /// <summary>Whom the player looks at doesn't matter.</summary>
        [Test]
        public void UnwatchedGroup_FindsIt()
        {
            using var sim = Begun();
            var finder = _crews.Crew(sim).Single();
            _crews.Crew(sim, name: "watched");

            sim.Teleport(finder, Near);
            sim.Tick();

            Assert.That(IsOpen(sim, Cellar), Is.True);
        }

        [Test]
        public void DeadCharacter_FindsNothing()
        {
            using var sim = Begun();
            var crew = _crews.Crew(sim, 2);
            sim.Teleport(crew[1], Near);
            sim.RequestDamage(crew[1], 100_000);

            sim.Tick(3);

            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(crew[1]), Is.True, "precondition");
            Assert.That(IsOpen(sim, Cellar), Is.False);
        }

        /// <summary>At the door's place counted from another location's corner.</summary>
        [Test]
        public void SamePlaceInAnotherLocation_FindsNothing()
        {
            using var sim = Begun();
            var hero = _crews.Crew(sim).Single();
            var crew = _crews.Crew(sim, name: "elsewhere").Single();
            sim.Queue(new UsePassageRequest { Group = sim.EntityManager.GetComponentData<GroupMember>(crew).Group, Passage = _passages.Find(sim, Cellar) });
            sim.Tick();
            Assert.That(IsOpen(sim, Cellar), Is.False, "precondition");

            sim.Teleport(crew, PassageContent.Door);
            sim.Tick(2);
            Assert.That(IsOpen(sim, Cellar), Is.False);

            sim.Teleport(hero, PassageContent.Door);
            sim.Tick();
            Assert.That(IsOpen(sim, Cellar), Is.True, "the same place in the door's own location");
        }

        /// <summary>The road to the hub only a quest opens.</summary>
        [Test]
        public void NotFoundByWalking_StaysClosed()
        {
            using var sim = Begun();
            var hero = _crews.Crew(sim).Single();

            sim.Teleport(hero, PassageContent.Road);
            sim.Tick(2);

            Assert.That(IsOpen(sim, PassageContent.Hub), Is.False);
        }

        /// <summary>A new game with the arena alone open.</summary>
        private SimTestWorld Begun()
        {
            return new SimTestWorld(_passages.Create(), startLocation: Arena);
        }

        private bool IsOpen(SimTestWorld sim, string location)
        {
            return sim.OpenOf(location).Length == 1;
        }
    }
}
