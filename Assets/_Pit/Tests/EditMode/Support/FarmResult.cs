using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>What a <see cref="FarmRun"/>'s character did.</summary>
    public sealed class FarmResult
    {
        private readonly IReadOnlyList<ContentId> _swings;

        /// <param name="swings">The skill of each swing the character started.</param>
        public FarmResult(IReadOnlyList<int> kills, bool hasExperience, long gold, IReadOnlyList<ContentId> swings)
        {
            Kills = kills;
            HasExperience = hasExperience;
            Gold = gold;
            _swings = swings;
        }

        /// <summary>What the character killed in each third of the time.</summary>
        public IReadOnlyList<int> Kills { get; }

        public bool HasExperience { get; }

        public long Gold { get; }

        /// <summary>How many swings of the skill the character started.</summary>
        public int SwingsOf(string skillKey)
        {
            var id = new ContentId(skillKey);
            return _swings.Count(skill => skill == id);
        }
    }
}
