using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// An enemy that goes round something after its target remembers it until it gets there (ChaseMemory), whatever stands between
    /// them: here a wall, where <see cref="ChaseRoundWaterTests"/> has a stream.
    /// </summary>
    public sealed class ChaseMemoryTests : ChaseFixture
    {
        /// <summary>The ticks an enemy ran after a faster one on ground without a long way, measured on the code before ChaseMemory.</summary>
        private const int LostOnOpenGround = 31;
        private const int LostPastATree = 25;
        private const float BiteRange = 0.5f;
        /// <summary>Beside the wall. From here the way round leads down.</summary>
        private static readonly float2 EdgeStart = new float2(8.5f, 8.5f);
        /// <summary>Across the wall and up, 4.95 tiles from there, edge to edge.</summary>
        private static readonly float2 AtTheEdge = EdgeStart + new float2(-0.6f, 0.8f) * 5.55f;
        /// <summary>Farther than the rat sees, and less than to the hero far across.</summary>
        private const float ShotRange = 7.5f;

        [Test]
        public void Enemy_AggroRoundAWall_Arrives()
        {
            using var sim = NewSim(WithWall());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);

            TickUntilBitten(sim, hero, rat);
        }

        [Test]
        public void Enemy_ShotRoundAWall_Arrives()
        {
            using var sim = NewSim(WithWall());
            var hero = Solo(sim, FarAcross);
            var rat = sim.TickUntilEnemyIn(Field);

            Hit(sim, rat, hero);

            TickUntilBitten(sim, hero, rat);
        }

        /// <summary>
        /// The hero stands within the last step of the rat's sight, and the way round starts away from it: after that one step the rat no
        /// longer sees it. How long the way is shows only then, and the rat remembers it with the whole walk.
        /// </summary>
        [Test]
        public void LastStepOfSight_WayRoundStartsAway_Arrives()
        {
            using var sim = NewSim(WithWall());
            var (hero, rat) = PutAtTheEdgeOfSight(sim);
            sim.Tick();
            AssertSetOutAndLost(sim, hero, rat);

            sim.Tick();

            var chase = ChaseOf(sim, rat);
            float room = 1f + sim.GetSingleton<DecisionRules>().ChaseRoomPercent / 100f;
            // The way where it stood when it decided: the step of this tick comes after.
            Assert.That(chase.WalkLeft, Is.EqualTo((LengthAhead(sim, rat) + Step) * room).Within(0.05f), "the whole walk, nothing taken off yet");
            Assert.That(chase.RememberedTick, Is.EqualTo(sim.CurrentTick));
            sim.Tick();
            Assert.That(ChaseOf(sim, rat).WalkLeft, Is.EqualTo(chase.WalkLeft - Step).Within(0.01f), "from then on it pays");
            TickUntilBitten(sim, hero, rat);
        }

        /// <summary>
        /// On open ground, or past one tree, the way isn't long: a hero that steps out of sight in the first tick is lost, as in any other.
        /// So is one on a way hardly longer than DetourPercent, when a step takes it below that.
        /// </summary>
        [Test]
        public void LastStepOfSight_WayNotLong_NothingRemembered([Values] bool isPastATree)
        {
            var content = WithField(20);
            if (isPastATree)
            {
                FieldOf(content).BlockedCells.Add(new int2(7, 10));
            }

            using var sim = NewSim(content);
            var (hero, rat) = PutAtTheEdgeOfSight(sim);
            sim.Tick();
            sim.Teleport(hero, AtTheEdge + math.normalize(AtTheEdge - EdgeStart) * 0.4f);
            AssertSetOutAndLost(sim, hero, rat);
            Assert.That(sim.EntityManager.GetBuffer<PathWaypoint>(rat).Length > 1, Is.EqualTo(isPastATree), "precondition: a way round the tree");
            Assert.That(ChaseOf(sim, rat).Unit, Is.EqualTo(hero), "precondition: noted");

            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
            Assert.That(ChaseOf(sim, rat).Unit, Is.EqualTo(Entity.Null));
        }

        /// <summary>
        /// The hero falls in the very tick the rat sets out after it, and lies there or gets up at once where it fell: the fall ends it, as
        /// it ends a chase under way.
        /// </summary>
        [Test]
        public void LastStepOfSight_TargetFallsInThatTick_Forgotten([Values] bool isBackAtOnce)
        {
            var content = WithWall();
            FieldOf(content).EntryPosition = AtTheEdge;
            using var sim = NewSim(content);
            var (hero, rat) = PutAtTheEdgeOfSight(sim);
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            sim.RequestDamage(hero, 100000);
            sim.Tick();
            Assert.That(ChaseOf(sim, rat).Unit, Is.EqualTo(hero), "precondition: it set out");
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: fell");

            if (isBackAtOnce)
            {
                sim.Rejoin(group);
                Assert.That(math.distance(sim.LocalPosition(hero), AtTheEdge), Is.LessThan(0.5f), "precondition: up again where the way leads");
                Assert.That(EdgeDistance(sim, rat, hero), Is.GreaterThan(AggroRange), "precondition: out of sight");
            }
            else
            {
                sim.Tick();
            }

            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
            Assert.That(ChaseOf(sim, rat).Unit, Is.EqualTo(Entity.Null));
        }

        /// <summary>A taunt lasts 60 ticks and is over on the way; this rat sees nobody by itself.</summary>
        [Test]
        public void Enemy_TauntEndsOnTheWayRoundAWall_StillFollows()
        {
            var content = new TauntContent().Add(WithWall());
            content.Enemies.Find(enemy => enemy.Key == "rat").AggroRange = 1f;
            using var sim = NewSim(content);
            var hero = Solo(sim, new float2(6.45f, 10.5f));
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "precondition: it doesn't see the hero");

            sim.OrderSkill(hero, TauntContent.Taunt, rat);

            TickUntilBitten(sim, hero, rat, TauntContent.DurationTicks);
        }

        /// <summary>The way is as good as straight: whoever gets out of the aggro range is lost at once, as ever.</summary>
        [Test]
        public void OpenGround_LostInTheSameTickAsBefore()
        {
            Assert.That(TicksUntilLost(WithField(BigField), new float2(12.5f, 10.5f), ratSpeed: 50), Is.EqualTo(LostOnOpenGround));
        }

        /// <summary>One blocked cell on the line between them.</summary>
        [Test]
        public void LoneTree_LostInTheSameTickAsBefore()
        {
            var content = WithField(BigField);
            FieldOf(content).BlockedCells.Add(new int2(13, 10));

            Assert.That(TicksUntilLost(content, new float2(15.5f, 10.5f), ratSpeed: 90), Is.EqualTo(LostPastATree));
        }

        /// <summary>Round the last corner the way is straight, which neither renews the memory nor ends it.</summary>
        [Test]
        public void JustRoundTheCorner_OrdinaryRulesLoseIt_StillArrives()
        {
            using var sim = NewSim(WithWall());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            for (int tick = 0; tick < LongEnough && !IsRoundTheCorner(sim, rat); tick++)
            {
                // Hit in every tick, but for the damage.
                sim.EntityManager.SetComponentData(rat, new LastAttacker { Unit = hero, Tick = sim.CurrentTick });
                sim.Tick();
            }

            Assert.That(IsRoundTheCorner(sim, rat), Is.True, "precondition");
            Assert.That(EdgeDistance(sim, rat, hero), Is.GreaterThan(AggroRange), "precondition: nothing but the hits holds it");
            // Held once more, now on the straight way.
            var before = ChaseOf(sim, rat);
            sim.EntityManager.SetComponentData(rat, new LastAttacker { Unit = hero, Tick = sim.CurrentTick });
            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition");
            Assert.That(ChaseOf(sim, rat), Is.EqualTo(before), "neither renewed nor ended");
            sim.EntityManager.SetComponentData(rat, default(LastAttacker));

            TickUntilBitten(sim, hero, rat, atLeast: 20);
        }

        /// <summary>A rat that sees the hero all the way: what it may walk alone shrinks with the way ahead.</summary>
        [Test]
        public void HalfTheWay_HalfTheWalkLeft()
        {
            var content = WithWall();
            content.Enemies.Find(enemy => enemy.Key == "rat").AggroRange = 30f;
            using var sim = NewSim(content);
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(3);
            float whole = ChaseOf(sim, rat).WalkLeft;
            float way = whole / (1f + sim.GetSingleton<DecisionRules>().ChaseRoomPercent / 100f);
            Assert.That(ChaseOf(sim, rat).Unit, Is.EqualTo(hero));
            Assert.That(way, Is.InRange(18f, 24f), "the way round is about 20 tiles");

            sim.Tick((int)math.round(way / 2f / Step));

            Assert.That(ChaseOf(sim, rat).WalkLeft / whole, Is.InRange(0.4f, 0.6f));
        }

        /// <summary>
        /// The hero, seen all the way, is suddenly a tile farther on, so a new path is due: how long that one is shows a tick later. Until
        /// then the walk left stays, and no note takes its place.
        /// </summary>
        [Test]
        public void TargetMovedOn_NewPathDue_WalkLeftStays()
        {
            var content = WithWall();
            content.Enemies.Find(enemy => enemy.Key == "rat").AggroRange = 30f;
            using var sim = NewSim(content);
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(5);
            float walkLeft = ChaseOf(sim, rat).WalkLeft;
            Assert.That(walkLeft, Is.GreaterThan(AggroRange), "precondition: a long way");
            Assert.That(sim.GetSingleton<MovementRules>().RetargetDistance, Is.LessThan(1f), "precondition: a tile is far enough for a new path");

            sim.Teleport(hero, Across + new float2(0f, 1f));
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: still held");
            Assert.That(sim.EntityManager.GetComponentData<PathState>(rat).SearchTick, Is.EqualTo(sim.CurrentTick), "precondition: searched anew after the decision");
            Assert.That(ChaseOf(sim, rat).WalkLeft, Is.EqualTo(walkLeft));
            sim.Tick();
            Assert.That(ChaseOf(sim, rat).RememberedTick, Is.EqualTo(sim.CurrentTick), "then the new way is measured");
        }

        /// <summary>
        /// The target runs on for good, so the way is searched again and again. That renews nothing: from the last tick the ordinary
        /// rules held it, the rat walks what it had left then, and a step.
        /// </summary>
        [Test]
        public void TargetRunsOnRoundAWall_GivenUp()
        {
            using var sim = NewSim(WithWall(BigField));
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(2);
            sim.OrderMove(hero, new float2(1.5f, 38.5f));
            // Held, a tick may renew nothing (the hero has just moved on from where the way was searched to) and takes nothing off
            // either: the chase by memory alone begins with the first tick that takes a step off.
            var given = ChaseOf(sim, rat);
            bool isAlone = false;
            for (int tick = 0; tick < 40 && !isAlone; tick++)
            {
                float before = given.WalkLeft;
                sim.Tick();
                given = ChaseOf(sim, rat);
                isAlone = given.RememberedTick != sim.CurrentTick && given.WalkLeft < before;
            }

            Assert.That(isAlone, Is.True, "precondition: the ordinary rules lost it");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "only the memory holds it now");
            float walkLeft = given.WalkLeft;
            Assert.That(walkLeft, Is.GreaterThan(AggroRange), "precondition: a long way");
            var searchedToward = sim.EntityManager.GetComponentData<PathState>(rat).PlannedTarget;

            float walked = WalkUntilGivenUp(sim, rat, hero);

            Assert.That(walked, Is.InRange(walkLeft * 0.8f, walkLeft + Step));
            Assert.That(math.distance(sim.LocalPosition(hero), searchedToward - sim.ToWorld(Field, float2.zero)), Is.GreaterThan(10f), "precondition: it ran far, so the way was searched again");
            Assert.That(ChaseOf(sim, rat).Unit, Is.EqualTo(Entity.Null), "forgotten");
        }

        [Test]
        public void SlowedAfterItIsLost_StillArrives()
        {
            using var sim = NewSim(WithWall());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);

            sim.AddModifier(rat, StatType.MoveSpeed, -50);

            TickUntilBitten(sim, hero, rat, atLeast: 100);
        }

        /// <summary>Whoever stands stunned pays nothing, not even the share of one that is blocked.</summary>
        [Test]
        public void StunnedAfterItIsLost_StillArrives()
        {
            const int stunTicks = 60;
            var content = new StunContent().Add(WithWall());
            content.Effects.Find(effect => effect.Key == StunContent.Stunned).DurationTicks = stunTicks;
            using var sim = NewSim(content);
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);

            sim.LandEffect(rat, StunContent.Stunned);
            // Lands, holds, and has held for a tick: from then on nothing is taken.
            sim.Tick(3);
            float walkLeft = ChaseOf(sim, rat).WalkLeft;
            sim.Tick(stunTicks - 5);
            Assert.That(ChaseOf(sim, rat).WalkLeft, Is.EqualTo(walkLeft), "it stands still");

            TickUntilBitten(sim, hero, rat);
        }

        /// <summary>A slow that ends on the way buys no longer chase: the walk is counted, not the ticks.</summary>
        [Test]
        public void SlowedWhileHeld_ThenFree_WalksNoFarther()
        {
            using var sim = NewSim(WithWall(BigField));
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.AddModifier(rat, StatType.MoveSpeed, -50);
            sim.Tick(5);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: it sees the hero");
            float walkLeft = ChaseOf(sim, rat).WalkLeft;
            Assert.That(walkLeft, Is.GreaterThan(AggroRange), "precondition: a long way");

            sim.Teleport(hero, new float2(1.5f, 38.5f));
            sim.EntityManager.GetBuffer<StatModifier>(rat).Clear();
            sim.EntityManager.SetComponentEnabled<StatsDirty>(rat, true);

            // A step is paid for in the tick after it: the slow one of the last tick it was held in still comes off, a fast last one no longer does.
            const float slowStep = Step / 2f;
            Assert.That(WalkUntilGivenUp(sim, rat, hero), Is.InRange(walkLeft * 0.8f, walkLeft + Step + (Step - slowStep)));
        }

        /// <summary>
        /// The opening is one cell, so twelve file through it, and whoever waits its turn walks little and pays little. They lose their
        /// target right after they set out, on a long way (the opening in row 0) and a shorter one, which leaves less room. All see the
        /// hero again and stay with it; not all fit close around it.
        /// </summary>
        [Test]
        public void TwelveThroughANarrowFord_AllArrive([Values(0, 4)] int opening)
        {
            var content = WithField(20);
            FieldOf(content).BlockedCells.AddRange(Column(7, 0, 19).Where(cell => cell.y != opening));
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = 1_000_000;
            FieldOf(content).SpawnZones.Clear();
            using var sim = NewSim(content);
            var hero = Solo(sim, FarAcross);
            var rats = Enumerable.Range(0, 12).Select(i => sim.SpawnEnemy("rat", Field, Home + new float2(i % 4 - 1.5f, i / 4 - 1f) * 0.8f)).ToList();
            foreach (var rat in rats)
            {
                sim.RequestDamage(rat, 1, source: hero);
            }

            sim.Tick(4);
            Assert.That(rats.Select(rat => EdgeDistance(sim, rat, hero)), Has.All.GreaterThan(AggroRange), "precondition: none sees it");
            var walks = rats.Select(rat => ChaseOf(sim, rat).WalkLeft).ToList();
            Assert.That(walks, Has.All.GreaterThan(AggroRange), "precondition: a long way for all");
            foreach (var rat in rats)
            {
                sim.EntityManager.SetComponentData(rat, default(LastAttacker));
            }

            // What each had left when it saw the hero again: from there on the ordinary rules hold it.
            var left = new Dictionary<Entity, float>();
            for (int tick = 0; tick < LongEnough; tick++)
            {
                sim.Tick();
                foreach (var rat in rats.Where(rat => !left.ContainsKey(rat) && EdgeDistance(sim, rat, hero) <= AggroRange))
                {
                    left.Add(rat, ChaseOf(sim, rat).WalkLeft);
                }
            }

            var distances = rats.Select(rat => EdgeDistance(sim, rat, hero)).ToList();
            TestContext.WriteLine($"{left.Count} of {rats.Count} saw the hero again; to walk at first {walks.Min():F2} to {walks.Max():F2}; "
                + $"left then, least first: {string.Join(" ", left.Values.OrderBy(value => value).Select(value => value.ToString("F2")))}; "
                + $"at the end from it: {string.Join(" ", distances.OrderBy(value => value).Select(value => value.ToString("F2")))}");
            Assert.That(left, Has.Count.EqualTo(rats.Count));
            Assert.That(distances, Has.All.LessThanOrEqualTo(AggroRange), "nobody turned back");
        }

        /// <summary>One that others hold on the spot for good waits longer than it would walk, but not for ever. The
        /// test holds it there itself; that a crowd leaves a body slow is shown by the narrow opening.</summary>
        [Test]
        public void BlockedForGood_GivenUp()
        {
            using var sim = NewSim(WithWall());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);
            var place = sim.LocalPosition(rat);
            float steps = ChaseOf(sim, rat).WalkLeft / Step;
            int most = (int)(steps * 100f / sim.GetSingleton<DecisionRules>().BlockedStepPercent) + 2;

            int ticks = 0;
            for (; ticks <= most && TargetOf(sim, rat) == hero; ticks++)
            {
                sim.Teleport(rat, place);
                sim.EntityManager.SetComponentData(rat, default(PhysicsVelocity));
                sim.Tick();
            }

            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
            Assert.That(ticks, Is.GreaterThan(steps * 2f), "waiting costs less than walking");
        }

        /// <summary>A character it sees on its way comes first, and the one across is forgotten for it.</summary>
        [Test]
        public void AnotherTargetHeld_ForgetsTheFirst()
        {
            using var sim = NewSim(WithWall());
            var hero = sim.Hire("hero", "warrior");
            var other = sim.Hire("other", "warrior");
            sim.SendGroup(sim.CreateGroup(hero, other), Field);
            var away = new float2(18.5f, 18.5f);
            sim.Teleport(hero, Across);
            sim.Teleport(other, away);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);

            sim.Teleport(other, sim.LocalPosition(rat) + new float2(4f, 0f));
            // The sensor sees the physics world of the tick before.
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(other));
            sim.Teleport(other, away);
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
        }

        /// <summary>
        /// A corridor between two rooms. One character stands behind its upper wall near the left end, and that room's door is at the
        /// right end; the other stands behind the lower wall near the right end, with its door at the left. The rat sees both all the
        /// while, so the ordinary rules hold the nearest, and on the way to its door the other one becomes the nearest: memory is never
        /// asked. Printed, not asserted: whether it gets to either.
        /// </summary>
        [Test]
        public void TwoTargetsAcrossAWall_Printed()
        {
            const int ticks = 200;
            var content = WithField(20);
            FieldOf(content).BlockedCells.AddRange(Enumerable.Range(0, 16).Select(x => new int2(x, 11)));
            FieldOf(content).BlockedCells.AddRange(Enumerable.Range(4, 16).Select(x => new int2(x, 9)));
            using var sim = NewSim(content);
            var above = sim.Hire("above", "warrior");
            var below = sim.Hire("below", "warrior");
            sim.SendGroup(sim.CreateGroup(above, below), Field);
            sim.Teleport(above, new float2(4.5f, 12.5f));
            sim.Teleport(below, new float2(12.5f, 8.5f));
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Teleport(rat, new float2(6.5f, 10.5f));
            sim.Tick(2);
            var last = TargetOf(sim, rat);
            Assert.That(last, Is.EqualTo(above), "precondition: it sets out after the nearest");

            int turns = 0;
            int without = 0;
            for (int tick = 0; tick < ticks; tick++)
            {
                sim.Tick();
                var target = TargetOf(sim, rat);
                without += target == Entity.Null ? 1 : 0;
                turns += target != Entity.Null && target != last ? 1 : 0;
                last = target != Entity.Null ? target : last;
            }

            TestContext.WriteLine($"{turns} changes of target in {ticks} ticks, {without} ticks without one; it is at {sim.LocalPosition(rat)}; "
                + $"health above {HealthOf(sim, above)}, below {HealthOf(sim, below)}");
        }

        [Test]
        public void TargetFellAndCameBack_Forgotten()
        {
            using var sim = NewSim(WithWall());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);

            FallAndRejoin(sim, hero);

            for (int tick = 0; tick < 5; tick++)
            {
                Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), $"{tick} ticks after the Rejoin");
                sim.Tick();
            }
        }

        [Test]
        public void TargetRecalled_WalksHome()
        {
            using var sim = NewSim(WithWall());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);

            sim.Recall(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);

            AssertWalksHome(sim, rat);
        }

        /// <summary>Once its bite reached the hero the chase is over: it is left alone when it gets away.</summary>
        [Test]
        public void Arrived_Forgets()
        {
            using var sim = NewSim(WithWall());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilBitten(sim, hero, rat);

            sim.Teleport(hero, new float2(18.5f, 18.5f));
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
            Assert.That(ChaseOf(sim, rat).Unit, Is.EqualTo(Entity.Null));
        }

        /// <summary>
        /// An own skill that reaches farther than the bite, and than the rat sees, is used on the way and ends nothing: only the bite's
        /// reach does.
        /// </summary>
        [Test]
        public void OwnSkillOnTheWay_StillArrives()
        {
            using var sim = NewSim(WithShootingRat(cooldownTicks: 10));
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);
            int health = HealthOf(sim, hero);

            float nearest = float.MaxValue;
            bool isShotFromAfar = false;
            for (int tick = 0; tick < LongEnough && nearest > BiteRange; tick++)
            {
                sim.Tick();
                nearest = math.min(nearest, EdgeDistance(sim, rat, hero));
                isShotFromAfar |= nearest > AggroRange && HealthOf(sim, hero) < health;
            }

            Assert.That(nearest, Is.LessThanOrEqualTo(BiteRange), $"the rat is at {sim.LocalPosition(rat)}, after {TargetOf(sim, rat)}");
            Assert.That(isShotFromAfar, Is.True, "precondition: it shot on the way");
        }

        /// <summary>
        /// A skill that is ready in every tick keeps the rat standing where it reaches the hero, out of its aggro range. It pays the
        /// share of a blocked one meanwhile, so it gives up in the end.
        /// </summary>
        [Test]
        public void OwnSkillAlwaysReady_GivenUp()
        {
            using var sim = NewSim(WithShootingRat(cooldownTicks: 1));
            var hero = Solo(sim, FarAcross);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, hero);
            sim.Tick(2);
            Assert.That(ChaseOf(sim, rat).Unit, Is.EqualTo(hero), "precondition: on a long way");
            sim.EntityManager.SetComponentData(rat, default(LastAttacker));
            int most = (int)(ChaseOf(sim, rat).WalkLeft / Step * 100f / sim.GetSingleton<DecisionRules>().BlockedStepPercent) + 2;

            float nearest = float.MaxValue;
            int ticks = 0;
            for (; ticks <= most && TargetOf(sim, rat) == hero; ticks++)
            {
                sim.Tick();
                nearest = math.min(nearest, EdgeDistance(sim, rat, hero));
            }

            TestContext.WriteLine($"given up after {ticks} ticks of {most}, {nearest:F2} from the hero at the nearest");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
            Assert.That(nearest, Is.InRange(AggroRange, ShotRange), "precondition: it stood and shot");
        }

        /// <summary>The hero gets into a corner that walls close off.</summary>
        [Test]
        public void WayGone_WalksHome()
        {
            var content = WithWall();
            FieldOf(content).BlockedCells.AddRange(new[] { new int2(1, 18), new int2(1, 19), new int2(0, 17), new int2(1, 17) });
            using var sim = NewSim(content);
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);

            sim.Teleport(hero, new float2(0.5f, 18.5f));
            sim.Tick();

            AssertWalksHome(sim, rat);
        }

        /// <summary>The rat and the hero in their places, before the rat sees it from there.</summary>
        private (Entity Hero, Entity Rat) PutAtTheEdgeOfSight(SimTestWorld sim)
        {
            var hero = Solo(sim, AtTheEdge);
            var rat = sim.TickUntilEnemyIn(Field);
            // The sensor sees the physics world of the tick before.
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "precondition: from its home it doesn't see the hero");
            sim.Teleport(rat, EdgeStart);
            Assert.That(EdgeDistance(sim, rat, hero), Is.InRange(AggroRange - Step, AggroRange), "precondition: within the last step of its sight");
            return (hero, rat);
        }

        private void AssertSetOutAndLost(SimTestWorld sim, Entity hero, Entity rat)
        {
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: it sets out");
            Assert.That(EdgeDistance(sim, rat, hero), Is.GreaterThan(AggroRange), "precondition: it no longer sees the hero");
        }

        private float LengthAhead(SimTestWorld sim, Entity unit)
        {
            return default(PathLength).From(sim.LocalPosition(unit) + sim.ToWorld(Field, float2.zero), sim.EntityManager.GetBuffer<PathWaypoint>(unit));
        }

        /// <summary>The stream, a rat that shoots over it as well as bites, and a hero that outlasts it.</summary>
        private ContentDefinitions WithShootingRat(int cooldownTicks)
        {
            var content = new ShootContent().Add(WithStream(), ShotRange, cooldownTicks);
            content.Enemies.Find(enemy => enemy.Key == "rat").Skills.Add(ShootContent.Shoot);
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = 1_000_000;
            return content;
        }

        /// <summary>The hero runs off to the right, faster than the rat: how many ticks the rat is after it.</summary>
        private int TicksUntilLost(ContentDefinitions content, float2 heroStart, int ratSpeed)
        {
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MoveSpeed = ratSpeed;
            using var sim = NewSim(content);
            var hero = Solo(sim, heroStart);
            var rat = sim.TickUntilEnemyIn(Field);
            // The sensor sees the physics world of the tick before.
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: it sees the hero");
            sim.OrderMove(hero, new float2(38.5f, 10.5f));
            int ticks = 0;
            while (ticks < LongEnough && TargetOf(sim, rat) == hero)
            {
                sim.Tick();
                ticks++;
            }

            TestContext.WriteLine($"lost after {ticks} ticks, the rat at {sim.LocalPosition(rat)}, the hero at {sim.LocalPosition(hero)}");
            return ticks;
        }

        /// <summary>On the hero's side of the wall with nothing but the straight way to it ahead.</summary>
        private bool IsRoundTheCorner(SimTestWorld sim, Entity rat)
        {
            return sim.LocalPosition(rat).x < 7f && sim.EntityManager.GetBuffer<PathWaypoint>(rat).Length == 1;
        }
    }
}
