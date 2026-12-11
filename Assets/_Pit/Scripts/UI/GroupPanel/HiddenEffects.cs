using System.Collections.Generic;

namespace Pit.UI.GroupPanel
{
    /// <summary>The groups whose effects the player hid, by their PersistentIds, while the game runs.</summary>
    public sealed class HiddenEffects
    {
        private readonly HashSet<ulong> _groups = new HashSet<ulong>();

        /// <summary>Goes up with every change.</summary>
        public uint Version { get; private set; }

        public bool Has(ulong group)
        {
            return _groups.Contains(group);
        }

        /// <summary>Hides a group's effects, or shows them again.</summary>
        public void Toggle(ulong group)
        {
            if (!_groups.Remove(group))
            {
                _groups.Add(group);
            }

            Version++;
        }
    }
}
