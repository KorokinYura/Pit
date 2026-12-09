using NUnit.Framework;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Integration
{
    /// <summary>The determinism hash tells apart two runs that differ only in where a fallen character's body lies.</summary>
    public sealed class SimStateHasherTests
    {
        [Test]
        public void FallenBody_Position_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var body = FallenBodyOfTwo(sim);
            var before = new SimStateHasher().Hash(sim);

            var transform = sim.EntityManager.GetComponentData<LocalTransform>(body);
            transform.Position.x += 0.5f;
            sim.EntityManager.SetComponentData(body, transform);

            Assert.That(new SimStateHasher().Hash(sim), Is.Not.EqualTo(before));
        }

        [Test]
        public void FallenBody_Location_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var body = FallenBodyOfTwo(sim);
            var before = new SimStateHasher().Hash(sim);

            var location = sim.EntityManager.GetSharedComponent<LocationId>(body);
            sim.EntityManager.SetSharedComponent(body, new LocationId { Index = location.Index + 1 });

            Assert.That(new SimStateHasher().Hash(sim), Is.Not.EqualTo(before));
        }

        [Test]
        public void Appearance_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var before = new SimStateHasher().Hash(sim);

            var look = sim.EntityManager.GetComponentData<Appearance>(hero);
            look.Body = look.Body == BodyType.Male ? BodyType.Female : BodyType.Male;
            sim.EntityManager.SetComponentData(hero, look);

            Assert.That(new SimStateHasher().Hash(sim), Is.Not.EqualTo(before));
        }

        [Test]
        public void Rejoining_ChangesHash()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var before = new SimStateHasher().Hash(sim);

            sim.EntityManager.SetComponentEnabled<Rejoining>(hero, true);

            Assert.That(new SimStateHasher().Hash(sim), Is.Not.EqualTo(before));
        }

        private Unity.Entities.Entity FallenBodyOfTwo(SimTestWorld sim)
        {
            var dead = sim.CreateDeadMember();
            var body = sim.EntityManager.GetComponentData<Fallen>(dead).Body;
            Assert.That(sim.EntityManager.Exists(body), Is.True, "precondition: a fell and its body lies");
            return body;
        }
    }
}
