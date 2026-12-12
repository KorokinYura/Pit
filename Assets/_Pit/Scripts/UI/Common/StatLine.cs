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

        /// <summary>Writes a number of this stat.</summary>
        public readonly void Append(StringBuilder text, int value)
        {
            switch (Format)
            {
                case StatFormat.PermilleAsPercent:
                    if (value < 0)
                    {
                        text.Append('-');
                    }

                    int permille = Math.Abs(value);
                    text.Append(permille / 10).Append('.').Append(permille % 10).Append('%');
                    break;
                case StatFormat.Percent:
                    text.Append(value).Append('%');
                    break;
                default:
                    text.Append(value);
                    break;
            }
        }
    }
}
