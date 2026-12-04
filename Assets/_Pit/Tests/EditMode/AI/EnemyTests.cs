using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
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

namespace Pit.Tests.AI
{
    public sealed class EnemyTests
    {
        private readonly float2 _ratHome = new float2(10.5f, 10.5f);

        [Test]
        public void EnemySpawnsOnFirstTick()
        {
            using var sim = new SimTestWorld();
            sim.Tick();

            var rat = SingleEnemy(sim, "rat");
            Assert.That(math.distance(sim.LocalPosition(rat), _ratHome), Is.LessThan(1e-3f));
            Assert.That(sim.EntityManager.GetComponentData<EnemyUnit>(rat).SpawnPointIndex, Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetBuffer<SpawnPointState>(sim.GetLocation("field"))[0].AliveEnemy, Is.EqualTo(rat));

            sim.Tick(5);
            Assert.That(CountEnemies(sim, "rat"), Is.EqualTo(1), "an occupied spawn point does not spawn again");
        }

        [Test]
        public void Rat_IgnoresHeroOutsideAggro()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "field");

            sim.Tick(50);

            Assert.That(math.distance(sim.LocalPosition(SingleEnemy(sim, "rat")), _ratHome), Is.LessThan(0.05f));
            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(100));
        }

        [Test]
        public void Rat_ChasesAndBitesHeroInAggro()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "field");
            sim.Teleport(hero, new float2(6.5f, 10.5f));

            for (int tick = 0; tick < 60 && sim.EntityManager.GetComponentData<Health>(hero).Current == 100; tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.LessThan(100));
        }

        [Test]
        public void RatKing_UsesPoisonBite()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "cellar");
            sim.Teleport(hero, new float2(7.5f, 6.5f));
            sim.Tick();
            var king = SingleEnemy(sim, "rat_king");
            var poisonBite = new ContentId("poison_bite");

            bool used = false;
            for (int tick = 0; tick < 200 && !used; tick++)
            {
                sim.Tick();
                var result = sim.EntityManager.GetComponentData<LastSkillResult>(king);
                used = result.SkillId == poisonBite && result.Value == SkillUseResult.Used;
            }

            Assert.That(used, Is.True);
        }

        [Test]
        public void Enemy_ReturnsHomeWhenTargetLeaves()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "field");
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            sim.Teleport(hero, new float2(6.5f, 10.5f));
            sim.Tick(15);
            var rat = SingleEnemy(sim, "rat");
            Assert.That(math.distance(sim.LocalPosition(rat), _ratHome), Is.GreaterThan(0.5f), "the rat was lured away");

            sim.Recall(group);
            for (int tick = 0; tick < 100 && math.distance(sim.LocalPosition(rat), _ratHome) > 0.2f; tick++)
            {
                sim.Tick();
            }

            Assert.That(math.distance(sim.LocalPosition(rat), _ratHome), Is.LessThanOrEqualTo(0.2f));
        }

        [Test]
        public void EnemyInReachOnCooldown_HoldsPosition()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "field");
            sim.Teleport(hero, new float2(11.5f, 10.5f));
            sim.Tick();
            var rat = SingleEnemy(sim, "rat");

            for (int tick = 0; tick < 10; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(rat), Is.False, $"tick {tick}");
            }

            Assert.That(math.distance(sim.LocalPosition(rat), _ratHome), Is.LessThan(0.05f));
        }

        [Test]
        public void Enemy_IgnoresHeroItCannotReach()
        {
            using var sim = new SimTestWorld(FieldWithWall());
            var hero = Solo(sim, "field");
            sim.Teleport(hero, new float2(6.5f, 10.5f));
            sim.Tick();
            var rat = SingleEnemy(sim, "rat");

            for (int tick = 0; tick < 30; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(rat), Is.False, $"tick {tick}: the hero is in aggro range but behind the wall");
            }

            Assert.That(math.distance(sim.LocalPosition(rat), _ratHome), Is.LessThan(0.05f));
            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(100));
            Assert.That(sim.EntityManager.GetComponentData<PathState>(rat).PathFailed, Is.False, "no path search toward the unreachable hero");
        }

        [Test]
        public void Enemy_ReturnsHomeWhenTargetEndsUpBehindWall()
        {
            using var sim = new SimTestWorld(FieldWithWall());
            var hero = Solo(sim, "field");
            sim.Teleport(hero, new float2(10.5f, 14.5f));
            sim.Tick(15);
            var rat = SingleEnemy(sim, "rat");
            Assert.That(math.distance(sim.LocalPosition(rat), _ratHome), Is.GreaterThan(1f), "the rat chased the hero north");

            // Still within aggro range, but on the other side of the wall.
            sim.Teleport(hero, new float2(7.5f, 13.5f));
            for (int tick = 0; tick < 60 && math.distance(sim.LocalPosition(rat), _ratHome) > 0.2f; tick++)
            {
                sim.Tick();
            }

            Assert.That(math.distance(sim.LocalPosition(rat), _ratHome), Is.LessThanOrEqualTo(0.2f));
        }

        [Test]
        public void Enemy_HitsHeroBehindWallWithRangedSkill_WithoutMoving()
        {
            var content = FieldWithWall();
            content.Skills.Add(new SkillDefinition { Key = "spit", Target = SkillTarget.Enemy, Range = 4f, CooldownTicks = 50, DamagePercent = 100 });
            content.Enemies.Find(enemy => enemy.Key == "rat").Skills.Add("spit");
            using var sim = new SimTestWorld(content);
            var hero = Solo(sim, "field");
            sim.Teleport(hero, new float2(6.5f, 10.5f));
            sim.Tick();
            var rat = SingleEnemy(sim, "rat");

            for (int tick = 0; tick < 30; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(rat), Is.False, $"tick {tick}: the rat can't walk around the wall");
            }

            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.LessThan(100), "spit reaches across the wall");
            Assert.That(math.distance(sim.LocalPosition(rat), _ratHome), Is.LessThan(0.05f));
            Assert.That(sim.EntityManager.GetComponentData<PathState>(rat).PathFailed, Is.False, "no path search toward the unreachable hero");
        }

        [Test]
        public void Sensor_CollectsNearestFirst()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var near = sim.Hire("near", "warrior");
            var far = sim.Hire("far", "warrior");
            sim.SendGroup(sim.CreateGroup(near, far), "arena");
            sim.Teleport(near, new float2(5.5f, 5.5f));
            sim.Teleport(far, new float2(3.5f, 5.5f));
            var rat = sim.SpawnEnemy("rat", "arena", new float2(7.5f, 5.5f));
            sim.Tick(2);

            var found = new NativeList<SensedUnit>(Allocator.Temp);
            Sensor(sim).CollectNearestFirst(Body(sim, rat), 5f, CollisionLayers.Player, rat, ref found);
            var units = new List<Entity>();
            foreach (var unit in found)
            {
                units.Add(unit.Unit);
            }

            found.Dispose();
            Assert.That(units, Is.EqualTo(new[] { near, far }));
        }

        [Test]
        public void Sensor_SkipsDeadAndBreaksTiesByPersistentId()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var first = sim.Hire("first", "warrior");
            var second = sim.Hire("second", "warrior");
            var third = sim.Hire("third", "warrior");
            sim.SendGroup(sim.CreateGroup(first, second, third), "arena");
            sim.Teleport(first, new float2(5.5f, 3.5f));
            sim.Teleport(second, new float2(5.5f, 7.5f));
            sim.Teleport(third, new float2(4.5f, 5.5f));
            sim.EntityManager.SetComponentEnabled<Dead>(third, true);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(5.5f, 5.5f));
            sim.Tick(2);

            Assert.That(Sensor(sim).TryFindNearest(Body(sim, rat), 5f, CollisionLayers.Player, rat, out var found), Is.True);
            Assert.That(found, Is.EqualTo(first), "the dead one is nearest; the two others are equally far");
        }

        [Test]
        public void Sensor_FindsNearestWithinEdgeDistance()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var near = sim.Hire("near", "warrior");
            var far = sim.Hire("far", "warrior");
            sim.SendGroup(sim.CreateGroup(near, far), "arena");
            sim.Teleport(near, new float2(5.5f, 5.5f));
            sim.Teleport(far, new float2(3.5f, 5.5f));
            var rat = sim.SpawnEnemy("rat", "arena", new float2(7.5f, 5.5f));
            sim.Tick(2);

            var ratBody = Body(sim, rat);
            Assert.That(Sensor(sim).TryFindNearest(ratBody, 5f, CollisionLayers.Player, rat, out var found), Is.True);
            Assert.That(found, Is.EqualTo(near));
            Assert.That(Sensor(sim).HasAny(ratBody, 1f, CollisionLayers.Player, rat), Is.False, "nearest edge distance is 1.4");
            Assert.That(Sensor(sim).HasAny(ratBody, 5f, CollisionLayers.Enemy, rat), Is.False, "the rat does not see itself");
        }

        [Test]
        public void Sensor_IgnoresOtherLocations()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = Solo(sim, "arena");
            sim.Teleport(hero, new float2(5.5f, 5.5f));
            var rat = sim.SpawnEnemy("rat", "field", new float2(5.5f, 5.5f));
            sim.Tick(2);

            Assert.That(Sensor(sim).TryFindNearest(Body(sim, rat), 100f, CollisionLayers.Player, rat, out _), Is.False);
        }

        /// <summary>
        /// A warrior sent alone to the location (entry (1.5, 1.5)), manually controlled and observed with no order,
        /// so character AI never moves it.
        /// </summary>
        private Entity Solo(SimTestWorld sim, string locationKey)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.EntityManager.SetComponentData(hero, new Control { Mode = ControlMode.Manual });
            var group = sim.CreateGroup(hero);
            sim.Observe(group);
            sim.SendGroup(group, locationKey);
            return hero;
        }

        /// <summary>Test content whose field has a wall along column 8, splitting the rat's home (10.5, 10.5) from the entry side.</summary>
        private ContentDefinitions FieldWithWall()
        {
            var content = new TestContent().Create();
            var field = content.Locations.Find(location => location.Key == "field");
            for (int y = 0; y < 20; y++)
            {
                field.BlockedCells.Add(new int2(8, y));
            }

            return content;
        }

        private Entity SingleEnemy(SimTestWorld sim, string enemyKey)
        {
            Assert.That(CountEnemies(sim, enemyKey), Is.EqualTo(1));
            return Enemies(sim, enemyKey)[0];
        }

        private int CountEnemies(SimTestWorld sim, string enemyKey)
        {
            return Enemies(sim, enemyKey).Length;
        }

        private Entity[] Enemies(SimTestWorld sim, string enemyKey)
        {
            var id = new ContentId(enemyKey);
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            var matching = new List<Entity>();
            foreach (var enemy in enemies)
            {
                if (sim.EntityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId == id)
                {
                    matching.Add(enemy);
                }
            }

            return matching.ToArray();
        }

        private UnitBody Body(SimTestWorld sim, Entity unit)
        {
            var position = sim.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy;
            return new UnitBody(position, sim.EntityManager.GetComponentData<BodyRadius>(unit).Value);
        }

        private UnitSensor Sensor(SimTestWorld sim)
        {
            return new UnitSensor(
                sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld,
                sim.GetSingleton<MovementRules>().SensorMargin,
                sim.GetLookup<PersistentId>(),
                sim.GetLookup<Dead>(),
                sim.GetLookup<BodyRadius>(),
                sim.GetLookup<LocalTransform>());
        }
    }
}
