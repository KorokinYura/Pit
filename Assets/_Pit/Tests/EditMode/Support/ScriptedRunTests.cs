using NUnit.Framework;

namespace Pit.Tests.Support
{
    public sealed class ScriptedRunTests
    {
        private const string SaveFlag = "-pitSaveDir";

        [Test]
        public void BatchModeWithSaveDirectoryAndSyncBurst_IsScripted()
        {
            var run = new ScriptedRun();

            Assert.That(run.IsScripted(new[] { "Unity.exe", "-batchmode", SaveFlag, "X:/save", SynchronousBurst.Flag }, true), Is.True);
        }

        [Test]
        public void MissingAnyMarker_NotScripted()
        {
            var run = new ScriptedRun();

            Assert.That(run.IsScripted(new[] { "Unity.exe", SaveFlag, "X:/save", SynchronousBurst.Flag }, false), Is.False, "an open editor");
            Assert.That(run.IsScripted(new[] { "Unity.exe", "-batchmode", SynchronousBurst.Flag }, true), Is.False, "no save directory");
            Assert.That(run.IsScripted(new[] { "Unity.exe", "-batchmode", SaveFlag, " ", SynchronousBurst.Flag }, true), Is.False, "a blank save directory");
            Assert.That(run.IsScripted(new[] { "Unity.exe", "-batchmode", SaveFlag, "X:/save" }, true), Is.False, "Burst not synchronous");
        }
    }
}
