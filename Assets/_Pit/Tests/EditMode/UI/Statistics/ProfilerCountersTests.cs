using System.Collections;
using NUnit.Framework;
using Pit.UI.Statistics;
using Unity.Profiling;
using UnityEngine.TestTools;

namespace Pit.Tests.UI.Statistics
{
    /// <summary>The engine's own counters: a misspelt name would read 0 for ever.</summary>
    public sealed class ProfilerCountersTests
    {
        [TestCase(ProfilerCounters.MainThread, true)]
        [TestCase(ProfilerCounters.RenderThread, true)]
        [TestCase(ProfilerCounters.GraphicsCard, true)]
        [TestCase(ProfilerCounters.Memory, true)]
        [TestCase("GPU Frame Tine", false)]
        public void Name_KnownToTheEngine(string name, bool isKnown)
        {
            using var recorder = new ProfilerRecorder(name);

            Assert.That(recorder.Valid, Is.EqualTo(isKnown));
        }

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
