using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Movement;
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
    public sealed class CharacterAITests
    {
        [Test]
        public void AutoWarrior_KillsRat()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "field");
            var rat = Rat(sim);

            for (int tick = 0; tick < 600 && sim.EntityManager.Exists(rat); tick++)
            {
                sim.Tick();
            }

            // A dead enemy is removed in its death tick.
            Assert.That(sim.EntityManager.Exists(rat), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<Character>(hero).Xp, Is.GreaterThan(0));
        }

        [Test]
        public void GroupBuff_UsedWhenLooped()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));

            sim.Tick(2);

            Assert.That(HasEffect(sim, hero, "battle_cry_fx"), Is.True);
        }

        /// <summary>A looped Group buff is wanted while any living member of the group lacks it, not only the caster.</summary>
        [Test]
        public void GroupBuff_RecastWhenAMemberLacksIt()
        {
            using var sim = new SimTestWorld();
            var caster = sim.Hire("caster", "warrior");
            var member = sim.Hire("member", "warrior");
            // Only the caster has the buff on its bar.
            var memberBar = sim.EntityManager.GetBuffer<SkillBarSlot>(member);
            memberBar[0] = default;
            sim.DisableSystem<CharacterDecisionSystem>();
            sim.SendGroup(sim.CreateGroup(caster, member), "arena");
            sim.EntityManager.GetBuffer<ActiveEffect>(caster).Add(new ActiveEffect { EffectId = new ContentId("battle_cry_fx"), Source = caster, RemainingTicks = 100 });
            sim.EnableSystem<CharacterDecisionSystem>();

            sim.Tick();

            Assert.That(HasEffect(sim, member, "battle_cry_fx"), Is.True);
        }

        [Test]
        public void Manual_Observed_MoveCommandReachesPoint()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            TakeControl(sim, hero);

            sim.OrderManualMove(hero, new float2(1.5f, 6.5f));
            sim.Tick(30);

            Assert.That(math.distance(sim.LocalPosition(hero), new float2(1.5f, 6.5f)), Is.LessThan(0.15f));
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        [Test]
        public void Manual_AttackOrder_ChasesAndKills()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "field");
            TakeControl(sim, hero);
            var rat = sim.SpawnEnemy("rat", "field", new float2(1.5f, 6.5f));

            sim.OrderManualAttack(hero, rat);
            for (int tick = 0; tick < 200 && sim.EntityManager.Exists(rat); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(rat), Is.False, "the rat died and was removed");
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        [Test]
        public void Manual_NotObserved_BehavesAsAuto()
        {
            ulong auto = RunInField(ControlMode.Auto, observe: false);
            ulong manualElsewhere = RunInField(ControlMode.Manual, observe: false);
            ulong manualObserved = RunInField(ControlMode.Manual, observe: true);

            Assert.That(manualElsewhere, Is.EqualTo(auto));
            Assert.That(manualObserved, Is.Not.EqualTo(auto), "an observed manual hero without orders stands still");
        }

        [Test]
        public void ControlMode_Unknown_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("hero", "warrior");

            sim.SetControlMode(hero, (ControlMode)5);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo("Unknown control mode."));
            Assert.That(sim.EntityManager.GetComponentData<Control>(hero).Mode, Is.EqualTo(ControlMode.Auto));
        }

        [Test]
        public void ManualCommand_RejectedWhenNotObserved()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.SetControlMode(hero, ControlMode.Manual);
            var start = sim.LocalPosition(hero);

            sim.OrderManualMove(hero, new float2(1.5f, 6.5f));

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.None));
            sim.Tick(10);
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        [Test]
        public void SetControlMode_ResetsOrder()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            TakeControl(sim, hero);
            sim.OrderManualMove(hero, new float2(8.5f, 8.5f));

            sim.SetControlMode(hero, ControlMode.Auto);

            Assert.That(sim.EntityManager.GetComponentData<Control>(hero).Mode, Is.EqualTo(ControlMode.Auto));
            Assert.That(sim.EntityManager.GetComponentData<ManualOrder>(hero).Kind, Is.EqualTo(ManualOrderKind.None));
        }

        [Test]
        public void Manual_NoOrders_AttacksInRangeWithoutMoving()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "field");
            TakeControl(sim, hero);
            sim.Teleport(hero, new float2(11.5f, 10.5f));
            sim.Tick();
            var start = sim.LocalPosition(hero);
            var rat = Rat(sim);

            // Two hits (12 each) leave the 30 HP rat alive, so it can still be inspected.
            sim.Tick(15);

            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
            Assert.That(sim.EntityManager.GetComponentData<Health>(rat).Current, Is.LessThan(30));
        }

        [Test]
        public void UnreachableEnemy_UnitIdlesWithoutException()
        {
            using var sim = new SimTestWorld(FieldWithWalledInSpawn());
            var hero = Solo(sim, "field");
            var start = sim.LocalPosition(hero);
            Assert.That(sim.EntityManager.Exists(Rat(sim)), Is.True);

            Assert.DoesNotThrow(() => sim.Tick(300));
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        [Test]
        public void UnreachableEnemy_SkippedForReachableOne()
        {
            using var sim = new SimTestWorld(FieldWithWalledInSpawn());
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, "field");
            var reachable = sim.SpawnEnemy("rat", "field", new float2(1.5f, 15.5f));

            for (int tick = 0; tick < 200 && sim.EntityManager.Exists(reachable); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(reachable), Is.False, "the walled-in rat is nearer but unreachable");
        }

        /// <summary>
        /// A path search that fails (a budget of one cell closes only the start) drops the target: the next decision picks
        /// another enemy.
        /// </summary>
        [Test]
        public void Autobattle_PathFails_PicksAnotherEnemy()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, "arena");
            var near = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 5.5f));
            var far = sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);

            sim.Tick();
            var path = sim.EntityManager.GetComponentData<PathState>(hero);
            Assert.That(path.PathFailed, Is.True, "precondition: the path to the nearest rat failed");
            Assert.That(path.PlannedTarget, Is.EqualTo(Position(sim, near)), "precondition: it went for the nearest rat");
            // Back to the normal budget, so the walk to the next pick is found (a failed walk would end at once).
            sim.SetSearchBudget(budget);

            sim.Tick();

            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, far)), "the dropped rat is skipped");
        }

        [Test]
        public void Autobattle_DroppedTarget_NotPickedUntilRetryTicks()
        {
            using var sim = new SimTestWorld();
            int retryTicks = DropOnlyRat(sim, out var hero, out _);

            for (int tick = 1; tick < retryTicks; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, $"{tick} ticks after the drop, a path would be found now");
            }
        }

        [Test]
        public void Autobattle_DroppedTarget_PickedAgainAfterRetryTicks()
        {
            using var sim = new SimTestWorld();
            int retryTicks = DropOnlyRat(sim, out var hero, out var rat);

            sim.Tick(retryTicks);

            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, rat)), "picked again in the tick UnreachableRetryTicks after the drop");
        }

        /// <summary>
        /// Three unreachable rats (every search fails): each costs one failed search, then stays dropped, so over
        /// UnreachableRetryTicks ticks there are at most three, not one per tick.
        /// </summary>
        [Test]
        public void Autobattle_ThreeUnreachable_AtMostThreeFailedSearchesPerRetryTicks()
        {
            using var sim = new SimTestWorld();
            int retryTicks = SetRetryTicks(sim, 20);
            sim.DisableSystem<EnemyDecisionSystem>();
            Solo(sim, "arena");
            sim.SpawnEnemy("rat", "arena", new float2(1.5f, 4.5f));
            sim.SpawnEnemy("rat", "arena", new float2(5.5f, 1.5f));
            sim.SpawnEnemy("rat", "arena", new float2(1.5f, 6.5f));
            sim.SetSearchBudget(1);

            int failed = 0;
            for (int tick = 0; tick < retryTicks; tick++)
            {
                sim.Tick();
                failed += sim.LastPathSearches().FailedPaths;
            }

            Assert.That(failed, Is.EqualTo(3), "one failed search per rat, then each stays dropped");
        }

        /// <summary>Five rats dropped one after another: the fifth drop replaces the oldest, so the first rat is picked again.</summary>
        [Test]
        public void Autobattle_FifthDrop_ReplacesOldest()
        {
            using var sim = new SimTestWorld();
            SetRetryTicks(sim, 100);
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, "arena");
            // Nearest first: each is picked after the ones before it are dropped.
            var first = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 4.5f));
            sim.SpawnEnemy("rat", "arena", new float2(5.5f, 1.5f));
            sim.SpawnEnemy("rat", "arena", new float2(1.5f, 6.5f));
            sim.SpawnEnemy("rat", "arena", new float2(7.5f, 1.5f));
            var fifth = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 8.5f));
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);

            // Tick 1 fails toward the first rat; ticks 2 to 5 drop one rat each and fail toward the next.
            sim.Tick(5);
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PlannedTarget, Is.EqualTo(Position(sim, fifth)), "precondition: four rats dropped, the fifth failed");
            sim.SetSearchBudget(budget);

            sim.Tick();

            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, first)), "the fifth drop pushed out the first, the oldest");
        }

        /// <summary>A dropped rat that comes within basic attack range is still fought (it hits back in melee).</summary>
        [Test]
        public void Autobattle_DroppedTargetInReach_StillFought()
        {
            using var sim = new SimTestWorld();
            DropOnlyRat(sim, out var hero, out var rat, retryTicks: 100);
            for (int tick = 0; tick < 6; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False, "precondition: dropped, though a path would be found");
            }

            // 0.3 from the hero's edge: within the slash's 0.5.
            sim.Teleport(rat, sim.LocalPosition(hero) + new float2(0f, 0.9f));
            sim.Tick(10);

            Assert.That(sim.EntityManager.GetComponentData<Health>(rat).Current, Is.LessThan(30));
        }

        /// <summary>
        /// Only an enemy within RetargetDistance of the failed search's goal is dropped: a rat that moved farther from
        /// that point is picked again (and its new spot is searched for).
        /// </summary>
        [Test]
        public void Autobattle_EnemyFartherThanRetargetDistanceFromFailedGoal_NotDropped()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, "arena");
            var rat = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 5.5f));
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PathFailed, Is.True, "precondition: the path failed");
            sim.SetSearchBudget(budget);

            // 1.0 from the failed goal, beyond RetargetDistance (0.5).
            sim.Teleport(rat, new float2(2.5f, 5.5f));
            Assert.That(sim.GetSingleton<MovementRules>().RetargetDistance, Is.LessThan(1f), "precondition");
            sim.Tick();

            Assert.That(MoveTarget(sim, hero), Is.EqualTo(Position(sim, rat)), "not dropped: it goes for the rat's new spot");
        }

        private int SetRetryTicks(SimTestWorld sim, int retryTicks)
        {
            var rules = sim.GetSingleton<DecisionRules>();
            rules.UnreachableRetryTicks = retryTicks;
            sim.SetSingleton(rules);
            return retryTicks;
        }

        /// <summary>
        /// A lone hero in the arena whose path to the only rat failed, then decided once more (the drop tick); the search
        /// budget is back to normal, so a new search would find the path. Returns UnreachableRetryTicks.
        /// </summary>
        private int DropOnlyRat(SimTestWorld sim, out Entity hero, out Entity rat, int retryTicks = 10)
        {
            SetRetryTicks(sim, retryTicks);
            sim.DisableSystem<EnemyDecisionSystem>();
            hero = Solo(sim, "arena");
            rat = sim.SpawnEnemy("rat", "arena", new float2(1.5f, 5.5f));
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PathFailed, Is.True, "precondition: the path failed");
            sim.SetSearchBudget(budget);

            sim.Tick();
            return retryTicks;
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

        /// <summary>Test content whose field rat zone (its one cell (10, 10)) is enclosed by walls.</summary>
        private ContentDefinitions FieldWithWalledInSpawn()
        {
            var content = new TestContent().Create();
            var field = content.Locations.Find(l => l.Key == "field");
            for (int x = 9; x <= 11; x++)
            {
                for (int y = 9; y <= 11; y++)
                {
                    if (x != 10 || y != 10)
                    {
                        field.BlockedCells.Add(new int2(x, y));
                    }
                }
            }

            return content;
        }

        /// <summary>The hash after a lone warrior spent 500 ticks in the field with the given control.</summary>
        private ulong RunInField(ControlMode mode, bool observe)
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("hero", "warrior");
            sim.EntityManager.SetComponentData(hero, new Control { Mode = mode });
            var group = sim.CreateGroup(hero);
            sim.Observe(observe ? group : Entity.Null);
            sim.SendGroup(group, "field");
            sim.Tick(500);
            return new SimStateHasher().Hash(sim);
        }

        /// <summary>A warrior sent alone to the location on autobattle; it stands at the entry (1.5, 1.5).</summary>
        private Entity Solo(SimTestWorld sim, string locationKey)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), locationKey);
            return hero;
        }

        /// <summary>Manual control and observation of the hero's group, as the player taking over.</summary>
        private void TakeControl(SimTestWorld sim, Entity hero)
        {
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
        }

        private Entity Rat(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            var id = new ContentId("rat");
            return enemies.ToArray().Single(enemy => sim.EntityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId == id);
        }

        private bool HasEffect(SimTestWorld sim, Entity unit, string effectKey)
        {
            var id = new ContentId(effectKey);
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Any(effect => effect.EffectId == id);
        }
    }
}
