using System;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Internal;

namespace Pit.Tests.Timing
{
    public sealed class MeasuredTimeTests
    {
        private readonly DateTime _start = new DateTime(2026, 12, 29, 1, 0, 0, DateTimeKind.Utc);

        [Test]
        public void Lines_NameEachStretch_InUtc()
        {
            var measured = new MeasuredTime();
            measured.Add(_start.AddSeconds(1), 500.0);
            measured.Add(_start.AddSeconds(1.5), 10.0);
            // After a warm-up.
            measured.Add(_start.AddSeconds(4), 1000.0);

            Assert.That(measured.Lines(), Is.EqualTo(new[]
            {
                "[Measured] 2026-12-29T01:00:00.5000000Z 2026-12-29T01:00:01.5000000Z",
                "[Measured] 2026-12-29T01:00:03.0000000Z 2026-12-29T01:00:04.0000000Z",
            }));
        }

        [Test]
        public void Dispose_PrintsTheLines_Once()
        {
            var measured = new MeasuredTime();
            measured.Add(5.0);
            string line = measured.Lines().Single();

            measured.Dispose();
            measured.Dispose();

            string output = TestExecutionContext.CurrentContext.CurrentResult.Output;
            Assert.That(output.Split(new[] { line }, StringSplitOptions.None).Length - 1, Is.EqualTo(1));
        }
    }
}
