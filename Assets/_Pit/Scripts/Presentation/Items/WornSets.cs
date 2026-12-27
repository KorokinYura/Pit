using System;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Presentation.Items
{
    /// <summary>
    /// The set pieces a character wears, as the item card shows them (Plan 06 M2 Task 6): which of each worn set's items
    /// are worn, how many count and which steps are reached, all asked of the simulation's rule (SetPieces) when read, so
    /// the interface counts nothing. The default value is read from no one: an item of no one's (a stash's, a shop's),
    /// whose card counts the selected character's instead.
    /// </summary>
    public readonly struct WornSets : IEquatable<WornSets>
    {
        /// <summary>The steps of a set that can be told reached: the width of a set's bitmask of reached steps.</summary>
        private const int MaxSteps = 32;

        // The bake puts set items only on the four armor slots: at most four worn pieces of at most four sets.
        private readonly FixedList32Bytes<ContentId> _pieces;
        private readonly FixedList64Bytes<WornSet> _sets;

        /// <summary>Reads a character's equipment, read-only, against the content; an item or a set missing from it counts nothing.</summary>
        public WornSets(DynamicBuffer<EquipmentSlot> worn, ref ContentBlob content)
        {
            var equipment = worn.AsNativeArray();
            IsRead = true;
            _pieces = default;
            _sets = default;
            var rule = default(SetPieces);
            var sets = rule.FindWornSets(equipment, ref content);
            for (int i = 0; i < sets.Length && _sets.Length < _sets.Capacity; i++)
            {
                ref var set = ref content.Sets[sets[i]];
                var setId = set.Id;
                int count = rule.CountWorn(ref set, equipment);
                int reached = 0;
                for (int step = 0; step < set.Steps.Length && step < MaxSteps; step++)
                {
                    reached |= rule.IsReached(ref set.Steps[step], count) ? 1 << step : 0;
                }

                _sets.Add(new WornSet(setId, count, reached));
                for (int piece = 0; piece < set.ItemIds.Length && _pieces.Length < _pieces.Capacity; piece++)
                {
                    if (rule.IsWorn(set.ItemIds[piece], equipment))
                    {
                        _pieces.Add(set.ItemIds[piece]);
                    }
                }
            }
        }

        /// <summary>Read from a character, even one wearing no set piece; false for the default value.</summary>
        public bool IsRead { get; }

        /// <summary>Whether a set's item is worn (an enhanced one counts as its template).</summary>
        public bool IsWorn(ContentId item)
        {
            // A copy: the list's Contains takes it by reference.
            var pieces = _pieces;
            return pieces.Contains(item);
        }

        /// <summary>The set's worn count; 0 for a set none of whose items is worn.</summary>
        public int CountOf(ContentId set) => TryFind(set, out var worn) ? worn.Count : 0;

        /// <summary>Whether the set's step, by its index in the set's steps, is reached.</summary>
        public bool IsReached(ContentId set, int step) => TryFind(set, out var worn) && step >= 0 && step < MaxSteps && (worn.Reached & (1 << step)) != 0;

        public bool Equals(WornSets other) => IsRead == other.IsRead && _pieces.Equals(other._pieces) && _sets.Equals(other._sets);

        public override bool Equals(object? obj) => obj is WornSets other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(IsRead, _pieces.Length, _sets.Length);

        private bool TryFind(ContentId set, out WornSet found)
        {
            foreach (var worn in _sets)
            {
                if (worn.Set == set)
                {
                    found = worn;
                    return true;
                }
            }

            found = default;
            return false;
        }

        private readonly struct WornSet : IEquatable<WornSet>
        {
            public readonly ContentId Set;
            public readonly int Count;
            /// <summary>A bit per reached step, by its index.</summary>
            public readonly int Reached;

            public WornSet(ContentId set, int count, int reached)
            {
                Set = set;
                Count = count;
                Reached = reached;
            }

            public bool Equals(WornSet other) => Set == other.Set && Count == other.Count && Reached == other.Reached;

            public override bool Equals(object? obj) => obj is WornSet other && Equals(other);

            public override int GetHashCode() => HashCode.Combine(Set, Count, Reached);
        }
    }
}
