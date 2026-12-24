using System.Collections;
using NUnit.Framework;
using Pit.UI.Statistics;
using UnityEngine.TestTools;

namespace Pit.Tests.UI.Statistics
{
    /// <summary>The engine's own counters: a misspelt name would read 0 for ever.</summary>
    public sealed class ProfilerCountersTests
    {
        [UnityTest]
        public IEnumerator Memory_ReadOnlyWhileStarted()
        {
            using var counters = new ProfilerCounters();
            Assert.That((counters.ProcessorMs, counters.GraphicsCardMs, counters.MemoryBytes), Is.EqualTo((0.0, 0.0, 0L)), "not started");
            counters.Start();
            for (int i = 0; i < 5; i++)
            {
                yield return null;
            }

            Assert.That(counters.MemoryBytes, Is.GreaterThan(0L));
            counters.Stop();
            counters.Stop();
            Assert.That(counters.MemoryBytes, Is.Zero, "stopped");
        }
    }
}
