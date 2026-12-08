using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// The focus target mode: the group attacks its leader's target. Enemies don't decide (their EnemyTarget stays
    /// empty), so the defend fallback picks the nearest enemy. Bodies are 0.3 in radius; the warrior's slash reaches 0.5.
    /// </summary>
    public sealed class FocusModeTests
    {
        [Test]
        public void Focus_MembersAttackLeadersTarget_NotTheirNearest()
        {
            using var sim = FocusWorld();
            var (leader, member) = Pair(sim, "arena");
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(8.5f, 1.5f));
            var nearLeader = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 4.5f));
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 4.5f));

            sim.Tick();

            Assert.That(MoveTarget(sim, leader), Is.EqualTo(Position(sim, nearLeader)));
            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, nearLeader)), "the member goes for the leader's target");
        }

        [Test]
        public void Focus_ManualLeaderOrder_IsGroupTarget()
        {
            using var sim = FocusWorld();
            var (leader, member) = Pair(sim, "arena");
            var group = GroupOf(sim, leader);
            sim.Observe(group);
            sim.SetControlMode(leader, ControlMode.Manual);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(3.5f, 1.5f));
            sim.SpawnEnemy("rat", "arena", new float2(3.5f, 4.5f));
            var ordered = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            sim.OrderManualAttack(leader, ordered);

            sim.Tick();

            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, ordered)), "the leader's ordered target, not the nearest rat");
        }

        [Test]
        public void Focus_LeaderTargetOutOfMemberReach_MemberDefends()
        {
            using var sim = FocusWorld();
            SetRegroup(sim, 6f, 2f);
            var (leader, member) = Pair(sim, "arena");
            sim.SetSearchRadius(member, 3f);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(8.5f, 1.5f));
            // 6.4 from the leader's edge, 9.3 from the member's: beyond its search distance of 3.
            var leaderTarget = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 8.5f));
            // 2.4 from the member's edge, 7.0 from the leader's: within 3 + 6.
            var own = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 4.5f));

            sim.Tick();

            Assert.That(MoveTarget(sim, leader), Is.EqualTo(Position(sim, leaderTarget)), "precondition: the leader's target");
            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, own)), "out of its reach: it defends");
        }

        /// <summary>
        /// The member's path to the leader's target fails (a budget of one cell), while the leader fights it in reach: the
        /// member drops it and picks as it does when the leader has no target (defend).
        /// </summary>
        [Test]
        public void Focus_LeaderTargetUnreachable_MemberPicksOwn()
        {
            using var sim = FocusWorld();
            var (leader, member) = Pair(sim, "arena");
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(8.5f, 1.5f));
            // Within the leader's slash; 6.5 from the member's edge.
            var leaderTarget = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 2.4f));
            // 2.4 from the member's edge.
            var own = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 4.5f));
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);

            sim.Tick();
            var path = sim.EntityManager.GetComponentData<PathState>(member);
            Assert.That(path.PathFailed, Is.True, "precondition: the member's path to the leader's target failed");
            Assert.That(path.PlannedTarget, Is.EqualTo(Position(sim, leaderTarget)), "precondition: it went for the leader's target");
            sim.SetSearchBudget(budget);

            sim.Tick();

            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, own)), "it picks its own, as in defend");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(leader), Is.False, "the leader still fights its target in reach");
        }

        [Test]
        public void Focus_LeaderIdle_MembersDefend()
        {
            using var sim = FocusWorld();
            var (leader, member) = Pair(sim, "arena");
            sim.SetSearchRadius(leader, 3f);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(8.5f, 1.5f));
            // 7.0 from the leader's edge: beyond its search distance.
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 4.5f));

            sim.Tick();

            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(leader), Is.False, "precondition: the leader has no target");
            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, rat)));
        }

        [Test]
        public void Focus_LeaderDecidesFirst_SameTickTarget()
        {
            using var sim = FocusWorld();
            // The member is hired first: its PersistentId is lower than the leader's.
            var member = sim.Hire("member", "warrior");
            var leader = sim.Hire("leader", "warrior");
            var group = sim.CreateGroup(leader, member);
            sim.SendGroup(group, "arena");
            sim.SetGroupTargetMode(group, GroupTargetMode.Focus);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(8.5f, 1.5f));
            var nearLeader = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 4.5f));
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 4.5f));

            sim.Tick();

            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, nearLeader)), "the leader decided first in this very tick");
        }

        [Test]
        public void Focus_LeaderUnreachable_MembersDefend()
        {
            using var sim = FocusWorld(FieldWithPocket());
            var (leader, member) = Pair(sim, "field");
            var group = GroupOf(sim, leader);
            sim.Observe(group);
            sim.SetControlMode(leader, ControlMode.Manual);
            sim.Teleport(leader, new float2(15.5f, 15.5f));
            sim.Teleport(member, new float2(1.5f, 1.5f));
            var own = sim.SpawnEnemy("rat", "field", new float2(1.5f, 4.5f));
            var ordered = sim.SpawnEnemy("rat", "field", new float2(10.5f, 1.5f));
            sim.OrderManualAttack(leader, ordered);

            sim.Tick();

            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, own)), "it can't walk to its leader: it defends on its own");
        }

        [Test]
        public void Focus_ManualLeader_GroupNotWatched_PicksByDefend()
        {
            using var sim = FocusWorld();
            var (leader, member) = Pair(sim, "arena");
            var group = GroupOf(sim, leader);
            sim.Observe(group);
            sim.SetControlMode(leader, ControlMode.Manual);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(8.5f, 1.5f));
            var nearLeader = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 4.5f));
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 4.5f));
            var ordered = sim.SpawnEnemy("rat", "arena", new float2(5f, 8.5f));
            sim.OrderManualAttack(leader, ordered);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(8.5f, 1.5f));

            // The hub view: nobody's group is watched, so the order no longer counts.
            sim.Observe(Entity.Null);

            Assert.That(MoveTarget(sim, leader), Is.EqualTo(Position(sim, nearLeader)), "the leader picks by the defend rule");
            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, nearLeader)), "and the group follows that pick");
        }

        /// <summary>A test world in which enemies don't decide.</summary>
        private SimTestWorld FocusWorld(ContentDefinitions? content = null)
        {
            var sim = new SimTestWorld(content);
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

        /// <summary>A leader and a member (hired in that order) sent to the location in focus mode.</summary>
        private (Entity Leader, Entity Member) Pair(SimTestWorld sim, string locationKey)
        {
            var leader = sim.Hire("leader", "warrior");
            var member = sim.Hire("member", "warrior");
            var group = sim.CreateGroup(leader, member);
            sim.SendGroup(group, locationKey);
            sim.SetGroupTargetMode(group, GroupTargetMode.Focus);
            return (leader, member);
        }

        private Entity GroupOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(character).Group;
        }

        /// <summary>Test content whose field has no spawn zone and a one-cell pocket at (15, 15) walled in on every side.</summary>
        private ContentDefinitions FieldWithPocket()
        {
            var content = new TestContent().Create();
            var field = content.Locations.Find(l => l.Key == "field");
            field.SpawnZones.Clear();
            for (int x = 14; x <= 16; x++)
            {
                for (int y = 14; y <= 16; y++)
                {
                    if (x != 15 || y != 15)
                    {
                        field.BlockedCells.Add(new int2(x, y));
                    }
                }
            }

            return content;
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
