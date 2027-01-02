using System;
using Pit.Sim.Content;
using Unity.Collections;

namespace Pit.Sim.Items
{
    /// <summary>
    /// The set pieces a character wears, each with the one set it counts for (an enhanced piece as its template), and its body
    /// armor's type, which breaks the ties. SetPieces deals them out.
    /// </summary>
    public struct DealtPieces : IEquatable<DealtPieces>
    {
        /// <summary>The worn body armor's, of whatever set or of none; None without one.</summary>
        public readonly ArmorType Armor;
        // The bake puts set items only on the four armor slots, so at most four (the list holds 7).
        private FixedList64Bytes<DealtPiece> _pieces;

        public DealtPieces(ArmorType armor)
        {
            Armor = armor;
            _pieces = default;
        }

        public void Add(ContentId item, ContentId set)
        {
            if (_pieces.Length < _pieces.Capacity)
            {
                _pieces.Add(new DealtPiece { Item = item, Set = set });
            }
        }

        /// <summary>How many pieces count for the set.</summary>
        public readonly int CountOf(ContentId set)
        {
            int count = 0;
            for (int i = 0; i < _pieces.Length; i++)
            {
                count += _pieces[i].Set == set ? 1 : 0;
            }

            return count;
        }

        /// <summary>The set a worn item counts for; none for one that isn't worn or is of no set.</summary>
        public readonly ContentId SetOf(ContentId item)
        {
            for (int i = 0; i < _pieces.Length; i++)
            {
                if (_pieces[i].Item == item)
                {
                    return _pieces[i].Set;
                }
            }

            return default;
        }

        public readonly bool Equals(DealtPieces other)
        {
            return Armor == other.Armor && _pieces.Equals(other._pieces);
        }

        public override readonly bool Equals(object obj)
        {
            return obj is DealtPieces other && Equals(other);
        }

        public override readonly int GetHashCode()
        {
            return HashCode.Combine((int)Armor, _pieces.Length);
        }

        private struct DealtPiece
        {
            public ContentId Item;
            public ContentId Set;
        }
    }
}
