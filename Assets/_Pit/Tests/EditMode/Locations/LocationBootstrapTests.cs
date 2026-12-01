using NUnit.Framework;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Tests.Support;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.Locations
{
    public sealed class LocationBootstrapTests
    {
        [Test]
        public void FirstTick_CreatesAllLocationsOnce()
        {
            using var sim = new SimTestWorld();
            sim.Tick(2);
            Assert.That(sim.CountEntitiesWith<Location>(), Is.EqualTo(4));
        }

        [Test]
        public void Locations_AreFarApart()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<Location>(sim.GetLocation("cellar")).Origin, Is.EqualTo(new float2(1000, 0)));
        }

        [Test]
        public void WallRun_BecomesOneBody()
        {
            var content = new TestContent().Create();
            var arena = content.Locations.Find(l => l.Key == "arena");
            arena.BlockedCells.AddRange(new[] { new int2(2, 5), new int2(3, 5), new int2(4, 5) });
            using var sim = new SimTestWorld(content);
            sim.Tick(2); // bodies exist after physics built the world once
            var world = sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var walls = default(CollisionLayers).ForQuery(CollisionLayers.Wall);
            Assert.That(world.CheckSphere(new float3(sim.ToWorld("arena", new float2(3.5f, 5.5f)), 0), 0.1f, walls), Is.True);
            Assert.That(world.CheckSphere(new float3(sim.ToWorld("arena", new float2(3.5f, 7.5f)), 0), 0.1f, walls), Is.False);
        }

        [Test]
        public void MapBoundary_IsWall()
        {
            using var sim = new SimTestWorld();
            sim.Tick(2);
            var world = sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var walls = default(CollisionLayers).ForQuery(CollisionLayers.Wall);
            Assert.That(world.CheckSphere(new float3(sim.ToWorld("arena", new float2(-0.5f, 5f)), 0), 0.1f, walls), Is.True);
            Assert.That(world.CheckSphere(new float3(sim.ToWorld("arena", new float2(10.5f, 10.5f)), 0), 0.1f, walls), Is.True);
            Assert.That(world.CheckSphere(new float3(sim.ToWorld("arena", new float2(5f, 5f)), 0), 0.1f, walls), Is.False);
        }

        [Test]
        public void SpawnPointStates_MatchContent()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var spawns = sim.EntityManager.GetBuffer<SpawnPointState>(sim.GetLocation("field"));
            Assert.That(spawns.Length, Is.EqualTo(1));
            Assert.That(spawns[0].RespawnTick, Is.EqualTo(1u));
        }
    }
}
