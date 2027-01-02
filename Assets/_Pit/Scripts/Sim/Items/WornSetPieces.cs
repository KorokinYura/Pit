using System;
using Pit.Sim.Content;
using Unity.Collections;

namespace Pit.Sim.Items
{
    /// <summary>
    /// The set pieces a character wears (an enhanced piece as its template), how many of them each set counts and which sets give
    /// their bonuses. SetPieces reads them.
    /// </summary>
    public struct WornSetPieces : IEquatable<WornSetPieces>
    {
        /// <summary>The worn body armor's, of whatever set or of none, which breaks the ties; None without one.</summary>
        public readonly ArmorType Armor;
        // The bake puts set items only on the four armor slots, and a piece in three sets at most, its armor in one: at most
        // four pieces (the list holds 7) of ten sets (15).
        private FixedList32Bytes<ContentId> _pieces;
        private FixedList128Bytes<SetCount> _sets;
        // They share no worn piece, so at most four (the list holds 7).
        private FixedList32Bytes<ContentId> _giving;

        public WornSetPieces(ArmorType armor)
        {
            Armor = armor;
            _pieces = default;
            _sets = default;
            _giving = default;
        }

        /// <summary>The sets with a worn piece, each once.</summary>
        public readonly FixedList128Bytes<SetCount> Sets => _sets;

        /// <summary>Adds a worn item and counts it in each of its sets; one of no set is left out.</summary>
        public void Add(ref ItemBlob item)
        {
            if (item.SetIds.Length == 0 || _pieces.Length == _pieces.Capacity)
            {
                return;
            }

            _pieces.Add(item.Id);
            for (int i = 0; i < item.SetIds.Length; i++)
            {
                Count(item.SetIds[i]);
            }
        }

        /// <summary>The set gives the bonuses its count reaches.</summary>
        public void GiveBonuses(ContentId set)
        {
            if (_giving.Length < _giving.Capacity)
            {
                _giving.Add(set);
            }
        }

        /// <summary>Whether the item is a worn set piece.</summary>
        public readonly bool IsWorn(ContentId item)
        {
            return Has(_pieces, item);
        }

        /// <summary>How many of the set's pieces are worn.</summary>
        public readonly int CountOf(ContentId set)
        {
            for (int i = 0; i < _sets.Length; i++)
            {
                if (_sets[i].Set == set)
                {
                    return _sets[i].Count;
                }
            }

            return 0;
        }

        /// <summary>Whether the set gives the bonuses its count reaches: no other set that shares a worn piece with it does.</summary>
        public readonly bool GivesBonuses(ContentId set)
        {
            return Has(_giving, set);
        }

        /// <summary>The same pieces under an armor of the same type: the sets follow from them.</summary>
        public readonly bool Equals(WornSetPieces other)
        {
            return Armor == other.Armor && _pieces.Equals(other._pieces);
        }

        public override readonly bool Equals(object obj)
        {
            return obj is WornSetPieces other && Equals(other);
        }

        public override readonly int GetHashCode()
        {
            return HashCode.Combine((int)Armor, _pieces.Length);
        }

        private readonly bool Has(in FixedList32Bytes<ContentId> ids, ContentId id)
        {
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] == id)
                {
                    return true;
                }
            }

            return false;
        }

        private void Count(ContentId set)
        {
            for (int i = 0; i < _sets.Length; i++)
            {
                if (_sets[i].Set == set)
                {
                    _sets[i] = new SetCount { Set = set, Count = _sets[i].Count + 1 };
                    return;
                }
            }

            if (_sets.Length < _sets.Capacity)
            {
                _sets.Add(new SetCount { Set = set, Count = 1 });
            }
        }

        /// <summary>A set and how many of its pieces are worn.</summary>
        public struct SetCount
        {
            public ContentId Set;
            public int Count;
        }
    }
}
