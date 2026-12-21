using System;
using System.Text;
using Pit.Sim.Stats;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>One stat as the interface shows it.</summary>
    [Serializable]
    public struct StatLine
    {
        public StatType Stat;
        public string Name;
        [Tooltip("One line: the stat's tooltip.")]
        public string Description;
        public StatFormat Format;

        /// <summary>Writes a number of this stat, allocating nothing once the builder is big enough.</summary>
        public readonly void Append(StringBuilder text, int value)
        {
            var number = default(NumberText);
            switch (Format)
            {
                case StatFormat.PermilleAsPercent:
                    // Always one decimal: 50 is 5.0%.
                    if (value < 0)
                    {
                        text.Append('-');
                    }

                    int permille = Math.Abs(value);
                    number.AppendWhole(text, permille / 10).Append('.');
                    number.AppendWhole(text, permille % 10).Append('%');
                    break;
                case StatFormat.Percent:
                    number.AppendWhole(text, value).Append('%');
                    break;
                default:
                    number.AppendWhole(text, value);
                    break;
            }
        }

        /// <summary>Writes how much something gives of this stat, with its sign.</summary>
        /// <param name="isPercent">The amount is a share of the stat, not a number of it.</param>
        public readonly void AppendAmount(StringBuilder text, int amount, bool isPercent)
        {
            if (amount >= 0)
            {
                text.Append('+');
            }

            AppendTotal(text, amount, isPercent);
        }

        /// <summary>
        /// Writes how much of this stat something has in all, an item's total (Yura, 2026-12-21: "Physical attack 9"): a sign
        /// only when it is negative.
        /// </summary>
        /// <param name="isPercent">The amount is a share of the stat, not a number of it.</param>
        public readonly void AppendTotal(StringBuilder text, int amount, bool isPercent)
        {
            if (!isPercent)
            {
                Append(text, amount);
                return;
            }

            // On a stat written as a percent, "+10%" is ten more of it.
            default(NumberText).AppendWhole(text, amount).Append(Format == StatFormat.Whole ? "%" : "% of total");
        }
    }
}
