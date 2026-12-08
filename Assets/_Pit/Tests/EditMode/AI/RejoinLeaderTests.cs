using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Core;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// A member that comes back with Rejoin walks from the entry to its group first, while the next living member leads
    /// (Yura, 2026-12-08): it is back once within RegroupDistance of that leader (edge distance). With nobody else
    /// alive, the first one back leads at once. The arena has no enemies, so every member is idle; bodies are 0.3 in
    /// radius.
    /// </summary>
    public sealed class RejoinLeaderTests
    {
        private const int MaxWalkTicks = 200;

        [Test]
        public void RejoinedFirst_SecondLeads_UntilWithinRegroupDistance()
        {
            using var sim = new SimTestWorld();
            var (a, b, _) = RejoinFirstOfThree(sim);
            Assert.That(IsRejoining(sim, a), Is.True, "precondition: a is on its way");

            bool arrived = false;
            for (int i = 0; i < MaxWalkTicks && !arrived; i++)
            {
                float distance = EdgeDistance(sim, a, b);
                var leaderPosition = Position(sim, b);
                sim.Tick();
                arrived = !IsRejoining(sim, a);
                Assert.That(arrived, Is.EqualTo(distance <= RegroupDistance(sim)), $"back exactly once within RegroupDistance (edge distance {distance})");
                if (!arrived)
                {
                    Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(b), Is.False, "b leads and stands");
                    Assert.That(MoveTarget(sim, a), Is.EqualTo(leaderPosition), "a walks to b");
                }
            }

            Assert.That(arrived, Is.True, "a reached its group");
        }

        [Test]
        public void RejoinedFirst_WalksToLeader_InSpreadModeToo()
        {
            using var sim = new SimTestWorld();
            var (a, b, c) = RejoinFirstOfThree(sim);
            sim.SetGroupTargetMode(GroupOf(sim, a), GroupTargetMode.Spread);
            Assert.That(IsRejoining(sim, a), Is.True, "precondition: a is on its way");

            var leaderPosition = Position(sim, b);
            sim.Tick();

            Assert.That(MoveTarget(sim, a), Is.EqualTo(leaderPosition), "a walks to b, whatever the group's mode");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(c), Is.False, "c, in spread, stands");
            TickUntilBack(sim, a, b);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(a), Is.False, "back, a leads in spread and stands");
        }

        [Test]
        public void RejoinedFirst_Arrives_LeadsAgain_SameTick()
        {
            using var sim = new SimTestWorld();
            var (a, b, c) = RejoinFirstOfThree(sim);
            for (int i = 0; i < MaxWalkTicks && EdgeDistance(sim, a, b) > RegroupDistance(sim); i++)
            {
                sim.Tick();
            }

            Assert.That(IsRejoining(sim, a), Is.True, "precondition: within RegroupDistance, not yet decided");
            // c far from both, so it walks to whoever leads this tick.
            sim.Teleport(c, new float2(1.5f, 8.5f));
            Assert.That(EdgeDistance(sim, c, a), Is.GreaterThan(RegroupDistance(sim)), "precondition");
            Assert.That(EdgeDistance(sim, c, b), Is.GreaterThan(RegroupDistance(sim)), "precondition");
            var position = Position(sim, a);

            sim.Tick();

            Assert.That(IsRejoining(sim, a), Is.False, "a is back");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(a), Is.False, "a leads and stands");
            Assert.That(MoveTarget(sim, c), Is.EqualTo(position), "c walks to a in the very tick a is back");
        }

        [Test]
        public void AllLivingRejoining_FirstArrivesAndLeads()
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            var group = sim.CreateGroup(a, b, c);
            sim.SendGroup(group, "arena");
            sim.Teleport(c, new float2(8.5f, 8.5f));
            sim.RequestDamage(a, 100000);
            sim.RequestDamage(b, 100000);
            sim.Tick();
            // a and b come back while c, the last other member, dies in the same tick (after the decisions).
            sim.RequestDamage(c, 100000);
            sim.Rejoin(group);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(c), Is.True, "precondition: c fell");
            Assert.That(IsRejoining(sim, a) && IsRejoining(sim, b), Is.True, "precondition: both on their way");
            sim.Teleport(b, new float2(8.5f, 8.5f));
            var position = Position(sim, a);

            sim.Tick();

            Assert.That(IsRejoining(sim, a), Is.False, "the first living member is back at once");
            Assert.That(IsRejoining(sim, b), Is.True, "b is still far from a");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(a), Is.False, "a leads and stands");
            Assert.That(MoveTarget(sim, b), Is.EqualTo(position), "b walks to a");
        }

        /// <summary>
        /// Group [A, B, C], A and B on their way, C leads: A is within RegroupDistance of C, B only of A. Every arrival of
        /// the tick is measured against the leader as the tick started, so B stays on its way, in whichever order the
        /// query yields A and B (the hire order changes their entity and PersistentId order).
        /// </summary>
        [Test]
        public void TwoRejoined_ArrivalIndependentOfOrder()
        {
            var inGroupOrder = TwoRejoined(false);
            var reversed = TwoRejoined(true);

            Assert.That(inGroupOrder, Is.EqualTo((false, true)), "A is back, B is not");
            Assert.That(reversed, Is.EqualTo(inGroupOrder));
        }

        [Test]
        public void Rejoined_OthersDie_LeadsAtOnce()
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var group = sim.CreateGroup(a, b);
            sim.SendGroup(group, "arena");
            sim.Teleport(b, new float2(8.5f, 8.5f));
            Kill(sim, a);
            sim.Rejoin(group);
            sim.Tick(2);
            Assert.That(IsRejoining(sim, a), Is.True, "precondition: a is on its way");

            Kill(sim, b);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(b), Is.True, "precondition: b fell");
            sim.Tick();

            Assert.That(IsRejoining(sim, a), Is.False, "no other member is alive: a is back");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(a), Is.False, "a leads and stands");
        }

        [Test]
        public void Rejoined_LeaderUnreachable_OtherStillLeads()
        {
            using var sim = new SimTestWorld(new TestContent().CreateFieldWithPocket());
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var group = sim.CreateGroup(a, b);
            sim.SendGroup(group, "field");
            sim.Teleport(b, new float2(15.5f, 15.5f));
            Kill(sim, a);
            sim.Rejoin(group);
            var start = sim.LocalPosition(a);

            sim.Tick(20);

            Assert.That(IsRejoining(sim, a), Is.True, "a never reaches b, so b keeps leading");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(a), Is.False, "a stands");
            Assert.That(sim.EntityManager.GetComponentData<PathState>(a).PathFailed, Is.False, "it never searched for a path to b");
            Assert.That(math.distance(sim.LocalPosition(a), start), Is.LessThan(0.05f));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(b), Is.False, "b leads and stands");
        }

        [Test]
        public void Recall_ClearsRejoining()
        {
            using var sim = new SimTestWorld();
            var (a, _, _) = RejoinFirstOfThree(sim);
            var group = GroupOf(sim, a);
            Assert.That(IsRejoining(sim, a), Is.True, "precondition: a is on its way");

            sim.Recall(group);

            Assert.That(IsRejoining(sim, a), Is.False);
            sim.SendGroup(group, "arena");
            Assert.That(IsRejoining(sim, a), Is.False, "sent again, a leads from the entry");
        }

        [Test]
        public void Fall_ClearsRejoining()
        {
            using var sim = new SimTestWorld();
            var (a, _, _) = RejoinFirstOfThree(sim);
            Assert.That(IsRejoining(sim, a), Is.True, "precondition: a is on its way");

            Kill(sim, a);

            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(a), Is.True, "precondition: a fell again");
            Assert.That(IsRejoining(sim, a), Is.False);
        }

        [Test]
        public void Wipe_ClearsRejoining()
        {
            using var sim = new SimTestWorld();
            var (a, b, c) = RejoinFirstOfThree(sim);
            Assert.That(IsRejoining(sim, a), Is.True, "precondition: a is on its way");

            sim.RequestDamage(a, 100000);
            sim.RequestDamage(b, 100000);
            sim.RequestDamage(c, 100000);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Group>(GroupOf(sim, a)).Location, Is.EqualTo(sim.GetLocation("arena")), "precondition: the wiped group lies there");
            foreach (var member in new[] { a, b, c })
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(member), Is.True, "precondition: fallen");
                Assert.That(IsRejoining(sim, member), Is.False);
            }
        }

        /// <summary>
        /// A wiped group lies in its location, and Rejoin still brings its dead back (Yura, 2026-12-08): "a", dead
        /// longest, is past RejoinDelayTicks first and arrives at the entry, its body gone; with nobody else alive it is
        /// back in that same tick and leads. b and c, rejoining later, walk to it.
        /// </summary>
        [Test]
        public void WipedGroup_Rejoin_FirstBackLeadsAtOnce()
        {
            using var sim = new SimTestWorld();
            var config = sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = 5;
            sim.SetSingleton(config);
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            var group = sim.CreateGroup(a, b, c);
            sim.SendGroup(group, "arena");
            sim.Teleport(b, new float2(8.5f, 8.5f));
            sim.Teleport(c, new float2(7.5f, 8.5f));
            Kill(sim, a);
            sim.Tick(2);
            sim.RequestDamage(b, 100000);
            sim.RequestDamage(c, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")), "precondition: the wiped group lies there");
            var body = sim.EntityManager.GetComponentData<Fallen>(a).Body;

            // a fell 4 ticks before this request is handled, b and c 1.
            sim.Rejoin(group);
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo("No fallen member is ready to rejoin yet."));

            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.EntityManager.Exists(body), Is.False, "a's body is gone");
            Assert.That(math.distance(sim.LocalPosition(a), new float2(1.5f, 1.5f)), Is.LessThan(0.01f), "a arrives at the entry");
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(b) && sim.EntityManager.IsComponentEnabled<Fallen>(c), Is.True, "b and c fell too recently");
            Assert.That(IsRejoining(sim, a), Is.False, "nobody else is alive: a is back in the very tick it arrives");
            sim.AssertNoBodyLeaks();

            sim.Tick();

            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(a), Is.False, "a leads and stands");

            sim.Tick(2);
            sim.Teleport(a, new float2(8.5f, 8.5f));
            sim.Rejoin(group);
            var leaderPosition = Position(sim, a);
            sim.Tick();

            Assert.That(IsRejoining(sim, b), Is.True, "b is far from a");
            Assert.That(MoveTarget(sim, b), Is.EqualTo(leaderPosition), "b walks to a, the leader");
            sim.AssertNoBodyLeaks();
        }

        [Test]
        public void Rejoined_Manual_FollowsOrders_TagClearedOnArrival()
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var group = sim.CreateGroup(a, b);
            sim.SetControlMode(a, ControlMode.Manual);
            sim.Observe(group);
            sim.SendGroup(group, "arena");
            sim.Teleport(b, new float2(8.5f, 8.5f));
            Kill(sim, a);
            sim.Rejoin(group);
            var start = sim.LocalPosition(a);

            sim.Tick(5);

            Assert.That(IsRejoining(sim, a), Is.True, "a is on its way");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(a), Is.False, "with no order, a stands");
            Assert.That(math.distance(sim.LocalPosition(a), start), Is.LessThan(0.05f));

            sim.OrderManualMove(a, new float2(7.5f, 7.5f));
            TickUntilBack(sim, a, b);
        }

        [Test]
        public void SameSeed_SameDecisions_WithRejoins()
        {
            var (hash, sawRejoining) = RunWithRejoins();

            Assert.That(sawRejoining, Is.True, "precondition: a member was on its way");
            Assert.That(RunWithRejoins().Hash, Is.EqualTo(hash));
        }

        private (ulong Hash, bool SawRejoining) RunWithRejoins()
        {
            using var sim = new SimTestWorld(seed: 7);
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            var group = sim.CreateGroup(a, b, c);
            sim.SendGroup(group, "field");
            for (int i = 0; i < 6; i++)
            {
                sim.SpawnEnemy("rat", "field", new float2(6.5f + i, 8.5f + (i % 3)));
            }

            sim.Tick(20);
            sim.RequestDamage(a, 100000);
            sim.RequestDamage(b, 100000);
            sim.Tick();
            sim.Rejoin(group);
            bool sawRejoining = false;
            for (int i = 0; i < 300; i++)
            {
                sawRejoining |= IsRejoining(sim, a) || IsRejoining(sim, b);
                sim.Tick();
            }

            return (new SimStateHasher().Hash(sim), sawRejoining);
        }

        /// <summary>The (A, B) on-their-way flags after the tick that measures them; hires B first when asked.</summary>
        private (bool A, bool B) TwoRejoined(bool hireBFirst)
        {
            using var sim = new SimTestWorld();
            var first = sim.Hire(hireBFirst ? "b" : "a", "warrior");
            var second = sim.Hire(hireBFirst ? "a" : "b", "warrior");
            var a = hireBFirst ? second : first;
            var b = hireBFirst ? first : second;
            var c = sim.Hire("c", "warrior");
            var group = sim.CreateGroup(a, b, c);
            sim.SendGroup(group, "arena");
            sim.Teleport(c, new float2(8.5f, 8.5f));
            sim.RequestDamage(a, 100000);
            sim.RequestDamage(b, 100000);
            sim.Tick();
            sim.Rejoin(group);
            Assert.That(IsRejoining(sim, a) && IsRejoining(sim, b), Is.True, "precondition: both on their way");
            sim.Teleport(c, new float2(8.5f, 8.5f));
            sim.Teleport(a, new float2(8.5f, 5.5f));
            sim.Teleport(b, new float2(8.5f, 1.5f));
            Assert.That(EdgeDistance(sim, a, c), Is.LessThanOrEqualTo(RegroupDistance(sim)), "precondition");
            Assert.That(EdgeDistance(sim, b, a), Is.LessThanOrEqualTo(RegroupDistance(sim)), "precondition");
            Assert.That(EdgeDistance(sim, b, c), Is.GreaterThan(RegroupDistance(sim)), "precondition");

            sim.Tick();

            return (IsRejoining(sim, a), IsRejoining(sim, b));
        }

        /// <summary>
        /// Group [a, b, c] in the arena, b and c in the far corner; a dies and rejoins at the entry, far from b. Returns
        /// after the Rejoin tick.
        /// </summary>
        private (Entity A, Entity B, Entity C) RejoinFirstOfThree(SimTestWorld sim)
        {
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            var group = sim.CreateGroup(a, b, c);
            sim.SendGroup(group, "arena");
            sim.Teleport(b, new float2(8.5f, 8.5f));
            sim.Teleport(c, new float2(7.5f, 8.5f));
            Kill(sim, a);
            sim.Rejoin(group);
            return (a, b, c);
        }

        /// <summary>
        /// Ticks until the character is back with its group, checking each tick that it comes back exactly when the tick
        /// starts with it within RegroupDistance of the leader (edge distance).
        /// </summary>
        private void TickUntilBack(SimTestWorld sim, Entity character, Entity leader)
        {
            for (int i = 0; i < MaxWalkTicks && IsRejoining(sim, character); i++)
            {
                float distance = EdgeDistance(sim, character, leader);
                sim.Tick();
                Assert.That(!IsRejoining(sim, character), Is.EqualTo(distance <= RegroupDistance(sim)), $"back exactly once within RegroupDistance (edge distance {distance})");
            }

            Assert.That(IsRejoining(sim, character), Is.False, "it reached its group");
        }

        private void Kill(SimTestWorld sim, Entity unit)
        {
            sim.RequestDamage(unit, 100000);
            sim.Tick();
        }

        private bool IsRejoining(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.IsComponentEnabled<Rejoining>(character);
        }

        private Entity GroupOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(character).Group;
        }

        private float RegroupDistance(SimTestWorld sim)
        {
            return sim.GetSingleton<DecisionRules>().RegroupDistance;
        }

        private float EdgeDistance(SimTestWorld sim, Entity unit, Entity other)
        {
            return Body(sim, unit).EdgeDistanceTo(Body(sim, other));
        }

        private UnitBody Body(SimTestWorld sim, Entity unit)
        {
            return new UnitBody(Position(sim, unit), sim.EntityManager.GetComponentData<BodyRadius>(unit).Value);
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
