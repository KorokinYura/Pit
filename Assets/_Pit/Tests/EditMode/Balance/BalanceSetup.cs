using System.Collections.Generic;

namespace Pit.Tests.Balance
{
    /// <summary>What one balance run needs, by content key: where it farms, with whom, at which level and in what gear.</summary>
    public sealed class BalanceSetup
    {
        public BalanceSetup(string name, string locationKey, string classKey, int characters, int level, IReadOnlyList<string> gearKeys)
        {
            Name = name;
            LocationKey = locationKey;
            ClassKey = classKey;
            Characters = characters;
            Level = level;
            GearKeys = gearKeys;
        }

        public string Name { get; }

        public string LocationKey { get; }

        public string ClassKey { get; }

        /// <summary>How many characters of the class farm together in one group.</summary>
        public int Characters { get; }

        public int Level { get; }

        /// <summary>The items each character wears, placed in order into the first free slot they fit.</summary>
        public IReadOnlyList<string> GearKeys { get; }
    }
}
