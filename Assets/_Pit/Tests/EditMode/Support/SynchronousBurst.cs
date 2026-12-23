using System;
using System.Linq;
using NUnit.Framework;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Whether the editor compiles Burst synchronously, which timed tests need. By default the editor compiles Burst in
    /// the background and runs managed code until it is done, so a timed test soon after a code change measures that
    /// managed fallback. The editor's command-line flag makes every compilation synchronous from startup (the
    /// <c>BurstCompiler.Options</c> switch set from a test comes too late for the systems requested at domain load);
    /// <c>tools/run-editmode-tests.ps1</c> passes it, and so does GitHub's run (<c>.github/workflows/ci.yml</c>), which
    /// leaves the timed tests out by their category: such a test needs <c>[Category("Performance")]</c> as well.
    /// </summary>
    public sealed class SynchronousBurst
    {
        public const string Flag = "--burst-force-sync-compilation";

        public bool IsForced => Environment.GetCommandLineArgs().Contains(Flag);

        /// <summary>Ignores the calling test (or fixture, from a one-time setup) unless Burst compiles synchronously.</summary>
        public void Require()
        {
            if (!IsForced)
            {
                Assert.Ignore($"Timed test: needs the editor started with {Flag}, as tools/run-editmode-tests.ps1 does.");
            }
        }
    }
}
