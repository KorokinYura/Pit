using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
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
        // The way LongWalk tests take, about 190 tiles.
        private const float WayStart = 1.5f;
        private const float WayEnd = 191.5f;
        private const string Arena = "arena";
        private const float BodyRadius = 0.3f;
        private const float ArrivalTolerance = 0.15f;

        [Test]
        public void MoveSpeed_ScalesWithPercent()
        {
            Assert.That(new TestConfig().CreateMovementRules().CalculateMoveSpeed(200), Is.EqualTo(5f));
        }

        [Test]
        public void IsStuck_WhenWayLeftShrankLessThanStuckDistance()
        {
            var rules = new MovementRules { StuckDistance = 0.05f };

            Assert.That(rules.IsStuck(10f, 9.97f), Is.True, "0.03 progress");
            Assert.That(rules.IsStuck(10f, 10.5f), Is.True, "pushed back");
            Assert.That(rules.IsStuck(10f, 9.9f), Is.False, "0.1 progress");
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
        public void Unit_WalksAroundWallOrWater([Values] bool isWater)
        {
            // A column at x = 5 for y = 0..7; the way around is the gap at y = 8..9.
            var blocked = Cells(Enumerable.Range(0, 8).Select(y => new int2(5, y)));
            using var sim = NewSim(ArenaWith(blocked, isWater));
            var hero = Party(sim, 1)[0];
            var target = new float2(8.5f, 1.5f);
            sim.OrderMove(hero, target);

            RunUntilStopped(sim, blocked, 120, hero);

            Assert.That(math.distance(sim.LocalPosition(hero), target), Is.LessThan(ArrivalTolerance));
        }

        /// <summary>
        /// A stream (deep water, column x = 5) with one cell to cross it at y = 1, painted and read as a map is: the unit goes
        /// straight through at the speed it has on grass.
        /// </summary>
        [TestCase(WaterDepth.Shallow)]
        [TestCase(WaterDepth.Covered)]
        public void Unit_CrossesShallowOrCovered_AtUsualSpeed(WaterDepth depth)
        {
            using var maps = new TestMaps();
            var map = maps.Create(new int2(10, 10));
            var deep = maps.CreateWaterTile("water_deep_tile", WaterDepth.Deep);
            var crossing = maps.CreateWaterTile("crossing_tile", depth);
            for (int y = 0; y < 10; y++)
            {
                maps.Paint(map.Ground, new int2(5, y), y == 1 ? crossing : deep);
            }

            var cells = new MapReader().Read(map, Arena, new MapTile[0], isHub: false);
            var content = new TestContent().Create();
            var arena = content.Locations.Find(l => l.Key == Arena);
            arena.BlockedCells.AddRange(cells.BlockedCells);
            arena.LowCells.AddRange(cells.LowCells);
            using var sim = NewSim(content);
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(8.5f, 1.5f));

            sim.Tick(10);
            Assert.That(sim.LocalPosition(hero).x, Is.EqualTo(4f).Within(0.3f), "before the water");
            sim.Tick(10);
            Assert.That(sim.LocalPosition(hero).x, Is.EqualTo(6.5f).Within(0.3f), "past it");
            Assert.That(sim.LocalPosition(hero).y, Is.EqualTo(1.5f).Within(0.1f));
        }

        /// <summary>Whatever pushes a body toward deep water, it stops at the shore as at a wall.</summary>
        [Test]
        public void Body_PushedAgainstWater_StopsAtTheShore()
        {
            var blocked = Cells(Enumerable.Range(0, 10).Select(y => new int2(5, y)));
            using var sim = NewSim(ArenaWith(blocked, isWater: true));
            var hero = Party(sim, 1)[0];
            sim.DisableSystem<UnitMovementSystem>();
            sim.Teleport(hero, new float2(3.5f, 4.5f));

            for (int tick = 0; tick < 20; tick++)
            {
                sim.EntityManager.SetComponentData(hero, new PhysicsVelocity { Linear = new float3(5f, 0f, 0f) });
                sim.Tick();
                Assert.That(sim.LocalPosition(hero).x, Is.LessThan(5f - BodyRadius + 0.1f), $"tick {tick}");
            }

            Assert.That(sim.LocalPosition(hero).x, Is.GreaterThan(4.6f), "it was pushed all the way there");
        }

        /// <summary>
        /// The enemy and its target on opposite sides of an L-shaped wall, the target tucked into its inner corner: the way
        /// around passes between each end of the wall and the map's edge, two cells wide. Up to just under the widest body, and
        /// a slow one, whose step is shorter than the distance a wall holds it off a waypoint: it drops one whose cell it is in at RepathTick.
        /// </summary>
        [TestCase(0.6f, 100, 120)]
        [TestCase(0.69f, 100, 120)]
        [TestCase(0.6f, 30, 400)]
        public void WideEnemy_WalksAroundWallCorner_ReachesTarget(float radius, int moveSpeed, int maxTicks)
        {
            var blocked = Cells(Enumerable.Range(2, 5).Select(y => new int2(5, y)).Concat(Enumerable.Range(6, 4).Select(x => new int2(x, 6))));

            AssertWideEnemyReaches(radius, moveSpeed, blocked, zoneCell: new int2(2, 8), target: new float2(6.5f, 5.5f), maxTicks);
        }

        /// <summary>The one way through is between two walls whose corners are 2 cells apart on both axes (about 1.41).</summary>
        [TestCase(0.6f)]
        [TestCase(0.69f)]
        public void WideEnemy_WalksThroughDiagonalGap_ReachesTarget(float radius)
        {
            var blocked = Cells(Enumerable.Range(0, 5).Select(x => new int2(x, 4)).Concat(Enumerable.Range(6, 6).Select(x => new int2(x, 6))));

            AssertWideEnemyReaches(radius, moveSpeed: 100, blocked, zoneCell: new int2(5, 10), target: new float2(5.5f, 0.5f), maxTicks: 120);
        }

        /// <summary>
        /// Bakes a wide rat king into the arena (12 x 12), puts a character that makes no decisions at the target, and
        /// ticks the rest of the simulation until the rat king's own chase brings the character into its basic attack's range.
        /// </summary>
        private void AssertWideEnemyReaches(float radius, int moveSpeed, HashSet<int2> blocked, int2 zoneCell, float2 target, int maxTicks)
        {
            var content = ArenaWith(blocked);
            var arena = content.Locations.Find(l => l.Key == Arena);
            arena.Size = new int2(12, 12);
            arena.SpawnZones.Add(new TestContent().Zone("rat_king", 100, zoneCell));
            var definition = content.Enemies.Find(enemy => enemy.Key == "rat_king");
            definition.BodyRadius = radius;
            definition.Stats.MoveSpeed = moveSpeed;
            definition.AggroRange = 20f;
            float biteRange = content.Skills.Find(skill => skill.Key == definition.BasicAttackSkill).Range;

            using var sim = new SimTestWorld(content);
            sim.DisableSystem<CharacterDecisionSystem>();
            var hero = Party(sim, 1)[0];
            var king = sim.TickUntilEnemyIn(Arena);
            sim.Teleport(hero, target);

            for (int tick = 1; tick <= maxTicks; tick++)
            {
                sim.Tick();
                var cell = (int2)math.floor(sim.LocalPosition(king));
                Assert.That(blocked.Contains(cell), Is.False, $"tick {tick}: inside wall cell {cell}");
                Assert.That(math.distance(sim.LocalPosition(hero), target), Is.LessThan(0.2f), $"tick {tick}: the target stood still");
                var body = new UnitBody(sim.LocalPosition(king), radius);
                if (body.EdgeDistanceTo(new UnitBody(sim.LocalPosition(hero), BodyRadius)) <= biteRange)
                {
                    return;
                }
            }

            Assert.Fail($"not in reach after {maxTicks} ticks: at {sim.LocalPosition(king)}, velocity {Velocity(sim, king)}");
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
            while (sim.CurrentTick + 1 < failed.RepathTick)
            {
                sim.OrderMove(hero, new float2(7.5f, 7.5f));
                sim.Tick();
                Assert.That(SearchTick(sim, hero), Is.EqualTo(failed.SearchTick), $"no new search in tick {sim.CurrentTick}");
            }

            sim.OrderMove(hero, new float2(7.5f, 7.5f));
            sim.Tick();
            Assert.That(SearchTick(sim, hero), Is.EqualTo(failed.RepathTick), "tried again at RepathTick");
        }

        /// <summary>
        /// A free walk over open ground, longer than three repath intervals, is searched once: nothing that could change the way
        /// has happened. It takes no longer than when the timer searched it again and again.
        /// </summary>
        [Test]
        public void CompletePath_StandingTarget_NoTimerSearch()
        {
            // Measured before the change: 28 steps of 0.25 and the tick that finds it there.
            const int TicksWithTimerSearches = 29;
            using var sim = NewSim();
            var hero = Party(sim, 1)[0];
            var target = new float2(8.5f, 1.5f);
            sim.OrderMove(hero, target);
            uint firstTick = sim.CurrentTick + 1;

            var (ticks, searchTicks) = WalkUntilStopped(sim, hero, 60);

            Assert.That(ticks, Is.GreaterThan(3 * sim.GetSingleton<MovementRules>().RepathIntervalTicks), "precondition: it outlasts three intervals");
            Assert.That(math.distance(sim.LocalPosition(hero), target), Is.LessThan(ArrivalTolerance), "arrived");
            Assert.That(searchTicks, Is.EqualTo(new[] { firstTick }), "searched once");
            Assert.That(ticks, Is.EqualTo(TicksWithTimerSearches), "as fast as before");
        }

        /// <summary>A unit on a complete path that is held in place searches again at each RepathTick, though its target stands.</summary>
        [Test]
        public void CompletePath_Stuck_SearchesAgainOnTimer()
        {
            using var sim = NewSim();
            int interval = sim.GetSingleton<MovementRules>().RepathIntervalTicks;
            var hero = Party(sim, 1)[0];
            var held = sim.LocalPosition(hero);
            sim.OrderMove(hero, new float2(8.5f, 1.5f));
            sim.Tick();
            var planned = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That((planned.IsPartial, planned.PathFailed), Is.EqualTo((false, false)), "precondition: on a complete path");

            var searchTicks = new List<uint>();
            for (int tick = 0; tick < interval * 2; tick++)
            {
                sim.Teleport(hero, held);
                sim.Tick();
                if (SearchTick(sim, hero) == sim.CurrentTick)
                {
                    searchTicks.Add(sim.CurrentTick);
                }
            }

            Assert.That(searchTicks, Is.EqualTo(new[] { planned.RepathTick, planned.RepathTick + (uint)interval }), "searched at each RepathTick while held");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.True, "still walking");
        }

        /// <summary>A target that moved a little is searched for at RepathTick, though the unit gets on, and not before.</summary>
        [Test]
        public void CompletePath_TargetShifted_SearchesAtRepathTick()
        {
            using var sim = NewSim();
            var hero = Party(sim, 1)[0];
            var target = new float2(8.5f, 1.5f);
            var shifted = new float2(8.5f, 1.8f);
            AssertShiftIsSmall(sim, target, shifted);
            sim.OrderMove(hero, target);
            sim.Tick();
            var planned = sim.EntityManager.GetComponentData<PathState>(hero);

            sim.OrderMove(hero, shifted);

            AssertSearchesAtRepathTick(sim, hero, planned);
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PlannedTarget, Is.EqualTo(sim.ToWorld(Arena, shifted)));
        }

        /// <summary>
        /// The target steps down behind the wall's end, less than RetargetDistance: the straight way there, the only leg the unit
        /// has, now runs into the wall's top. The search at RepathTick leads around the end.
        /// </summary>
        [Test]
        public void CompletePath_TargetShiftedBehindCorner_Arrives()
        {
            // Column wall at x = 5 for y = 0..7. The body's radius is 0.3: over the wall the first way runs at 8.41 and more, the
            // one to the shifted target would pass its corner (6, 8) at 8.03.
            var blocked = Cells(Enumerable.Range(0, 8).Select(y => new int2(5, y)));
            using var sim = NewSim(ArenaWith(blocked));
            var hero = Party(sim, 1)[0];
            var target = new float2(6.5f, 8.4f);
            var shifted = new float2(6.5f, 7.95f);
            AssertShiftIsSmall(sim, target, shifted);
            sim.Teleport(hero, new float2(2.5f, 8.5f));
            sim.OrderMove(hero, target);
            sim.Tick();
            var planned = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That(sim.EntityManager.GetBuffer<PathWaypoint>(hero).Length, Is.EqualTo(1), "precondition: straight to the target");
            sim.Tick(2);

            sim.OrderMove(hero, shifted);

            AssertSearchesAtRepathTick(sim, hero, planned);
            Assert.That(sim.EntityManager.GetBuffer<PathWaypoint>(hero).Length, Is.GreaterThan(1), "precondition: the wall's end was in the straight way");
            RunUntilStopped(sim, blocked, 60, hero);
            Assert.That(math.distance(sim.LocalPosition(hero), shifted), Is.LessThan(ArrivalTolerance));
        }

        /// <summary>
        /// Put on the other side of a wall or a water in the middle of its walk, as by other bodies' shoves (no Push), the unit slides along the
        /// wall and gets nearer to the target behind it, so it is not stuck: the wall between it and its waypoint makes it search at
        /// the next RepathTick.
        /// </summary>
        [Test]
        public void CompletePath_PushedBehindWall_FindsItsWay([Values] bool isWater)
        {
            // Column wall at x = 5 for y = 0..7; the way around is the gap at y = 8..9.
            var blocked = Cells(Enumerable.Range(0, 8).Select(y => new int2(5, y)));
            using var sim = NewSim(ArenaWith(blocked, isWater));
            var hero = Party(sim, 1)[0];
            var target = new float2(3.5f, 5.5f);
            var start = WorldPosition(sim, hero);
            sim.OrderMove(hero, target);
            sim.Tick();
            var planned = sim.EntityManager.GetComponentData<PathState>(hero);
            float plannedLength = RemainingLength(start, sim.EntityManager.GetBuffer<PathWaypoint>(hero));
            sim.Tick(2);

            sim.Teleport(hero, new float2(6.5f, 3.5f));

            while (sim.CurrentTick + 1 < planned.RepathTick)
            {
                sim.Tick();
            }

            float remaining = RemainingLength(WorldPosition(sim, hero), sim.EntityManager.GetBuffer<PathWaypoint>(hero));
            Assert.That(sim.GetSingleton<MovementRules>().IsStuck(plannedLength, remaining), Is.False, "precondition: it seems to get on");
            AssertSearchesAtRepathTick(sim, hero, planned);
            RunUntilStopped(sim, blocked, 120, hero);
            Assert.That(math.distance(sim.LocalPosition(hero), target), Is.LessThan(ArrivalTolerance));
        }

        /// <summary>
        /// A body wider than a cell walks a row beside a wall, pressed against it all the way: its waypoints are cell centers 0.19
        /// nearer to the wall than it can get. The line to the next one is clear for its center, so it is searched once.
        /// </summary>
        [Test]
        public void WideEnemy_AlongWall_SearchesOnce()
        {
            // Wall row at y = 4, its top at 5: the body's center stays at 5.69 and more, the row's cell centers are at 5.5.
            var content = ArenaWith(Cells(Enumerable.Range(0, 12).Select(x => new int2(x, 4))));
            content.Locations.Find(l => l.Key == Arena).Size = new int2(12, 12);
            content.Enemies.Find(enemy => enemy.Key == "rat_king").BodyRadius = 0.69f;
            using var sim = NewSim(content);
            sim.Tick();
            var king = sim.SpawnEnemy("rat_king", Arena, new float2(1.5f, 5.75f));
            // The body stops a tile before the point, which it couldn't stand on.
            sim.OrderMove(king, new float2(10.5f, 5.5f), 1f);
            sim.Tick();
            uint firstTick = sim.CurrentTick;
            Assert.That(SearchTick(sim, king), Is.EqualTo(firstTick), "precondition: searched");
            Assert.That(sim.EntityManager.GetBuffer<PathWaypoint>(king).Length, Is.GreaterThan(3), "precondition: cell by cell, a sweep along the wall touches it");

            var (ticks, searchTicks) = WalkUntilStopped(sim, king, 60);

            Assert.That(ticks, Is.GreaterThan(3 * sim.GetSingleton<MovementRules>().RepathIntervalTicks), "precondition: it outlasts three intervals");
            Assert.That(sim.LocalPosition(king).y, Is.InRange(5.65f, 5.72f), "precondition: against the wall");
            Assert.That(searchTicks, Is.Empty, "no search after the first");
        }

        /// <summary>
        /// A slowed body whose step is shorter than the distance the wall holds it off its waypoints reaches none of them: it
        /// drops the one whose cell it is in at RepathTick, and so needs no more ticks than when the timer searched the path again.
        /// So it does on the legs of a partial path, which are searched again at their middles, long before RepathTick calls it stuck.
        /// </summary>
        /// <param name="ticksWithTimerSearches">Measured with the timer's searches, on a complete path.</param>
        [TestCase(0.69f, 60, 139, 8000)]
        [TestCase(0.6f, 30, 250, 8000)]
        [TestCase(0.69f, 60, 139, 12)]
        [TestCase(0.6f, 30, 250, 12)]
        public void WideEnemy_SlowedAlongWall_DropsWaypointsItCannotReach(float radius, int moveSpeed, int ticksWithTimerSearches, int searchBudget)
        {
            var content = ArenaOfSize(24, 12);
            content.Locations.Find(l => l.Key == Arena).BlockedCells.AddRange(Enumerable.Range(0, 24).Select(x => new int2(x, 4)));
            var definition = content.Enemies.Find(enemy => enemy.Key == "rat_king");
            definition.BodyRadius = radius;
            definition.Stats.MoveSpeed = moveSpeed;
            using var sim = NewSim(content);
            sim.SetSearchBudget(searchBudget);
            sim.Tick();
            var king = sim.SpawnEnemy("rat_king", Arena, new float2(1.5f, 5.75f));
            sim.OrderMove(king, new float2(21.5f, 5.5f), 1f);
            Assert.That(StepReachDistance(sim, king), Is.LessThan(radius - 0.5f), "precondition: a waypoint beside the wall is out of reach");

            sim.Tick();
            bool isPartial = sim.EntityManager.GetComponentData<PathState>(king).IsPartial;
            Assert.That(isPartial, Is.EqualTo(searchBudget < 24), "precondition: its path");

            var (ticks, searchTicks) = WalkUntilStopped(sim, king, 1000);

            Assert.That(ticks + 1, Is.LessThanOrEqualTo(ticksWithTimerSearches), "as fast as before");
            if (!isPartial)
            {
                Assert.That(searchTicks, Is.Empty, "no search after the first");
            }
        }

        /// <summary>
        /// A narrow body in its next waypoint's cell at RepathTick has not passed the waypoint by that: the wall's end is still
        /// between its body and the one after it, so it keeps the waypoint, without a search.
        /// </summary>
        [Test]
        public void NarrowUnit_InWaypointsCell_KeepsTheWaypoint()
        {
            // Column wall at x = 5 for y = 0..7.
            using var sim = NewSim(ArenaWith(Cells(Enumerable.Range(0, 8).Select(y => new int2(5, y)))));
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(8.5f, 3.5f));
            sim.Tick();
            var planned = sim.EntityManager.GetComponentData<PathState>(hero);
            var waypoints = sim.EntityManager.GetBuffer<PathWaypoint>(hero);
            int count = waypoints.Length;
            Assert.That(count, Is.GreaterThan(1), "precondition: a corner on the way");
            var corner = waypoints[0].Position;
            while (sim.CurrentTick + 1 < planned.RepathTick)
            {
                sim.Tick();
            }

            var offset = new float2(-0.2f, -0.45f);
            Assert.That(math.length(offset), Is.GreaterThan(StepReachDistance(sim, hero)), "precondition: not reached");
            sim.Teleport(hero, sim.LocalPosition(hero) + corner + offset - WorldPosition(sim, hero));
            sim.Tick();

            var path = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That((path.SearchTick, path.RepathTick > planned.RepathTick), Is.EqualTo((planned.SearchTick, true)), "precondition: a check without a search");
            waypoints = sim.EntityManager.GetBuffer<PathWaypoint>(hero);
            Assert.That((waypoints.Length, waypoints[0].Position), Is.EqualTo((count, corner)), "keeps the corner");
        }

        /// <summary>
        /// A wide body in the cell of its partial leg's last waypoint at RepathTick keeps it, since no other one follows, and
        /// searches its next leg from there.
        /// </summary>
        [Test]
        public void WideEnemy_InLastWaypointsCell_SearchesItsNextLeg()
        {
            var content = ArenaOfSize(60, 10);
            content.Enemies.Find(enemy => enemy.Key == "rat_king").BodyRadius = 0.69f;
            using var sim = NewSim(content);
            sim.SetSearchBudget(20);
            sim.Tick();
            var king = sim.SpawnEnemy("rat_king", Arena, new float2(1.5f, 5.5f));
            sim.OrderMove(king, new float2(55.5f, 5.5f), 1f);
            sim.Tick();
            var planned = sim.EntityManager.GetComponentData<PathState>(king);
            var waypoints = sim.EntityManager.GetBuffer<PathWaypoint>(king);
            Assert.That((planned.IsPartial, waypoints.Length), Is.EqualTo((true, 1)), "precondition: a leg of one waypoint");
            var end = waypoints[0].Position;
            while (sim.CurrentTick + 1 < planned.RepathTick)
            {
                sim.Tick();
            }

            Assert.That(SearchTick(sim, king), Is.EqualTo(planned.SearchTick), "precondition: no search before RepathTick");
            var offset = new float2(-0.3f, -0.3f);
            Assert.That(math.length(offset), Is.GreaterThan(StepReachDistance(sim, king)), "precondition: not reached");
            sim.Teleport(king, sim.LocalPosition(king) + end + offset - WorldPosition(sim, king));
            sim.Tick();

            Assert.That(SearchTick(sim, king), Is.EqualTo(sim.CurrentTick), "searched its next leg");
            waypoints = sim.EntityManager.GetBuffer<PathWaypoint>(king);
            Assert.That(waypoints.Length, Is.GreaterThan(0), "has a way");
            Assert.That(waypoints[waypoints.Length - 1].Position.x, Is.GreaterThan(end.x), "farther than the last leg's end");
        }

        /// <summary>
        /// Shoved past the corner on its way, as by other bodies (no Push), the unit doesn't turn back to it for longer than until
        /// RepathTick: its body has a clear way to the waypoint after the corner, so it drops the corner, without a search.
        /// </summary>
        [Test]
        public void CompletePath_ShovedPastCorner_DropsTheCorner([Values] bool isWater)
        {
            // Measured with the timer's searches, which smoothed the path from where the unit stood.
            const int TicksWithTimerSearches = 48;
            // Column wall at x = 5 for y = 0..7; the target is level with the free row above it, so there is one corner alone.
            var content = ArenaWith(Cells(Enumerable.Range(0, 8).Select(y => new int2(5, y))), isWater);
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MoveSpeed = 30;
            using var sim = NewSim(content);
            var hero = Party(sim, 1)[0];
            var start = WorldPosition(sim, hero);
            var target = new float2(8.5f, 8.5f);
            sim.OrderMove(hero, target);
            sim.Tick();
            var waypoints = sim.EntityManager.GetBuffer<PathWaypoint>(hero);
            Assert.That(waypoints.Length, Is.EqualTo(2), "precondition: one corner on the way");
            float plannedLength = RemainingLength(start, waypoints);
            var past = waypoints[0].Position + math.normalize(waypoints[1].Position - waypoints[0].Position);
            sim.Teleport(hero, sim.LocalPosition(hero) + past - WorldPosition(sim, hero));
            float remaining = RemainingLength(WorldPosition(sim, hero), sim.EntityManager.GetBuffer<PathWaypoint>(hero));
            Assert.That(sim.GetSingleton<MovementRules>().IsStuck(plannedLength, remaining), Is.False, "precondition: it seems to get on");

            var (ticks, searchTicks) = WalkUntilStopped(sim, hero, 400);

            Assert.That(math.distance(sim.LocalPosition(hero), target), Is.LessThan(ArrivalTolerance), "arrived");
            Assert.That(ticks, Is.LessThanOrEqualTo(TicksWithTimerSearches), "as fast as before");
            Assert.That(searchTicks, Is.Empty, "no search after the first");
        }

        /// <summary>
        /// The slowest and the fastest class the game has, ordered together down a way as long as the shipped field's from its
        /// entry to the bandits' camp: both arrive, and the slow one falls behind by no more than their speeds' difference makes
        /// of the way and two tiles more, for their start and their bodies.
        /// </summary>
        [Test]
        public void LongWalk_MostDifferentDexterity_GapIsTheSpeedsDifference()
        {
            using var sim = NewSim(LongWay());
            var (fast, slow) = FastAndSlow(sim);
            var (fastGoal, slowGoal) = (new float2(3.5f, WayEnd), new float2(5.5f, WayEnd));
            sim.OrderMove(fast, fastGoal);
            sim.OrderMove(slow, slowGoal);

            float gap = WalkTo(sim, fast, slow, fastGoal, out int ticks);

            TestContext.WriteLine($"ordered together: {gap:F2} tiles edge to edge after {ticks} ticks, {SpeedOf(sim, fast)} against {SpeedOf(sim, slow)} percent");
            Assert.That(gap, Is.LessThan(LostOnTheWay(sim, fast, slow) + 2f), "two tiles for their start and their bodies");
            sim.Tick(200);
            Assert.That(math.distance(sim.LocalPosition(slow), slowGoal), Is.LessThan(ArrivalTolerance), "the slow one arrives too");
        }

        /// <summary>
        /// The same way led by hand, the slow one on autobattle: it falls behind by no more than RegroupDistance and what
        /// their speeds' difference makes of the way, with two tiles more for their start and their bodies,
        /// and is back with its leader soon after the leader stops.
        /// </summary>
        [Test]
        public void LongWalk_LedByHand_SlowFollowerComesBackToItsLeader()
        {
            using var sim = new SimTestWorld(LongWay());
            var (fast, slow) = FastAndSlow(sim);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(fast).Group);
            sim.SetControlMode(fast, ControlMode.Manual);
            var goal = new float2(3.5f, WayEnd);
            sim.OrderManualMove(fast, goal);

            float gap = WalkTo(sim, fast, slow, goal, out int ticks);

            var rules = sim.GetSingleton<DecisionRules>();
            TestContext.WriteLine($"led by hand: {gap:F2} tiles edge to edge after {ticks} ticks, {SpeedOf(sim, fast)} against {SpeedOf(sim, slow)} percent");
            Assert.That(gap, Is.LessThan(rules.RegroupDistance + LostOnTheWay(sim, fast, slow) + 2f));
            sim.Tick(200);
            Assert.That(math.distance(sim.LocalPosition(fast), sim.LocalPosition(slow)) - (2f * BodyRadius), Is.LessThan(rules.RegroupDistance), "back with its leader");
        }

        /// <summary>
        /// Knocked aside near the start of a long partial leg, the unit searches and gets the same end again, though it walked
        /// none of the leg's middle yet: the leg keeps its search at the middle.
        /// </summary>
        [Test]
        public void PartialPath_PushedNearItsStart_KeepsItsMiddle()
        {
            var content = ArenaOfSize(60, 10);
            content.Locations.Find(l => l.Key == Arena).BlockedCells.AddRange(Enumerable.Range(0, 9).Select(y => new int2(20, y)));
            using var sim = NewSim(content);
            sim.SetSearchBudget(40);
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(50.5f, 1.5f));
            sim.Tick(2);
            var planned = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That(planned.IsPartial, Is.True, "precondition: a partial leg");

            sim.Queue(new PushRequest { Target = hero, Direction = new float2(0f, 1f), Distance = 1f });
            for (int tick = 1; tick <= 20 && SearchTick(sim, hero) == planned.SearchTick; tick++)
            {
                sim.Tick();
            }

            var path = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That(path.SearchTick, Is.GreaterThan(planned.SearchTick), "precondition: searched after the push");
            Assert.That((path.IsPartial, path.PartialEnd), Is.EqualTo((true, planned.PartialEnd)), "precondition: the same end");
            Assert.That(path.HalfLegLength, Is.GreaterThan(0f), "the middle's search");
        }

        /// <summary>
        /// A push throws a walking unit over the end of the wall beside it: from there the straight way to its waypoint is through
        /// the wall, so it searches in its first free step, long before RepathTick. On a complete path the wall goes down to the
        /// map's edge; on a partial one its lower end is within the budget too.
        /// </summary>
        [TestCase(8000, 0, false)]
        [TestCase(20, 34, true)]
        public void Push_AcrossACorner_SearchesInTheFirstFreeStep(int searchBudget, int wallBottom, bool isPartial)
        {
            using var sim = NewSim(TallArenaWithWall(wallBottom));
            sim.SetSearchBudget(searchBudget);
            var (hero, target) = WalkDownBesideWall(sim);
            var planned = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That((planned.IsPartial, planned.PathFailed), Is.EqualTo((isPartial, false)), "precondition: its path");

            PushOverWall(sim, hero);

            AssertSearchesAcrossWallAndArrives(sim, hero, target, planned);
        }

        /// <summary>A swing right after the push holds the unit where it landed: its first free step comes after the swing.</summary>
        [Test]
        public void Push_ThenSwing_SearchesInTheFirstFreeStep()
        {
            using var sim = NewSim(TallArenaWithWall(wallBottom: 0));
            var (hero, target) = WalkDownBesideWall(sim);
            var planned = sim.EntityManager.GetComponentData<PathState>(hero);
            PushOverWall(sim, hero);

            sim.EntityManager.SetComponentData(hero, new Swing { StartTick = sim.CurrentTick, ImpactTick = sim.CurrentTick + 100 });
            sim.EntityManager.SetComponentEnabled<Swing>(hero, true);
            sim.Tick(3);
            sim.EntityManager.SetComponentEnabled<Swing>(hero, false);

            AssertSearchesAcrossWallAndArrives(sim, hero, target, planned);
        }

        /// <summary>The same after a charge over the wall's end that broke off there, its target dead.</summary>
        [Test]
        public void Charge_BrokenOffAcrossACorner_SearchesInTheFirstFreeStep()
        {
            var content = new ChargeContent().Add(new StunContent().Add(TallArenaWithWall(wallBottom: 0)));
            using var sim = NewSim(content);
            // The locations exist from the first tick on.
            sim.Tick();
            var rat = sim.SpawnEnemy("rat", Arena, new float2(8.5f, 40.5f));
            var (hero, target) = WalkDownBesideWall(sim);
            var planned = sim.EntityManager.GetComponentData<PathState>(hero);

            sim.OrderSkill(hero, ChargeContent.Charge, rat);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Charge>(hero), Is.True, "precondition: it charges");
            sim.Tick(2);
            // Dead at the end of the third tile's tick; the charge finds nobody to run at in the one after and ends.
            sim.RequestDamage(rat, 1_000_000);
            sim.Tick(2);
            Assert.That(sim.EntityManager.IsComponentEnabled<Charge>(hero), Is.False, "precondition: it broke off");
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "precondition: without a blow");

            AssertSearchesAcrossWallAndArrives(sim, hero, target, planned);
        }

        /// <summary>
        /// The one way through is a doorway a standing unit fills, which nothing shoves aside: the walker keeps its path and its
        /// intent, and searches at each RepathTick while it gets no nearer.
        /// </summary>
        [Test]
        public void CompletePath_BlockedByStandingUnit_KeepsSearching()
        {
            using var sim = NewSim(ArenaWithDoorway());
            int interval = sim.GetSingleton<MovementRules>().RepathIntervalTicks;
            var (walker, _) = WalkerAndFilledDoorway(sim);

            // 14 ticks to the standing body, then two intervals to find out.
            int searches = 0;
            for (int tick = 1; tick <= 30 + 4 * interval; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(walker), Is.True, $"tick {tick}: gave up");
                Assert.That(sim.EntityManager.GetBuffer<PathWaypoint>(walker).Length, Is.GreaterThan(0), $"tick {tick}: no path");
                searches += tick > 30 && SearchTick(sim, walker) == sim.CurrentTick ? 1 : 0;
            }

            Assert.That(sim.LocalPosition(walker).y, Is.InRange(4.5f, 5f), "precondition: held up before the doorway");
            Assert.That(searches, Is.EqualTo(4), "one search an interval");
            Assert.That(IsStuck(sim, walker), Is.True);

            sim.OrderMove(walker, new float2(4.5f, 1.5f));
            sim.Tick();
            Assert.That(IsStuck(sim, walker), Is.False, "on a way to another place");
        }

        /// <summary>One held up that is freed gets on, and isn't stuck from the next check on; nor is one that stands.</summary>
        [Test]
        public void Stuck_UntilItGetsOnOrStands([Values] bool isOrderEnded)
        {
            using var sim = NewSim(ArenaWithDoorway());
            int interval = sim.GetSingleton<MovementRules>().RepathIntervalTicks;
            var (walker, standing) = WalkerAndFilledDoorway(sim);
            sim.Tick(10);
            Assert.That(IsStuck(sim, walker), Is.False, "it gets on");
            sim.Tick(20 + interval);
            Assert.That(IsStuck(sim, walker), Is.True, "precondition: held up");

            if (isOrderEnded)
            {
                sim.EntityManager.SetComponentEnabled<MoveIntent>(walker, false);
                sim.EntityManager.SetComponentData(walker, new ManualOrder());
                sim.Tick();
            }
            else
            {
                sim.Teleport(standing, new float2(1.5f, 1.5f));
                sim.Tick(2 * interval);
            }

            Assert.That(IsStuck(sim, walker), Is.False);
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

        [Test]
        public void Yield_IgnoresAStunnedNeighbour()
        {
            Assert.That(math.length(PassingVelocity(swinging: false, stunned: true)), Is.GreaterThan(0.5f), "it stands with its move order");
        }

        [Test]
        public void Yield_IgnoresAPushedNeighbour()
        {
            Assert.That(math.length(PassingVelocity(swinging: false, pushed: true)), Is.GreaterThan(0.5f), "it flies, whatever its move order says");
        }

        /// <summary>The velocity of the second hero, heading up past the first, which has a move order and may be swinging, stunned or pushed.</summary>
        private float3 PassingVelocity(bool swinging, bool stunned = false, bool pushed = false)
        {
            using var sim = NewSim();
            var heroes = Party(sim, 2);
            PlaceTouching(sim, heroes);
            if (swinging)
            {
                sim.EntityManager.SetComponentData(heroes[0], new Swing { StartTick = sim.CurrentTick, ImpactTick = sim.CurrentTick + 100 });
                sim.EntityManager.SetComponentEnabled<Swing>(heroes[0], true);
            }

            sim.EntityManager.SetComponentEnabled<Stunned>(heroes[0], stunned);
            // In its last tick: the one processed after it must still see it pushed.
            sim.EntityManager.SetComponentData(heroes[0], new Push { Velocity = new float2(6f, 0f), EndTick = sim.CurrentTick + 1 });
            sim.EntityManager.SetComponentEnabled<Push>(heroes[0], pushed);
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
        public void Crowd_PassesGapWithoutTunneling([Values] bool isWater)
        {
            // A row of wall or water at y = 5 with a one-tile gap at x = 4.
            var blocked = Cells(Enumerable.Range(0, 10).Where(x => x != 4).Select(x => new int2(x, 5)));
            using var sim = NewSim(ArenaWith(blocked, isWater));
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
            sim.SetSearchBudget(20);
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
            sim.SetSearchBudget(20);
            // No timed replans: only a partial leg's middle or end (the unit walks freely, so never stuck) may search again.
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
        /// Half a leg of a partial path takes far longer than RepathIntervalTicks; with the target standing still and the
        /// unit walking freely, a new search runs only once the unit has passed the leg's middle, never at RepathTick before.
        /// </summary>
        [Test]
        public void PartialPath_TargetUnchanged_NoSearchBeforeMiddle()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            sim.SetSearchBudget(20);
            var rules = sim.GetSingleton<MovementRules>();
            var hero = Party(sim, 1)[0];
            var target = new float2(55.5f, 5.5f);
            var start = WorldPosition(sim, hero);
            sim.OrderMove(hero, target);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).IsPartial, Is.True, "the first plan is partial");
            float legLength = RemainingLength(start, sim.EntityManager.GetBuffer<PathWaypoint>(hero));

            int searches = 0;
            int longestLeg = 0;
            int legTicks = 0;
            for (int tick = 0; tick < 600 && sim.EntityManager.IsComponentEnabled<MoveIntent>(hero); tick++)
            {
                var path = sim.EntityManager.GetComponentData<PathState>(hero);
                var waypoints = sim.EntityManager.GetBuffer<PathWaypoint>(hero);
                var position = WorldPosition(sim, hero);
                float remaining = RemainingLength(position, waypoints);
                bool wasPartial = path.IsPartial && waypoints.Length > 0;

                sim.Tick();
                legTicks++;
                if (sim.LastPathSearches().Searches == 0)
                {
                    continue;
                }

                // The next leg was planned from where the unit stood before this tick.
                float nextLegLength = RemainingLength(position, sim.EntityManager.GetBuffer<PathWaypoint>(hero));
                if (wasPartial)
                {
                    searches++;
                    Assert.That(remaining, Is.LessThanOrEqualTo(legLength / 2f + 1e-3f), $"tick {tick}: searched again before the leg's middle");
                    longestLeg = math.max(longestLeg, legTicks);
                }

                // The last leg may be a complete one, which has no middle.
                legLength = nextLegLength;
                legTicks = 0;
            }

            Assert.That(searches, Is.GreaterThan(0), "walked in legs");
            Assert.That(longestLeg, Is.GreaterThan(rules.RepathIntervalTicks), "half a leg outlasts the repath interval");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, "arrived");
            Assert.That(math.distance(sim.LocalPosition(hero), target), Is.LessThan(ArrivalTolerance));
        }

        /// <summary>
        /// A unit on a partial path that makes no progress along it (held in place here) searches again at RepathTick, and
        /// again one interval later, though its target never moved.
        /// </summary>
        [Test]
        public void PartialPath_Stuck_SearchesAgainOnTimer()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            sim.SetSearchBudget(20);
            var rules = sim.GetSingleton<MovementRules>();
            var hero = Party(sim, 1)[0];
            var held = sim.LocalPosition(hero);
            sim.OrderMove(hero, new float2(55.5f, 5.5f));
            sim.Tick();
            var planned = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That(planned.IsPartial, Is.True, "precondition: on a partial path");

            var searchTicks = new List<uint>();
            for (int tick = 0; tick < rules.RepathIntervalTicks * 2; tick++)
            {
                sim.Teleport(hero, held);
                sim.Tick();
                if (sim.LastPathSearches().Searches > 0)
                {
                    searchTicks.Add(sim.EntityManager.GetComponentData<PathState>(hero).SearchTick);
                }
            }

            uint interval = (uint)rules.RepathIntervalTicks;
            Assert.That(searchTicks, Is.EqualTo(new[] { planned.RepathTick, planned.RepathTick + interval }), "searched at each RepathTick while held");
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).IsPartial, Is.True, "still a partial path");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.True, "still walking");
        }

        /// <summary>One failed check may be an ally that is about to step aside; the second in a row makes it stuck.</summary>
        [Test]
        public void Stuck_AfterTwoFailedChecksInARow()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            uint interval = (uint)sim.GetSingleton<MovementRules>().RepathIntervalTicks;
            var hero = Party(sim, 1)[0];
            var held = sim.LocalPosition(hero);
            sim.OrderMove(hero, new float2(55.5f, 1.5f));
            sim.Tick();
            uint planned = SearchTick(sim, hero);

            var stuck = new List<bool>();
            for (int check = 1; check <= 2; check++)
            {
                HoldFor(sim, hero, held, (int)interval);
                Assert.That(SearchTick(sim, hero), Is.EqualTo(planned + (check * interval)), "precondition: this check failed");
                stuck.Add(IsStuck(sim, hero));
            }

            Assert.That(stuck, Is.EqualTo(new[] { false, true }));
        }

        /// <summary>
        /// Legs so short that every timer check finds their middle passed first: the searches from there on don't carry the old
        /// answer along.
        /// </summary>
        [Test]
        public void PartialPath_StuckThenFreed_NotStuckOnTheNextLegs()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            sim.SetSearchBudget(2);
            int interval = sim.GetSingleton<MovementRules>().RepathIntervalTicks;
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(55.5f, 1.5f));
            sim.Tick();
            HoldFor(sim, hero, sim.LocalPosition(hero), 3 * interval);
            Assert.That(IsStuck(sim, hero), Is.True, "precondition: held up");

            uint lastSearch = SearchTick(sim, hero);
            sim.Tick(2 * interval);

            Assert.That((SearchTick(sim, hero) > lastSearch, sim.EntityManager.GetComponentData<PathState>(hero).IsPartial), Is.EqualTo((true, true)), "precondition: on another leg");
            Assert.That(IsStuck(sim, hero), Is.False);
        }

        /// <summary>A unit walking a partial path freely is not searched again at RepathTick before the leg's middle.</summary>
        [Test]
        public void PartialPath_Progressing_NoTimerSearch()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            sim.SetSearchBudget(20);
            var rules = sim.GetSingleton<MovementRules>();
            var hero = Party(sim, 1)[0];
            var start = WorldPosition(sim, hero);
            sim.OrderMove(hero, new float2(55.5f, 5.5f));
            sim.Tick();
            var planned = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That(planned.IsPartial, Is.True, "precondition: on a partial path");
            float legLength = RemainingLength(start, sim.EntityManager.GetBuffer<PathWaypoint>(hero));

            int searches = 0;
            for (int tick = 0; tick < rules.RepathIntervalTicks * 3; tick++)
            {
                sim.Tick();
                searches += sim.LastPathSearches().Searches;
            }

            Assert.That(sim.CurrentTick, Is.GreaterThan(planned.RepathTick + (uint)rules.RepathIntervalTicks), "precondition: RepathTick passed twice");
            float remaining = RemainingLength(WorldPosition(sim, hero), sim.EntityManager.GetBuffer<PathWaypoint>(hero));
            Assert.That(remaining, Is.GreaterThan(legLength / 2f), "precondition: the leg's middle not reached yet");
            Assert.That(searches, Is.Zero, "no search at RepathTick while the unit progresses");
        }

        /// <summary>
        /// A partial path whose target stands still is searched again once the unit has walked half the leg (its length
        /// along the waypoints, from where it was planned), well before the leg's end.
        /// </summary>
        [Test]
        public void PartialPath_SearchedAgainAtMiddle()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            sim.SetSearchBudget(20);
            var hero = Party(sim, 1)[0];
            var start = WorldPosition(sim, hero);
            sim.OrderMove(hero, new float2(55.5f, 5.5f));
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).IsPartial, Is.True, "precondition: on a partial path");
            float legLength = RemainingLength(start, sim.EntityManager.GetBuffer<PathWaypoint>(hero));
            float step = StepReachDistance(sim, hero);

            for (int tick = 0; tick < 400; tick++)
            {
                var waypoints = sim.EntityManager.GetBuffer<PathWaypoint>(hero);
                var position = WorldPosition(sim, hero);
                float remaining = RemainingLength(position, waypoints);
                float toEnd = math.distance(position, waypoints[waypoints.Length - 1].Position);

                sim.Tick();
                if (sim.LastPathSearches().Searches == 0)
                {
                    continue;
                }

                Assert.That(toEnd, Is.GreaterThan(step), "searched again before the leg's end");
                Assert.That(remaining, Is.LessThanOrEqualTo(legLength / 2f + 1e-3f), "searched again once half the leg was walked");
                Assert.That(remaining, Is.GreaterThan(legLength / 2f - 2f * step), "searched again as soon as half the leg was walked");
                return;
            }

            Assert.Fail("never searched again");
        }

        /// <summary>
        /// The tick half of the dead-end guard: a short leg whose middle is passed within RepathIntervalTicks of its search
        /// is not searched again before SearchTick + RepathIntervalTicks (the leg's end not reached yet).
        /// </summary>
        [Test]
        public void PartialPath_MiddlePassedEarly_NoSearchBeforeRepathInterval()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            sim.SetSearchBudget(20);
            var hero = Party(sim, 1)[0];
            var start = WorldPosition(sim, hero);
            sim.OrderMove(hero, new float2(55.5f, 5.5f));
            sim.Tick();
            var planned = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That(planned.IsPartial, Is.True, "precondition: on a partial path");
            float legLength = RemainingLength(start, sim.EntityManager.GetBuffer<PathWaypoint>(hero));
            float step = StepReachDistance(sim, hero);
            int middleTicks = (int)math.ceil(legLength / 2f / step);
            int endTicks = (int)math.floor((legLength - step) / step);
            Assert.That(endTicks - middleTicks, Is.GreaterThan(4), "precondition: the leg's end is several ticks past its middle");
            // The guard lifts between the middle and the end.
            int interval = (middleTicks + endTicks) / 2;
            var rules = sim.GetSingleton<MovementRules>();
            rules.RepathIntervalTicks = interval;
            sim.SetSingleton(rules);

            uint middlePassedTick = 0;
            for (int tick = 0; tick < endTicks; tick++)
            {
                sim.Tick();
                if (sim.LastPathSearches().Searches > 0)
                {
                    Assert.That(middlePassedTick, Is.Not.Zero, "precondition: the middle was passed before the search");
                    Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).SearchTick, Is.EqualTo(planned.SearchTick + (uint)interval),
                        "searched again once RepathIntervalTicks passed since the search, not when the middle was passed");
                    Assert.That(middlePassedTick, Is.LessThan(planned.SearchTick + (uint)interval), "precondition: the middle was passed early");
                    return;
                }

                float remaining = RemainingLength(WorldPosition(sim, hero), sim.EntityManager.GetBuffer<PathWaypoint>(hero));
                if (middlePassedTick == 0 && remaining <= planned.HalfLegLength)
                {
                    middlePassedTick = sim.CurrentTick;
                }
            }

            Assert.Fail("never searched again");
        }

        /// <summary>
        /// The moved-target rule still holds on a partial path: a target moved more than RetargetDistance before the partial
        /// end is searched for at once, in the same tick.
        /// </summary>
        [Test]
        public void PartialPath_TargetMoved_SearchesAtOnce()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            sim.SetSearchBudget(20);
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

            Assert.That(sim.LastPathSearches().Searches, Is.EqualTo(1), "searched in the tick the target moved");
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PlannedTarget, Is.EqualTo(sim.ToWorld(Arena, moved)));
        }

        /// <summary>
        /// A wall across the arena with its only gap at the far edge: the way around is longer than the budget, so every
        /// search ends at the same cell in front of the wall (a dead end deeper than the budget). The first plan and the
        /// search at the first leg's middle are the only partial searches (bound: 2), since the middle search returns the
        /// same end and the unit then walks to it; there the search gets no nearer and fails. Without the guard the legs
        /// would halve (searches at ℓ/2, ℓ/4, …) and bunch full-budget searches in front of the wall.
        /// </summary>
        [Test]
        public void PartialPath_DeadEndDeeperThanBudget_BoundedSearches()
        {
            var content = ArenaOfSize(60, 10);
            content.Locations.Find(l => l.Key == Arena).BlockedCells.AddRange(Enumerable.Range(0, 9).Select(y => new int2(20, y)));
            using var sim = NewSim(content);
            sim.SetSearchBudget(40);
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(50.5f, 1.5f));

            int partialSearches = 0;
            int failedSearches = 0;
            for (int tick = 0; tick < 400 && sim.EntityManager.IsComponentEnabled<MoveIntent>(hero); tick++)
            {
                sim.Tick();
                var counts = sim.LastPathSearches();
                partialSearches += counts.PartialPaths;
                failedSearches += counts.FailedPaths;
            }

            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, "the order ended at the wall");
            Assert.That(failedSearches, Is.EqualTo(1), "the search from the dead end fails");
            Assert.That(partialSearches, Is.InRange(1, 2), "the first plan and at most one search at the first leg's middle");
            Assert.That(sim.LocalPosition(hero).x, Is.GreaterThan(18f), "walked up to the wall");
        }

        /// <summary>A budget of 1 closes only the start cell: nothing nearer the target to walk to, so the move fails.</summary>
        [Test]
        public void PartialPath_NoProgress_Fails()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            sim.SetSearchBudget(1);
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
            sim.SetSearchBudget(20);
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(55.5f, 1.5f));

            sim.Tick();

            var counts = sim.LastPathSearches();
            Assert.That(counts.Searches, Is.EqualTo(1));
            Assert.That(counts.ClosedCells, Is.EqualTo(20));
            Assert.That(counts.MostClosedCells, Is.EqualTo(20));
            Assert.That(counts.PartialPaths, Is.EqualTo(1));
            Assert.That(counts.FailedPaths, Is.Zero);

            // The partial end lies several cells ahead and no replan is due: nothing searched in this tick.
            sim.Tick();

            Assert.That(sim.LastPathSearches().Searches, Is.Zero, "the next tick starts a new count");
        }

        [Test]
        public void LastSearches_CountsFailedPaths()
        {
            using var sim = NewSim(ArenaOfSize(60, 10));
            sim.SetSearchBudget(1);
            var hero = Party(sim, 1)[0];
            sim.OrderMove(hero, new float2(55.5f, 1.5f));

            sim.Tick();

            var counts = sim.LastPathSearches();
            Assert.That(counts.Searches, Is.EqualTo(1));
            Assert.That(counts.FailedPaths, Is.EqualTo(1));
            Assert.That(counts.PartialPaths, Is.Zero, "a partial search with no progress counts as failed");
        }

        /// <summary>A wall row at y = 5 with a one-tile gap at x = 4: 0.2 is left on each side of a body that stands in it.</summary>
        private ContentDefinitions ArenaWithDoorway()
        {
            return ArenaWith(Cells(Enumerable.Range(0, 10).Where(x => x != 4).Select(x => new int2(x, 5))));
        }

        /// <summary>A hero ordered through the doorway, and one in it that nothing shoves aside.</summary>
        private (Entity Walker, Entity Standing) WalkerAndFilledDoorway(SimTestWorld sim)
        {
            var heroes = Party(sim, 2);
            var (walker, standing) = (heroes[0], heroes[1]);
            sim.Teleport(walker, new float2(4.5f, 1.5f));
            sim.Teleport(standing, new float2(4.5f, 5.5f));
            sim.MakeImmovable(standing);
            sim.OrderMove(walker, new float2(4.5f, 8.5f));
            return (walker, standing);
        }

        /// <summary>Puts the unit back before each of these ticks, so it gets nowhere.</summary>
        private void HoldFor(SimTestWorld sim, Entity unit, float2 place, int ticks)
        {
            for (int tick = 0; tick < ticks; tick++)
            {
                sim.Teleport(unit, place);
                sim.Tick();
            }
        }

        private bool IsStuck(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<PathState>(unit).IsStuck;
        }

        private uint SearchTick(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<PathState>(unit).SearchTick;
        }

        /// <summary>Ticks until the unit's MoveIntent is disabled: how many ticks that took, and those it searched in.</summary>
        private (int Ticks, List<uint> SearchTicks) WalkUntilStopped(SimTestWorld sim, Entity unit, int maxTicks)
        {
            var searchTicks = new List<uint>();
            for (int tick = 1; tick <= maxTicks; tick++)
            {
                sim.Tick();
                if (SearchTick(sim, unit) == sim.CurrentTick)
                {
                    searchTicks.Add(sim.CurrentTick);
                }

                if (!sim.EntityManager.IsComponentEnabled<MoveIntent>(unit))
                {
                    return (tick, searchTicks);
                }
            }

            throw new AssertionException($"Still walking after {maxTicks} ticks, at {sim.LocalPosition(unit)}; searched in ticks {string.Join(", ", searchTicks)}.");
        }

        /// <summary>The target's move is one the last waypoint follows at once, but the search only at RepathTick.</summary>
        private void AssertShiftIsSmall(SimTestWorld sim, float2 target, float2 shifted)
        {
            var rules = sim.GetSingleton<MovementRules>();
            float shift = math.distance(target, shifted);
            Assert.That(shift, Is.GreaterThan(rules.WaypointReachDistance).And.LessThan(rules.RetargetDistance), "precondition: a small shift");
        }

        /// <summary>Runs to the planned path's RepathTick: the unit searches in that tick and in none before.</summary>
        private void AssertSearchesAtRepathTick(SimTestWorld sim, Entity unit, PathState planned)
        {
            while (sim.CurrentTick + 1 < planned.RepathTick)
            {
                sim.Tick();
                Assert.That(SearchTick(sim, unit), Is.EqualTo(planned.SearchTick), $"searched before RepathTick, in tick {sim.CurrentTick}");
            }

            sim.Tick();
            Assert.That(SearchTick(sim, unit), Is.EqualTo(planned.RepathTick), "searched at RepathTick");
        }

        /// <summary>An arena 10 wide and 60 high with a wall in column 5, from this row up to its end at y = 40.</summary>
        private ContentDefinitions TallArenaWithWall(int wallBottom)
        {
            var content = ArenaOfSize(10, 60);
            content.Locations.Find(l => l.Key == Arena).BlockedCells.AddRange(Enumerable.Range(wallBottom, 40 - wallBottom).Select(y => new int2(5, y)));
            return content;
        }

        /// <summary>
        /// A hero two ticks into its walk down the column left of the tall arena's wall, which it began above the wall's end; after
        /// one tick more it is at (3.5, 40.5), level with the free row over that end. The timer never searches in these tests.
        /// </summary>
        private (Entity Hero, float2 Target) WalkDownBesideWall(SimTestWorld sim)
        {
            var rules = sim.GetSingleton<MovementRules>();
            rules.RepathIntervalTicks = 100_000;
            sim.SetSingleton(rules);
            var hero = Party(sim, 1)[0];
            var target = new float2(3.5f, 10.5f);
            sim.Teleport(hero, new float2(3.5f, 41.25f));
            sim.OrderMove(hero, target);
            sim.Tick(2);
            return (hero, target);
        }

        /// <summary>Pushes the hero of <see cref="WalkDownBesideWall"/> three tiles to the right and runs the push to its last tick.</summary>
        private void PushOverWall(SimTestWorld sim, Entity hero)
        {
            sim.Queue(new PushRequest { Target = hero, Direction = new float2(1f, 0f), Distance = 3f });
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Push>(hero), Is.True, "precondition: pushed");
            uint endTick = sim.EntityManager.GetComponentData<Push>(hero).EndTick;
            while (sim.CurrentTick < endTick)
            {
                sim.Tick();
            }
        }

        /// <summary>
        /// The unit was carried right over the end of the tall arena's wall, without a search on the way, and is free from the next
        /// tick on: it searches in that one, and arrives. On a complete path that search is the last one.
        /// </summary>
        private void AssertSearchesAcrossWallAndArrives(SimTestWorld sim, Entity unit, float2 target, PathState planned)
        {
            Assert.That(math.distance(sim.LocalPosition(unit), new float2(6.5f, 40.5f)), Is.LessThan(0.1f), "precondition: across the wall's end");
            Assert.That(SearchTick(sim, unit), Is.EqualTo(planned.SearchTick), "precondition: no search on the way");

            sim.Tick();

            Assert.That(SearchTick(sim, unit), Is.EqualTo(sim.CurrentTick), "searched in its first free step");
            var (_, searchTicks) = WalkUntilStopped(sim, unit, 300);
            if (!planned.IsPartial)
            {
                Assert.That(searchTicks, Is.Empty, "no search after that one");
            }

            Assert.That(math.distance(sim.LocalPosition(unit), target), Is.LessThan(ArrivalTolerance), "arrived");
        }

        /// <summary>The unit's step reach distance, as UnitMovementSystem computes it: a waypoint within one step is passed.</summary>
        private float StepReachDistance(SimTestWorld sim, Entity unit)
        {
            var rules = sim.GetSingleton<MovementRules>();
            float deltaTime = 1f / sim.GetSingleton<SimConfig>().TicksPerSecond;
            float speed = rules.CalculateMoveSpeed(sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MoveSpeed);
            return math.max(rules.WaypointReachDistance, speed * deltaTime);
        }

        /// <summary>The length of the path still ahead: from the position to the first waypoint, then along the waypoints.</summary>
        private float RemainingLength(float2 position, DynamicBuffer<PathWaypoint> waypoints)
        {
            float length = math.distance(position, waypoints[0].Position);
            for (int i = 1; i < waypoints.Length; i++)
            {
                length += math.distance(waypoints[i - 1].Position, waypoints[i].Position);
            }

            return length;
        }

        /// <summary>The unit's world position, the frame its waypoints are in.</summary>
        private float2 WorldPosition(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy;
        }

        private PathScratch Scratch(SimTestWorld sim)
        {
            var handle = sim.World.Unmanaged.GetExistingUnmanagedSystem<UnitMovementSystem>();
            return sim.World.Unmanaged.GetUnsafeSystemRef<UnitMovementSystem>(handle).Scratch;
        }

        private ContentDefinitions ArenaOfSize(int width, int height)
        {
            var content = new TestContent().Create();
            content.Locations.Find(l => l.Key == Arena).Size = new int2(width, height);
            return content;
        }

        /// <summary>The arena as a strip as long as that way, a warrior with the most Dexterity a shipped class has and a cleric with the least.</summary>
        private ContentDefinitions LongWay()
        {
            var dexterities = new ShippedContent().Create().Classes.Select(definition => definition.CharacterStats.Dexterity).ToArray();
            Assert.That(dexterities.Max(), Is.GreaterThan(dexterities.Min()), "precondition: the classes differ");
            var content = ArenaOfSize(10, 200);
            content.Classes.Find(definition => definition.Key == "warrior").CharacterStats.Dexterity = dexterities.Max();
            content.Classes.Find(definition => definition.Key == "cleric").CharacterStats.Dexterity = dexterities.Min();
            return content;
        }

        private (Entity Fast, Entity Slow) FastAndSlow(SimTestWorld sim)
        {
            var fast = sim.Hire("fast", "warrior");
            var slow = sim.Hire("slow", "cleric");
            sim.SendGroup(sim.CreateGroup(fast, slow), Arena);
            sim.Teleport(fast, new float2(3.5f, WayStart));
            sim.Teleport(slow, new float2(5.5f, WayStart));
            return (fast, slow);
        }

        /// <summary>Ticks until the fast one stands at its goal; returns how far apart the two bodies are then.</summary>
        private float WalkTo(SimTestWorld sim, Entity fast, Entity slow, float2 goal, out int ticks)
        {
            for (ticks = 0; math.distance(sim.LocalPosition(fast), goal) > 0.5f; ticks++)
            {
                Assert.That(ticks, Is.LessThan(2000), $"still walking at {sim.LocalPosition(fast)}, the other at {sim.LocalPosition(slow)}");
                sim.Tick();
            }

            return math.distance(sim.LocalPosition(fast), sim.LocalPosition(slow)) - (2f * BodyRadius);
        }

        private float LostOnTheWay(SimTestWorld sim, Entity fast, Entity slow)
        {
            return (WayEnd - WayStart) * (1f - ((float)SpeedOf(sim, slow) / SpeedOf(sim, fast)));
        }

        private int SpeedOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MoveSpeed;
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
            return new SimTestWorld(content, decisions: false);
        }

        /// <summary>Hires warriors, groups them and sends the group to the arena (entry (1.5, 1.5)).</summary>
        private Entity[] Party(SimTestWorld sim, int size)
        {
            var heroes = Enumerable.Range(0, size).Select(i => sim.Hire($"hero{i}", "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), Arena);
            return heroes;
        }

        /// <summary>Ticks until no unit has an enabled MoveIntent, checking every tick that no body center is on a blocked cell or off the plane.</summary>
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
                    Assert.That(blocked.Contains(cell), Is.False, $"tick {tick}: {unit} is inside blocked cell {cell}");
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

        private ContentDefinitions ArenaWith(HashSet<int2> blocked, bool isWater = false)
        {
            var content = new TestContent().Create();
            var arena = content.Locations.Find(l => l.Key == Arena);
            if (isWater)
            {
                new TestContent().AddLow(arena, blocked.ToArray());
            }
            else
            {
                arena.BlockedCells.AddRange(blocked);
            }

            return content;
        }

        private HashSet<int2> Cells(IEnumerable<int2>? cells = null)
        {
            return cells == null ? new HashSet<int2>() : new HashSet<int2>(cells);
        }
    }
}
