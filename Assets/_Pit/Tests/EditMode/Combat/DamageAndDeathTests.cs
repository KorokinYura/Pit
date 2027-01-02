using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.Combat
{
    public sealed class DamageAndDeathTests
    {
        [Test]
        public void Damage_ReducesHealthAndRecordsSource()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 30);
            var source = sim.Hire("source", "warrior");
            sim.RequestDamage(hero, 12, source: source);

            sim.Tick();

            Assert.That(sim.EntityManager.HealthOf(hero), Is.EqualTo(18));
            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source, Is.EqualTo(source));
            Assert.That(sim.CountEntitiesWith<DamageRequest>(), Is.EqualTo(0));
        }

        [Test]
        public void Damage_NeverBelowZero()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 30);
            sim.RequestDamage(hero, 50, source: Entity.Null);

            sim.Tick();

            Assert.That(sim.EntityManager.HealthOf(hero), Is.EqualTo(0));
        }

        [Test]
        public void ZeroDamage_KeepsLastSource()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 30);
            var source = sim.Hire("source", "warrior");
            sim.RequestDamage(hero, 5, source: source);
            sim.Tick();

            sim.RequestDamage(hero, 0, source: sim.Hire("other", "warrior"));
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source, Is.EqualTo(source));
        }

        [Test]
        public void LastSource_DoesNotDependOnRequestOrder()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 100);
            var first = sim.Hire("first", "warrior");
            var second = sim.Hire("second", "warrior");

            sim.RequestDamage(hero, 1, source: first);
            sim.RequestDamage(hero, 1, source: second);
            sim.Tick();
            var forward = sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source;

            sim.RequestDamage(hero, 1, source: second);
            sim.RequestDamage(hero, 1, source: first);
            sim.Tick();
            var backward = sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source;

            Assert.That(backward, Is.EqualTo(forward));
            Assert.That(sim.EntityManager.HealthOf(hero), Is.EqualTo(96));
        }

        [Test]
        public void Death_EnablesDeadEmitsEvent()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 5);
            var killer = sim.Hire("killer", "warrior");
            sim.OrderMove(hero, new float2(8.5f, 1.5f));
            sim.Tick(2);
            sim.RequestDamage(hero, 10, source: killer);

            sim.Tick();

            Assert.That(sim.EntityManager.IsComponentEnabled<Dead>(hero), Is.True);
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
            Assert.That(sim.EntityManager.IsComponentEnabled<ActionIntent>(hero), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<PhysicsVelocity>(hero).Linear, Is.EqualTo(float3.zero));

            var events = DiedEvents(sim);
            Assert.That(events.Length, Is.EqualTo(1));
            Assert.That(events[0].Victim, Is.EqualTo(hero));
            Assert.That(events[0].Killer, Is.EqualTo(killer));
            Assert.That(events[0].LocationIndex, Is.EqualTo(sim.EntityManager.GetComponentData<Location>(sim.GetLocation("arena")).Index));
            Assert.That(events[0].Position, Is.EqualTo(sim.EntityManager.GetComponentData<LocalTransform>(hero).Position.xy));
        }

        [Test]
        public void TwoLethalHitsInOneTick_OneDeath_KillingBlowCredited()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 5);
            var killer = sim.Hire("killer", "warrior");
            var late = sim.Hire("late", "warrior");

            // Requests run by source PersistentId: 'killer' hits first and kills, 'late' finds the target at 0.
            sim.RequestDamage(hero, 10, source: late);
            sim.RequestDamage(hero, 10, source: killer);
            sim.Tick();

            var events = DiedEvents(sim);
            Assert.That(events.Length, Is.EqualTo(1));
            Assert.That(events[0].Killer, Is.EqualTo(killer));
            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source, Is.EqualTo(killer));
        }

        [Test]
        public void SourcelessDamage_AppliedAfterDamageWithASource()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 5);
            var killer = sim.Hire("killer", "warrior");
            var destroyed = sim.EntityManager.CreateEntity();
            sim.EntityManager.DestroyEntity(destroyed);

            // Damage with no source (none, or a destroyed one) comes after every hit with a source, whatever its amount.
            sim.RequestDamage(hero, 10, source: Entity.Null);
            sim.RequestDamage(hero, 10, source: destroyed);
            sim.RequestDamage(hero, 10, source: killer);
            sim.Tick();

            var events = DiedEvents(sim);
            Assert.That(events.Length, Is.EqualTo(1));
            Assert.That(events[0].Killer, Is.EqualTo(killer));
            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source, Is.EqualTo(killer));
        }

        [Test]
        public void MissingTarget_SkippedAndRequestDestroyed()
        {
            using var sim = NewSim();
            var gone = sim.EntityManager.CreateEntity();
            sim.EntityManager.DestroyEntity(gone);
            sim.RequestDamage(gone, 10, source: Entity.Null);
            sim.RequestDamage(sim.EntityManager.CreateEntity(), 10, source: Entity.Null);

            sim.Tick();

            Assert.That(sim.CountEntitiesWith<DamageRequest>(), Is.EqualTo(0));
        }

        [Test]
        public void DeadUnit_IgnoresFurtherDamage()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 5);
            var killer = sim.Hire("killer", "warrior");
            sim.RequestDamage(hero, 10, source: killer);
            sim.Tick();

            sim.RequestDamage(hero, 10, source: sim.Hire("late", "warrior"));
            sim.Tick();

            Assert.That(sim.EntityManager.HealthOf(hero), Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source, Is.EqualTo(killer));
            Assert.That(DiedEvents(sim).Length, Is.EqualTo(0));
            Assert.That(sim.CountEntitiesWith<DamageRequest>(), Is.EqualTo(0));
        }

        /// <summary>
        /// A skill's magic part scales with the user's magic attack and is divided by the target's magic defense; its physical
        /// part keeps attack and defense, each part on its own (Plan 06 M2 Task 4).
        /// </summary>
        [Test]
        public void MagicSkill_UsesMagicAttackAndMagicDefense()
        {
            var content = new TestContent().Create();
            var warrior = content.Classes.Find(characterClass => characterClass.Key == "warrior");
            warrior.BaseStats.Attack = 12;
            warrior.BaseStats.MagicAttack = 30;
            var king = content.Enemies.Find(enemy => enemy.Key == "rat_king");
            king.Stats.Defense = 200;
            king.Stats.MagicDefense = 150;
            king.Stats.MaxHp = 1000;
            var spark = content.Skills.Find(skill => skill.Key == "spark");
            spark.DamagePercent = 0;
            spark.MagicDamagePercent = 100;
            content.Skills.Add(new SkillDefinition { Key = "hybrid_strike", Target = SkillTarget.Enemy, Range = 0.5f, CooldownTicks = 20, DamagePercent = 100, MagicDamagePercent = 50, Kind = SkillKind.Magic });
            using var sim = NewSim(content);
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            var target = sim.SpawnEnemy("rat_king", "arena", new float2(2.5f, 1.5f));

            Assert.That(HitFor(sim, hero, "spark", target), Is.EqualTo(20), "magic attack 30 * 100% against magic defense 150; attack and defense unused");
            Assert.That(HitFor(sim, hero, "hybrid_strike", target), Is.EqualTo(16), "12 * 100% against 200 + 30 * 50% against 150; with the defenses swapped 8 + 7.5");
        }

        /// <summary>Orders the skill, runs the tick it hits in and returns the damage dealt; then waits out its cooldown.</summary>
        private int HitFor(SimTestWorld sim, Entity user, string skillKey, Entity target)
        {
            int before = sim.EntityManager.HealthOf(target);
            sim.OrderSkill(user, skillKey, target);
            sim.Tick();
            int damage = before - sim.EntityManager.HealthOf(target);
            sim.Tick(100);
            return damage;
        }

        /// <summary>
        /// A test world without AI decisions and without death outcomes, so only the tests' requests act and a dead unit
        /// stays in place to be inspected.
        /// </summary>
        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            var sim = new SimTestWorld(content, decisions: false);
            try
            {
                sim.DisableSystem<CharacterDeathSystem>();
                sim.DisableSystem<EnemyDeathSystem>();
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        [Test]
        public void Blow_RemembersItsTick_DamageOverTimeDoesNot()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 30);
            Assert.That(LastBlowOf(sim, hero), Is.Zero, "never hurt");

            sim.RequestDamage(hero, 3, effectId: new ContentId("poison"));
            sim.Tick();
            Assert.That(sim.EntityManager.HealthOf(hero), Is.EqualTo(27), "precondition: the poison hurt");
            Assert.That(LastBlowOf(sim, hero), Is.Zero);

            sim.RequestDamage(hero, 3);
            sim.Tick();
            uint tick = sim.CurrentTick;
            Assert.That(LastBlowOf(sim, hero), Is.EqualTo(tick));

            sim.RequestDamage(hero, 3, effectId: new ContentId("poison"));
            sim.Tick();
            Assert.That(LastBlowOf(sim, hero), Is.EqualTo(tick));
        }

        /// <summary>A parried hit is the one request of 0 that counts: an event and a blow, and nothing lost; any other 0 is no hit.</summary>
        [Test]
        public void HitOfZero_OnlyAParriedOneTold([Values] bool isParried)
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 30);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));

            sim.RequestDamage(hero, 0, source: rat, isParried: isParried);
            sim.Tick();

            Assert.That(sim.Events<HitEvent>().Select(hit => (hit.Target, hit.Source, hit.Amount, hit.IsParried)), Is.EqualTo(isParried ? new[] { (hero, rat, 0, true) } : new (Entity, Entity, int, bool)[0]));
            Assert.That(LastBlowOf(sim, hero), Is.EqualTo(isParried ? sim.CurrentTick : 0));
            Assert.That((sim.EntityManager.HealthOf(hero), sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source), Is.EqualTo((30, Entity.Null)));
        }

        [Test]
        public void LastBlow_SentOutAgainOrRaised_None([Values] bool isFall)
        {
            // Deaths are handled, unlike in NewSim.
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero, sim.Hire("other", "warrior"));
            sim.SendGroup(group, "arena");
            sim.RequestDamage(hero, isFall ? 100000 : 1);
            sim.Tick();
            if (isFall)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition");
                sim.Queue(new ReviveRequest { Character = hero, Percent = 100 });
                sim.Tick(sim.GetSingleton<SimConfig>().RiseTicks + 1);
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False, "precondition: it got up");
            }
            else
            {
                Assert.That(LastBlowOf(sim, hero), Is.Not.Zero, "precondition");
                sim.Recall(group);
                sim.SendGroup(group, "arena");
            }

            Assert.That(LastBlowOf(sim, hero), Is.Zero);
        }

        private uint LastBlowOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<LastBlow>(character).Tick;
        }

        /// <summary>A warrior sent alone to the arena, with its health set.</summary>
        private Entity HeroInArena(SimTestWorld sim, int health)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.EntityManager.SetHealth(hero, health);
            return hero;
        }

        private UnitDiedEvent[] DiedEvents(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<UnitDiedEvent>());
            using var events = query.ToComponentDataArray<UnitDiedEvent>(Allocator.Temp);
            return events.ToArray();
        }
    }
}
