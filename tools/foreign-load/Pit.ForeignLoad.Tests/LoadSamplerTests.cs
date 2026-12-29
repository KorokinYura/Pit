using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;

namespace Pit.ForeignLoad.Tests
{
    public sealed class LoadSamplerTests
    {
        private const int PeriodMs = 5;
        private const int PatienceMs = 5000;

        [Test]
        public void Sampler_ReadsUntilStopped()
        {
            var reader = new Reader();
            var sampler = new LoadSampler(reader, 1, 4, PeriodMs);
            sampler.Start();
            Assert.That(SpinWait.SpinUntil(() => reader.Count > 3, PatienceMs), Is.True);
            sampler.Stop();

            int count = reader.Count;
            Assert.That(sampler.Record.Samples, Is.Not.Empty);
            Assert.That(sampler.Error, Is.Null);
            Assert.That(reader.IsDisposed, Is.True);
            Thread.Sleep(PeriodMs * 5);
            Assert.That(reader.Count, Is.EqualTo(count));
        }

        [Test]
        public void Sampler_ABrokenReading_EndsItWithTheReason()
        {
            var sampler = new LoadSampler(new Reader { BreaksAt = 3 }, 1, 4, PeriodMs);
            sampler.Start();
            Assert.That(SpinWait.SpinUntil(() => sampler.Error != null, PatienceMs), Is.True);
            sampler.Stop();

            Assert.That(sampler.Error, Is.EqualTo("no counter"));
        }

        [Test]
        public void Stop_AReadingThatHangs_IsNotWaitedForForever()
        {
            using (var release = new ManualResetEvent(false))
            {
                var reader = new Reader { Hold = release };
                var sampler = new LoadSampler(reader, 1, 4, PeriodMs) { PatienceMs = 20 };
                sampler.Start();
                Assert.That(SpinWait.SpinUntil(() => reader.Count > 0, PatienceMs), Is.True);

                sampler.Stop();

                Assert.That(sampler.Error, Is.Not.Null);
                Assert.That(sampler.Record.Samples, Is.Empty, "the thread may still write to its own record");
                release.Set();
            }
        }

        private sealed class Reader : ILoadReader
        {
            public int Count;
            public int BreaksAt = int.MaxValue;
            public bool IsDisposed;
            public ManualResetEvent Hold;

            public LoadReading Read()
            {
                Count++;
                if (Hold != null)
                {
                    Hold.WaitOne();
                }

                if (Count >= BreaksAt)
                {
                    throw new InvalidOperationException("no counter");
                }

                return new LoadReading { Time = DateTime.UtcNow, Processes = new List<ProcessTime>() };
            }

            public void Dispose()
            {
                IsDisposed = true;
            }
        }
    }
}
