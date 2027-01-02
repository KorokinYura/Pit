using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Tests.Support;
using Unity.Entities;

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

        /// <summary>The blows on tanks in each tick.</summary>
        public List<int> Blows { get; } = new List<int>();

        public List<int> Parries { get; } = new List<int>();

        /// <summary>
        /// The counters that ended in each tick with a basic attack begun at the one parried; one that the tank would have begun by
        /// itself in that tick is among them.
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
        }

        public string Describe()
        {
            return $"blows on tanks {Blows.Sum()} (most in a tick {Blows.Max()}), parries {Parries.Sum()} (most {Parries.Max()}), counters struck {Counters.Sum()} (most {Counters.Max()})";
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
                && swing.Target == counter.Target
                && skill >= 0
                && content.Skills[skill].IsBasicAttack;
        }
    }
}
