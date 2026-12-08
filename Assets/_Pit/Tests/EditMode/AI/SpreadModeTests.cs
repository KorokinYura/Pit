using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// The spread target mode: each member takes the nearest enemy no earlier member took this tick. Enemies don't decide
    /// unless a test says so. Bodies are 0.3 in radius; the warrior's slash reaches 0.5.
    /// </summary>
    public sealed class SpreadModeTests
    {
        [Test]
        public void Spread_ThreeMembersThreeEnemies_ThreeDifferentTargets()
        {
            using var sim = SpreadWorld();
            var members = Group(sim, GroupTargetMode.Spread, "a", "b", "c");
            sim.Teleport(members[0], new float2(1.5f, 1.5f));
            sim.Teleport(members[1], new float2(2.5f, 1.5f));
            sim.Teleport(members[2], new float2(1.5f, 2.5f));
            var rats = new[]
            {
                sim.SpawnEnemy("rat", "arena", new float2(4.5f, 1.5f)),
                sim.SpawnEnemy("rat", "arena", new float2(6.5f, 4.5f)),
                sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f)),
            };

            sim.Tick();

            var targets = new HashSet<float2>();
            foreach (var member in members)
            {
                targets.Add(MoveTarget(sim, member));
            }

            var ratPositions = new HashSet<float2>();
            foreach (var rat in rats)
            {
                ratPositions.Add(Position(sim, rat));
            }

            Assert.That(targets, Is.EquivalentTo(ratPositions), "each member took a different rat");
        }

        [Test]
        public void Spread_MoreMembersThanEnemies_ExtraTakesNearest()
        {
            using var sim = SpreadWorld();
            var members = Group(sim, GroupTargetMode.Spread, "a", "b", "c");
            sim.Teleport(members[0], new float2(1.5f, 1.5f));
            sim.Teleport(members[1], new float2(1.5f, 3.5f));
            sim.Teleport(members[2], new float2(5.5f, 1.5f));
            var first = sim.SpawnEnemy("rat", "arena", new float2(3.5f, 1.5f));
            var second = sim.SpawnEnemy("rat", "arena", new float2(3.5f, 8.5f));

            sim.Tick();

            Assert.That(MoveTarget(sim, members[0]), Is.EqualTo(Position(sim, first)), "the leader takes its nearest");
            Assert.That(MoveTarget(sim, members[1]), Is.EqualTo(Position(sim, second)), "the next one takes what is left");
            Assert.That(MoveTarget(sim, members[2]), Is.EqualTo(Position(sim, first)), "all taken: the nearest one");
        }

        [Test]
        public void Spread_IdleStands_NoRegroup()
        {
            using var sim = SpreadWorld();
            var members = Group(sim, GroupTargetMode.Spread, "leader", "member");
            sim.Teleport(members[0], new float2(1.5f, 1.5f));
            sim.Teleport(members[1], new float2(8.5f, 8.5f));
            var start = sim.LocalPosition(members[1]);

            sim.Tick(10);

            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(members[1]), Is.False, "far from its leader, it stands");
            Assert.That(math.distance(sim.LocalPosition(members[1]), start), Is.LessThan(0.05f));
        }

        [Test]
        public void Spread_SearchesFromItself_NoLeaderLimit()
        {
            using var sim = SpreadWorld();
            SetRegroup(sim, 1f, 0.5f);
            var members = Group(sim, GroupTargetMode.Spread, "leader", "member");
            sim.SetSearchRadius(members[0], 3f);
            sim.SetSearchRadius(members[1], 3f);
            sim.Teleport(members[0], new float2(1.5f, 1.5f));
            sim.Teleport(members[1], new float2(5.5f, 1.5f));
            // 2.4 from the member's edge (within its search distance), 6.4 from the leader's: beyond 3 + 1.
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 1.5f));

            sim.Tick();

            Assert.That(MoveTarget(sim, members[1]), Is.EqualTo(Position(sim, rat)));
        }

        [Test]
        public void Spread_ClaimsFollowDecisionOrder()
        {
            using var sim = SpreadWorld();
            // The member is hired first: its PersistentId is lower than the leader's, yet the leader picks first.
            var member = sim.Hire("member", "warrior");
            var leader = sim.Hire("leader", "warrior");
            var group = sim.CreateGroup(leader, member);
            sim.SendGroup(group, "arena");
            sim.SetGroupTargetMode(group, GroupTargetMode.Spread);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(2.5f, 1.5f));
            var near = sim.SpawnEnemy("rat", "arena", new float2(5.5f, 1.5f));
            var far = sim.SpawnEnemy("rat", "arena", new float2(5.5f, 8.5f));

            sim.Tick();

            Assert.That(MoveTarget(sim, leader), Is.EqualTo(Position(sim, near)));
            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, far)));
        }

        [Test]
        public void Spread_ManualMemberTarget_Reserved()
        {
            using var sim = SpreadWorld();
            // The manual member is not the leader: it decides after the leader, yet its target is reserved first.
            var (leader, manual) = ManualPair(sim, GroupTargetMode.Spread);
            var ordered = sim.SpawnEnemy("rat", "arena", new float2(4.5f, 1.5f));
            var other = sim.SpawnEnemy("rat", "arena", new float2(4.5f, 8.5f));
            sim.OrderManualAttack(manual, ordered);

            sim.Tick();

            Assert.That(MoveTarget(sim, manual), Is.EqualTo(Position(sim, ordered)), "precondition: the manual member follows its order");
            Assert.That(MoveTarget(sim, leader), Is.EqualTo(Position(sim, other)), "the leader leaves the reserved rat");
        }

        [Test]
        public void Spread_ManualTargetOnlyEnemy_AutobattleStillAttacks()
        {
            using var sim = SpreadWorld();
            var (leader, manual) = ManualPair(sim, GroupTargetMode.Spread);
            var ordered = sim.SpawnEnemy("rat", "arena", new float2(4.5f, 1.5f));
            sim.OrderManualAttack(manual, ordered);

            sim.Tick();

            Assert.That(MoveTarget(sim, leader), Is.EqualTo(Position(sim, ordered)), "nothing else to take: it shares the reserved rat");
        }

        [Test]
        public void Spread_ManualMemberWithoutAttackTarget_ReservesNothing()
        {
            using var sim = SpreadWorld();
            var (leader, manual) = ManualPair(sim, GroupTargetMode.Spread);
            var near = sim.SpawnEnemy("rat", "arena", new float2(4.5f, 1.5f));
            sim.SpawnEnemy("rat", "arena", new float2(4.5f, 8.5f));
            // Idle without an order, the manual member hits the rat in its reach, which reserves nothing.
            sim.Teleport(manual, new float2(4.5f, 2.2f));

            sim.Tick();

            Assert.That(MoveTarget(sim, leader), Is.EqualTo(Position(sim, near)), "idle: the leader takes its nearest");

            sim.OrderManualMove(manual, new float2(8.5f, 4.5f));
            sim.Tick();

            Assert.That(MoveTarget(sim, leader), Is.EqualTo(Position(sim, near)), "moving: the leader takes its nearest");
        }

        [Test]
        public void Focus_And_Defend_Unchanged_ByManualTarget()
        {
            foreach (var mode in new[] { GroupTargetMode.Focus, GroupTargetMode.Defend })
            {
                using var sim = SpreadWorld();
                var (leader, manual) = ManualPair(sim, mode);
                var ordered = sim.SpawnEnemy("rat", "arena", new float2(4.5f, 1.5f));
                sim.SpawnEnemy("rat", "arena", new float2(4.5f, 8.5f));
                sim.OrderManualAttack(manual, ordered);

                sim.Tick();

                Assert.That(MoveTarget(sim, leader), Is.EqualTo(Position(sim, ordered)), $"{mode}: the leader takes its nearest");
            }
        }

        [Test]
        public void ModeSwitch_AppliesNextTick()
        {
            using var sim = SpreadWorld();
            var members = Group(sim, GroupTargetMode.Defend, "leader", "member");
            var group = sim.EntityManager.GetComponentData<GroupMember>(members[0]).Group;
            sim.Teleport(members[0], new float2(1.5f, 1.5f));
            sim.Teleport(members[1], new float2(2.5f, 1.5f));
            var near = sim.SpawnEnemy("rat", "arena", new float2(5.5f, 1.5f));
            var far = sim.SpawnEnemy("rat", "arena", new float2(5.5f, 8.5f));

            sim.Tick();
            Assert.That(MoveTarget(sim, members[1]), Is.EqualTo(Position(sim, near)), "defend: the nearest");

            // The request is handled before the decisions of the same tick.
            sim.SetGroupTargetMode(group, GroupTargetMode.Spread);
            Assert.That(MoveTarget(sim, members[1]), Is.EqualTo(Position(sim, far)), "spread: the one the leader left");

            sim.SetGroupTargetMode(group, GroupTargetMode.Defend);
            Assert.That(MoveTarget(sim, members[1]), Is.EqualTo(Position(sim, near)), "defend again: nothing kept from spread");
        }

        /// <summary>Two groups in the field, one in focus and one in spread, with the same seed and requests end in the same state.</summary>
        [Test]
        public void SameSeed_SameDecisions()
        {
            Assert.That(RunTwoGroups(), Is.EqualTo(RunTwoGroups()));
        }

        private ulong RunTwoGroups()
        {
            using var sim = new SimTestWorld(seed: 7);
            var focus = sim.CreateGroup(sim.Hire("a", "warrior"), sim.Hire("b", "warrior"), sim.Hire("c", "warrior"));
            var spread = sim.CreateGroup(sim.Hire("d", "warrior"), sim.Hire("e", "warrior"), sim.Hire("f", "warrior"));
            sim.SetGroupTargetMode(focus, GroupTargetMode.Focus);
            sim.SetGroupTargetMode(spread, GroupTargetMode.Spread);
            sim.SendGroup(focus, "field");
            sim.SendGroup(spread, "field");
            for (int i = 0; i < 8; i++)
            {
                sim.SpawnEnemy("rat", "field", new float2(4.5f + i, 6.5f + (i % 3)));
            }

            sim.Tick(300);
            return new SimStateHasher().Hash(sim);
        }

        /// <summary>A test world in which enemies don't decide.</summary>
        private SimTestWorld SpreadWorld()
        {
            var sim = new SimTestWorld();
            try
            {
                sim.DisableSystem<EnemyDecisionSystem>();
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        /// <summary>Warriors hired in the given order, grouped in that order and sent to the arena in the mode.</summary>
        private Entity[] Group(SimTestWorld sim, GroupTargetMode mode, params string[] names)
        {
            var members = new Entity[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                members[i] = sim.Hire(names[i], "warrior");
            }

            var group = sim.CreateGroup(members);
            sim.SendGroup(group, "arena");
            sim.SetGroupTargetMode(group, mode);
            return members;
        }

        /// <summary>
        /// A watched group in the mode: an autobattle leader at (1.5, 1.5) and a manually controlled member at (2.5, 1.5)
        /// in the arena.
        /// </summary>
        private (Entity Leader, Entity Manual) ManualPair(SimTestWorld sim, GroupTargetMode mode)
        {
            var members = Group(sim, mode, "leader", "manual");
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(members[0]).Group);
            sim.SetControlMode(members[1], ControlMode.Manual);
            sim.Teleport(members[0], new float2(1.5f, 1.5f));
            sim.Teleport(members[1], new float2(2.5f, 1.5f));
            return (members[0], members[1]);
        }

        private void SetRegroup(SimTestWorld sim, float distance, float stopDistance)
        {
            var rules = sim.GetSingleton<DecisionRules>();
            rules.RegroupDistance = distance;
            rules.RegroupStopDistance = stopDistance;
            sim.SetSingleton(rules);
        }

        private float2 MoveTarget(SimTestWorld sim, Entity character)
        {
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(character), Is.True, "it walks");
            return sim.EntityManager.GetComponentData<MoveIntent>(character).TargetPosition;
        }

        private float2 Position(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy;
        }
    }
}
