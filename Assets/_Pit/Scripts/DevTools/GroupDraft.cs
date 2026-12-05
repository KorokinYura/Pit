using System.Collections.Generic;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>The pool characters the player ticked for a new group, until the group is created.</summary>
    public sealed class GroupDraft
    {
        private readonly List<Entity> _ticked = new List<Entity>();
        /// <summary>The pool of the last synced snapshot, in PersistentId order.</summary>
        private readonly List<Entity> _pool = new List<Entity>();

        public int Count => _ticked.Count;

        public void Toggle(Entity character)
        {
            if (!_ticked.Remove(character))
            {
                _ticked.Add(character);
            }
        }

        public bool Contains(Entity character)
        {
            return _ticked.Contains(character);
        }

        /// <summary>Remembers the snapshot's pool and drops ticked characters that left it.</summary>
        public void Sync(DebugSnapshot snapshot)
        {
            _pool.Clear();
            foreach (var row in snapshot.Characters)
            {
                if (row.IsInPool)
                {
                    _pool.Add(row.Entity);
                }
            }

            _ticked.RemoveAll(character => !_pool.Contains(character));
        }

        /// <summary>The ticked characters in the synced pool's order (any not synced yet last), and clears the draft.</summary>
        public IReadOnlyList<Entity> Take()
        {
            var taken = new List<Entity>(_ticked.Count);
            foreach (var character in _pool)
            {
                if (_ticked.Contains(character))
                {
                    taken.Add(character);
                }
            }

            foreach (var character in _ticked)
            {
                if (!taken.Contains(character))
                {
                    taken.Add(character);
                }
            }

            _ticked.Clear();
            return taken;
        }
    }
}
