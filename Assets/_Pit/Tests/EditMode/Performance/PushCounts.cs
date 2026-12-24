using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Movement;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Performance
{
    /// <summary>What the force waves of a crowd did, tick by tick: the pushes that started and the units in flight.</summary>
    public sealed class PushCounts
    {
        // The end of each flight the last tick left going, by who flies.
        private Dictionary<Entity, uint> _flights = new Dictionary<Entity, uint>();

        /// <summary>The pushes that started in each tick, one that replaced another too.</summary>
        public List<int> Started { get; } = new List<int>();

        /// <summary>The units a push carried after each tick.</summary>
        public List<int> Flying { get; } = new List<int>();

        /// <summary>Call it after every tick, first after one that isn't counted.</summary>
        public void Look(SimTestWorld sim, bool isCounted)
        {
            var flights = new Dictionary<Entity, uint>();
            // Enableable: only the units a push carries.
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Push>());
            using var units = query.ToEntityArray(Allocator.Temp);
            foreach (var unit in units)
            {
                flights[unit] = sim.EntityManager.GetComponentData<Push>(unit).EndTick;
            }

            if (isCounted)
            {
                // One that starts later over the same distance ends later.
                Started.Add(flights.Count(flight => !_flights.TryGetValue(flight.Key, out uint end) || end != flight.Value));
                Flying.Add(flights.Count);
            }

            _flights = flights;
        }

        public string Describe()
        {
            return $"pushes started {Started.Sum()}, per tick {Started.Average():F2} (most {Started.Max()}); units in flight {Flying.Average():F2} (most {Flying.Max()})";
        }
    }
}
