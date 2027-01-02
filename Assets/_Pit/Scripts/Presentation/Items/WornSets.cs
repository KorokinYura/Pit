using System;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Presentation.Items
{
    /// <summary>
    /// The set pieces a character wears, as the item card shows them (Plan 06 M2 Task 6): which are worn, how many of a set,
    /// which steps are reached and which of its sets an item shows, all asked of the simulation's rule
    /// (SetPieces), so the interface counts nothing. The default value is read from no one: an item of no one's (a stash's, a
    /// shop's), whose card counts the selected character's instead.
    /// </summary>
    public readonly struct WornSets : IEquatable<WornSets>
    {
        // The worn body armor's type is in it too: another one can change the set an item shows with no other piece changed.
        private readonly WornSetPieces _pieces;

        /// <summary>Reads a character's equipment, read-only, against the content; an item or a set missing from it counts nothing.</summary>
        public WornSets(DynamicBuffer<EquipmentSlot> worn, ref ContentBlob content)
        {
            IsRead = true;
            _pieces = default(SetPieces).Read(worn.AsNativeArray(), ref content);
        }

        /// <summary>Read from a character, even one wearing no set piece; false for the default value.</summary>
        public bool IsRead { get; }

        /// <summary>Whether an item is a worn set piece (an enhanced one counts as its template).</summary>
        public bool IsWorn(ContentId item) => _pieces.IsWorn(item);

        /// <summary>How many of the set's pieces are worn.</summary>
        public int CountOf(ContentId set) => _pieces.CountOf(set);

        /// <summary>The one of its sets an item shows, worn or not (SetPieces.ShownSetOf); none for an item of no set.</summary>
        public ContentId SetOf(ref ItemBlob item, ref ContentBlob content) => default(SetPieces).ShownSetOf(ref item, _pieces, ref content);

        /// <summary>
        /// Whether the set's step of this many pieces is reached. So it is too when another set that shares worn pieces gives the
        /// bonus (SetPieces): their first steps are the same.
        /// </summary>
        public bool IsReached(ContentId set, int pieces) => default(SetPieces).IsReached(pieces, CountOf(set));

        public bool Equals(WornSets other) => IsRead == other.IsRead && _pieces.Equals(other._pieces);

        public override bool Equals(object? obj) => obj is WornSets other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(IsRead, _pieces);
    }
}
