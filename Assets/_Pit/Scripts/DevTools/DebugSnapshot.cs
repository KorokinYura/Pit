using System.Collections.Generic;

namespace Pit.DevTools
{
    /// <summary>What the debug panel shows, read from the world in one go.</summary>
    public sealed class DebugSnapshot
    {
        public DebugSnapshot(uint tick, long gold, int activeCharacterLimit, IReadOnlyList<CharacterRow> characters, IReadOnlyList<GroupRow> groups, IReadOnlyList<string> locationKeys, IReadOnlyList<string> classKeys, IReadOnlyList<string> rejections)
        {
            Tick = tick;
            Gold = gold;
            ActiveCharacterLimit = activeCharacterLimit;
            Characters = characters;
            Groups = groups;
            LocationKeys = locationKeys;
            ClassKeys = classKeys;
            Rejections = rejections;
        }

        public uint Tick { get; }

        public long Gold { get; }

        public int ActiveCharacterLimit { get; }

        /// <summary>Sorted by PersistentId.</summary>
        public IReadOnlyList<CharacterRow> Characters { get; }

        /// <summary>Sorted by PersistentId.</summary>
        public IReadOnlyList<GroupRow> Groups { get; }

        /// <summary>Every location but the hub, in definition order: where a group can be sent.</summary>
        public IReadOnlyList<string> LocationKeys { get; }

        /// <summary>Starter classes first, each part in content order.</summary>
        public IReadOnlyList<string> ClassKeys { get; }

        /// <summary>Reasons of rejected commands, newest first, at most DevToolsConfig.RejectionCount.</summary>
        public IReadOnlyList<string> Rejections { get; }
    }
}
