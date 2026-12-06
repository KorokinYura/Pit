using Pit.Sim.Progression;
using Pit.Sim.Roster;

namespace Pit.Tests.Support
{
    /// <summary>Experience a character earned in total: everything spent on passed levels plus the current pool.</summary>
    public sealed class XpTotals
    {
        private readonly LevelingRules _rules;

        public XpTotals(LevelingRules rules)
        {
            _rules = rules;
        }

        public long Of(Character character)
        {
            long total = character.Xp;
            for (int level = 1; level < character.Level; level++)
            {
                total += _rules.CalculateXpToNextLevel(level);
            }

            return total;
        }
    }
}
