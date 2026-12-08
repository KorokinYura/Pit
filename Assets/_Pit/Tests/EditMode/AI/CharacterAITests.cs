using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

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
