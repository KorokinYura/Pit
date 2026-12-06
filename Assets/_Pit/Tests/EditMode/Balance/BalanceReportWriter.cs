using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Pit.Tests.Balance
{
    /// <summary>Writes the balance report as a Markdown table, one row per scenario, numbers in the invariant culture.</summary>
    public sealed class BalanceReportWriter
    {
        public string Write(IReadOnlyList<(BalanceSetup setup, BalanceMetrics mean)> rows, float hours, IReadOnlyList<int> seeds)
        {
            var culture = CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            text.Append("# Balance report ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm", culture)).Append('\n').Append('\n');
            text.Append(string.Format(culture, "{0} game hours per run, seeds {1}; each row is the mean over the seeds.", hours, string.Join(", ", seeds))).Append('\n').Append('\n');
            text.Append("| Scenario | Location | Class | Chars | Level | Gear | Gold/h | XP/h | Kills/h | Loot value/h | Deaths/h | End level | Tick ms |\n");
            text.Append("|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|\n");
            foreach (var (setup, mean) in rows)
            {
                text.Append(string.Format(
                    culture,
                    "| {0} | {1} | {2} | {3} | {4} | {5} | {6:0} | {7:0} | {8:0} | {9:0} | {10:0} | {11:0.0} | {12:0.00} |",
                    setup.Name,
                    setup.LocationKey,
                    setup.ClassKey,
                    setup.Characters,
                    setup.Level,
                    setup.GearKeys.Count,
                    mean.GoldPerHour,
                    mean.XpPerHour,
                    mean.KillsPerHour,
                    mean.LootValuePerHour,
                    mean.DeathsPerHour,
                    mean.EndLevel,
                    mean.TickMs)).Append('\n');
            }

            return text.ToString();
        }
    }
}
