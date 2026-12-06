namespace Pit.Tests.Balance
{
    /// <summary>What one balance run (or the mean of several) measured, per game hour where it says so.</summary>
    public readonly struct BalanceMetrics
    {
        public BalanceMetrics(double goldPerHour, double xpPerHour, double killsPerHour, double lootValuePerHour, double deathsPerHour, double endLevel, double tickMs)
        {
            GoldPerHour = goldPerHour;
            XpPerHour = xpPerHour;
            KillsPerHour = killsPerHour;
            LootValuePerHour = lootValuePerHour;
            DeathsPerHour = deathsPerHour;
            EndLevel = endLevel;
            TickMs = tickMs;
        }

        /// <summary>Gold the wallet gained, counted from an empty wallet after the hires.</summary>
        public double GoldPerHour { get; }

        /// <summary>Experience all the run's characters earned together.</summary>
        public double XpPerHour { get; }

        /// <summary>Deaths of units that are not the run's characters.</summary>
        public double KillsPerHour { get; }

        /// <summary>The sell value (EconomyRules.CalculateSellPrice) of every item that reached the stash.</summary>
        public double LootValuePerHour { get; }

        /// <summary>Deaths of the run's characters.</summary>
        public double DeathsPerHour { get; }

        /// <summary>The characters' mean level at the end.</summary>
        public double EndLevel { get; }

        /// <summary>Wall-clock milliseconds per simulation tick.</summary>
        public double TickMs { get; }
    }
}
