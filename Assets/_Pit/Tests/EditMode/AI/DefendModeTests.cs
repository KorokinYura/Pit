using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// The defend target mode, the default: attackers of the group first, members other than the leader fight around it
    /// and walk back to it when idle. Bodies are 0.3 in radius; the warrior's slash reaches 0.5.
    /// </summary>
    public sealed class DefendModeTests
    {
        private const float SmallRadius = 3f;

        [Test]
        public void Defend_AttackerOfAGroupmateFirst_OverANearerIdleEnemy()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            var leader = sim.Hire("leader", "warrior");
            var member = sim.Hire("member", "warrior");
            sim.SendGroup(sim.CreateGroup(leader, member), "arena");
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(3.5f, 1.5f));
            var idle = sim.SpawnEnemy("rat", "arena", new float2(3.5f, 4.5f));
            var attacker = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 6.5f));
            sim.EntityManager.SetComponentData(attacker, new EnemyTarget { Value = leader });

            sim.Tick();

            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, attacker)), "the member goes for the leader's attacker");
            Assert.That(MoveTarget(sim, leader), Is.EqualTo(Position(sim, attacker)), "and so does the leader");
            Assert.That(sim.EntityManager.GetComponentData<Health>(idle).Current, Is.EqualTo(30));
        }

        [Test]
        public void Defend_EnemyFarFromLeader_Skipped()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            SetRegroup(sim, 1f, 0.5f);
            var (leader, member) = Pair(sim, SmallRadius);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(5.5f, 1.5f));
            // 2.4 from the member's edge (within its search distance), 6.4 from the leader's: beyond 3 + 1.
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 1.5f));

            sim.Tick();

            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, leader)), "idle, it walks back to the leader");
            Assert.That(MoveTarget(sim, member), Is.Not.EqualTo(Position(sim, rat)));
        }

        [Test]
        public void Defend_EnemyInOwnAttackRange_AlwaysCandidate()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            SetRegroup(sim, 1f, 0.5f);
            var (leader, member) = Pair(sim, SmallRadius);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(5.5f, 1.5f));
            // 0.4 from the member's edge (within its slash), 4.4 from the leader's: beyond 3 + 1.
            var rat = sim.SpawnEnemy("rat", "arena", new float2(6.5f, 1.5f));

            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<ActionIntent>(member).Target, Is.EqualTo(rat), "it fights back in melee");
        }

        [Test]
        public void Defend_IdleFarFromLeader_WalksToLeader_StopsAtStopDistance()
        {
            using var sim = new SimTestWorld();
            SetRegroup(sim, 4f, 2f);
            var (leader, member) = Pair(sim, SmallRadius);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(8.5f, 8.5f));

            sim.Tick();
            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, leader)));
            sim.Tick(100);

            float edgeDistance = math.distance(Position(sim, member), Position(sim, leader)) - 0.6f;
            Assert.That(edgeDistance, Is.InRange(1.8f, 2.05f), "stops at RegroupStopDistance");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(member), Is.False, "and stands");
        }

        [Test]
        public void Defend_IdleWithinRegroupDistance_Stands()
        {
            using var sim = new SimTestWorld();
            SetRegroup(sim, 4f, 2f);
            var (leader, member) = Pair(sim, SmallRadius);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            // Edge distance 2.9: beyond the stop distance, within the regroup distance.
            sim.Teleport(member, new float2(5f, 1.5f));
            var start = sim.LocalPosition(member);

            sim.Tick(10);

            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(member), Is.False);
            Assert.That(math.distance(sim.LocalPosition(member), start), Is.LessThan(0.05f));
        }

        /// <summary>
        /// 30 rats around a group of three in the field, two of its members starting among them: at every decision, each member's picked target is within its
        /// search distance + RegroupDistance of the leader, or within its own attack range (the leader picks freely).
        /// </summary>
        [Test]
        public void Defend_DenseZone_PickedTargetsNearLeader()
        {
            using var sim = new SimTestWorld();
            var rules = SetRegroup(sim, 1f, 0.5f);
            var members = new[] { sim.Hire("a", "warrior"), sim.Hire("b", "warrior"), sim.Hire("c", "warrior") };
            foreach (var member in members)
            {
                sim.SetSearchRadius(member, SmallRadius);
            }

            sim.SendGroup(sim.CreateGroup(members), "field");
            // The leader stays at the entry; the others start among the rats, far from it.
            sim.Teleport(members[1], new float2(11.6f, 5.4f));
            sim.Teleport(members[2], new float2(2.35f, 12.6f));
            for (int i = 0; i < 30; i++)
            {
                sim.SpawnEnemy("rat", "field", new float2(1.5f + (i % 6) * 1.7f, 4.5f + (i / 6) * 1.7f));
            }

            int checkedPicks = 0;
            int memberPicks = 0;
            for (int tick = 0; tick < 150; tick++)
            {
                var leader = FirstLiving(sim, members);
                if (leader == Entity.Null)
                {
                    break;
                }

                var enemies = EnemyPositions(sim);
                var leaderPosition = Position(sim, leader);
                foreach (var member in members)
                {
                    if (sim.EntityManager.HasComponent<ActionIntent>(member))
                    {
                        sim.EntityManager.SetComponentData(member, new ActionIntent());
                    }
                }

                var positions = new Dictionary<Entity, float2>();
                foreach (var member in members)
                {
                    if (sim.EntityManager.HasComponent<LocalTransform>(member))
                    {
                        positions[member] = Position(sim, member);
                    }
                }

                sim.Tick();
                foreach (var member in members)
                {
                    if (!positions.TryGetValue(member, out var position) || !sim.EntityManager.HasComponent<LocalTransform>(member))
                    {
                        continue;
                    }

                    var picked = Picked(sim, member, enemies);
                    if (picked == null)
                    {
                        continue;
                    }

                    checkedPicks++;
                    if (member == leader)
                    {
                        continue;
                    }

                    memberPicks++;
                    float fromLeader = math.distance(leaderPosition, picked.Value) - 0.6f;
                    float fromMember = math.distance(position, picked.Value) - 0.6f;
                    Assert.That(fromLeader <= SmallRadius + rules.RegroupDistance + 1e-4f || fromMember <= 0.5f + 1e-4f, Is.True, $"tick {tick}: a target {fromLeader} from the leader, {fromMember} from the member");
                }
            }

            Assert.That(memberPicks, Is.GreaterThan(0), $"precondition: members other than the leader picked targets ({checkedPicks} picks in all)");
        }

        [Test]
        public void Defend_AttackerFarther_StillBlocksLootByNearest()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            Assert.That(sim.GetSingleton<SimConfig>().LootSafeRadius, Is.EqualTo(5f), "precondition");
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.Teleport(hero, new float2(1.5f, 1.5f));
            // Edge distance 4.0: within LootSafeRadius, idle.
            sim.SpawnEnemy("rat", "arena", new float2(6.1f, 1.5f));
            // Edge distance 6.4: beyond LootSafeRadius, attacking the hero.
            var attacker = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 8.5f));
            sim.EntityManager.SetComponentData(attacker, new EnemyTarget { Value = hero });
            var tail = sim.DropItem("rat_tail", 1, "arena", new float2(2.5f, 2.5f));

            sim.Tick();

            Assert.That(sim.EntityManager.Exists(tail), Is.True);
            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, attacker)), "no pickup: the nearer idle rat is within LootSafeRadius");
        }

        [Test]
        public void Defend_Rejoined_WalksToLeader()
        {
            using var sim = new SimTestWorld();
            SetRegroup(sim, 4f, 2f);
            var (leader, member) = Pair(sim, SmallRadius);
            var group = sim.EntityManager.GetComponentData<GroupMember>(leader).Group;
            sim.RequestDamage(member, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(member), Is.True, "precondition: the member fell");
            sim.Teleport(leader, new float2(8.5f, 8.5f));

            sim.Rejoin(group);
            sim.Tick();

            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(member), Is.True, "precondition: it is back");
            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, leader)));
        }

        /// <summary>
        /// The first member is the leader again as soon as it rejoins: it appears at the entry and the member that led
        /// meanwhile, idle and beyond RegroupDistance of it, walks back to it.
        /// </summary>
        [Test]
        public void Defend_FirstMemberRejoins_LeadsAtOnce_IdleMembersWalkBack()
        {
            using var sim = new SimTestWorld();
            SetRegroup(sim, 4f, 2f);
            var (leader, member) = Pair(sim, SmallRadius);
            var group = sim.EntityManager.GetComponentData<GroupMember>(leader).Group;
            sim.RequestDamage(leader, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(leader), Is.True, "precondition: the first member fell");
            sim.Teleport(member, new float2(8.5f, 8.5f));

            sim.Rejoin(group);
            sim.Tick();

            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(leader), Is.True, "precondition: it is back");
            float edgeDistance = math.distance(Position(sim, member), Position(sim, leader)) - 0.6f;
            Assert.That(edgeDistance, Is.GreaterThan(4f), "precondition: the member stands beyond RegroupDistance of the entry");
            Assert.That(MoveTarget(sim, member), Is.EqualTo(Position(sim, leader)), "the member walks back to the rejoined first member");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(leader), Is.False, "the first member leads: it stands at the entry");
        }

        [Test]
        public void EnemyTarget_WrittenEachTick_NullWithoutTarget()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<CharacterDecisionSystem>();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "arena");
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));

            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "the hero is beyond its aggro range");

            sim.Teleport(rat, new float2(4f, 1.5f));
            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero));

            sim.Recall(group);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(rat), Is.True, "precondition: it walks home");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
        }

        /// <summary>Two groups in the field with the same seed and the same requests end in the same state.</summary>
        [Test]
        public void SameSeed_SameDecisions()
        {
            Assert.That(RunTwoGroups(), Is.EqualTo(RunTwoGroups()));
        }

        private ulong RunTwoGroups()
        {
            using var sim = new SimTestWorld(seed: 7);
            SetRegroup(sim, 2f, 1f);
            var first = sim.CreateGroup(sim.Hire("a", "warrior"), sim.Hire("b", "warrior"));
            var second = sim.CreateGroup(sim.Hire("c", "warrior"), sim.Hire("d", "warrior"));
            sim.SendGroup(first, "field");
            sim.SendGroup(second, "field");
            for (int i = 0; i < 8; i++)
            {
                sim.SpawnEnemy("rat", "field", new float2(4.5f + i, 6.5f + (i % 3)));
            }

            sim.Tick(300);
            return new SimStateHasher().Hash(sim);
        }

        /// <summary>A leader and a member with this search distance, sent to the arena.</summary>
        private (Entity Leader, Entity Member) Pair(SimTestWorld sim, float searchRadius)
        {
            var leader = sim.Hire("leader", "warrior");
            var member = sim.Hire("member", "warrior");
            sim.SetSearchRadius(leader, searchRadius);
            sim.SetSearchRadius(member, searchRadius);
            sim.SendGroup(sim.CreateGroup(leader, member), "arena");
            return (leader, member);
        }

        private DecisionRules SetRegroup(SimTestWorld sim, float distance, float stopDistance)
        {
            var rules = sim.GetSingleton<DecisionRules>();
            rules.RegroupDistance = distance;
            rules.RegroupStopDistance = stopDistance;
            sim.SetSingleton(rules);
            return rules;
        }

        private Entity FirstLiving(SimTestWorld sim, Entity[] members)
        {
            foreach (var member in members)
            {
                if (sim.EntityManager.HasComponent<LocalTransform>(member) && !sim.EntityManager.IsComponentEnabled<Dead>(member))
                {
                    return member;
                }
            }

            return Entity.Null;
        }

        private Dictionary<Entity, float2> EnemyPositions(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<LocalTransform>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            var positions = new Dictionary<Entity, float2>();
            foreach (var enemy in enemies)
            {
                if (!sim.EntityManager.IsComponentEnabled<Dead>(enemy))
                {
                    positions[enemy] = Position(sim, enemy);
                }
            }

            return positions;
        }

        /// <summary>
        /// The position the member's pick stood at when it decided: its attack's target, or the enemy whose position its
        /// move intent heads for; null when it picked no enemy (it stood, regrouped or waited on a cooldown).
        /// </summary>
        private float2? Picked(SimTestWorld sim, Entity member, Dictionary<Entity, float2> enemies)
        {
            var attacked = sim.EntityManager.GetComponentData<ActionIntent>(member).Target;
            if (attacked != Entity.Null && enemies.TryGetValue(attacked, out var attackedPosition))
            {
                return attackedPosition;
            }

            if (!sim.EntityManager.IsComponentEnabled<MoveIntent>(member))
            {
                return null;
            }

            var target = sim.EntityManager.GetComponentData<MoveIntent>(member).TargetPosition;
            foreach (var position in enemies.Values)
            {
                if (position.Equals(target))
                {
                    return position;
                }
            }

            return null;
        }

        private Entity TargetOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value;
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
