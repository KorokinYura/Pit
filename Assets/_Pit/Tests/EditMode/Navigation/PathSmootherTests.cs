using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.Navigation
{
    public sealed class PathSmootherTests
    {
        private const float BodyRadius = 0.3f;

        [Test]
        public void OpenField_SingleWaypointToGoal()
        {
            using var sim = new SimTestWorld();
            sim.Tick(2);
            var start = sim.ToWorld("arena", new float2(1.5f, 1.5f));
            var goal = sim.ToWorld("arena", new float2(8.5f, 1.5f));

            var waypoints = FindSmoothPath(sim, start, goal);

            Assert.That(waypoints.Length, Is.EqualTo(1));
            Assert.That(waypoints[0], Is.EqualTo(goal));
        }

        [Test]
        public void AroundWallOrWater_WaypointsAvoidIt([Values] bool isWater)
        {
            var content = new TestContent().Create();
            var arena = content.Locations.Find(l => l.Key == "arena");
            var column = Enumerable.Range(0, 8).Select(y => new int2(5, y)).ToArray();
            if (isWater)
            {
                new TestContent().AddDeepWater(arena, column);
            }
            else
            {
                arena.BlockedCells.AddRange(column);
            }

            using var sim = new SimTestWorld(content);
            sim.Tick(2);
            var start = sim.ToWorld("arena", new float2(1.5f, 1.5f));
            var goal = sim.ToWorld("arena", new float2(8.5f, 1.5f));

            var waypoints = FindSmoothPath(sim, start, goal);

            Assert.That(waypoints.Length, Is.GreaterThanOrEqualTo(2));
            Assert.That(waypoints[waypoints.Length - 1], Is.EqualTo(goal));
            AssertSegmentsClear(sim, start, waypoints);
        }

        [Test]
        public void Smoother_Serpentine_EverySegmentClear()
        {
            var content = new CrowdedContent().Create(1, 0, new int2(30, 30), walled: true);
            using var sim = new SimTestWorld(content);
            sim.Tick(2);
            var start = sim.ToWorld("crowd0", new float2(1.5f, 1.5f));
            var goal = sim.ToWorld("crowd0", new float2(28.5f, 28.5f));

            var waypoints = FindSmoothPath(sim, start, goal, "crowd0");

            // Four wall rows, each passed through its gap: at least one turn per row.
            Assert.That(waypoints.Length, Is.GreaterThanOrEqualTo(5));
            Assert.That(waypoints[waypoints.Length - 1], Is.EqualTo(goal));
            AssertSegmentsClear(sim, start, waypoints);
        }

        private void AssertSegmentsClear(SimTestWorld sim, float2 start, float2[] waypoints)
        {
            var world = sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var blockers = default(CollisionLayers).ForQuery(CollisionLayers.Wall | CollisionLayers.Water);
            var from = start;
            foreach (var to in waypoints)
            {
                var offset = to - from;
                var length = math.length(offset);
                var hit = world.SphereCast(new float3(from, 0f), BodyRadius, new float3(offset / length, 0f), length, blockers);
                Assert.That(hit, Is.False, $"segment {from} -> {to} hits a wall or water");
                from = to;
            }
        }

        private float2[] FindSmoothPath(SimTestWorld sim, float2 start, float2 goal, string locationKey = "arena")
        {
            var locationEntity = sim.GetLocation(locationKey);
            var location = sim.EntityManager.GetComponentData<Location>(locationEntity);
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            var map = new NavGridView(content, location.ContentIndex, location.Origin);

            var cells = new NativeList<int2>(Allocator.Temp);
            var scratch = new PathScratch(map.Size.x * map.Size.y);
            try
            {
                Assert.That(new GridPathfinder().FindPath(map, map.ToCell(start), map.ToCell(goal), int.MaxValue, ref scratch, ref cells), Is.EqualTo(PathResult.Found));

                var agent = sim.EntityManager.CreateEntity();
                var waypoints = sim.EntityManager.AddBuffer<PathWaypoint>(agent);
                var world = sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
                new PathSmoother(world, default(CollisionLayers)).Smooth(start, goal, map, cells, BodyRadius, ref waypoints);

                var result = new float2[waypoints.Length];
                for (int i = 0; i < waypoints.Length; i++)
                {
                    result[i] = waypoints[i].Position;
                }

                return result;
            }
            finally
            {
                cells.Dispose();
                scratch.Dispose();
            }
        }
    }
}
