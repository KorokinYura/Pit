using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Loot;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// What the search for loot costs where it is dearest: characters among calm enemies with full bags, so that each looks
    /// through every item on the ground in every tick and finds none it could take. Printed, no ceiling. A file of its own, so that
    /// it also runs on an older commit, to compare; so it doesn't mark its measured time (MeasuredTime) either.
    /// </summary>
    [Category("Performance")]
    public sealed class LootBesideCalmEnemiesTests
    {
        private const int Locations = 12;
        private const int CharactersPerLocation = 20;
        private const int RatsPerLocation = 24;
        private const int GroupSize = 8;
        private const int WarmUpTicks = CrowdRun.WarmUpTicks;
        private const int MeasuredTicks = CrowdRun.MeasuredTicks;
        private const string Buff = "battle_cry";
        private const string Item = "rat_tail";
        private readonly int2 _size = new int2(30, 30);

        /// <summary>
        /// Open locations; the characters' auto-attack is off and only Battle cry is looped, so nobody ever provokes a rat. The plain
        /// ticks give the times, a second world run system by system the decisions' share.
        /// </summary>
        [Test]
        public void FullBags_CalmRats_Printed([Values(0, 100, 300)] int itemsPerLocation)
        {
            double[] ticks = Measure(itemsPerLocation, null).OrderBy(ms => ms).ToArray();
            var split = new Dictionary<string, double>();
            Measure(itemsPerLocation, split);

            double all = split.Values.Sum();
            double decisions = split.Single(system => system.Key.EndsWith(nameof(CharacterDecisionSystem))).Value;
            TestContext.WriteLine($"[Stress] {Locations} open locations, {CharactersPerLocation} characters with full bags and {RatsPerLocation} calm rats each, {itemsPerLocation} items a location: " +
                $"{ticks.Average():F3} ms per tick (average), p99 {ticks[(int)(MeasuredTicks * 0.99)]:F3} ms, worst {ticks[MeasuredTicks - 1]:F3} ms; " +
                $"by system {nameof(CharacterDecisionSystem)} {decisions / MeasuredTicks:F3} of {all / MeasuredTicks:F3} ms ({100.0 * decisions / all:F1} %)");
        }

        /// <summary>Each measured tick's milliseconds; with <paramref name="split"/> the ticks run system by system and add their times to it.</summary>
        private double[] Measure(int itemsPerLocation, Dictionary<string, double>? split)
        {
            var content = new CrowdedContent().Create(Locations, RatsPerLocation, _size);
            content.Enemies.Find(enemy => enemy.Key == "rat").Temperament = Temperament.Passive;
            using var sim = new SimTestWorld(content);
            var config = sim.GetSingleton<SimConfig>();
            config.GroundItemDespawnTicks = 1_000_000;
            sim.SetSingleton(config);
            sim.Tick();
            sim.ActiveCharacterLimit = Locations * CharactersPerLocation;
            // An older commit may have no such limit: leave the line out there.
            sim.CharacterLimit = Locations * CharactersPerLocation;
            for (int location = 0; location < Locations; location++)
            {
                SendCharacters(sim, location);
                DropItems(sim, location, itemsPerLocation);
            }

            sim.Tick(WarmUpTicks);
            var milliseconds = new double[MeasuredTicks];
            var stopwatch = new Stopwatch();
            for (int tick = 0; tick < MeasuredTicks; tick++)
            {
                stopwatch.Restart();
                if (split != null)
                {
                    sim.TickBySystem(split);
                }
                else
                {
                    sim.Tick();
                }

                stopwatch.Stop();
                milliseconds[tick] = stopwatch.Elapsed.TotalMilliseconds;
            }

            AssertRatsCalm(sim);
            Assert.That(sim.CountEntitiesWith<GroundItem>(), Is.EqualTo(Locations * itemsPerLocation), "every item still lies there");
            return milliseconds;
        }

        private void SendCharacters(SimTestWorld sim, int location)
        {
            var members = Enumerable.Range(0, CharactersPerLocation).Select(index => HireFullyLoaded(sim, $"tank{location}_{index}")).ToArray();
            for (int first = 0; first < members.Length; first += GroupSize)
            {
                sim.SendGroup(sim.CreateGroup(members.Skip(first).Take(GroupSize).ToArray()), $"crowd{location}");
            }
        }

        private Entity HireFullyLoaded(SimTestWorld sim, string name)
        {
            var character = sim.Hire(name, "tank");
            Assert.That(character, Is.Not.EqualTo(Entity.Null), "precondition: every hire was accepted");
            for (int slot = 0; slot < sim.BarOf(character).Length; slot++)
            {
                sim.PutOnBar(character, slot);
            }

            sim.PutOnBar(character, 0, Buff, isLooped: true);
            sim.SetAutoAttack(character, false);
            int slots = sim.EntityManager.GetBuffer<InventorySlot>(character).Length;
            for (int slot = 0; slot < slots; slot++)
            {
                sim.Put(sim.InventoryOf(character), slot, "crystal", 1);
            }

            return character;
        }

        /// <summary>On a square grid over the whole location.</summary>
        private void DropItems(SimTestWorld sim, int location, int count)
        {
            int columns = (int)math.ceil(math.sqrt(count));
            for (int i = 0; i < count; i++)
            {
                var place = 1f + new float2(i % columns, i / columns) * (new float2(_size) - 2f) / columns;
                sim.DropItem(Item, 1, $"crowd{location}", place);
            }
        }

        private void AssertRatsCalm(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<EnemyTarget>(), ComponentType.ReadOnly<LastAttacker>());
            using var targets = query.ToComponentDataArray<EnemyTarget>(Allocator.Temp);
            using var attackers = query.ToComponentDataArray<LastAttacker>(Allocator.Temp);
            Assert.That(targets.Length, Is.GreaterThanOrEqualTo(Locations * RatsPerLocation), "the rats are there");
            Assert.That(targets.ToArray().Select(target => target.Value), Is.All.EqualTo(Entity.Null), "nobody is after anyone");
            Assert.That(attackers.ToArray().Select(attacker => attacker.Unit), Is.All.EqualTo(Entity.Null), "nobody was hit");
        }
    }
}
