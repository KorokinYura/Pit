using System.Collections.Generic;
using Pit.Presentation.Roster;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.UI.Groups
{
    /// <summary>The group the player is putting together: the characters chosen from the pool, in order, and its target mode.</summary>
    public sealed class NewGroup
    {
        private readonly List<RosterCharacter> _chosen = new List<RosterCharacter>();

        public IReadOnlyList<RosterCharacter> Chosen => _chosen;

        public GroupTargetMode Mode { get; set; } = GroupTargetMode.Defend;

        /// <summary>Starts anew.</summary>
        public void Clear()
        {
            _chosen.Clear();
            Mode = GroupTargetMode.Defend;
        }

        public bool Has(Entity character)
        {
            return IndexIn(_chosen, character) >= 0;
        }

        /// <summary>Chooses a character, or lets a chosen one go.</summary>
        public void Toggle(in RosterCharacter character)
        {
            int index = IndexIn(_chosen, character.Character);
            if (index >= 0)
            {
                _chosen.RemoveAt(index);
            }
            else
            {
                _chosen.Add(character);
            }
        }

        /// <summary>Moves a chosen character to an index of the list as it is now; another one is left where it is.</summary>
        public void Move(Entity character, int index)
        {
            int from = IndexIn(_chosen, character);
            if (from < 0)
            {
                return;
            }

            var moved = _chosen[from];
            _chosen.RemoveAt(from);
            _chosen.Insert(index > from ? index - 1 : index, moved);
        }

        /// <summary>Drops those no longer in the pool and takes the rest as they are now.</summary>
        public void Sync(IReadOnlyList<RosterCharacter> pool)
        {
            for (int i = _chosen.Count - 1; i >= 0; i--)
            {
                int index = IndexIn(pool, _chosen[i].Character);
                if (index < 0)
                {
                    _chosen.RemoveAt(i);
                }
                else
                {
                    _chosen[i] = pool[index];
                }
            }
        }

        /// <summary>Somebody is chosen, and the active characters stay within the limit.</summary>
        public bool CanBeCreated(RosterSnapshot roster)
        {
            return _chosen.Count > 0 && roster.ActiveCount + _chosen.Count <= roster.ActiveLimit;
        }

        private int IndexIn(IReadOnlyList<RosterCharacter> characters, Entity character)
        {
            for (int i = 0; i < characters.Count; i++)
            {
                if (characters[i].Character == character)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
