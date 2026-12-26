using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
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
        private const string BanditArcher = "bandit_archer";
        private const int Sturdy = 100_000;

        private readonly float2 _ratHome = new float2(10.5f, 10.5f);

        [Test]
        public void EnemySpawnsOnFirstTick()
        {
            using var sim = new SimTestWorld();
            sim.Tick();

            var rat = SingleEnemy(sim, "rat");
            Assert.That(math.distance(sim.LocalPosition(rat), _ratHome), Is.LessThan(1e-3f));
            Assert.That(sim.EntityManager.GetComponentData<EnemyUnit>(rat).SpawnSlotIndex, Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetBuffer<SpawnSlotState>(sim.GetLocation("field"))[0].AliveEnemy, Is.EqualTo(rat));

            sim.Tick(5);
            Assert.That(CountEnemies(sim, "rat"), Is.EqualTo(1), "an occupied spawn slot does not spawn again");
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

        /// <summary>An enemy uses an area skill as any skill used on enemies: on the target its reach covers (Plan 06 M6).</summary>
        [TestCase(AreaContent.Spin)]
        [TestCase(AreaContent.Sweep)]
        public void Enemy_AreaSkill_UsedInReach(string skill)
        {
            var content = new AreaContent().Add(new TestContent().Create());
            content.Enemies.Find(enemy => enemy.Key == "rat").Skills.Add(skill);
            using var sim = new SimTestWorld(content);
            var hero = Solo(sim, "arena");
            var rat = sim.SpawnEnemy("rat", "arena", new float2(5.5f, 1.5f));
            var id = new ContentId(skill);

            bool isUsed = false;
            for (int tick = 0; tick < 100 && !isUsed; tick++)
            {
                sim.Tick();
                var result = sim.EntityManager.GetComponentData<LastSkillResult>(rat);
                Assert.That(result.SkillId == id && result.Value != SkillUseResult.Used, Is.False, $"tried in vain in tick {tick}");
                isUsed = result.SkillId == id;
            }

            Assert.That(isUsed, Is.True);
            Assert.That(HealthOf(sim, hero), Is.LessThan(100));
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
            using var sim = new SimTestWorld(new TestContent().CreateFieldWithWall());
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
            using var sim = new SimTestWorld(new TestContent().CreateFieldWithWall());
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
            var content = new TestContent().CreateFieldWithWall();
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

        /// <summary>A rat whose bite flies 4 tiles bites from there: it takes no step toward the hero.</summary>
        [Test]
        public void Enemy_Shoots_FromItsRange()
        {
            using var sim = new SimTestWorld(WithShootingRats(new TestContent().Create()));
            var hero = Solo(sim, "field");
            sim.DisableSystem<CharacterDecisionSystem>();
            // 3.4 from the rat, edge to edge.
            sim.Teleport(hero, new float2(6.5f, 10.5f));
            sim.Tick();
            var rat = SingleEnemy(sim, "rat");

            for (int tick = 0; tick < 30; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(rat), Is.False, $"tick {tick}");
            }

            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.LessThan(100));
            Assert.That(math.distance(sim.LocalPosition(rat), _ratHome), Is.LessThan(0.05f));
        }

        /// <summary>In range behind a tree the enemy walks until its line opens, then stands and shoots: it never walks again.</summary>
        [Test]
        public void Enemy_BlockedLine_Approaches()
        {
            var content = WithShootingRats(new TestContent().Create());
            content.Locations.Find(location => location.Key == "field").BlockedCells.Add(new int2(8, 10));
            using var sim = new SimTestWorld(content);
            var hero = Solo(sim, "field");
            sim.DisableSystem<CharacterDecisionSystem>();
            sim.Teleport(hero, new float2(6.5f, 10.5f));
            sim.Tick(2);
            var rat = SingleEnemy(sim, "rat");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(rat), Is.True, "it has no line from its home");

            bool hasStood = false;
            for (int tick = 0; tick < 100; tick++)
            {
                sim.Tick();
                bool isWalking = sim.EntityManager.IsComponentEnabled<MoveIntent>(rat);
                Assert.That(hasStood && isWalking, Is.False, $"it walks again at tick {tick}");
                hasStood |= !isWalking;
                Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(rat).Value, Is.Not.EqualTo(SkillUseResult.NoClearLine));
            }

            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.LessThan(100));
            Assert.That(math.distance(sim.LocalPosition(rat), _ratHome), Is.GreaterThan(0.2f));
        }

        /// <summary>A shot, unlike the ranged skill above, makes no target of a hero across a wall it can't walk around.</summary>
        [Test]
        public void Enemy_ShotAcrossWall_IgnoresHero()
        {
            using var sim = new SimTestWorld(WithShootingRats(new TestContent().CreateFieldWithWall()));
            var hero = Solo(sim, "field");
            sim.DisableSystem<CharacterDecisionSystem>();
            sim.Teleport(hero, new float2(6.5f, 10.5f));
            sim.Tick();
            var rat = SingleEnemy(sim, "rat");

            for (int tick = 0; tick < 30; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.GetComponentData<EnemyTarget>(rat).Value, Is.EqualTo(Entity.Null), $"tick {tick}");
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(rat), Is.False, $"tick {tick}");
            }

            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(100));
        }

        /// <summary>
        /// The shipped bandit archer against the shipped bandit: less health, defense and attack, and less damage over time
        /// against an unprotected target, its hits rarer and harder, so against a protected one it may deal more (Yura,
        /// 2026-12-22: the numbers are balanced later); the same experience and gold. Its arrow leaves after a draw that is
        /// over before it may shoot again.
        /// </summary>
        [Test]
        public void BanditArcher_LessHealthThanBandit_LessDamageOverTimeWhenUnprotected()
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false);
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            int archerIndex = content.FindEnemy(new ContentId(BanditArcher));
            Assert.That(archerIndex, Is.GreaterThanOrEqualTo(0), "it ships");
            ref var archer = ref content.Enemies[archerIndex];
            ref var bandit = ref content.Enemies[content.FindEnemy(new ContentId("bandit"))];
            ref var shot = ref content.Skills[content.FindSkill(archer.BasicAttackSkillId)];
            ref var slash = ref content.Skills[content.FindSkill(bandit.BasicAttackSkillId)];

            Assert.That(archer.Stats.MaxHp, Is.LessThan(bandit.Stats.MaxHp), "less health");
            Assert.That(archer.Stats.Attack, Is.LessThan(bandit.Stats.Attack));
            Assert.That(archer.Stats.Defense, Is.LessThan(bandit.Stats.Defense));
            Assert.That((archer.XpReward, archer.GoldMin, archer.GoldMax), Is.EqualTo((bandit.XpReward, bandit.GoldMin, bandit.GoldMax)));

            Assert.That((shot.IsShot, slash.IsShot), Is.EqualTo((true, false)));
            var rules = sim.GetSingleton<CombatRules>();
            ref var shotLevel = ref shot.AtLevel(1);
            ref var slashLevel = ref slash.AtLevel(1);
            int shotDamage = rules.CalculateDamage(archer.Stats.Attack, shotLevel.DamagePercent, 0, 0, shotLevel.MagicDamagePercent, 0);
            int slashDamage = rules.CalculateDamage(bandit.Stats.Attack, slashLevel.DamagePercent, 0, 0, slashLevel.MagicDamagePercent, 0);
            Assert.That(shotDamage, Is.GreaterThan(slashDamage), "a harder hit on an unprotected target");
            Assert.That((float)shotDamage / shotLevel.CooldownTicks, Is.LessThan((float)slashDamage / slashLevel.CooldownTicks), "less damage over time against an unprotected target");
            Assert.That(shot.ImpactTicks, Is.InRange(1, shotLevel.CooldownTicks), "the bow is drawn first");
        }

        /// <summary>
        /// The shipped bandit archer, shot from 6.5 tiles by an archer with Eagle eye, half a tile beyond what it sees: it goes
        /// for the shooter only once it is hit, walks up to its own range and shoots back from there.
        /// </summary>
        [Test]
        public void BanditArcher_OutsideAggro_AnswersShot()
        {
            using var sim = new SimTestWorld(ShippedOnTestMaps());
            var hero = sim.HireAfterStarter("shooter", ArcherContent.Archer);
            sim.Gold = 500;
            sim.SetLevel(hero, 3);
            sim.Learn(hero, ArcherContent.EagleEye);
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.DisableSystem<CharacterDecisionSystem>();
            sim.Teleport(hero, new float2(1.5f, 5.5f));
            var archer = sim.SpawnEnemy(BanditArcher, "arena", new float2(8.6f, 5.5f));
            sim.Tick(5);
            Assert.That(TargetOf(sim, archer), Is.EqualTo(Entity.Null), "precondition: beyond its aggro range");
            int full = HealthOf(sim, archer);
            int heroFull = HealthOf(sim, hero);

            sim.OrderSkill(hero, BowContent.Shot, archer);
            for (int tick = 0; tick < 20 && HealthOf(sim, archer) == full; tick++)
            {
                Assert.That(TargetOf(sim, archer), Is.EqualTo(Entity.Null), "not hit yet");
                sim.Tick();
            }

            Assert.That(HealthOf(sim, archer), Is.LessThan(full), "precondition: hit");
            sim.Tick();
            Assert.That(TargetOf(sim, archer), Is.EqualTo(hero));
            for (int tick = 0; tick < 40 && HealthOf(sim, hero) == heroFull; tick++)
            {
                sim.Tick();
            }

            Assert.That(HealthOf(sim, hero), Is.LessThan(heroFull));
            Assert.That(EdgeDistance(sim, archer, hero), Is.InRange(4.5f, 5f), "from its own range, no nearer");
        }

        /// <summary>Reached by its target it neither runs nor stops: it stands and goes on shooting.</summary>
        [Test]
        public void BanditArcher_Reached_ShootsPointBlank()
        {
            var content = ShippedOnTestMaps();
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = Sturdy;
            using var sim = new SimTestWorld(content);
            var hero = Solo(sim, "arena");
            sim.DisableSystem<CharacterDecisionSystem>();
            sim.Teleport(hero, new float2(4.5f, 5.5f));
            var place = new float2(5.2f, 5.5f);
            var archer = sim.SpawnEnemy(BanditArcher, "arena", place);

            int hits = 0;
            int health = HealthOf(sim, hero);
            for (int tick = 0; tick < 100; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(archer), Is.False, $"tick {tick}");
                hits += HealthOf(sim, hero) < health ? 1 : 0;
                health = HealthOf(sim, hero);
            }

            Assert.That(hits, Is.GreaterThanOrEqualTo(3), "one every 30 ticks");
            Assert.That(math.distance(sim.LocalPosition(archer), place), Is.LessThan(0.1f));
        }

        /// <summary>Two bandits in front of an archer: on autobattle a warrior kills them and walks on to the archer, which has shot it over their heads.</summary>
        [Test]
        public void BanditArcher_BehindBandits_WarriorGetsToIt()
        {
            var content = ShippedOnTestMaps();
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = Sturdy;
            using var sim = new SimTestWorld(content);
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.Teleport(hero, new float2(3.5f, 5.5f));
            sim.SpawnEnemy("bandit", "arena", new float2(5.5f, 5f));
            sim.SpawnEnemy("bandit", "arena", new float2(5.5f, 6f));
            var archer = sim.SpawnEnemy(BanditArcher, "arena", new float2(8.5f, 5.5f));

            bool hasShot = false;
            for (int tick = 0; tick < 600 && CountEnemies(sim, BanditArcher) > 0; tick++)
            {
                sim.Tick();
                hasShot |= CountEnemies(sim, BanditArcher) > 0 && CountEnemies(sim, "bandit") > 0 && sim.EntityManager.GetComponentData<LastSkillResult>(archer).Value == SkillUseResult.Used;
            }

            Assert.That(hasShot, Is.True, "it shot while the bandits stood");
            Assert.That((CountEnemies(sim, "bandit"), CountEnemies(sim, BanditArcher)), Is.EqualTo((0, 0)));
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
        /// A warrior sent alone to the location (entry (1.5, 1.5)), manually controlled and observed with no order and its auto-attack
        /// off, so it stands and hits nobody.
        /// </summary>
        private Entity Solo(SimTestWorld sim, string locationKey)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.EntityManager.SetComponentData(hero, new Control { Mode = ControlMode.Manual });
            sim.EntityManager.SetComponentData(hero, new AutoAttack { IsOn = false });
            var group = sim.CreateGroup(hero);
            sim.Observe(group);
            sim.SendGroup(group, locationKey);
            return hero;
        }

        /// <summary>Everything the game ships, on the test content's small maps.</summary>
        private ContentDefinitions ShippedOnTestMaps()
        {
            var content = new ShippedContent().Create();
            content.Locations = new TestContent().Create().Locations;
            return content;
        }

        private Entity TargetOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value;
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Health>(unit).Current;
        }

        private float EdgeDistance(SimTestWorld sim, Entity a, Entity b)
        {
            return math.distance(sim.LocalPosition(a), sim.LocalPosition(b)) - sim.EntityManager.GetComponentData<BodyRadius>(a).Value - sim.EntityManager.GetComponentData<BodyRadius>(b).Value;
        }

        /// <summary>The content with a rat whose basic attack flies 4 tiles.</summary>
        private ContentDefinitions WithShootingRats(ContentDefinitions content)
        {
            content.Enemies.Find(enemy => enemy.Key == "rat").BasicAttackSkill = ShootContent.Shoot;
            return new ShootContent().Add(content, range: 4f);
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
