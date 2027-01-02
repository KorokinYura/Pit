using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The blows that the tanks of a crowd with two swords took, tick by tick, and what came of them where the tanks know Parry. For
    /// a crowd whose enemies strike from near with physical skills alone and where nobody is stunned or pushed: there every blow
    /// is rolled.
    /// </summary>
    public sealed class ParryCounts
    {
        /// <summary>Both chances of such a tank in permille: nearly sure, and still both are rolled.</summary>
        public const int ChancePermille = 900;

        // When each tank's basic attack was to be ready again after the last look: a counter makes it ready at once.
        private readonly Dictionary<Entity, uint> _readyTicks = new Dictionary<Entity, uint>();

        /// <summary>The blows on tanks in each tick.</summary>
        public List<int> Blows { get; } = new List<int>();

        public List<int> Parries { get; } = new List<int>();

        /// <summary>
        /// The counters that ended in each tick with a basic attack begun at the one parried, while the tank's own was still cooling
        /// down: one it could have begun by itself in that tick doesn't count.
        /// </summary>
        public List<int> Counters { get; } = new List<int>();

        /// <summary>The parries to be expected of these blows from tanks who know Parry.</summary>
        public double Expected => Blows.Sum() * ChancePermille / (double)Parry.MaxPermille;

        /// <summary>Call it after every measured tick.</summary>
        public void Look(SimTestWorld sim, IReadOnlyList<Entity> tanks)
        {
            var blows = sim.Events<HitEvent>().Where(hit => !hit.IsOverTime && !hit.IsShot && tanks.Contains(hit.Target)).ToArray();
            Blows.Add(blows.Length);
            Parries.Add(blows.Count(hit => hit.IsParried));
            Counters.Add(tanks.Count(tank => HasJustCountered(sim, tank)));
            foreach (var tank in tanks)
            {
                _readyTicks[tank] = ReadyTickOf(sim, tank);
            }
        }

        public string Describe()
        {
            return $"blows on tanks {Blows.Sum()} (most in a tick {Blows.Max()}), parries {Parries.Sum()} (most {Parries.Max()}), counters struck {Counters.Sum()} (most {Counters.Max()})";
        }

        /// <summary>When the tank's basic attack is ready again; 0 when it never struck or has no cooldowns any more.</summary>
        private uint ReadyTickOf(SimTestWorld sim, Entity tank)
        {
            uint ready = 0;
            if (!sim.EntityManager.HasBuffer<SkillCooldown>(tank))
            {
                return ready;
            }

            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            foreach (var cooldown in sim.EntityManager.GetBuffer<SkillCooldown>(tank, true))
            {
                int skill = content.FindSkill(cooldown.SkillId);
                ready = skill >= 0 && content.Skills[skill].IsBasicAttack ? math.max(ready, cooldown.ReadyTick) : ready;
            }

            return ready;
        }

        private bool HasJustCountered(SimTestWorld sim, Entity tank)
        {
            var entities = sim.EntityManager;
            // A disabled Counter and a disabled Swing keep their last values.
            if (!entities.HasComponent<Swing>(tank) || entities.IsComponentEnabled<Counter>(tank))
            {
                return false;
            }

            var counter = entities.GetComponentData<Counter>(tank);
            var swing = entities.GetComponentData<Swing>(tank);
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            int skill = content.FindSkill(swing.SkillId);
            return counter.Target != Entity.Null
                && counter.StartTick + (uint)sim.GetSingleton<CombatRules>().CounterDelayTicks == sim.CurrentTick
                && swing.StartTick == sim.CurrentTick
                // Not the second blow of its own attack, which starts anew.
                && swing.HitIndex == 0
                && swing.Target == counter.Target
                && skill >= 0
                && content.Skills[skill].IsBasicAttack
                && _readyTicks.TryGetValue(tank, out uint ready)
                && ready > sim.CurrentTick;
        }
    }
}
