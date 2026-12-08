using System.Linq;
using NUnit.Framework;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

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
        public void WallRuns_OfOneSize_ShareOneCollider()
        {
            using var sim = WithWallRuns();

            // Two runs of three cells share a box; the run of two has its own. The two boundaries along x (12 x 1) share
            // one too, and the two along y (1 x 10) another.
            Assert.That(WallCollider(sim, new float2(3.5f, 5.5f)) == WallCollider(sim, new float2(6.5f, 7.5f)), Is.True, "two runs of three");
            Assert.That(WallCollider(sim, new float2(3.5f, 5.5f)) == WallCollider(sim, new float2(2f, 2.5f)), Is.False, "runs of three and two");
            Assert.That(WallCollider(sim, new float2(5f, -0.5f)) == WallCollider(sim, new float2(5f, 10.5f)), Is.True, "the boundaries along x");
            Assert.That(WallCollider(sim, new float2(-0.5f, 5f)) == WallCollider(sim, new float2(10.5f, 5f)), Is.True, "the boundaries along y");
            Assert.That(WallCollider(sim, new float2(5f, -0.5f)) == WallCollider(sim, new float2(-0.5f, 5f)), Is.False, "boundaries of two sizes");
        }

        [Test]
        public void WallColliders_EachInTheLibraryOnce()
        {
            using var sim = WithWallRuns();

            using var libraryQuery = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ColliderLibraryEntry>());
            var library = sim.EntityManager.GetBuffer<ColliderLibraryEntry>(libraryQuery.GetSingletonEntity(), true);
            var entries = Enumerable.Range(0, library.Length).Select(i => library[i].Collider).ToList();
            foreach (var collider in Walls(sim).Select(wall => sim.EntityManager.GetComponentData<PhysicsCollider>(wall).Value).Distinct())
            {
                // The library disposes each collider once, so a shared one must not be listed twice.
                Assert.That(entries.Count(entry => entry == collider), Is.EqualTo(1));
            }
        }

        [Test]
        public void Wall_IsAStaticBodyInItsLocation()
        {
            using var sim = WithWallRuns();

            var wall = WallAt(sim, new float2(3.5f, 5.5f));
            using var types = sim.EntityManager.GetComponentTypes(wall);
            Assert.That(types.Select(type => type.GetManagedType().Name).OrderBy(name => name),
                Is.EqualTo(new[] { "LocalTransform", "LocationId", "PhysicsCollider", "PhysicsWorldIndex", "Simulate" }));
            Assert.That(sim.EntityManager.GetSharedComponent<LocationId>(wall).Index,
                Is.EqualTo(sim.EntityManager.GetComponentData<Location>(sim.GetLocation("arena")).Index));
            Assert.That(sim.EntityManager.GetSharedComponent<PhysicsWorldIndex>(wall).Value, Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetComponentData<LocalTransform>(wall), Is.EqualTo(LocalTransform.FromPosition(new float3(sim.ToWorld("arena", new float2(3.5f, 5.5f)), 0f))));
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

        /// <summary>The arena with runs of three blocked cells at (2..4, 5) and (5..7, 7) and a run of two at (1..2, 2), after one tick.</summary>
        private SimTestWorld WithWallRuns()
        {
            var content = new TestContent().Create();
            content.Locations.Find(l => l.Key == "arena").BlockedCells.AddRange(new[]
            {
                new int2(2, 5), new int2(3, 5), new int2(4, 5),
                new int2(5, 7), new int2(6, 7), new int2(7, 7),
                new int2(1, 2), new int2(2, 2),
            });
            return new SimTestWorld(content, decisions: false, ticks: 1);
        }

        /// <summary>Every wall body (a collider without a velocity) of every location.</summary>
        private Entity[] Walls(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<PhysicsCollider>(), ComponentType.ReadOnly<LocalTransform>() },
                None = new[] { ComponentType.ReadOnly<PhysicsVelocity>() },
            });
            using var walls = query.ToEntityArray(Allocator.Temp);
            return walls.ToArray();
        }

        /// <summary>The arena's wall body centered on <paramref name="localCenter"/>.</summary>
        private Entity WallAt(SimTestWorld sim, float2 localCenter)
        {
            var center = new float3(sim.ToWorld("arena", localCenter), 0f);
            var found = Walls(sim).Where(wall => math.distance(sim.EntityManager.GetComponentData<LocalTransform>(wall).Position, center) < 0.001f).ToArray();
            Assert.That(found.Length, Is.EqualTo(1), $"one wall at {localCenter}");
            return found[0];
        }

        private BlobAssetReference<Collider> WallCollider(SimTestWorld sim, float2 localCenter)
        {
            return sim.EntityManager.GetComponentData<PhysicsCollider>(WallAt(sim, localCenter)).Value;
        }
    }
}
