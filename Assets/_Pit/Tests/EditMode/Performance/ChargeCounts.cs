using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Performance
{
    /// <summary>What the charges of a crowd did, tick by tick: those that started, the units on their run and the blows that landed.</summary>
    public sealed class ChargeCounts
    {
        private readonly ContentId _charge;
        // The end of each run the last tick left going, by who runs.
        private Dictionary<Entity, uint> _runs = new Dictionary<Entity, uint>();

        /// <param name="charge">The skill the crowd charges with.</param>
        public ChargeCounts(ContentId charge)
        {
            _charge = charge;
        }

        /// <summary>The charges that started in each tick.</summary>
        public List<int> Started { get; } = new List<int>();

        /// <summary>The units on their run after each tick.</summary>
        public List<int> Running { get; } = new List<int>();

        /// <summary>The blows that ended a charge in each tick.</summary>
        public List<int> Landed { get; } = new List<int>();

        /// <summary>Call it after every tick, first after one that isn't counted.</summary>
        public void Look(SimTestWorld sim, bool isCounted)
        {
            var runs = new Dictionary<Entity, uint>();
            // Enableable: only the units on their run.
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Charge>());
            using var units = query.ToEntityArray(Allocator.Temp);
            foreach (var unit in units)
            {
                runs[unit] = sim.EntityManager.GetComponentData<Charge>(unit).EndTick;
            }

            if (isCounted)
            {
                Started.Add(runs.Count(run => !_runs.TryGetValue(run.Key, out uint end) || end != run.Value));
                Running.Add(runs.Count);
                Landed.Add(CountLanded(sim));
            }

            _runs = runs;
        }

        public string Describe()
        {
            return $"charges started {Started.Sum()}, blows landed {Landed.Sum()}; units on their run {Running.Average():F2} (most {Running.Max()})";
        }

        /// <summary>The charges' blows due in the last tick; a disabled Swing keeps its last values.</summary>
        private int CountLanded(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(new EntityQueryDesc { All = new[] { ComponentType.ReadOnly<Swing>() }, Options = EntityQueryOptions.IgnoreComponentEnabledState });
            using var swings = query.ToComponentDataArray<Swing>(Allocator.Temp);
            uint tick = sim.CurrentTick;
            return swings.Count(swing => swing.SkillId == _charge && swing.ImpactTick == tick);
        }
    }
}
