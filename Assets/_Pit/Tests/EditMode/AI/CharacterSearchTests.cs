using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// Autobattle looks for enemies and loot only within the character's own SearchRadius (edge distance from its body).
    /// Bodies are 0.3 wide in radius; a lone hero stands at the arena entry (1.5, 1.5); enemies stand still.
    /// </summary>
    public sealed class CharacterSearchTests
    {
        private const float SmallRadius = 3f;

        [Test]
        public void EnemyOutsideRadius_Ignored_CharacterStands()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, SmallRadius);
            var start = sim.LocalPosition(hero);
            // Edge distance 6.4.
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 1.5f));

            sim.Tick(10);

            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
            Assert.That(sim.EntityManager.HealthOf(rat), Is.EqualTo(30));
        }

        [Test]
        public void EnemyInsideRadius_Attacked()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            Solo(sim, SmallRadius);
            // Edge distance 1.9.
            var rat = sim.SpawnEnemy("rat", "arena", new float2(4f, 1.5f));

            sim.Tick(30);

            Assert.That(!sim.EntityManager.Exists(rat) || sim.EntityManager.HealthOf(rat) < 30, Is.True);
        }

        [Test]
        public void NearestInsideRadius_Wins_FartherOutsideIgnored()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            Solo(sim, SmallRadius);
            var near = sim.SpawnEnemy("rat", "arena", new float2(3.5f, 1.5f));
            var far = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));

            for (int tick = 0; tick < 200 && sim.EntityManager.Exists(near); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(near), Is.False, "the rat inside the radius was killed");
            // Time to pick up the dropped tail, and more than enough to walk to the far rat and bite it.
            sim.Tick(100);
            Assert.That(sim.EntityManager.Exists(far), Is.True, "the rat outside is not killed");
            Assert.That(sim.EntityManager.HealthOf(far), Is.EqualTo(30), "the rat outside is left alone");
        }

        [Test]
        public void TwoCharacters_DifferentRadius_DifferentTargets()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            var shortSighted = sim.Hire("short", "warrior");
            var farSighted = sim.Hire("far", "warrior");
            sim.SetSearchRadius(shortSighted, SmallRadius);
            sim.SetSearchRadius(farSighted, 10f);
            sim.SendGroup(sim.CreateGroup(shortSighted, farSighted), "arena");
            // Both stand in formation around the entry, 4…7 from the rat's edge.
            var rat = sim.SpawnEnemy("rat", "arena", new float2(7.5f, 1.5f));

            sim.Tick();

            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(shortSighted), Is.False, "the rat is beyond 3");
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(farSighted), Is.True, "the rat is within 10");
            var ratPosition = sim.EntityManager.GetComponentData<LocalTransform>(rat).Position.xy;
            Assert.That(math.distance(sim.EntityManager.GetComponentData<MoveIntent>(farSighted).TargetPosition, ratPosition), Is.LessThan(0.01f));
        }

        [Test]
        public void LootOutsideRadius_NotPickedUp()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, SmallRadius);
            var start = sim.LocalPosition(hero);
            var tail = sim.DropItem("rat_tail", 1, "arena", new float2(8.5f, 1.5f));

            sim.Tick(20);

            Assert.That(sim.EntityManager.Exists(tail), Is.True);
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f));
        }

        /// <summary>A full bag with room in one stack: the hero passes the nearer items over, also one whose stack is full.</summary>
        [Test]
        public void FullBag_WalksToTheItemOneStackHasRoomFor()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, SmallRadius);
            int slots = sim.EntityManager.GetBuffer<InventorySlot>(hero).Length;
            for (int slot = 0; slot < slots; slot++)
            {
                sim.Put(sim.InventoryOf(hero), slot, "crystal", 999);
            }

            sim.Put(sim.InventoryOf(hero), slots - 1, "coal", 998);
            var start = sim.LocalPosition(hero);
            sim.DropItem("iron_ore", 1, "arena", start + new float2(0f, 1.5f));
            sim.DropItem("crystal", 1, "arena", start + new float2(1.5f, 0f));
            var coal = sim.DropItem("coal", 1, "arena", start + new float2(0f, 2.5f));
            sim.DropItem("rat_tail", 1, "arena", start + new float2(1.7f, 0f));

            sim.Tick();

            AssertWalksTo(sim, hero, coal);
        }

        [Test]
        public void LootEquallyNear_SmallerPersistentIdWins([Values] bool isFirstSmaller)
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, SmallRadius);
            var start = sim.LocalPosition(hero);
            var first = sim.DropItem("rat_tail", 1, "arena", start + new float2(0f, 2f));
            var second = sim.DropItem("rat_tail", 1, "arena", start + new float2(2f, 0f));
            if (!isFirstSmaller)
            {
                var firstId = sim.EntityManager.GetComponentData<PersistentId>(first);
                sim.EntityManager.SetComponentData(first, sim.EntityManager.GetComponentData<PersistentId>(second));
                sim.EntityManager.SetComponentData(second, firstId);
            }

            sim.Tick();

            AssertWalksTo(sim, hero, isFirstSmaller ? first : second);
        }

        [Test]
        public void LootSafeRadius_CountsEnemiesOutsideSearchRadius()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            Assert.That(sim.GetSingleton<SimConfig>().LootSafeRadius, Is.GreaterThan(3.4f), "precondition: the rat is within LootSafeRadius");
            var hero = Solo(sim, SmallRadius);
            var start = sim.LocalPosition(hero);
            // Edge distance 3.4: beyond the search radius, within LootSafeRadius.
            sim.SpawnEnemy("rat", "arena", new float2(5.5f, 1.5f));
            var tail = sim.DropItem("rat_tail", 1, "arena", new float2(1.5f, 3.5f));

            sim.Tick(20);

            Assert.That(sim.EntityManager.Exists(tail), Is.True, "an enemy is near, so no pickup");
            Assert.That(math.distance(sim.LocalPosition(hero), start), Is.LessThan(0.05f), "and the rat is not a target");
        }

        [Test]
        public void ManualCharacter_OrdersIgnoreRadius()
        {
            using var sim = new SimTestWorld();
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim, SmallRadius);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.SetAutoAttack(hero, false);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));

            sim.OrderManualAttack(hero, rat);
            for (int tick = 0; tick < 300 && sim.EntityManager.Exists(rat); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(rat), Is.False);
        }

        [Test]
        public void SetSearchRadius_ClampedToConfigRange()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("hero", "warrior");
            var rules = sim.GetSingleton<DecisionRules>();

            sim.SetSearchRadius(hero, 7.5f);
            Assert.That(RadiusOf(sim, hero), Is.EqualTo(7.5f));

            sim.SetSearchRadius(hero, 1f);
            Assert.That(RadiusOf(sim, hero), Is.EqualTo(rules.MinSearchRadius));

            sim.SetSearchRadius(hero, rules.MaxSearchRadius + 500f);
            Assert.That(RadiusOf(sim, hero), Is.EqualTo(rules.MaxSearchRadius));

            sim.SetSearchRadius(hero, 7.5f);
            sim.SetSearchRadius(hero, float.NaN);
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1), "not a number");
            Assert.That(RadiusOf(sim, hero), Is.EqualTo(7.5f));

            sim.SetSearchRadius(sim.Stash, 7.5f);
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1), "not a character");
        }

        [TestCase(5f, 12f)]
        [TestCase(12f, 5f)]
        public void SetSearchRadius_TwoInOneTick_LargestWins(float first, float second)
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("hero", "warrior");

            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new SetSearchRadiusRequest { Character = hero, Value = first });
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new SetSearchRadiusRequest { Character = hero, Value = second });
            sim.Tick();

            Assert.That(RadiusOf(sim, hero), Is.EqualTo(12f));
        }

        [Test]
        public void NewCharacter_GetsDefaultSearchRadius()
        {
            using var sim = new SimTestWorld();
            var rules = sim.GetSingleton<DecisionRules>();
            rules.DefaultSearchRadius = 8f;
            sim.SetSingleton(rules);

            var hero = sim.Hire("hero", "warrior");

            Assert.That(RadiusOf(sim, hero), Is.EqualTo(8f));
        }

        /// <summary>A warrior with this search radius sent alone to the arena; it stands at the entry.</summary>
        private Entity Solo(SimTestWorld sim, float radius)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SetSearchRadius(hero, radius);
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            return hero;
        }

        private void AssertWalksTo(SimTestWorld sim, Entity hero, Entity item)
        {
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.True, "it walks");
            var goal = sim.EntityManager.GetComponentData<MoveIntent>(hero).TargetPosition;
            Assert.That(goal, Is.EqualTo(sim.EntityManager.GetComponentData<LocalTransform>(item).Position.xy));
        }

        private float RadiusOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<SearchRadius>(character).Value;
        }
    }
}
