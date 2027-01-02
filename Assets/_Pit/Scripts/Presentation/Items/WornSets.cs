using System;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Presentation.Items
{
    /// <summary>
    /// The set pieces a character wears, as the item card shows them (Plan 06 M2 Task 6): which set each counts for, how many
    /// count for a set, which steps are reached and which of its sets an item shows, all asked of the simulation's rule
    /// (SetPieces), so the interface counts nothing. The default value is read from no one: an item of no one's (a stash's, a
    /// shop's), whose card counts the selected character's instead.
    /// </summary>
    public readonly struct WornSets : IEquatable<WornSets>
    {
        /// <summary>The steps of a set that can be told reached: the width of a set's bitmask of reached steps.</summary>
        private const int MaxSteps = 32;

        // The worn body armor's type is in it too: another one can change the set an item shows with no other piece changed.
        private readonly DealtPieces _pieces;
        // Only of the sets with a reached step: at most four, as the pieces.
        private readonly FixedList64Bytes<ReachedSteps> _reached;

        /// <summary>Reads a character's equipment, read-only, against the content; an item or a set missing from it counts nothing.</summary>
        public WornSets(DynamicBuffer<EquipmentSlot> worn, ref ContentBlob content)
        {
            var rule = default(SetPieces);
            IsRead = true;
            _pieces = rule.Deal(worn.AsNativeArray(), ref content);
            _reached = default;
            for (int i = 0; i < content.Sets.Length && _reached.Length < _reached.Capacity; i++)
            {
                ref var set = ref content.Sets[i];
                int count = _pieces.CountOf(set.Id);
                int reached = 0;
                for (int step = 0; step < set.Steps.Length && step < MaxSteps; step++)
                {
                    reached |= rule.IsReached(ref set.Steps[step], count) ? 1 << step : 0;
                }

                if (reached != 0)
                {
                    _reached.Add(new ReachedSteps { Set = set.Id, Steps = reached });
                }
            }
        }

        /// <summary>Read from a character, even one wearing no set piece; false for the default value.</summary>
        public bool IsRead { get; }

        /// <summary>Whether an item is worn and counts for this set (an enhanced one counts as its template).</summary>
        public bool IsCounted(ContentId set, ContentId item) => !set.IsNone && _pieces.SetOf(item) == set;

        /// <summary>How many worn pieces count for the set.</summary>
        public int CountOf(ContentId set) => _pieces.CountOf(set);

        /// <summary>The one of its sets an item shows, worn or not (SetPieces.ShownSetOf); none for an item of no set.</summary>
        public ContentId SetOf(ref ItemBlob item, ref ContentBlob content) => default(SetPieces).ShownSetOf(ref item, _pieces, ref content);

        /// <summary>Whether the set's step, by its index in the set's steps, is reached.</summary>
        public bool IsReached(ContentId set, int step)
        {
            int steps = 0;
            foreach (var reached in _reached)
            {
                steps = reached.Set == set ? reached.Steps : steps;
            }

            return step >= 0 && step < MaxSteps && (steps & (1 << step)) != 0;
        }

        public bool Equals(WornSets other) => IsRead == other.IsRead && _pieces.Equals(other._pieces) && _reached.Equals(other._reached);

        public override bool Equals(object? obj) => obj is WornSets other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(IsRead, _pieces, _reached.Length);

        private struct ReachedSteps
        {
            public ContentId Set;
            /// <summary>A bit per reached step, by its index.</summary>
            public int Steps;
        }
    }
}
