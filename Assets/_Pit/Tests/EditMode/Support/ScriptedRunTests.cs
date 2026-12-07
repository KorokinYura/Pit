using NUnit.Framework;

namespace Pit.Tests.Support
{
    public sealed class ScriptedRunTests
    {
        private const string SaveFlag = "-pitSaveDir";
        private const string ScriptFlag = "-pitSomeScript";

        [Test]
        public void BatchModeWithSaveDirectorySyncBurstAndScriptFlag_IsScripted()
        {
            var run = new ScriptedRun();

            Assert.That(run.IsScripted(new[] { "Unity.exe", "-batchmode", SaveFlag, "X:/save", SynchronousBurst.Flag, ScriptFlag }, true, ScriptFlag), Is.True);
        }

        [Test]
        public void MissingAnyMarker_NotScripted()
        {
            var run = new ScriptedRun();

            Assert.That(run.IsScripted(new[] { "Unity.exe", SaveFlag, "X:/save", SynchronousBurst.Flag, ScriptFlag }, false, ScriptFlag), Is.False, "an open editor");
            Assert.That(run.IsScripted(new[] { "Unity.exe", "-batchmode", SynchronousBurst.Flag, ScriptFlag }, true, ScriptFlag), Is.False, "no save directory");
            Assert.That(run.IsScripted(new[] { "Unity.exe", "-batchmode", SaveFlag, " ", SynchronousBurst.Flag, ScriptFlag }, true, ScriptFlag), Is.False, "a blank save directory");
            Assert.That(run.IsScripted(new[] { "Unity.exe", "-batchmode", SaveFlag, "X:/save", ScriptFlag }, true, ScriptFlag), Is.False, "Burst not synchronous");
        }

        /// <summary>
        /// tools/run-editmode-tests.ps1 passes the save directory and synchronous Burst too, so a broad -Filter there must not
        /// count as the script a test asks for.
        /// </summary>
        [Test]
        public void TheTestScriptsFlagsWithoutTheScriptFlag_NotScripted()
        {
            var run = new ScriptedRun();

            Assert.That(run.IsScripted(new[] { "Unity.exe", "-batchmode", SaveFlag, "X:/save", SynchronousBurst.Flag }, true, ScriptFlag), Is.False);
        }
    }
}
