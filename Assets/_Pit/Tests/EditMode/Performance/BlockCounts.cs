using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The hits that the tanks of a crowd in a stance took, tick by tick, and what their shields did with them. For a crowd whose
    /// enemies strike with physical skills alone and where nobody is stunned or pushed: there every hit on a shield is rolled.
    /// </summary>
    public sealed class BlockCounts
    {
        private const int Sure = 1000;

        private readonly ContentId _stance;
        private readonly ContentId _wall = new ContentId("shield_wall_fx");

        /// <param name="stance">Empty for a crowd without one, which is never looked at.</param>
        public BlockCounts(string stance)
        {
            _stance = stance.Length > 0 ? new ContentId(stance) : default;
        }

        /// <summary>The hits on tanks in each tick, arrows too.</summary>
        public List<int> Hits { get; } = new List<int>();

        /// <summary>Those of them that drew a random number for the block.</summary>
        public List<int> Rolls { get; } = new List<int>();

        public List<int> Blocks { get; } = new List<int>();

        /// <summary>The arrows among the blocked hits.</summary>
        public List<int> BlockedShots { get; } = new List<int>();

        /// <summary>The blocks to be expected in each tick: the chances of the tanks hit, added up.</summary>
        public List<double> Expected { get; } = new List<double>();

        /// <summary>The tanks whose stance is on and awake after each tick.</summary>
        public List<int> Awake { get; } = new List<int>();

        /// <summary>The tanks behind a Shield wall after each tick.</summary>
        public List<int> Walls { get; } = new List<int>();

        /// <summary>The tanks that were behind one after any tick.</summary>
        public HashSet<Entity> Walled { get; } = new HashSet<Entity>();

        /// <summary>The lowest BlockDefense of any tank after any tick, in hundredths of a point.</summary>
        public int LeastDefense { get; private set; } = int.MaxValue;

        /// <summary>Call it after every measured tick, while every tank lives.</summary>
        public void Look(SimTestWorld sim, IReadOnlyList<Entity> tanks)
        {
            var stats = tanks.ToDictionary(tank => tank, tank => sim.EntityManager.GetComponentData<FinalStats>(tank).Value);
            var hits = sim.Events<HitEvent>().Where(hit => !hit.IsOverTime && stats.ContainsKey(hit.Target)).ToArray();
            int[] chances = hits.Select(hit => stats[hit.Target]).Select(struck => struck.BlockDefense > 0 ? struck.BlockChance : 0).ToArray();
            Hits.Add(hits.Length);
            Rolls.Add(chances.Count(chance => chance is > 0 and < Sure));
            Expected.Add(chances.Sum() / (double)Sure);
            Blocks.Add(hits.Count(hit => hit.IsBlocked));
            BlockedShots.Add(hits.Count(hit => hit.IsBlocked && hit.IsShot));
            Awake.Add(tanks.Count(tank => sim.EntityManager.GetBuffer<ActiveToggle>(tank, true).AsNativeArray().Any(toggle => toggle.SkillId == _stance && !toggle.IsAsleep)));
            var walled = tanks.Where(tank => sim.EntityManager.GetBuffer<ActiveEffect>(tank, true).AsNativeArray().Any(effect => effect.EffectId == _wall)).ToArray();
            Walls.Add(walled.Length);
            Walled.UnionWith(walled);
            LeastDefense = Math.Min(LeastDefense, stats.Values.Min(tank => tank.BlockDefense));
        }

        public string Describe()
        {
            return $"hits on tanks {Hits.Sum()} (most in a tick {Hits.Max()}), rolls {Rolls.Sum()} (most {Rolls.Max()}), blocks {Blocks.Sum()} of {Expected.Sum():F0} expected, arrows among them {BlockedShots.Sum()}; " +
                $"tanks in their stance after a tick {Awake.Average():F1} (fewest {Awake.Min()}), behind a Shield wall {Walls.Average():F1} ({Walled.Count} of them in all); the lowest BlockDefense {LeastDefense} hundredths";
        }
    }
}
