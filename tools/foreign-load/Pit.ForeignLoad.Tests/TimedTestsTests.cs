using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Pit.ForeignLoad.Tests
{
    public sealed class TimedTestsTests
    {
        private const string Quiet = "Pit.Quiet";
        private const string Noisy = "Pit.Noisy(1920,1080).Frame(\"a;b\")";
        private const string Output = "[Perf] 5 ms\n[Measured] 2026-12-29T01:00:01.0000000Z 2026-12-29T01:00:02.0000000Z\r\n[Measured] 2026-12-29T01:00:04.5000000Z 2026-12-29T01:00:05.0000000Z\n";
        private const string Ceiling = "  Expected: less than 5.0d\n  But was:  6.0d\n";
        private static readonly DateTime Start = new DateTime(2026, 12, 29, 1, 0, 0, DateTimeKind.Utc);

        [Test]
        public void Stretches_AreTheMarkedOnes()
        {
            var test = new TimedTest(Quiet, "Passed", null, null, Output, "2026-12-29 01:00:00Z", "2026-12-29 01:00:09Z");

            Assert.That(test.Stretches.Select(stretch => (stretch.From - Start).TotalSeconds), Is.EqualTo(new[] { 1.0, 4.5 }));
            Assert.That(test.Stretches.Select(stretch => (stretch.To - Start).TotalSeconds), Is.EqualTo(new[] { 2.0, 5.0 }));
        }

        [Test]
        public void Stretches_WithoutMarks_AreTheWholeTest()
        {
            var test = new TimedTest(Quiet, "Failed", null, Ceiling, null, "2026-12-29 01:00:00Z", "2026-12-29 01:00:09Z");

            Assert.That(test.Stretches.Single().From, Is.EqualTo(Start));
            Assert.That(test.Stretches.Single().To, Is.EqualTo(Start.AddSeconds(9)));
        }

        [TestCase(20, 101, true)]
        [TestCase(101, 20, true)]
        [TestCase(30, 30, false)]
        public void Test_IsNoisy_WhenItsOwnLoadIsOverALimit(double cpuLimit, double gpuLimit, bool isNoisy)
        {
            Assert.That(Tests(cpuLimit, gpuLimit, true).Noisy.Any(), Is.EqualTo(isNoisy));
        }

        [TestCase(20, 101, "processor over 20 %")]
        [TestCase(101, 12.5, "graphics card over 12.5 %")]
        [TestCase(20, 20, "processor over 20 %, graphics card over 20 %")]
        public void Excess_NamesOnlyTheLimitsPassed(double cpuLimit, double gpuLimit, string excess)
        {
            var tests = Tests(cpuLimit, gpuLimit, true);

            Assert.That(tests.Excess(tests.Noisy.Single()), Is.EqualTo(excess));
        }

        [Test]
        public void NoisyFailed_AreTheRedOnesMeasuredInNoise()
        {
            var tests = Tests(20, 101, false);

            Assert.That(tests.Noisy.Select(test => test.Name), Is.EqualTo(new[] { Noisy }));
            Assert.That(tests.NoisyFailed.Select(test => test.Name), Is.EqualTo(new[] { Noisy }));
            Assert.That(Tests(20, 101, true).NoisyFailed, Is.Empty);
        }

        [TestCase(null, "  the average\n  Expected: less than 16.6667d\n  But was:  17.02d\n", true)]
        [TestCase(null, "  Expected: less than 5.0d\n  But was:  6.0d\n  Expected: less than 9.5d\r\n  But was:  10.0d\r\n", true)]
        [TestCase(null, "  the ceilings the frames broke\n  Expected: <empty>\n  But was:  < \"the average: 17.02 ms, not under 16.7 ms\" >\n", true)]
        [TestCase(null, "  units off the screen\n  Expected: <empty>\n  But was:  < 5 >\n", false)]
        [TestCase(null, "  Expected: less than 5.0d\n  But was:  6.0d\n  tanks alive\n  Expected: 24\n  But was:  0\n", false)]
        [TestCase(null, "  no effect was left out\n  Expected: less than 1000\n  But was:  1000\n", false)]
        [TestCase(null, "  the camera stopped\n  Expected: less than 0.02f\n  But was:  0.3f\n", false)]
        [TestCase(null, "  Expected: less than or equal to 5\n  But was:  6\n", false)]
        [TestCase(null, "Unhandled log message: '[Exception] NullReferenceException'", false)]
        [TestCase("Error", "  Expected: less than 5.0d\n  But was:  6.0d\nTearDown : System.Exception", false)]
        [TestCase(null, null, false)]
        public void NoisyFailed_HoldsBrokenCeilingsOnly(string label, string message, bool isExcused)
        {
            Assert.That(Tests(20, 101, false, label, message).NoisyFailed.Any(), Is.EqualTo(isExcused));
        }

        [Test]
        public void Unmarked_AreThePassedOnesJudgedAsAWhole()
        {
            var tests = Tests(101, 101, true);
            tests.Add(new TimedTest("Pit.Marked", "Passed", null, null, Output, "2026-12-29 01:00:00Z", "2026-12-29 01:00:09Z"));

            Assert.That(tests.Unmarked.Select(test => test.Name), Is.EqualTo(new[] { Noisy }));
        }

        [Test]
        public void Load_IsThatOfAllMeasuredTime()
        {
            // One of two measured seconds has a quarter of the processors taken.
            Assert.That(Tests(101, 101, true).Load.CpuAverage, Is.EqualTo(12.5).Within(0.01));
        }

        [Test]
        public void Filter_MatchesTheNamesOnly()
        {
            string filter = Tests(20, 101, false).FilterOf(new[] { Noisy });

            Assert.That(filter, Does.Not.Contain("\"").And.Not.Contain(";"), "Unity's command line splits there");
            Assert.That(Noisy, Does.Match(filter));
            Assert.That(Noisy + "2", Does.Not.Match(filter));
            Assert.That(Quiet, Does.Not.Match(filter));
        }

        /// <summary>A test in a quiet second and one in a second in which a browser takes a quarter of the processors and of the card.</summary>
        private TimedTests Tests(double cpuLimit, double gpuLimit, bool isPassed, string label = null, string message = Ceiling)
        {
            var record = new LoadRecord(1, 4);
            record.Add(Reading(0, 0, 0));
            record.Add(Reading(1, 4, 0));
            record.Add(Reading(2, 7, 25));
            var tests = new TimedTests(record, cpuLimit, gpuLimit);
            tests.Add(new TimedTest(Quiet, "Failed", null, Ceiling, null, "2026-12-29 01:00:00Z", "2026-12-29 01:00:01Z"));
            tests.Add(new TimedTest(Noisy, isPassed ? "Passed" : "Failed", label, message, null, "2026-12-29 01:00:01Z", "2026-12-29 01:00:02Z"));
            return tests;
        }

        private LoadReading Reading(int second, int idleSeconds, double gpu)
        {
            return new LoadReading
            {
                Time = Start.AddSeconds(second),
                IdleTicks = idleSeconds * TimeSpan.TicksPerSecond,
                Processes = new List<ProcessTime>(),
                Gpu = new List<GpuUse> { new GpuUse { ProcessId = 30, Engine = "3D", Percent = gpu } },
            };
        }
    }
}
