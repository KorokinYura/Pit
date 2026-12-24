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

        [Test]
        public void IsLineClear_WallBetween_False()
        {
            using var sim = WalledArena();

            Assert.That(IsLineClear(sim, new float2(1.5f, 1.5f), new float2(8.5f, 1.5f)), Is.False, "through the wall");
            Assert.That(IsLineClear(sim, new float2(1.5f, 8.5f), new float2(8.5f, 8.5f)), Is.True, "past its end");
        }

        /// <summary>A body that touches a wall it walks along has a clear line, though no clear sweep.</summary>
        [Test]
        public void IsLineClear_AlongTouchedWall_True()
        {
            using var sim = WalledArena();
            var from = new float2(5f - BodyRadius, 1.5f);
            var to = new float2(5f - BodyRadius, 6.5f);

            Assert.That(IsLineClear(sim, from, to), Is.True);
            Assert.That(Smoother(sim).IsWayClear(sim.ToWorld("arena", from), sim.ToWorld("arena", to), BodyRadius + 0.05f), Is.False, "precondition: a body that wide touches the wall");
        }

        [Test]
        public void IsLineClear_StartInsideWall_False()
        {
            using var sim = WalledArena();

            Assert.That(IsLineClear(sim, new float2(5.5f, 3.5f), new float2(8.5f, 3.5f)), Is.False);
        }

        /// <summary>The arena with a wall in the column x = 5, y = 0..7.</summary>
        private SimTestWorld WalledArena()
        {
            var content = new TestContent().Create();
            var arena = content.Locations.Find(l => l.Key == "arena");
            for (int y = 0; y <= 7; y++)
            {
                arena.BlockedCells.Add(new int2(5, y));
            }

            var sim = new SimTestWorld(content);
            sim.Tick(2);
            return sim;
        }

        private bool IsLineClear(SimTestWorld sim, float2 from, float2 to)
        {
            return Smoother(sim).IsLineClear(sim.ToWorld("arena", from), sim.ToWorld("arena", to));
        }

        private PathSmoother Smoother(SimTestWorld sim)
        {
            return new PathSmoother(sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld, default(CollisionLayers));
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
                Smoother(sim).Smooth(start, goal, map, cells, BodyRadius, ref waypoints);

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
