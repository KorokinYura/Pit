using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.AI
{
    public sealed class SpawnZoneTests
    {
        private const string Arena = "arena";
        private readonly TestContent _testContent = new TestContent();

        [Test]
        public void FirstTick_EveryZoneFull()
        {
            var content = ArenaWith(
                Zone("rat", 100, 3, new int2(2, 2), new int2(3, 2), new int2(4, 2)),
                Zone("rat_king", 100, 5, new int2(6, 6), new int2(7, 6)));
            using var sim = new SimTestWorld(content, ticks: 1, decisions: false);

            Assert.That(EnemiesIn(sim, Arena, "rat").Length, Is.EqualTo(3));
            Assert.That(EnemiesIn(sim, Arena, "rat_king").Length, Is.EqualTo(5));
            var slots = Slots(sim, Arena);
            Assert.That(slots.Select(slot => slot.Zone), Is.EqualTo(new[] { 0, 0, 0, 1, 1, 1, 1, 1 }), "one slot per enemy, zones in content order");
            for (int s = 0; s < slots.Length; s++)
            {
                var expected = new ContentId(slots[s].Zone == 0 ? "rat" : "rat_king");
                Assert.That(sim.EntityManager.GetComponentData<EnemyUnit>(slots[s].AliveEnemy), Is.EqualTo(new EnemyUnit { DefinitionId = expected, SpawnSlotIndex = s }), $"slot {s}");
            }
        }

        [Test]
        public void Enemy_SpawnsOnACellCenterOfItsZone()
        {
            var centers = new[] { new float2(2.5f, 2.5f), new float2(5.5f, 3.5f), new float2(7.5f, 7.5f) };
            using var sim = new SimTestWorld(ArenaWith(Zone("rat", 1, 1, new int2(2, 2), new int2(5, 3), new int2(7, 7))), ticks: 1, decisions: false);

            for (int spawn = 0; spawn < 10; spawn++)
            {
                var rat = EnemiesIn(sim, Arena, "rat").Single();
                var position = sim.LocalPosition(rat);
                Assert.That(centers.Any(center => math.distance(center, position) < 1e-3f), Is.True, $"spawn {spawn} at {position}");
                Kill(sim, rat);
                sim.Tick();
            }
        }

        [Test]
        public void Enemy_HomeIsItsSpawnCell()
        {
            var cells = new[] { new int2(2, 2), new int2(5, 3), new int2(7, 7) };
            using var sim = new SimTestWorld(ArenaWith(Zone("rat", 1, 1, cells)), ticks: 1, decisions: false);

            for (int spawn = 0; spawn < 10; spawn++)
            {
                var rat = EnemiesIn(sim, Arena, "rat").Single();
                var home = Home(sim, Arena, rat);
                Assert.That(math.distance(home, sim.LocalPosition(rat)), Is.LessThan(1e-3f), $"spawn {spawn}: home is where it spawned");
                Assert.That(cells, Does.Contain((int2)math.floor(home)), $"spawn {spawn}");
                Assert.That(math.frac(home), Is.EqualTo(new float2(0.5f, 0.5f)), $"spawn {spawn}: the cell's center");
                Kill(sim, rat);
                sim.Tick();
            }
        }

        [Test]
        public void Death_SlotRespawnsAfterRespawnTicks()
        {
            using var sim = new SimTestWorld(ArenaWith(Zone("rat", 50, 2, new int2(2, 2), new int2(6, 6))), ticks: 1, decisions: false);
            var slotsBefore = Slots(sim, Arena);
            var victim = slotsBefore[1].AliveEnemy;

            Kill(sim, victim);
            uint deathTick = sim.CurrentTick;

            var slots = Slots(sim, Arena);
            Assert.That(sim.EntityManager.Exists(victim), Is.False);
            Assert.That(slots[1].RespawnTick, Is.EqualTo(deathTick + 50));
            Assert.That(slots[0], Is.EqualTo(slotsBefore[0]), "the other slot is untouched");

            sim.Tick(49);
            Assert.That(EnemiesIn(sim, Arena, "rat").Length, Is.EqualTo(1));

            sim.Tick();
            Assert.That(EnemiesIn(sim, Arena, "rat").Length, Is.EqualTo(2));
            var respawned = Slots(sim, Arena)[1].AliveEnemy;
            Assert.That(sim.EntityManager.GetComponentData<EnemyUnit>(respawned).SpawnSlotIndex, Is.EqualTo(1));
        }

        [Test]
        public void Respawn_RollsANewCell()
        {
            var cells = new[] { new int2(1, 1), new int2(8, 1), new int2(1, 8), new int2(8, 8) };
            using var sim = new SimTestWorld(ArenaWith(Zone("rat", 1, 1, cells)), ticks: 1, decisions: false);
            var used = new HashSet<int2>();

            for (int spawn = 0; spawn < 20; spawn++)
            {
                var rat = EnemiesIn(sim, Arena, "rat").Single();
                used.Add((int2)math.floor(Home(sim, Arena, rat)));
                Kill(sim, rat);
                sim.Tick();
            }

            Assert.That(used.Count, Is.GreaterThan(1), "each respawn rolls its cell again");
        }

        [Test]
        public void FirstTick_CountUpToCells_EveryEnemyOnItsOwnCell()
        {
            var content = ArenaWith(
                Zone("rat", 100, 4, new int2(1, 1), new int2(2, 1), new int2(3, 1), new int2(4, 1)),
                Zone("rat_king", 100, 3, new int2(1, 6), new int2(2, 6), new int2(3, 6), new int2(4, 6), new int2(5, 6)));
            using var sim = new SimTestWorld(content, ticks: 1, decisions: false);

            foreach (var enemyKey in new[] { "rat", "rat_king" })
            {
                var homes = EnemiesIn(sim, Arena, enemyKey).Select(enemy => Home(sim, Arena, enemy)).ToArray();
                Assert.That(homes, Is.Unique, enemyKey);
            }
        }

        [Test]
        public void Respawn_NeverTakesAHeldCellWhileOneIsFree()
        {
            using var sim = new SimTestWorld(ArenaWith(Zone("rat", 1, 3, new int2(1, 1), new int2(8, 1), new int2(1, 8), new int2(8, 8))), ticks: 1, decisions: false);

            for (int round = 0; round < 15; round++)
            {
                Kill(sim, Slots(sim, Arena)[round % 3].AliveEnemy);
                sim.Tick();

                var homes = Slots(sim, Arena).Select(slot => Home(sim, Arena, slot.AliveEnemy)).ToArray();
                Assert.That(homes, Is.Unique, $"round {round}");
            }
        }

        [Test]
        public void Respawn_LastFreeCell_DrawsNothing()
        {
            using var sim = new SimTestWorld(ArenaWith(Zone("rat", 1, 2, new int2(2, 2), new int2(7, 7))), ticks: 1, decisions: false);
            var victim = Slots(sim, Arena)[0].AliveEnemy;
            var freedHome = Home(sim, Arena, victim);
            Kill(sim, victim);
            uint before = sim.GetSingleton<SimRandom>().Value.state;

            sim.Tick();

            Assert.That(Home(sim, Arena, Slots(sim, Arena)[0].AliveEnemy), Is.EqualTo(freedHome), "the only free cell");
            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(before), "a roll that cannot change the result draws nothing");
        }

        /// <summary>Enemies on cells of their own stand still at home; two on one cell would keep nudging each other.</summary>
        [Test]
        public void IdleZoneEnemies_SettleAtHome()
        {
            using var sim = new SimTestWorld(ArenaWith(Zone("rat", 100, 2, new int2(5, 5), new int2(6, 5))));

            sim.Tick(200);

            foreach (var rat in EnemiesIn(sim, Arena, "rat"))
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(rat), Is.False);
                Assert.That(math.length(sim.EntityManager.GetComponentData<PhysicsVelocity>(rat).Linear), Is.LessThan(1e-3f));
            }
        }

        [Test]
        public void Death_SlotWaitsItsOwnZonesRespawnTicks()
        {
            using var sim = new SimTestWorld(ArenaWith(Zone("rat", 50, 1, new int2(2, 2)), Zone("rat_king", 80, 1, new int2(6, 6))), ticks: 1, decisions: false);

            Kill(sim, Slots(sim, Arena)[1].AliveEnemy);

            Assert.That(Slots(sim, Arena)[1].RespawnTick, Is.EqualTo(sim.CurrentTick + 80));
        }

        [Test]
        public void ZoneSmallerThanCount_SpawnsAll()
        {
            using var sim = new SimTestWorld(ArenaWith(Zone("rat", 100, 4, new int2(5, 5))), ticks: 1, decisions: false);

            var rats = EnemiesIn(sim, Arena, "rat");
            Assert.That(rats.Length, Is.EqualTo(4));
            foreach (var rat in rats)
            {
                Assert.That(Home(sim, Arena, rat), Is.EqualTo(new float2(5.5f, 5.5f)));
            }
        }

        /// <summary>The cellar's rat king: a one-cell zone with one enemy, as a spawn point was.</summary>
        [Test]
        public void OneCellZone_SpawnsLikeAPoint_DrawsNothing()
        {
            using var sim = new SimTestWorld(new TestContent().Create(), seed: 5);
            sim.DisableDecisions();
            uint before = sim.GetSingleton<SimRandom>().Value.state;

            sim.Tick();

            var king = EnemiesIn(sim, "cellar", "rat_king").Single();
            Assert.That(math.distance(sim.LocalPosition(king), new float2(6.5f, 6.5f)), Is.LessThan(1e-3f));
            Assert.That(Home(sim, "cellar", king), Is.EqualTo(new float2(6.5f, 6.5f)));
            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(before), "a roll that cannot change the result draws nothing");
        }

        [Test]
        public void SameSeed_SameSpawnCells()
        {
            var cells = new List<int2>();
            for (int x = 1; x <= 8; x++)
            {
                for (int y = 1; y <= 8; y++)
                {
                    cells.Add(new int2(x, y));
                }
            }

            Assert.That(SpawnHomes(7, cells.ToArray()), Is.EqualTo(SpawnHomes(7, cells.ToArray())));
        }

        private float2[] SpawnHomes(uint seed, int2[] cells)
        {
            using var sim = new SimTestWorld(ArenaWith(Zone("rat", 100, 6, cells)), seed);
            sim.DisableDecisions();
            sim.Tick();
            return Slots(sim, Arena).Select(slot => Home(sim, Arena, slot.AliveEnemy)).ToArray();
        }

        private SpawnZoneDefinition Zone(string enemy, int respawnTicks, int count, params int2[] cells)
        {
            var zone = _testContent.Zone(enemy, respawnTicks, cells);
            zone.Count = count;
            return zone;
        }

        private ContentDefinitions ArenaWith(params SpawnZoneDefinition[] zones)
        {
            var content = _testContent.Create();
            content.Locations.Find(location => location.Key == Arena).SpawnZones.AddRange(zones);
            return content;
        }

        private void Kill(SimTestWorld sim, Entity unit)
        {
            sim.RequestDamage(unit, 100000);
            sim.Tick();
        }

        private SpawnSlotState[] Slots(SimTestWorld sim, string locationKey)
        {
            return sim.EntityManager.GetBuffer<SpawnSlotState>(sim.GetLocation(locationKey)).AsNativeArray().ToArray();
        }

        /// <summary>The enemy's home in its location's coordinates.</summary>
        private float2 Home(SimTestWorld sim, string locationKey, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<HomePosition>(enemy).Value - sim.EntityManager.GetComponentData<Location>(sim.GetLocation(locationKey)).Origin;
        }

        private Entity[] EnemiesIn(SimTestWorld sim, string locationKey, string enemyKey)
        {
            var id = new ContentId(enemyKey);
            int index = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(locationKey)).Index;
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<LocationId>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            return enemies.ToArray()
                .Where(enemy => sim.EntityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId == id && sim.EntityManager.GetSharedComponent<LocationId>(enemy).Index == index)
                .ToArray();
        }
    }
}
