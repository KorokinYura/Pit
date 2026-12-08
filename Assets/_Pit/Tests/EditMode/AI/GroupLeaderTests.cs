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
    /// A group's leader is its first member in the group's order that is alive in the location; an idle member farther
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
        public void LeaderUnreachable_Stands()
        {
            using var sim = new SimTestWorld(FieldWithPocket());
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

        /// <summary>Test content whose field has no spawn point and a one-cell pocket at (15, 15) walled in on every side.</summary>
        private ContentDefinitions FieldWithPocket()
        {
            var content = new TestContent().Create();
            var field = content.Locations.Find(l => l.Key == "field");
            field.SpawnPoints.Clear();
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
