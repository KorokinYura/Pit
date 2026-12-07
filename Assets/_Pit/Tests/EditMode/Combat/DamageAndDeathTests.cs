using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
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
            RequestDamage(sim, hero, source, 12);

            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(18));
            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source, Is.EqualTo(source));
            Assert.That(sim.CountEntitiesWith<DamageRequest>(), Is.EqualTo(0));
        }

        [Test]
        public void Damage_NeverBelowZero()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 30);
            RequestDamage(sim, hero, Entity.Null, 50);

            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(0));
        }

        [Test]
        public void ZeroDamage_KeepsLastSource()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 30);
            var source = sim.Hire("source", "warrior");
            RequestDamage(sim, hero, source, 5);
            sim.Tick();

            RequestDamage(sim, hero, sim.Hire("other", "warrior"), 0);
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

            RequestDamage(sim, hero, first, 1);
            RequestDamage(sim, hero, second, 1);
            sim.Tick();
            var forward = sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source;

            RequestDamage(sim, hero, second, 1);
            RequestDamage(sim, hero, first, 1);
            sim.Tick();
            var backward = sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source;

            Assert.That(backward, Is.EqualTo(forward));
            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(96));
        }

        [Test]
        public void Death_EnablesDeadEmitsEvent()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 5);
            var killer = sim.Hire("killer", "warrior");
            sim.OrderMove(hero, new float2(8.5f, 1.5f));
            sim.Tick(2);
            RequestDamage(sim, hero, killer, 10);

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
            RequestDamage(sim, hero, late, 10);
            RequestDamage(sim, hero, killer, 10);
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
            RequestDamage(sim, hero, Entity.Null, 10);
            RequestDamage(sim, hero, destroyed, 10);
            RequestDamage(sim, hero, killer, 10);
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
            RequestDamage(sim, gone, Entity.Null, 10);
            RequestDamage(sim, sim.EntityManager.CreateEntity(), Entity.Null, 10);

            sim.Tick();

            Assert.That(sim.CountEntitiesWith<DamageRequest>(), Is.EqualTo(0));
        }

        [Test]
        public void DeadUnit_IgnoresFurtherDamage()
        {
            using var sim = NewSim();
            var hero = HeroInArena(sim, health: 5);
            var killer = sim.Hire("killer", "warrior");
            RequestDamage(sim, hero, killer, 10);
            sim.Tick();

            RequestDamage(sim, hero, sim.Hire("late", "warrior"), 10);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(hero).Source, Is.EqualTo(killer));
            Assert.That(DiedEvents(sim).Length, Is.EqualTo(0));
            Assert.That(sim.CountEntitiesWith<DamageRequest>(), Is.EqualTo(0));
        }

        /// <summary>
        /// A test world without AI decisions and without death outcomes, so only the tests' requests act and a dead unit
        /// stays in place to be inspected.
        /// </summary>
        private SimTestWorld NewSim()
        {
            var sim = new SimTestWorld();
            sim.DisableDecisions();
            sim.DisableSystem<CharacterDeathSystem>();
            sim.DisableSystem<EnemyDeathSystem>();
            return sim;
        }

        /// <summary>A warrior sent alone to the arena, with its health set.</summary>
        private Entity HeroInArena(SimTestWorld sim, int health)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.EntityManager.SetComponentData(hero, new Health { Current = health });
            return hero;
        }

        private void RequestDamage(SimTestWorld sim, Entity target, Entity source, int amount)
        {
            var request = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(request, new DamageRequest { Target = target, Source = source, Amount = amount });
        }

        private UnitDiedEvent[] DiedEvents(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<UnitDiedEvent>());
            using var events = query.ToComponentDataArray<UnitDiedEvent>(Allocator.Temp);
            return events.ToArray();
        }
    }
}
