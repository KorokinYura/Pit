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
            arena.DeepWaterCells.AddRange(cells.DeepWaterCells);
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
        /// a slow one, whose step is shorter than the distance a wall holds it off a waypoint: the timed replan carries it on.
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

                // A complete last leg is still replanned at RepathTick.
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
                new TestContent().AddDeepWater(arena, blocked.ToArray());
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
