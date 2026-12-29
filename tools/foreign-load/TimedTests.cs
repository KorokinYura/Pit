using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Pit.ForeignLoad
{
    /// <summary>A timed test of a run and when it measured.</summary>
    public sealed class TimedTest
    {
        /// <summary>What a test prints for each stretch it measured in (MeasuredTime, in the tests' code).</summary>
        private const string Mark = @"^\[Measured\] (\S+) (\S+?)\r?$";

        /// <summary>What NUnit says of any broken expectation, one line for each.</summary>
        private const string Expectation = @"^\s*Expected: ";

        /// <summary>What it says of a broken ceiling: Is.LessThan of a double (the d; a count or a distance has none), or GroupPanelFieldTests' list of all it broke.</summary>
        private const string Ceiling = @"^\s*(?:the ceilings the frames broke\r?\n\s*Expected: <empty>|Expected: less than [^\s]+d\r?$)";

        /// <param name="result">NUnit's result; its label is <c>Error</c> for a test that threw.</param>
        /// <param name="message">Why it failed.</param>
        /// <param name="output">What the test printed. Without a mark in it (a test that failed before it measured) the whole test counts.</param>
        /// <param name="start">The test's start and end as the results file has them.</param>
        public TimedTest(string name, string result, string label, string message, string output, string start, string end)
        {
            Name = name;
            IsPassed = result == "Passed";
            IsOverCeiling = !IsPassed && label != "Error" && Count(message, Ceiling) > 0 && Count(message, Ceiling) == Count(message, Expectation);
            Stretches = new List<Stretch>();
            foreach (Match match in Regex.Matches(output ?? string.Empty, Mark, RegexOptions.Multiline))
            {
                Stretches.Add(new Stretch(Utc(match.Groups[1].Value), Utc(match.Groups[2].Value)));
            }

            IsMarked = Stretches.Count > 0;
            if (!IsMarked)
            {
                Stretches.Add(new Stretch(Utc(start), Utc(end)));
            }
        }

        public string Name { get; private set; }

        public bool IsPassed { get; private set; }

        /// <summary>Whether it failed for nothing but a broken ceiling, the one failure that noise can cause.</summary>
        public bool IsOverCeiling { get; private set; }

        /// <summary>Whether it printed when it measured.</summary>
        public bool IsMarked { get; private set; }

        public List<Stretch> Stretches { get; private set; }

        /// <summary>The foreign load while it measured.</summary>
        public LoadSummary Load { get; internal set; }

        private int Count(string text, string pattern)
        {
            return Regex.Matches(text ?? string.Empty, pattern, RegexOptions.Multiline).Count;
        }

        private DateTime Utc(string time)
        {
            return DateTime.Parse(time, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
        }
    }

    /// <summary>
    /// The timed tests of a run, judged one by one: over a long run's average a short disturbance would not show. A test is
    /// noisy when the foreign load took more than a limit on average while it measured.
    /// </summary>
    public sealed class TimedTests
    {
        private readonly LoadRecord _record;
        private readonly double _cpuLimit;
        private readonly double _gpuLimit;
        private readonly List<TimedTest> _tests = new List<TimedTest>();

        /// <param name="cpuLimit">Percent of all processors.</param>
        /// <param name="gpuLimit">Percent of the graphics card's engine.</param>
        public TimedTests(LoadRecord record, double cpuLimit, double gpuLimit)
        {
            _record = record;
            _cpuLimit = cpuLimit;
            _gpuLimit = gpuLimit;
        }

        public int Count
        {
            get { return _tests.Count; }
        }

        public List<TimedTest> Noisy
        {
            get { return _tests.FindAll(IsNoisy); }
        }

        /// <summary>The passed ones that did not tell when they measured, so that the whole test was judged.</summary>
        public List<TimedTest> Unmarked
        {
            get { return _tests.FindAll(test => test.IsPassed && !test.IsMarked); }
        }

        /// <summary>The ones red for a ceiling broken in noise, which says nothing about the code.</summary>
        public List<TimedTest> NoisyFailed
        {
            get { return _tests.FindAll(test => test.IsOverCeiling && IsNoisy(test)); }
        }

        /// <summary>The foreign load over all the time in which any of them measured.</summary>
        public LoadSummary Load
        {
            get
            {
                var stretches = new List<Stretch>();
                foreach (var test in _tests)
                {
                    stretches.AddRange(test.Stretches);
                }

                return _record.Over(stretches);
            }
        }

        public void Add(TimedTest test)
        {
            test.Load = _record.Over(test.Stretches);
            _tests.Add(test);
        }

        /// <summary>A regular expression for Unity's -testFilter that matches just these names. A quote or a semicolon would end it on the command line.</summary>
        public string FilterOf(IEnumerable<string> names)
        {
            var patterns = new List<string>();
            foreach (string name in names)
            {
                patterns.Add(Regex.Escape(name).Replace('"', '.').Replace(';', '.'));
            }

            return "^(?:" + string.Join("|", patterns.ToArray()) + ")$";
        }

        /// <summary>The limits that the test's load passed, for the reader; empty for a quiet test.</summary>
        public string Excess(TimedTest test)
        {
            var passed = new List<string>();
            // A load that isn't a number is over no limit.
            if (test.Load.CpuAverage > _cpuLimit)
            {
                passed.Add(Over("processor", _cpuLimit));
            }

            if (test.Load.GpuAverage > _gpuLimit)
            {
                passed.Add(Over("graphics card", _gpuLimit));
            }

            return string.Join(", ", passed.ToArray());
        }

        private string Over(string part, double limit)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0} over {1} %", part, limit);
        }

        private bool IsNoisy(TimedTest test)
        {
            return Excess(test).Length > 0;
        }
    }
}
