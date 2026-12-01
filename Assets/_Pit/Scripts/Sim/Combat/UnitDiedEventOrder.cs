using System;
using Pit.Sim.Core;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// This tick's UnitDiedEvents ordered by victim PersistentId, so systems that roll random numbers per death
    /// (gold, loot) do it in an order that never depends on entity indices.
    /// </summary>
    public struct UnitDiedEventOrder
    {
        private ComponentLookup<PersistentId> _persistentIds;

        public UnitDiedEventOrder(ComponentLookup<PersistentId> persistentIds)
        {
            _persistentIds = persistentIds;
        }

        /// <summary>The events of <paramref name="deaths"/> (a query over UnitDiedEvent) in victim order; the caller disposes it.</summary>
        public NativeArray<UnitDiedEvent> ToOrderedArray(EntityQuery deaths, Allocator allocator)
        {
            var events = deaths.ToComponentDataArray<UnitDiedEvent>(Allocator.Temp);
            var ordered = new NativeArray<OrderedDeath>(events.Length, Allocator.Temp);
            for (int i = 0; i < events.Length; i++)
            {
                var victim = events[i].Victim;
                ordered[i] = new OrderedDeath
                {
                    VictimId = _persistentIds.HasComponent(victim) ? _persistentIds[victim].Value : 0,
                    Event = events[i],
                };
            }

            ordered.Sort();
            var result = new NativeArray<UnitDiedEvent>(events.Length, allocator);
            for (int i = 0; i < ordered.Length; i++)
            {
                result[i] = ordered[i].Event;
            }

            events.Dispose();
            ordered.Dispose();
            return result;
        }

        private struct OrderedDeath : IComparable<OrderedDeath>
        {
            public ulong VictimId;
            public UnitDiedEvent Event;

            public int CompareTo(OrderedDeath other)
            {
                return VictimId.CompareTo(other.VictimId);
            }
        }
    }
}
