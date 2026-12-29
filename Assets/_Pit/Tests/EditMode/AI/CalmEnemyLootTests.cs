using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// A calm passive enemy near doesn't keep a character on autobattle from picking up loot; one that is aggressive or angry
    /// does. A lone warrior at the arena entry (1.5, 1.5), a tail 2 tiles above it, enemies that decide nothing and stand
    /// within LootSafeRadius. The search distance is shorter than the way to them, so that
    /// nobody is a target unless a test says so.
    /// </summary>
    public sealed class CalmEnemyLootTests
    {
        private const string Arena = "arena";
        private const string Spark = "spark";
        private const float SmallRadius = 3f;
        /// <summary>More than the walk to the tail takes.</summary>
        private const int Ticks = 20;
        /// <summary>3.4 from the hero's edge.</summary>
        private static readonly float2 Near = new float2(5.5f, 1.5f);
        /// <summary>4.4 from the hero's edge.</summary>
        private static readonly float2 Farther = new float2(6.5f, 1.5f);

        [Test]
        public void CalmPassive_LootPickedUp()
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = Send(sim);
            sim.SpawnEnemy("rat", Arena, Near);

            Assert.That(PicksUp(sim, hero), Is.True);
        }

        [Test]
        public void CalmAggressive_LootLeft()
        {
            using var sim = NewSim(Temperament.Aggressive);
            var hero = Send(sim);
            sim.SpawnEnemy("rat", Arena, Near);

            Assert.That(PicksUp(sim, hero), Is.False);
        }

        [Test]
        public void PassiveWithTarget_LootLeft()
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = Send(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Near);
            sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = hero });

            Assert.That(PicksUp(sim, hero), Is.False);
        }

        /// <summary>One that was hit and can't get at anybody has no target, but it is angry until RetaliationTicks have passed.</summary>
        [Test]
        public void PassiveAttackedLately_LootLeftUntilItCalmsDown()
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = Send(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Near);
            int retaliation = sim.GetSingleton<DecisionRules>().RetaliationTicks;
            Assert.That(retaliation, Is.GreaterThan(Ticks), "precondition");
            sim.EntityManager.SetComponentData(rat, new LastAttacker { Unit = hero, Tick = sim.CurrentTick });

            Assert.That(PicksUp(sim, hero), Is.False);

            sim.Tick(retaliation);
            Assert.That(sim.CountOf(hero, "rat_tail"), Is.EqualTo(1));
        }

        /// <summary>The nearest one is calm, the angry one behind it still counts.</summary>
        [Test]
        public void AngryBehindCalm_LootLeft([Values] bool isAngryFirst)
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = Send(sim);
            var first = sim.SpawnEnemy("rat", Arena, isAngryFirst ? Farther : Near);
            var second = sim.SpawnEnemy("rat", Arena, isAngryFirst ? Near : Farther);
            sim.EntityManager.SetComponentData(isAngryFirst ? first : second, new EnemyTarget { Value = hero });

            Assert.That(PicksUp(sim, hero), Is.False);
        }

        /// <summary>Also when it is a target the hero could go for: the loot comes first, as with nobody near.</summary>
        [Test]
        public void CalmPassiveTarget_LootFirst()
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = Send(sim);
            sim.SetSearchRadius(hero, 12f);
            var rat = sim.SpawnEnemy("rat", Arena, Near);

            Assert.That(PicksUp(sim, hero), Is.True);
            Assert.That(sim.EntityManager.HealthOf(rat), Is.EqualTo(30), "not attacked before");
            sim.Tick(60);
            Assert.That(!sim.EntityManager.Exists(rat) || sim.EntityManager.HealthOf(rat) < 30, Is.True, "attacked after");
        }

        /// <summary>
        /// Two calm rats before the tail in a dead end one cell wide: they can't be pushed out of the way, so the hero, once it gets no
        /// farther, fights them as if nothing lay there.
        /// </summary>
        [Test]
        public void CalmPassiveBlocksTheOnlyWay_FoughtThenPickedUp()
        {
            var content = Content(Temperament.Passive);
            var walls = content.Locations.Find(location => location.Key == Arena).BlockedCells;
            for (int x = 5; x < 9; x++)
            {
                walls.Add(new int2(x, 4));
                walls.Add(new int2(x, 6));
            }

            walls.Add(new int2(9, 5));
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var hero = Send(sim);
            sim.SetSearchRadius(hero, 12f);
            sim.Teleport(hero, new float2(3.5f, 5.5f));
            sim.SpawnEnemy("rat", Arena, new float2(6.5f, 5.5f));
            sim.SpawnEnemy("rat", Arena, new float2(7.5f, 5.5f));
            sim.DropItem("rat_tail", 1, Arena, new float2(8.5f, 5.5f));

            for (int tick = 0; tick < 300 && sim.CountOf(hero, "rat_tail") == 0; tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.CountOf(hero, "rat_tail"), Is.GreaterThan(0));
        }

        /// <summary>
        /// An ally that nothing shoves aside fills the only way to the tail, and the calm rat stands out of reach on the hero's side: the hero
        /// goes for it for good, instead of a step to it and back again and again, for one item after another where many lie spread.
        /// </summary>
        [Test]
        public void AllyBlocksTheOnlyWay_CalmPassiveOutOfReach_Hit([Values] bool isSpread)
        {
            var content = Content(Temperament.Passive);
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(Enumerable.Range(0, 10).Where(y => y != 5).Select(y => new int2(5, y)));
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var hero = sim.Hire("hero", "warrior");
            var ally = sim.Hire("ally", "warrior");
            sim.SendGroup(sim.CreateGroup(hero, ally), Arena);
            sim.StandForGood(ally, new float2(5.5f, 5.5f));
            sim.Teleport(hero, new float2(3.5f, 5.5f));
            var rat = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 1.5f));
            // Out of the ally's pickup reach.
            sim.DropItem("rat_tail", 1, Arena, new float2(8.5f, 5.5f));
            if (isSpread)
            {
                foreach (float y in new[] { 1.5f, 3.5f, 7.5f, 9.5f })
                {
                    sim.DropItem("rat_tail", 1, Arena, new float2(8.5f, y));
                }
            }

            int searches = 0;
            for (int tick = 0; tick < 100 && sim.EntityManager.HealthInHundredths(rat) == 3000; tick++)
            {
                sim.Tick();
                searches += sim.EntityManager.GetComponentData<PathState>(hero).SearchTick == sim.CurrentTick ? 1 : 0;
            }

            Assert.That(sim.EntityManager.HealthInHundredths(rat), Is.LessThan(3000));
            Assert.That(searches, Is.LessThanOrEqualTo(6), "two or three before the doorway, one to the rat, and the rat may be shoved");
        }

        /// <summary>The same for a hero that could strike the rat with a looped skill from where it stands (Yura, 2026-12-28).</summary>
        [Test]
        public void LoopedSkill_CalmPassiveInReach_LootFirst([Values] bool autoAttacks)
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = SendWithSpark(sim, autoAttacks);
            sim.SpawnEnemy("rat", Arena, Near);
            sim.DropItem("rat_tail", 1, Arena, new float2(1.5f, 3.5f));

            AssertNothingSwungUntilLooted(sim, hero);

            Assert.That(sim.SkillsSwung(hero, 5), Has.Member(new ContentId(Spark)), "and then the rat");
        }

        /// <summary>Angry is a passive one that has a target.</summary>
        [Test]
        public void LoopedSkill_AggressiveOrAngryInReach_StruckFirst([Values] bool isAngry)
        {
            using var sim = NewSim(isAngry ? Temperament.Passive : Temperament.Aggressive);
            var hero = SendWithSpark(sim, autoAttacks: false);
            var rat = sim.SpawnEnemy("rat", Arena, Near);
            sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = isAngry ? hero : Entity.Null });
            sim.DropItem("rat_tail", 1, Arena, new float2(1.5f, 3.5f));

            Assert.That(sim.SkillsSwung(hero, 1), Is.EqualTo(new[] { new ContentId(Spark) }));
        }

        [Test]
        public void LoopedSkill_FullBag_CalmPassiveStruck()
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = SendWithSpark(sim, autoAttacks: false);
            FillBag(sim, hero);
            sim.SpawnEnemy("rat", Arena, Near);
            sim.DropItem("rat_tail", 1, Arena, new float2(1.5f, 3.5f));

            Assert.That(sim.SkillsSwung(hero, 1), Is.EqualTo(new[] { new ContentId(Spark) }));
        }

        /// <summary>An ally that nothing shoves aside fills the only way to the tail: the hero strikes the calm rat meanwhile, but not before.</summary>
        [Test]
        public void LoopedSkill_LootHeldUp_CalmPassiveStruckMeanwhile()
        {
            var content = Content(Temperament.Passive);
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(Enumerable.Range(0, 10).Where(y => y != 5).Select(y => new int2(5, y)));
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var hero = sim.Hire("hero", "warrior");
            var ally = sim.Hire("ally", "warrior");
            sim.SendGroup(sim.CreateGroup(hero, ally), Arena);
            LoopSpark(sim, hero, autoAttacks: false);
            sim.StandForGood(ally, new float2(5.5f, 5.5f));
            sim.Teleport(hero, new float2(2.5f, 5.5f));
            sim.SpawnEnemy("rat", Arena, new float2(2.5f, 3.5f));
            sim.DropItem("rat_tail", 1, Arena, new float2(8.5f, 5.5f));

            Assert.That(sim.SkillsSwung(hero, 5), Is.Empty, "it is on its way");
            Assert.That(sim.SkillsSwung(hero, 100), Has.Member(new ContentId(Spark)));
        }

        /// <summary>A tail no way is found to is no reason to spare a calm rat: nobody stands idle beside one.</summary>
        [Test]
        public void WalkToLootFails_CalmPassiveStruck([Values] bool isLooped)
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = Send(sim);
            sim.SetSearchRadius(hero, 12f);
            if (isLooped)
            {
                LoopSpark(sim, hero, autoAttacks: false);
            }

            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.4f, 1.5f));
            sim.DropItem("rat_tail", 1, Arena, new float2(8.5f, 8.5f));
            sim.SetSearchBudget(1);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PathFailed, Is.True, "precondition: the walk failed");
            Assert.That(sim.EntityManager.HealthOf(rat), Is.EqualTo(30), "precondition: not struck yet");

            Assert.That(sim.SkillsSwung(hero, 5), Is.Not.Empty);
        }

        /// <summary>The leader spares its nearest rat for the loot, so in spread that one stays free for a member that has no room for any.</summary>
        [Test]
        public void Spread_SparedTarget_FreeForTheOthers()
        {
            using var sim = NewSim(Temperament.Passive);
            var (_, member) = LooterAndFullMember(sim, GroupTargetMode.Spread);
            var near = sim.SpawnEnemy("rat", Arena, new float2(5.5f, 1.5f));
            sim.SpawnEnemy("rat", Arena, new float2(8.5f, 1.5f));
            var place = PositionOf(sim, near);

            sim.Tick();

            Assert.That(MoveTarget(sim, member), Is.EqualTo(place));
        }

        /// <summary>In focus the others go for the one the leader comes back to, not for their own nearest.</summary>
        [Test]
        public void Focus_LeaderGoesForLoot_ItsTargetStaysTheGroups()
        {
            using var sim = NewSim(Temperament.Passive);
            var (leader, member) = LooterAndFullMember(sim, GroupTargetMode.Focus);
            var leaders = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 5.5f));
            sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f));
            var place = PositionOf(sim, leaders);

            sim.Tick();

            Assert.That(MoveTarget(sim, leader), Is.EqualTo(sim.ToWorld(Arena, new float2(1.5f, 3.5f))), "precondition: to the loot");
            Assert.That(MoveTarget(sim, member), Is.EqualTo(place));
        }

        /// <summary>The shipped archer and warrior as they fight, their auto-attack on, a calm rat within reach of the skill.</summary>
        [TestCase(ArcherContent.Archer, ArcherContent.PowerShot)]
        [TestCase("warrior", "double_strike")]
        [TestCase("warrior", "blade_storm")]
        public void ShippedLoopedSkill_CalmPassiveBeside_LootFirst(string classKey, string skillKey)
        {
            using var sim = new SimTestWorld(new ShippedContent().CreateOnTestMaps(100_000), enemyDecisions: false);
            var hero = classKey == "warrior" ? sim.Hire("hero", classKey) : sim.HireAfterStarter("hero", classKey);
            sim.SetKnownLevel(hero, skillKey, 1);
            sim.PutOnBar(hero, 0, skillKey, isLooped: true);
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            Assert.That((sim.EntityManager.GetComponentData<AutoAttack>(hero).IsOn, sim.AreRequirementsMet(hero, skillKey)), Is.EqualTo((true, true)), "precondition");
            sim.SpawnEnemy("rat", Arena, new float2(2.4f, 1.5f));
            sim.DropItem("rat_tail", 1, Arena, new float2(1.5f, 4.5f));

            AssertNothingSwungUntilLooted(sim, hero);

            Assert.That(sim.SkillsSwung(hero, 60), Has.Member(new ContentId(skillKey)), "and then the rat");
        }

        /// <summary>The hero picks up the tail; a test failure when it starts any skill before.</summary>
        private void AssertNothingSwungUntilLooted(SimTestWorld sim, Entity hero)
        {
            for (int tick = 0; tick < 60 && sim.CountOf(hero, "rat_tail") == 0; tick++)
            {
                Assert.That(sim.SkillsSwung(hero, 1), Is.Empty, $"tick {tick}");
            }

            Assert.That(sim.CountOf(hero, "rat_tail"), Is.EqualTo(1));
        }

        /// <summary>A leader and a member whose bag is full, at the entry and beside it, and a tail two tiles above the leader.</summary>
        private (Entity Leader, Entity Member) LooterAndFullMember(SimTestWorld sim, GroupTargetMode mode)
        {
            var leader = sim.Hire("leader", "warrior");
            var member = sim.Hire("member", "warrior");
            var group = sim.CreateGroup(leader, member);
            sim.SendGroup(group, Arena);
            sim.SetGroupTargetMode(group, mode);
            sim.Teleport(leader, new float2(1.5f, 1.5f));
            sim.Teleport(member, new float2(2.5f, 1.5f));
            FillBag(sim, member);
            sim.DropItem("rat_tail", 1, Arena, new float2(1.5f, 3.5f));
            return (leader, member);
        }

        private void FillBag(SimTestWorld sim, Entity hero)
        {
            int slots = sim.EntityManager.GetBuffer<InventorySlot>(hero).Length;
            for (int slot = 0; slot < slots; slot++)
            {
                sim.Put(sim.InventoryOf(hero), slot, "crystal", 1);
            }
        }

        /// <summary>A hero that sees the whole arena, with a looped spark that reaches 5 and nothing else on its bar.</summary>
        private Entity SendWithSpark(SimTestWorld sim, bool autoAttacks)
        {
            var hero = Send(sim);
            sim.SetSearchRadius(hero, 12f);
            LoopSpark(sim, hero, autoAttacks);
            return hero;
        }

        private void LoopSpark(SimTestWorld sim, Entity hero, bool autoAttacks)
        {
            sim.SetKnownLevel(hero, Spark, 1);
            for (int slot = 0; slot < sim.BarOf(hero).Length; slot++)
            {
                sim.PutOnBar(hero, slot);
            }

            sim.PutOnBar(hero, 0, Spark, isLooped: true);
            sim.SetAutoAttack(hero, autoAttacks);
        }

        private float2 MoveTarget(SimTestWorld sim, Entity unit)
        {
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(unit), Is.True, "it walks");
            return sim.EntityManager.GetComponentData<MoveIntent>(unit).TargetPosition;
        }

        private float2 PositionOf(SimTestWorld sim, Entity unit)
        {
            return sim.ToWorld(Arena, sim.LocalPosition(unit));
        }

        private SimTestWorld NewSim(Temperament temperament)
        {
            return new SimTestWorld(Content(temperament), enemyDecisions: false);
        }

        private ContentDefinitions Content(Temperament temperament)
        {
            var content = new TestContent().Create();
            content.Enemies.Find(enemy => enemy.Key == "rat").Temperament = temperament;
            content.Skills.Find(skill => skill.Key == Spark).Range = 5f;
            return content;
        }

        private Entity Send(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SetSearchRadius(hero, SmallRadius);
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            Assert.That(sim.GetSingleton<SimConfig>().LootSafeRadius, Is.GreaterThan(4.4f), "precondition: the enemies are near");
            return hero;
        }

        /// <summary>Drops the tail and tells whether the hero has it soon after.</summary>
        private bool PicksUp(SimTestWorld sim, Entity hero)
        {
            sim.DropItem("rat_tail", 1, Arena, new float2(1.5f, 3.5f));
            sim.Tick(Ticks);
            return sim.CountOf(hero, "rat_tail") == 1;
        }
    }
}
