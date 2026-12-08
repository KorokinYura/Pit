using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.Movement
{
    public sealed class MovementTests
    {
        private const string Arena = "arena";
        private const float BodyRadius = 0.3f;
        private const float ArrivalTolerance = 0.15f;

        [Test]
        public void MoveSpeed_ScalesWithPercent()
        {
            Assert.That(new TestConfig().CreateMovementRules().CalculateMoveSpeed(200), Is.EqualTo(5f));
        }

        [Test]
        public void Unit_ReachesPointAtExpectedSpeed()
        {
            using var sim = NewSim();
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(1.5f, 6.5f));

            TickNeverTurningBack(sim, hero, 10);
            Assert.That(sim.LocalPosition(hero).y, Is.EqualTo(4.0f).Within(0.3f));

            TickNeverTurningBack(sim, hero, 20);
            Assert.That(math.distance(sim.LocalPosition(hero), new float2(1.5f, 6.5f)), Is.LessThan(ArrivalTolerance));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
            Assert.That(sim.EntityManager.GetBuffer<PathWaypoint>(hero).Length, Is.EqualTo(0));
            Assert.That(math.length(Velocity(sim, hero)), Is.LessThan(1e-5f));
        }

        [Test]
        public void IdleUnit_StandsStill()
        {
            using var sim = NewSim();
            var hero = Party(sim, 1)[0];
            var start = sim.LocalPosition(hero);
            sim.EntityManager.SetComponentData(hero, new PhysicsVelocity { Linear = new float3(1f, 0f, 0f) });

            sim.Tick(5);

            Assert.That(math.length(Velocity(sim, hero)), Is.LessThan(1e-5f));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(1e-3f));
        }

        [Test]
        public void Unit_WalksAroundWall()
        {
            // Column wall at x = 5 for y = 0..7; the way around is the gap at y = 8..9.
            var blocked = Cells(Enumerable.Range(0, 8).Select(y => new int2(5, y)));
            using var sim = NewSim(ArenaWith(blocked));
            var hero = Party(sim, 1)[0];
            var target = new float2(8.5f, 1.5f);
            sim.OrderMove(hero, target);

            RunUntilStopped(sim, blocked, 120, hero);

            Assert.That(math.distance(sim.LocalPosition(hero), target), Is.LessThan(ArrivalTolerance));
        }

        [Test]
        public void StopDistance_StopsShort()
        {
            using var sim = NewSim();
            var hero = Party(sim, 1)[0];
            var target = new float2(1.5f, 6.5f);
            sim.OrderMove(hero, target, 1f);

            RunUntilStopped(sim, Cells(), 40, hero);

            // Never farther than asked (a skill range must hold), at most the arrival tolerance closer.
            var edgeDistance = new UnitBody(sim.LocalPosition(hero), BodyRadius).EdgeDistanceTo(target);
            Assert.That(edgeDistance, Is.InRange(0.9f, 1.0f + 1e-3f));
        }

        [Test]
        public void NewTarget_ReplansRightAway()
        {
            using var sim = NewSim();
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(8.5f, 1.5f));
            sim.Tick(3);

            // Well inside the repath interval, but the target moved too far to keep the old path.
            sim.OrderMove(hero, new float2(1.5f, 8.5f));
            sim.Tick();

            Assert.That(math.normalize(Velocity(sim, hero).xy).y, Is.GreaterThan(0.9f));
        }

        [Test]
        public void NoPath_DisablesIntentAndStands()
        {
            // A closed room around cell (7, 7).
            var blocked = Cells(Enumerable.Range(6, 3).SelectMany(x => Enumerable.Range(6, 3).Select(y => new int2(x, y))).Where(c => !c.Equals(new int2(7, 7))));
            using var sim = NewSim(ArenaWith(blocked));
            var hero = Party(sim, 1)[0];
            var start = sim.LocalPosition(hero);
            sim.OrderMove(hero, new float2(7.5f, 7.5f));

            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
            Assert.That(math.length(Velocity(sim, hero)), Is.LessThan(1e-5f));

            sim.Tick(5);
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(1e-3f));
        }

        [Test]
        public void NoPath_NotSearchedAgainBeforeRepathInterval()
        {
            var blocked = Cells(Enumerable.Range(6, 3).SelectMany(x => Enumerable.Range(6, 3).Select(y => new int2(x, y))).Where(c => !c.Equals(new int2(7, 7))));
            using var sim = NewSim(ArenaWith(blocked));
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(7.5f, 7.5f));
            sim.Tick();
            var failed = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That(failed.PathFailed, Is.True);

            // AI would re-issue the same unreachable move every tick.
            sim.OrderMove(hero, new float2(7.5f, 7.5f));
            sim.Tick();

            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).RepathTick, Is.EqualTo(failed.RepathTick), "no new search yet");
        }

        [Test]
        public void Units_PushApartInsteadOfOverlapping()
        {
            using var sim = NewSim();
            var heroes = Party(sim, 2);
            foreach (var hero in heroes)
            {
                sim.OrderMove(hero, new float2(5.5f, 5.5f));
            }

            sim.Tick(40);

            // Radii 0.3 + 0.3, minus what the solver lets overlap.
            Assert.That(math.distance(sim.LocalPosition(heroes[0]), sim.LocalPosition(heroes[1])), Is.GreaterThanOrEqualTo(0.5f));
        }

        [Test]
        public void Yield_WaitsForMovingUnitWithSmallerIdAhead()
        {
            using var sim = NewSim();
            var heroes = Party(sim, 2);
            PlaceTouching(sim, heroes);

            sim.OrderMove(heroes[0], new float2(4.18f, 8.5f));
            sim.OrderMove(heroes[1], new float2(8.5f, 4f));
            sim.Tick();

            Assert.That(math.length(Velocity(sim, heroes[1])), Is.LessThan(1e-5f), "the smaller id ahead goes first");
        }

        /// <summary>
        /// The collision world is the previous tick's: a neighbour that has since left (moved, sent elsewhere, died) is
        /// measured where it is now, so its old body doesn't hold anyone up.
        /// </summary>
        [Test]
        public void Yield_IgnoresTheOldBodyOfANeighbourThatLeft()
        {
            using var sim = NewSim();
            var heroes = Party(sim, 2);
            PlaceTouching(sim, heroes);

            sim.Teleport(heroes[0], new float2(4.5f, 8.5f));
            sim.OrderMove(heroes[0], new float2(5.5f, 8.5f));
            sim.OrderMove(heroes[1], new float2(8.5f, 4f));
            sim.Tick();

            Assert.That(Velocity(sim, heroes[1]).x, Is.GreaterThan(0f), "nobody is ahead any more");
        }

        /// <summary>
        /// A swinging unit stands still even with its MoveIntent enabled, so a neighbour does not wait for it: the same
        /// layout yields while the smaller id is moving and does not while it swings.
        /// </summary>
        [Test]
        public void Yield_IgnoresASwingingNeighbour()
        {
            Assert.That(math.length(PassingVelocity(swinging: false)), Is.LessThan(1e-5f), "control: the moving smaller id goes first");
            Assert.That(math.length(PassingVelocity(swinging: true)), Is.GreaterThan(0.5f), "a swinging smaller id stands, so nobody waits for it");
        }

        /// <summary>The velocity of the second hero, heading up past the first, which has a move order and may be swinging.</summary>
        private float3 PassingVelocity(bool swinging)
        {
            using var sim = NewSim();
            var heroes = Party(sim, 2);
            PlaceTouching(sim, heroes);
            if (swinging)
            {
                sim.EntityManager.SetComponentData(heroes[0], new Swing { StartTick = sim.CurrentTick, ImpactTick = sim.CurrentTick + 100 });
                sim.EntityManager.SetComponentEnabled<Swing>(heroes[0], true);
            }

            sim.OrderMove(heroes[0], new float2(8.5f, 4f));
            sim.OrderMove(heroes[1], new float2(4.5f, 8.5f));
            sim.Tick();
            return Velocity(sim, heroes[1]);
        }

        /// <summary>
        /// Puts the second hero just behind the first along +x, within YieldDistance edge to edge but not overlapping,
        /// and runs one idle tick so the physics world holds both bodies there.
        /// </summary>
        private void PlaceTouching(SimTestWorld sim, Entity[] heroes)
        {
            sim.Teleport(heroes[0], new float2(4.18f, 4f));
            sim.Teleport(heroes[1], new float2(3.5f, 4f));
            sim.Tick();
        }

        [Test]
        public void Crowd_PassesDoorwayWithoutTunneling()
        {
            // Wall row at y = 5 with a one-tile gap at x = 4.
            var blocked = Cells(Enumerable.Range(0, 10).Where(x => x != 4).Select(x => new int2(x, 5)));
            using var sim = NewSim(ArenaWith(blocked));
            var heroes = Party(sim, 4);
            var targets = new[] { new float2(1.5f, 8.5f), new float2(3.5f, 8.5f), new float2(5.5f, 8.5f), new float2(7.5f, 8.5f) };
            for (int i = 0; i < heroes.Length; i++)
            {
                sim.OrderMove(heroes[i], targets[i]);
            }

            RunUntilStopped(sim, blocked, 200, heroes);

            for (int i = 0; i < heroes.Length; i++)
            {
                Assert.That(math.distance(sim.LocalPosition(heroes[i]), targets[i]), Is.LessThan(ArrivalTolerance), $"hero {i}");
            }
        }

        [Test]
        public void PartialPath_LastWaypointIsPartialEnd_NotTarget()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            SetSearchBudget(sim, 20);
            var hero = Party(sim, 1)[0];
            var start = sim.LocalPosition(hero);
            var target = new float2(55.5f, 1.5f);
            sim.OrderMove(hero, target);

            sim.Tick();

            var path = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That(path.IsPartial, Is.True);
            Assert.That(path.PathFailed, Is.False, "a partial path is not a failure");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.True);
            var waypoints = sim.EntityManager.GetBuffer<PathWaypoint>(hero);
            // Waypoints are world positions; the location starts at a whole-number origin.
            var end = waypoints[waypoints.Length - 1].Position - sim.ToWorld(Arena, float2.zero);
            Assert.That(end, Is.Not.EqualTo(target), "the target does not replace the partial end");
            Assert.That(math.frac(end), Is.EqualTo(new float2(0.5f, 0.5f)), "the partial end is a cell center");
            Assert.That(math.distance(end, target), Is.LessThan(math.distance(start, target)), "the partial end is nearer the target");
            Assert.That(Velocity(sim, hero).x, Is.GreaterThan(0f));
        }

        [Test]
        public void PartialPath_ReplansWhenReached()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            SetSearchBudget(sim, 20);
            // No timed replans: only reaching a partial end may search again.
            var rules = sim.GetSingleton<MovementRules>();
            rules.RepathIntervalTicks = 100_000;
            sim.SetSingleton(rules);
            var hero = Party(sim, 1)[0];
            var target = new float2(55.5f, 5.5f);
            sim.OrderMove(hero, target);

            int partialPlans = 0;
            for (int tick = 0; tick < 400 && sim.EntityManager.IsComponentEnabled<MoveIntent>(hero); tick++)
            {
                sim.Tick();
                partialPlans += sim.EntityManager.GetComponentData<PathState>(hero).IsPartial ? 1 : 0;
            }

            Assert.That(partialPlans, Is.GreaterThan(0), "the walk was planned in partial paths");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, "arrived");
            Assert.That(math.distance(sim.LocalPosition(hero), target), Is.LessThan(ArrivalTolerance));
        }

        /// <summary>
        /// A leg of a partial path takes far longer than RepathIntervalTicks; with the target standing still, a new search
        /// runs only once the unit reaches the partial end, never at RepathTick on the way.
        /// </summary>
        [Test]
        public void PartialPath_TargetUnchanged_NoSearchBeforeEnd()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            SetSearchBudget(sim, 20);
            var rules = sim.GetSingleton<MovementRules>();
            var hero = Party(sim, 1)[0];
            var target = new float2(55.5f, 5.5f);
            sim.OrderMove(hero, target);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).IsPartial, Is.True, "the first plan is partial");
            float reachDistance = StepReachDistance(sim, hero) + 1e-3f;

            int searches = 0;
            int longestLeg = 0;
            int legTicks = 0;
            for (int tick = 0; tick < 600 && sim.EntityManager.IsComponentEnabled<MoveIntent>(hero); tick++)
            {
                var path = sim.EntityManager.GetComponentData<PathState>(hero);
                var waypoints = sim.EntityManager.GetBuffer<PathWaypoint>(hero);
                var partialEnd = waypoints.Length > 0 ? waypoints[waypoints.Length - 1].Position : float2.zero;
                var position = sim.EntityManager.GetComponentData<LocalTransform>(hero).Position.xy;
                bool wasPartial = path.IsPartial && waypoints.Length > 0;

                sim.Tick();
                legTicks++;
                if (LastSearches(sim).Searches == 0)
                {
                    continue;
                }

                if (!wasPartial)
                {
                    // The last leg is a complete path, still replanned at RepathTick.
                    continue;
                }

                searches++;
                // Searched again only at the partial end (within the step reach distance of it).
                Assert.That(math.distance(position, partialEnd), Is.LessThanOrEqualTo(reachDistance), $"tick {tick}: searched again before the partial end");
                longestLeg = math.max(longestLeg, legTicks);
                legTicks = 0;
            }

            Assert.That(searches, Is.GreaterThan(0), "walked in legs");
            Assert.That(longestLeg, Is.GreaterThan(rules.RepathIntervalTicks), "a leg outlasts the repath interval");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, "arrived");
            Assert.That(math.distance(sim.LocalPosition(hero), target), Is.LessThan(ArrivalTolerance));
        }

        /// <summary>
        /// The moved-target rule still holds on a partial path: a target moved more than RetargetDistance before the partial
        /// end is searched for at once, in the same tick.
        /// </summary>
        [Test]
        public void PartialPath_TargetMoved_SearchesAtOnce()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            SetSearchBudget(sim, 20);
            var rules = sim.GetSingleton<MovementRules>();
            var hero = Party(sim, 1)[0];
            var target = new float2(55.5f, 5.5f);
            sim.OrderMove(hero, target);
            sim.Tick(4);
            var path = sim.EntityManager.GetComponentData<PathState>(hero);
            var waypoints = sim.EntityManager.GetBuffer<PathWaypoint>(hero);
            Assert.That(path.IsPartial, Is.True, "precondition: on a partial path");
            Assert.That(math.distance(sim.EntityManager.GetComponentData<LocalTransform>(hero).Position.xy, waypoints[waypoints.Length - 1].Position),
                Is.GreaterThan(StepReachDistance(sim, hero)), "precondition: mid-leg, not at the partial end");

            var moved = new float2(55.5f, 8.5f);
            Assert.That(math.distance(moved, target), Is.GreaterThan(rules.RetargetDistance), "precondition: moved past RetargetDistance");
            sim.OrderMove(hero, moved);
            sim.Tick();

            Assert.That(LastSearches(sim).Searches, Is.EqualTo(1), "searched in the tick the target moved");
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PlannedTarget, Is.EqualTo(sim.ToWorld(Arena, moved)));
        }

        /// <summary>A budget of 1 closes only the start cell: nothing nearer the target to walk to, so the move fails.</summary>
        [Test]
        public void PartialPath_NoProgress_Fails()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            SetSearchBudget(sim, 1);
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(55.5f, 1.5f));

            sim.Tick();

            var path = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That(path.PathFailed, Is.True);
            Assert.That(path.IsPartial, Is.False);
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
            Assert.That(math.length(Velocity(sim, hero)), Is.LessThan(1e-5f));
        }

        [Test]
        public void NoTempAllocationPerSearch()
        {
            using var sim = NewSim(ArenaOfSize(200, 200));
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(150.5f, 120.5f));
            sim.Tick();
            var before = Scratch(sim);
            Assert.That(before.Capacity, Is.GreaterThanOrEqualTo(200 * 200));

            for (int i = 0; i < 10; i++)
            {
                // A new target every tick forces a new search.
                sim.OrderMove(hero, new float2(150.5f - (i + 1) * 5, 120.5f));
                sim.Tick();
            }

            var after = Scratch(sim);
            Assert.That(after.Costs.Equals(before.Costs), Is.True, "costs: same memory");
            Assert.That(after.Parents.Equals(before.Parents), Is.True, "parents: same memory");
            Assert.That(after.Stamps.Equals(before.Stamps), Is.True, "stamps: same memory");
            Assert.That(after.ClosedStamps.Equals(before.ClosedStamps), Is.True, "closed stamps: same memory");
            Assert.That(after.LastStamp, Is.GreaterThanOrEqualTo(before.LastStamp + 10), "every tick searched");
        }

        [Test]
        public void LastSearches_CountsTheTicksSearches()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            SetSearchBudget(sim, 20);
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(55.5f, 1.5f));

            sim.Tick();

            var counts = LastSearches(sim);
            Assert.That(counts.Searches, Is.EqualTo(1));
            Assert.That(counts.ClosedCells, Is.EqualTo(20));
            Assert.That(counts.MostClosedCells, Is.EqualTo(20));
            Assert.That(counts.PartialPaths, Is.EqualTo(1));
            Assert.That(counts.FailedPaths, Is.Zero);

            // The partial end lies several cells ahead and no replan is due: nothing searched in this tick.
            sim.Tick();

            Assert.That(LastSearches(sim).Searches, Is.Zero, "the next tick starts a new count");
        }

        [Test]
        public void LastSearches_CountsFailedPaths()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            SetSearchBudget(sim, 1);
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(55.5f, 1.5f));

            sim.Tick();

            var counts = LastSearches(sim);
            Assert.That(counts.Searches, Is.EqualTo(1));
            Assert.That(counts.FailedPaths, Is.EqualTo(1));
            Assert.That(counts.PartialPaths, Is.Zero, "a partial search with no progress counts as failed");
        }

        /// <summary>The unit's step reach distance, as UnitMovementSystem computes it: a waypoint within one step is passed.</summary>
        private float StepReachDistance(SimTestWorld sim, Entity unit)
        {
            var rules = sim.GetSingleton<MovementRules>();
            float deltaTime = 1f / sim.GetSingleton<SimConfig>().TicksPerSecond;
            float speed = rules.CalculateMoveSpeed(sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MoveSpeed);
            return math.max(rules.WaypointReachDistance, speed * deltaTime);
        }

        private PathSearchCounts LastSearches(SimTestWorld sim)
        {
            var handle = sim.World.Unmanaged.GetExistingUnmanagedSystem<UnitMovementSystem>();
            return sim.World.Unmanaged.GetUnsafeSystemRef<UnitMovementSystem>(handle).LastSearches;
        }

        private PathScratch Scratch(SimTestWorld sim)
        {
            var handle = sim.World.Unmanaged.GetExistingUnmanagedSystem<UnitMovementSystem>();
            return sim.World.Unmanaged.GetUnsafeSystemRef<UnitMovementSystem>(handle).Scratch;
        }

        private void SetSearchBudget(SimTestWorld sim, int maxSearchNodes)
        {
            var rules = sim.GetSingleton<MovementRules>();
            rules.MaxSearchNodes = maxSearchNodes;
            sim.SetSingleton(rules);
        }

        private ContentDefinitions ArenaOfSize(int width, int height)
        {
            var content = new TestContent().Create();
            content.Locations.Find(l => l.Key == Arena).Size = new int2(width, height);
            return content;
        }

        /// <summary>Ticks while checking that a unit walking toward +y never moves back.</summary>
        private void TickNeverTurningBack(SimTestWorld sim, Entity unit, int ticks)
        {
            for (int tick = 0; tick < ticks; tick++)
            {
                float before = sim.LocalPosition(unit).y;
                sim.Tick();
                Assert.That(sim.LocalPosition(unit).y, Is.GreaterThanOrEqualTo(before - 1e-4f), $"tick {tick}: moved back");
            }
        }

        /// <summary>A test world without AI decisions, so the tests' move orders are the only intents.</summary>
        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            var sim = new SimTestWorld(content);
            sim.DisableDecisions();
            return sim;
        }

        /// <summary>Hires warriors, groups them and sends the group to the arena (entry (1.5, 1.5)).</summary>
        private Entity[] Party(SimTestWorld sim, int size)
        {
            var heroes = Enumerable.Range(0, size).Select(i => sim.Hire($"hero{i}", "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), Arena);
            return heroes;
        }

        /// <summary>Ticks until no unit has an enabled MoveIntent, checking every tick that no body center is in a wall or off the plane.</summary>
        private void RunUntilStopped(SimTestWorld sim, HashSet<int2> blocked, int maxTicks, params Entity[] units)
        {
            for (int tick = 1; tick <= maxTicks; tick++)
            {
                sim.Tick();
                bool moving = false;
                foreach (var unit in units)
                {
                    var position = sim.EntityManager.GetComponentData<LocalTransform>(unit).Position;
                    var cell = (int2)math.floor(sim.LocalPosition(unit));
                    Assert.That(blocked.Contains(cell), Is.False, $"tick {tick}: {unit} is inside wall cell {cell}");
                    Assert.That(math.all(cell >= 0) && math.all(cell < 10), Is.True, $"tick {tick}: {unit} left the map at {cell}");
                    Assert.That(position.z, Is.EqualTo(0f), $"tick {tick}: {unit} left the ground plane");
                    moving |= sim.EntityManager.IsComponentEnabled<MoveIntent>(unit);
                }

                if (!moving)
                {
                    return;
                }
            }

            var states = units.Select(unit => $"{unit} at {sim.LocalPosition(unit)} moving {sim.EntityManager.IsComponentEnabled<MoveIntent>(unit)} velocity {Velocity(sim, unit)}");
            Assert.Fail($"Units still moving after {maxTicks} ticks: {string.Join("; ", states)}");
        }

        private float3 Velocity(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<PhysicsVelocity>(unit).Linear;
        }

        private ContentDefinitions ArenaWith(HashSet<int2> blocked)
        {
            var content = new TestContent().Create();
            content.Locations.Find(l => l.Key == Arena).BlockedCells.AddRange(blocked);
            return content;
        }

        private HashSet<int2> Cells(IEnumerable<int2>? cells = null)
        {
            return cells == null ? new HashSet<int2>() : new HashSet<int2>(cells);
        }
    }
}
