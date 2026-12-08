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

        private Unity.Entities.Entity FallenBodyOfTwo(SimTestWorld sim)
        {
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var group = sim.CreateGroup(a, b);
            sim.SendGroup(group, "arena");
            sim.RequestDamage(a, 100000);
            sim.Tick();
            var body = sim.EntityManager.GetComponentData<Fallen>(a).Body;
            Assert.That(sim.EntityManager.Exists(body), Is.True, "precondition: a fell and its body lies");
            return body;
        }
    }
}
