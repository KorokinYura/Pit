using System.Collections.Generic;
using Pit.UI.Common;
using Unity.Collections;

namespace Pit.UI.Skills
{
    /// <summary>
    /// The skills of one character's class and the others it knows, as its window lists them. <see cref="SkillsReader"/> fills it
    /// in place.
    /// </summary>
    public sealed class SkillsSnapshot
    {
        private readonly List<SkillRow> _rows = new List<SkillRow>();

        public FixedString64Bytes Name { get; private set; }

        public bool IsDead { get; private set; }

        /// <summary>What the character brings to its skills, for their names and tooltips.</summary>
        public SkillUser User { get; private set; }

        /// <summary>
        /// The class's starting skills, then those it can learn, in its order; last the known ones it doesn't teach, in the order
        /// learned.
        /// </summary>
        public IReadOnlyList<SkillRow> Rows => _rows;

        /// <summary>Returns whether anything differs from before, as the other setters do.</summary>
        internal bool SetOwner(in FixedString64Bytes name, bool isDead)
        {
            bool isChanged = name != Name || isDead != IsDead;
            Name = name;
            IsDead = isDead;
            return isChanged;
        }

        internal bool SetUser(in SkillUser user)
        {
            bool isChanged = !user.Equals(User);
            User = user;
            return isChanged;
        }

        internal bool SetRow(int index, in SkillRow row)
        {
            if (index == _rows.Count)
            {
                _rows.Add(row);
                return true;
            }

            if (_rows[index].Equals(row))
            {
                return false;
            }

            _rows[index] = row;
            return true;
        }

        /// <summary>How many rows there are.</summary>
        internal bool EndRowsAt(int count)
        {
            if (_rows.Count <= count)
            {
                return false;
            }

            _rows.RemoveRange(count, _rows.Count - count);
            return true;
        }
    }
}
