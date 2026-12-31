using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Roster;
using Pit.Sim.Setup;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Balance
{
    /// <summary>
    /// Plays balance scenarios headless, each run in a fresh world, as a player who leaves a group farming: hires the
    /// characters (the wallet holds just the hire cost before each hire and is emptied after the last, so gold counts from
    /// 0), sets their level, equips the gear, groups and sends them; the BalanceSession then plays the game hours.
    /// </summary>
    public sealed class BalanceRun
    {
        private const int SecondsPerHour = 3600;
        private const int SecondsPerMinute = 60;
        // More stacks than a run can farm: a full stash would leave loot out of the report's loot value.
        private const int StashCapacity = int.MaxValue;

        private readonly ContentDefinitions _content;
        private readonly ISimSettings _settings;
        private readonly BalanceLoadout _loadout;
        private readonly Dictionary<ContentId, ItemDefinition> _items;

        public BalanceRun(ContentDefinitions content, ISimSettings settings)
        {
            _content = content;
            _settings = settings;
            _loadout = new BalanceLoadout(content);
            _items = content.Items.ToDictionary(item => new ContentId(item.Key));
        }

        /// <summary>Plays the whole run at once.</summary>
        public BalanceMetrics Run(BalanceSetup setup, int seed, float hours, int unloadEveryMinutes)
        {
            using var session = Start(setup, seed, hours, unloadEveryMinutes);
            session.Advance(int.MaxValue);
            return session.Finish();
        }

        /// <summary>Sets the scenario up and sends the group; the caller plays the session and disposes it.</summary>
        public BalanceSession Start(BalanceSetup setup, int seed, float hours, int unloadEveryMinutes)
        {
            if (seed <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(seed), seed, "A seed is positive: the world's random rejects 0.");
            }

            var gearSlots = _loadout.Place(setup.GearKeys);
            var config = _settings.CreateSimConfig();
            var economy = _settings.CreateEconomyRules();
            int ticks = (int)Math.Round(hours * SecondsPerHour * config.TicksPerSecond);
            int unloadEveryTicks = Math.Max(1, unloadEveryMinutes * SecondsPerMinute * config.TicksPerSecond);

            var sim = new SimTestWorld(_content, (uint)seed, _settings, stashCapacity: StashCapacity);
            try
            {
                // The wallet, the stash and the locations exist from the first tick.
                sim.Tick();
                var characters = Hire(sim, setup, economy);
                foreach (var character in characters)
                {
                    sim.SetLevel(character, setup.Level);
                    for (int i = 0; i < gearSlots.Count; i++)
                    {
                        sim.Equip(character, setup.GearKeys[i], gearSlots[i]);
                    }
                }

                var group = sim.CreateGroup(characters);
                if (group == Entity.Null)
                {
                    throw new InvalidOperationException($"'{setup.Name}': the group of {characters.Length} was rejected.");
                }

                sim.SendGroup(group, setup.LocationKey);
                if (sim.EntityManager.GetComponentData<Group>(group).Location == Entity.Null)
                {
                    throw new InvalidOperationException($"'{setup.Name}': the group could not be sent to '{setup.LocationKey}'.");
                }

                var xpTotals = new XpTotals(_settings.CreateLevelingRules());
                return new BalanceSession(sim, group, new ContentId(setup.LocationKey), economy, xpTotals, _items, hours, ticks, unloadEveryTicks);
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        private Entity[] Hire(SimTestWorld sim, BalanceSetup setup, EconomyRules economy)
        {
            var characters = new Entity[setup.Characters];
            for (int i = 0; i < characters.Length; i++)
            {
                sim.Gold = economy.CalculateHireCost(i, 0);
                characters[i] = sim.Hire($"{setup.ClassKey} {i + 1}", setup.ClassKey);
                if (characters[i] == Entity.Null)
                {
                    throw new InvalidOperationException($"'{setup.Name}': hiring '{setup.ClassKey}' {i + 1} was rejected.");
                }
            }

            sim.Gold = 0;
            return characters;
        }
    }
}
