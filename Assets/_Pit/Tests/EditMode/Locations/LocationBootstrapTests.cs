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
        public void SpawnSlots_OnePerEnemyOfEveryZone_InContentOrder()
        {
            var testContent = new TestContent();
            var content = testContent.Create();
            var kings = testContent.Zone("rat_king", 300, new int2(3, 3));
            kings.Count = 2;
            content.Locations.Find(l => l.Key == "field").SpawnZones.Add(kings);
            using var sim = new SimTestWorld(content);
            sim.DisableSystem<Pit.Sim.AI.EnemySpawnSystem>();
            sim.Tick();

            var slots = sim.EntityManager.GetBuffer<SpawnSlotState>(sim.GetLocation("field"));
            Assert.That(slots.Length, Is.EqualTo(3));
            for (int s = 0; s < slots.Length; s++)
            {
                Assert.That(slots[s], Is.EqualTo(new SpawnSlotState { Zone = s == 0 ? 0 : 1, AliveEnemy = Unity.Entities.Entity.Null, RespawnTick = 1 }), $"slot {s}");
            }

            Assert.That(sim.EntityManager.GetBuffer<SpawnSlotState>(sim.GetLocation("arena")).Length, Is.EqualTo(0));
        }
    }
}
