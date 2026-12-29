using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Pit.Tests.Timing
{
    /// <summary>
    /// When a timed test measured, without its warm-up. Disposed, it prints that into the test's output, where
    /// <c>tools/foreign-load.ps1</c> reads it to judge how busy other programs kept the PC just then. It allocates nothing
    /// while the test measures.
    /// </summary>
    public sealed class MeasuredTime : IDisposable
    {
        /// <summary>What a printed line starts with; the start and the end of a stretch in UTC follow.</summary>
        public const string Mark = "[Measured]";

        /// <summary>Measurements no further apart are one stretch: the script reads the load once a second.</summary>
        private const double LongestGapSeconds = 1.0;
        private const int UsualStretches = 64;

        private readonly List<(DateTime From, DateTime To)> _stretches = new List<(DateTime, DateTime)>(UsualStretches);
        private readonly TextWriter? _output;

        /// <param name="output">Where <see cref="Dispose"/> prints; the running test's output when left out.</param>
        public MeasuredTime(TextWriter? output = null)
        {
            _output = output;
        }

        /// <summary>Adds a measurement that has just ended.</summary>
        public void Add(double milliseconds)
        {
            Add(DateTime.UtcNow, milliseconds);
        }

        public void Add(DateTime end, double milliseconds)
        {
            var start = end.AddMilliseconds(-milliseconds);
            int last = _stretches.Count - 1;
            if (last >= 0 && (start - _stretches[last].To).TotalSeconds <= LongestGapSeconds)
            {
                _stretches[last] = (_stretches[last].From, end);
                return;
            }

            _stretches.Add((start, end));
        }

        public IEnumerable<string> Lines()
        {
            return _stretches.Select(stretch => string.Format(CultureInfo.InvariantCulture, "{0} {1:o} {2:o}", Mark, stretch.From, stretch.To));
        }

        public void Dispose()
        {
            var output = _output ?? TestContext.Out;
            foreach (string line in Lines())
            {
                output.WriteLine(line);
            }

            _stretches.Clear();
        }
    }
}
