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
        [Tooltip("Named only where something changes the stat (tooltips, item cards): the stats window has no row for it.")]
        public bool IsInTooltipsOnly;
        [Tooltip("Its row starts a group in the stats window: a gap stands above it.")]
        public bool StartsGroup;

        /// <summary>
        /// Writes a number of this stat as a character has it, allocating nothing once the builder is big enough; not of one in
        /// tiles, which no window shows.
        /// </summary>
        /// <param name="perInterval">How a character's regeneration ends: <see cref="ContentFacts.PerInterval"/>.</param>
        public readonly void Append(StringBuilder text, int value, string perInterval)
        {
            var number = default(NumberText);
            switch (Format)
            {
                case StatFormat.PermilleAsPercent:
                    AppendOneDecimal(text, value).Append('%');
                    break;
                case StatFormat.Percent:
                    number.AppendWhole(text, value).Append('%');
                    break;
                case StatFormat.PerInterval:
                    // Hundredths of a point, cut to a tenth.
                    AppendOneDecimal(text, value / 10).Append(perInterval);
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

            AppendPart(text, amount, isPercent);
        }

        /// <summary>
        /// Writes how much of this stat something has in all, an item's total (Yura, 2026-12-21: "Physical attack 9"): a sign
        /// only when it is negative, except a regeneration's number, which keeps its plus (Yura, 2026-12-28: "+2").
        /// </summary>
        /// <param name="isPercent">The amount is a share of the stat, not a number of it.</param>
        public readonly void AppendTotal(StringBuilder text, int amount, bool isPercent)
        {
            if (Format == StatFormat.PerInterval && !isPercent)
            {
                AppendAmount(text, amount, isPercent);
                return;
            }

            AppendPart(text, amount, isPercent);
        }

        /// <summary>Writes a number something gives of this stat without a plus, as one part of a total.</summary>
        /// <param name="isPercent">The amount is a share of the stat, not a number of it.</param>
        public readonly void AppendPart(StringBuilder text, int amount, bool isPercent)
        {
            var number = default(NumberText);
            if (isPercent)
            {
                // On a stat written as a percent, "+10%" is ten more of it.
                bool isWrittenAsPercent = Format == StatFormat.PermilleAsPercent || Format == StatFormat.Percent;
                number.AppendWhole(text, amount).Append(isWrittenAsPercent ? "% of total" : "%");
                return;
            }

            if (Format == StatFormat.PerInterval)
            {
                // What something gives is in whole points, not in the stat's hundredths, and says no step.
                number.AppendWhole(text, amount);
                return;
            }

            if (Format == StatFormat.Tiles)
            {
                AppendTiles(text, amount);
                return;
            }

            // No step: a regeneration is written above.
            Append(text, amount, perInterval: "");
        }

        /// <summary>A distance in tenths of a tile: "1 tile", "1.5 tiles", and "0" alone.</summary>
        private readonly void AppendTiles(StringBuilder text, int tenths)
        {
            default(NumberText).AppendTenths(text, tenths);
            if (tenths != 0)
            {
                text.Append(tenths == 10 || tenths == -10 ? " tile" : " tiles");
            }
        }

        /// <summary>A number of tenths, always with its decimal: 50 is 5.0.</summary>
        private readonly StringBuilder AppendOneDecimal(StringBuilder text, int tenths)
        {
            if (tenths < 0)
            {
                text.Append('-');
            }

            var number = default(NumberText);
            int size = Math.Abs(tenths);
            number.AppendWhole(text, size / 10).Append('.');
            return number.AppendWhole(text, size % 10);
        }
    }
}
