using System;
using System.Collections.Generic;
using System.Linq;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// A marker's times in some measured frames, in milliseconds, without the broken ones: in some frames the profiler reads
    /// near <see cref="long.MinValue"/>, likely of a marker still open on a worker thread when the frame ended.
    /// </summary>
    public sealed class MarkerReadings
    {
        /// <param name="readings">Per frame, the marker's time; null when the profiler has no such marker.</param>
        public MarkerReadings(IEnumerable<double?> readings)
        {
            foreach (double? reading in readings)
            {
                if (reading >= 0.0)
                {
                    Known.Add(reading.Value);
                }
                else if (reading != null)
                {
                    LeftOut++;
                }
            }
        }

        public List<double> Known { get; } = new List<double>();

        /// <summary>How many frames had a broken reading.</summary>
        public int LeftOut { get; }

        /// <summary>NaN when no reading is known, as <see cref="Worst"/>.</summary>
        public double Average => Known.DefaultIfEmpty(double.NaN).Average();

        public double Worst => Known.DefaultIfEmpty(double.NaN).Max();

        /// <summary>For the printout, behind the times: how many frames were left out; empty when none was.</summary>
        public string Note => LeftOut > 0 ? $" ({LeftOut} frames with a broken reading left out)" : string.Empty;
    }
}
