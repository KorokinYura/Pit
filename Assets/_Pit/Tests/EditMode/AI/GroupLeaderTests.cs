using NUnit.Framework;
using Pit.Sim.AI;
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
    /// A group's leader is its first member in the group's order that is alive in the location and not on its way back
    /// after a Rejoin (Rejoining), or the first living one when every living member is on its way; an idle member farther
    /// than RegroupDistance from it walks to it. Bodies are 0.3 in radius; no enemies, so every member is idle.
    /// </summary>
    public sealed class GroupLeaderTests
    {
        [Test]
        public void Leader_IsFirstLivingMemberInOrder()
        {
            using var sim = new SimTestWorld();
            SetRegroup(sim, 2f, 1f);
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            // The group's order, not PersistentId order: c leads.
            sim.SendGroup(sim.CreateGroup(c, a, b), "arena");
            sim.Teleport(c, new float2(8.5f, 8.5f));
            sim.Teleport(a, new float2(1.5f, 1.5f));
            sim.Teleport(b, new float2(1.5f, 8.5f));

            sim.Tick();

            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(c), Is.False, "the leader stands");
            Assert.That(MoveTarget(sim, a), Is.EqualTo(Position(sim, c)), "a walks to c");
            Assert.That(MoveTarget(sim, b), Is.EqualTo(Position(sim, c)), "b walks to c");
        }

        [Test]
        public void LeaderDies_NextMemberLeads_SameTick()
        {
            using var sim = new SimTestWorld();
            SetRegroup(sim, 2f, 1f);
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            sim.SendGroup(sim.CreateGroup(a, b, c), "arena");
            sim.Teleport(a, new float2(8.5f, 8.5f));
            sim.Teleport(b, new float2(1.5f, 8.5f));
            sim.Teleport(c, new float2(1.5f, 1.5f));
            sim.Tick();
            Assert.That(MoveTarget(sim, c), Is.EqualTo(Position(sim, a)), "precondition: a leads");

            // a dies in this tick (after the decisions); the very next decision follows b.
            sim.RequestDamage(a, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(a), Is.False, "precondition: a fell");
            sim.Tick();

            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(b), Is.False, "b leads and stands");
            Assert.That(MoveTarget(sim, c), Is.EqualTo(Position(sim, b)), "c walks to b (b stood still this tick)");
        }

        [Test]
        public void Leader_SkipsMemberOnItsWayBack()
        {
            using var sim = new SimTestWorld();
            SetRegroup(sim, 2f, 1f);
            var (a, b, c) = SpreadThree(sim);
            // Test setup: a is on its way back to its group (as after a Rejoin) and far from everyone.
            sim.EntityManager.SetComponentEnabled<Rejoining>(a, true);

            sim.Tick();

            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(b), Is.False, "b leads and stands");
            Assert.That(MoveTarget(sim, a), Is.EqualTo(Position(sim, b)), "a walks to b");
            Assert.That(MoveTarget(sim, c), Is.EqualTo(Position(sim, b)), "c walks to b");
            Assert.That(sim.EntityManager.IsComponentEnabled<Rejoining>(a), Is.True, "a is still on its way");
        }

        [Test]
        public void Leader_EveryLivingMemberOnItsWayBack_FirstLeads()
        {
            using var sim = new SimTestWorld();
            SetRegroup(sim, 2f, 1f);
            var (a, b, c) = SpreadThree(sim);
            foreach (var member in new[] { a, b, c })
            {
                sim.EntityManager.SetComponentEnabled<Rejoining>(member, true);
            }

            sim.Tick();

            Assert.That(sim.EntityManager.IsComponentEnabled<Rejoining>(a), Is.False, "the first living member is back at once");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(a), Is.False, "a leads and stands");
            Assert.That(MoveTarget(sim, b), Is.EqualTo(Position(sim, a)), "b walks to a");
            Assert.That(MoveTarget(sim, c), Is.EqualTo(Position(sim, a)), "c walks to a");
            Assert.That(sim.EntityManager.IsComponentEnabled<Rejoining>(b), Is.True, "b is still far from a");
            Assert.That(sim.EntityManager.IsComponentEnabled<Rejoining>(c), Is.True, "c is still far from a");
        }

        [Test]
        public void LeaderUnreachable_Stands()
        {
            using var sim = new SimTestWorld(new TestContent().CreateFieldWithPocket());
            SetRegroup(sim, 2f, 1f);
            var leader = sim.Hire("leader", "warrior");
            var member = sim.Hire("member", "warrior");
            sim.SendGroup(sim.CreateGroup(leader, member), "field");
            sim.Teleport(leader, new float2(15.5f, 15.5f));
            sim.Teleport(member, new float2(1.5f, 1.5f));
            var start = sim.LocalPosition(member);

            sim.Tick(20);

            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(member), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<PathState>(member).PathFailed, Is.False, "it never searched for a path to the leader");
            Assert.That(math.distance(sim.LocalPosition(member), start), Is.LessThan(0.05f));
        }

        [Test]
        public void ManualCharacter_LeadsOnlyWhenFirst()
        {
            using (var sim = new SimTestWorld())
            {
                SetRegroup(sim, 2f, 1f);
                var manual = sim.Hire("manual", "warrior");
                var auto = sim.Hire("auto", "warrior");
                var group = sim.CreateGroup(manual, auto);
                sim.SetControlMode(manual, ControlMode.Manual);
                sim.Observe(group);
                sim.SendGroup(group, "arena");
                sim.Teleport(manual, new float2(8.5f, 8.5f));
                sim.Teleport(auto, new float2(1.5f, 1.5f));

                sim.Tick();

                Assert.That(MoveTarget(sim, auto), Is.EqualTo(Position(sim, manual)), "first: the manual character leads");
            }

            using (var sim = new SimTestWorld())
            {
                SetRegroup(sim, 2f, 1f);
                var auto = sim.Hire("auto", "warrior");
                var manual = sim.Hire("manual", "warrior");
                var group = sim.CreateGroup(auto, manual);
                sim.SetControlMode(manual, ControlMode.Manual);
                sim.Observe(group);
                sim.SendGroup(group, "arena");
                sim.Teleport(auto, new float2(8.5f, 8.5f));
                sim.Teleport(manual, new float2(1.5f, 1.5f));

                sim.Tick();

                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(auto), Is.False, "auto leads and stands");
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(manual), Is.False, "not first: the manual character keeps to its orders");
            }
        }

        /// <summary>Group [a, b, c] in the arena, standing in three corners: a at the entry, b and c far from it and from each other.</summary>
        private (Entity A, Entity B, Entity C) SpreadThree(SimTestWorld sim)
        {
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            sim.SendGroup(sim.CreateGroup(a, b, c), "arena");
            sim.Teleport(a, new float2(1.5f, 1.5f));
            sim.Teleport(b, new float2(8.5f, 8.5f));
            sim.Teleport(c, new float2(1.5f, 8.5f));
            return (a, b, c);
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
