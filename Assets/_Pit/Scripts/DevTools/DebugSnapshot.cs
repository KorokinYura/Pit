using System.Collections.Generic;

namespace Pit.DevTools
{
    /// <summary>What the debug panel shows, read from the world in one go.</summary>
    public sealed class DebugSnapshot
    {
        public DebugSnapshot(uint tick, long gold, int activeCharacterLimit, bool hasSearchRange, float minSearchRadius, float maxSearchRadius, IReadOnlyList<CharacterRow> characters, IReadOnlyList<GroupRow> groups, IReadOnlyList<string> locationKeys, IReadOnlyList<string> classKeys, AppearanceKeys appearanceKeys, IReadOnlyList<string> rejections)
        {
            Tick = tick;
            Gold = gold;
            ActiveCharacterLimit = activeCharacterLimit;
            HasSearchRange = hasSearchRange;
            MinSearchRadius = minSearchRadius;
            MaxSearchRadius = maxSearchRadius;
            Characters = characters;
            Groups = groups;
            LocationKeys = locationKeys;
            ClassKeys = classKeys;
            AppearanceKeys = appearanceKeys;
            Rejections = rejections;
        }

        public uint Tick { get; }

        public long Gold { get; }

        public int ActiveCharacterLimit { get; }

        /// <summary>
        /// False in a frame without DecisionRules (a rebaked config subscene streaming in again): the search range below is
        /// then 0…0 and must not be shown.
        /// </summary>
        public bool HasSearchRange { get; }

        /// <summary>The range a character's search distance can be set to (DecisionRules).</summary>
        public float MinSearchRadius { get; }

        public float MaxSearchRadius { get; }

        /// <summary>Sorted by PersistentId.</summary>
        public IReadOnlyList<CharacterRow> Characters { get; }

        /// <summary>Sorted by PersistentId.</summary>
        public IReadOnlyList<GroupRow> Groups { get; }

        /// <summary>Every location but the hub, in definition order: where a group can be sent.</summary>
        public IReadOnlyList<string> LocationKeys { get; }

        /// <summary>Starter classes first, each part in content order.</summary>
        public IReadOnlyList<string> ClassKeys { get; }

        /// <summary>The look options a character can be given.</summary>
        public AppearanceKeys AppearanceKeys { get; }

        /// <summary>Reasons of rejected commands, newest first, at most DevToolsConfig.RejectionCount.</summary>
        public IReadOnlyList<string> Rejections { get; }
    }
}
