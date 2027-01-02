using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.Units
{
    public sealed class UnitFactoryTests
    {
        private const int LocationIndex = 3;

        [Test]
        public void UnitFactory_AddsTheSameComponents_ToAnEnemy()
        {
            using var world = new World("UnitFactory");
            var entities = world.EntityManager;
            var content = new ContentBlobBuilder().Build(new TestContent().Create());
            var collider = SphereCollider.Create(new SphereGeometry { Radius = 0.4f });
            try
            {
                ref var rat = ref content.Value.Enemies[content.Value.FindEnemy(new ContentId("rat"))];
                var position = new float2(4.5f, 7.5f);
                var commands = new EntityCommandBuffer(Allocator.Temp);
                var rules = new TestConfig().CreateStatRules();
                new UnitFactory(commands).CreateEnemy(ref rat, rules, LocationIndex, 2, position, 42, collider);
                commands.Playback(entities);
                commands.Dispose();

                using var query = entities.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>());
                var enemy = query.GetSingletonEntity();

                AssertTypes(entities, enemy, UnitTypes().Concat(new[]
                {
                    typeof(PersistentId), typeof(EnemyUnit), typeof(BaseStats), typeof(FinalStats), typeof(StatModifier), typeof(StatsDirty), typeof(SkillCooldown), typeof(EnemyTarget), typeof(LastAttacker), typeof(LedOut),
                }));
                Assert.That(entities.GetComponentData<PersistentId>(enemy).Value, Is.EqualTo(42UL));
                Assert.That(entities.GetComponentData<EnemyUnit>(enemy), Is.EqualTo(new EnemyUnit { DefinitionId = rat.Id, SpawnSlotIndex = 2 }));
                Assert.That(entities.GetComponentData<BaseStats>(enemy).Value, Is.EqualTo(rat.Stats));
                Assert.That(entities.GetComponentData<FinalStats>(enemy).Value, Is.EqualTo(rules.CalculateFinalStats(rat.Stats)));
                Assert.That(entities.GetBuffer<StatModifier>(enemy).Length, Is.EqualTo(0));
                Assert.That(entities.IsComponentEnabled<StatsDirty>(enemy), Is.True);
                Assert.That(entities.GetBuffer<SkillCooldown>(enemy).Length, Is.EqualTo(0));
                Assert.That(entities.GetComponentData<EnemyTarget>(enemy).Value, Is.EqualTo(Entity.Null));
                Assert.That(entities.GetComponentData<LastAttacker>(enemy).Unit, Is.EqualTo(Entity.Null));
                Assert.That(entities.IsComponentEnabled<LedOut>(enemy), Is.False);
                Assert.That(entities.GetComponentData<ChasedTarget>(enemy).Unit, Is.EqualTo(Entity.Null));
                Assert.That(entities.GetComponentData<ChosenStand>(enemy), Is.EqualTo(new ChosenStand()));
                AssertUnitValues(entities, enemy, position, position, TeamKind.Enemies, rat.BodyRadius, collider, PointReads.Hundredths(rat.Stats.MaxHp));
            }
            finally
            {
                collider.Dispose();
                content.Dispose();
            }
        }

        [Test]
        public void UnitFactory_AddsTheSameComponents_ToACharacter()
        {
            using var world = new World("UnitFactory");
            var entities = world.EntityManager;
            var collider = SphereCollider.Create(new SphereGeometry { Radius = 0.4f });
            try
            {
                var character = entities.CreateEntity();
                var position = new float2(2.5f, 1.5f);
                var home = new float2(2f, 2f);
                var commands = new EntityCommandBuffer(Allocator.Temp);
                new UnitFactory(commands).AddUnitComponents(character, LocationIndex, position, home, TeamKind.Players, 0.4f, collider, 55, 30);
                commands.Playback(entities);
                commands.Dispose();

                AssertTypes(entities, character, UnitTypes().Concat(new[] { typeof(ManualOrder), typeof(DroppedTarget), typeof(Mana), typeof(Charge), typeof(AwayShot), typeof(LastBlow) }));
                Assert.That(entities.IsComponentEnabled<Charge>(character), Is.False);
                Assert.That(entities.GetComponentData<Mana>(character), Is.EqualTo(new Mana { Current = 30 }), "full");
                Assert.That(entities.GetComponentData<ManualOrder>(character), Is.EqualTo(new ManualOrder()));
                Assert.That(entities.GetComponentData<ChosenStand>(character), Is.EqualTo(new ChosenStand()));
                Assert.That(entities.GetComponentData<DroppedTarget>(character).Entries.Length, Is.EqualTo(0));
                Assert.That(entities.GetBuffer<AwayShot>(character).Length, Is.EqualTo(0));
                Assert.That(entities.GetComponentData<LastBlow>(character).Tick, Is.Zero);
                AssertUnitValues(entities, character, position, home, TeamKind.Players, 0.4f, collider, 55);
            }
            finally
            {
                collider.Dispose();
            }
        }

        /// <summary>Only an enemy whose kind has a charge among its skills gets the state of one: in every enemy's chunk it would cost room.</summary>
        [TestCase(BoarContent.Boar, true)]
        [TestCase("rat_king", false)]
        public void Enemy_HasACharge_OnlyWithASkillForIt(string key, bool canCharge)
        {
            using var world = new World("UnitFactory");
            var entities = world.EntityManager;
            var content = new ContentBlobBuilder().Build(new BoarContent().Add(new TestContent().Create()));
            var collider = SphereCollider.Create(new SphereGeometry { Radius = 0.4f });
            try
            {
                ref var kind = ref content.Value.Enemies[content.Value.FindEnemy(new ContentId(key))];
                var commands = new EntityCommandBuffer(Allocator.Temp);
                new UnitFactory(commands).CreateEnemy(ref kind, new TestConfig().CreateStatRules(), LocationIndex, 2, float2.zero, 42, collider);
                commands.Playback(entities);
                commands.Dispose();

                using var query = entities.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>());
                var enemy = query.GetSingletonEntity();
                Assert.That(entities.HasComponent<Charge>(enemy), Is.EqualTo(canCharge));
                Assert.That(canCharge && entities.IsComponentEnabled<Charge>(enemy), Is.False);
            }
            finally
            {
                collider.Dispose();
                content.Dispose();
            }
        }

        /// <summary>The same for an enemy that calls others.</summary>
        [TestCase(PackContent.Leader, true)]
        [TestCase(PackContent.Wolf, false)]
        public void Enemy_CountsItsCalls_OnlyWithASkillForIt(string key, bool canSummon)
        {
            using var sim = new SimTestWorld(new PackContent().Add(new TestContent().Create()), decisions: false, ticks: 1);

            var enemy = sim.SpawnEnemy(key, "arena", new float2(5.5f, 5.5f));

            Assert.That(sim.EntityManager.HasComponent<SummonState>(enemy), Is.EqualTo(canSummon));
        }

        /// <summary>The team decides who has mana and regenerates, not the maximum it is given; an enemy's charge comes from its kind.</summary>
        [Test]
        public void Enemy_HasNoManaNorCharge()
        {
            using var world = new World("UnitFactory");
            var entities = world.EntityManager;
            var collider = SphereCollider.Create(new SphereGeometry { Radius = 0.4f });
            try
            {
                var enemy = entities.CreateEntity();
                var commands = new EntityCommandBuffer(Allocator.Temp);
                new UnitFactory(commands).AddUnitComponents(enemy, LocationIndex, float2.zero, float2.zero, TeamKind.Enemies, 0.4f, collider, 55, 30);
                commands.Playback(entities);
                commands.Dispose();

                Assert.That(entities.HasComponent<Mana>(enemy), Is.False);
                Assert.That(entities.HasComponent<Charge>(enemy), Is.False);
            }
            finally
            {
                collider.Dispose();
            }
        }

        [Test]
        public void UnitFactory_RemovesEveryUnitComponent()
        {
            using var world = new World("UnitFactory");
            var entities = world.EntityManager;
            var collider = SphereCollider.Create(new SphereGeometry { Radius = 0.4f });
            try
            {
                var character = entities.CreateEntity(typeof(PersistentId));
                var commands = new EntityCommandBuffer(Allocator.Temp);
                var units = new UnitFactory(commands);
                units.AddUnitComponents(character, LocationIndex, float2.zero, float2.zero, TeamKind.Players, 0.4f, collider, 55, 30);
                units.RemoveUnitComponents(character);
                commands.Playback(entities);
                commands.Dispose();

                AssertTypes(entities, character, new[] { typeof(Simulate), typeof(PersistentId) });
            }
            finally
            {
                collider.Dispose();
            }
        }

        private Type[] UnitTypes()
        {
            return new[]
            {
                typeof(Simulate),
                typeof(LocationId), typeof(LocalTransform), typeof(PhysicsCollider), typeof(PhysicsVelocity), typeof(PhysicsMass),
                typeof(PhysicsDamping), typeof(PhysicsGravityFactor), typeof(PhysicsWorldIndex), typeof(Team), typeof(BodyRadius),
                typeof(HomePosition), typeof(Health), typeof(LastDamagedBy), typeof(Dead), typeof(MoveIntent), typeof(PathState),
                typeof(PathWaypoint), typeof(ActionIntent), typeof(ActiveEffect), typeof(LastSkillResult), typeof(Swing), typeof(Stunned),
                typeof(Push), typeof(ChasedTarget), typeof(ChosenStand),
            };
        }

        private void AssertTypes(EntityManager entities, Entity entity, IEnumerable<Type> expected)
        {
            using var types = entities.GetComponentTypes(entity);
            var actual = types.Select(type => type.GetManagedType().FullName).OrderBy(name => name).ToArray();
            Assert.That(actual, Is.EqualTo(expected.Select(type => type.FullName).OrderBy(name => name).ToArray()));
        }

        private void AssertUnitValues(EntityManager entities, Entity unit, float2 position, float2 home, TeamKind team, float bodyRadius, BlobAssetReference<Collider> collider, int maxHp)
        {
            Assert.That(entities.GetSharedComponent<LocationId>(unit).Index, Is.EqualTo(LocationIndex));
            Assert.That(entities.GetComponentData<LocalTransform>(unit), Is.EqualTo(LocalTransform.FromPosition(new float3(position, 0f))));
            Assert.That(entities.GetComponentData<PhysicsCollider>(unit).Value == collider, Is.True);
            Assert.That(entities.GetComponentData<PhysicsVelocity>(unit), Is.EqualTo(new PhysicsVelocity()));
            var mass = PhysicsMass.CreateDynamic(collider.Value.MassProperties, 1f);
            mass.InverseInertia = float3.zero;
            Assert.That(entities.GetComponentData<PhysicsMass>(unit), Is.EqualTo(mass));
            Assert.That(entities.GetComponentData<PhysicsDamping>(unit), Is.EqualTo(new PhysicsDamping { Linear = 0f, Angular = 0f }));
            Assert.That(entities.GetComponentData<PhysicsGravityFactor>(unit).Value, Is.EqualTo(0f));
            Assert.That(entities.GetSharedComponent<PhysicsWorldIndex>(unit).Value, Is.EqualTo(0));
            Assert.That(entities.GetComponentData<Team>(unit).Value, Is.EqualTo(team));
            Assert.That(entities.GetComponentData<BodyRadius>(unit).Value, Is.EqualTo(bodyRadius));
            Assert.That(entities.GetComponentData<HomePosition>(unit).Value, Is.EqualTo(home));
            Assert.That(entities.GetComponentData<Health>(unit).Current, Is.EqualTo(maxHp));
            Assert.That(entities.GetComponentData<LastDamagedBy>(unit).Source, Is.EqualTo(Entity.Null));
            Assert.That(entities.IsComponentEnabled<Dead>(unit), Is.False);
            Assert.That(entities.IsComponentEnabled<MoveIntent>(unit), Is.False);
            Assert.That(entities.GetComponentData<MoveIntent>(unit), Is.EqualTo(new MoveIntent()));
            Assert.That(entities.GetComponentData<PathState>(unit), Is.EqualTo(new PathState()));
            Assert.That(entities.GetBuffer<PathWaypoint>(unit).Length, Is.EqualTo(0));
            Assert.That(entities.IsComponentEnabled<ActionIntent>(unit), Is.False);
            Assert.That(entities.GetComponentData<ActionIntent>(unit), Is.EqualTo(new ActionIntent()));
            Assert.That(entities.GetBuffer<ActiveEffect>(unit).Length, Is.EqualTo(0));
            Assert.That(entities.GetComponentData<LastSkillResult>(unit), Is.EqualTo(new LastSkillResult()));
            Assert.That(entities.IsComponentEnabled<Swing>(unit), Is.False);
            Assert.That(entities.IsComponentEnabled<Stunned>(unit), Is.False);
            Assert.That(entities.IsComponentEnabled<Push>(unit), Is.False);
            Assert.That(entities.GetComponentData<Swing>(unit), Is.EqualTo(new Swing()));
        }
    }
}
